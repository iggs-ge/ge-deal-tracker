using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace GeDeals.Core.Shops;

/// <param name="ProductIds">Everything whose prices must be judged again, also products that something left.</param>
/// <param name="Changed">Known items with another price.</param>
/// <param name="Skipped">Without a usable price, an offer that has not begun, a normal price after its last day, or tobacco.</param>
public sealed record ShopStored(IReadOnlyList<long> ProductIds, int New, int Changed, int Skipped);

/// <summary>A page that says something impossible about what we know. Nothing of it is stored.</summary>
public sealed class SiteTroubleException(SiteTrouble trouble, string message) : FormatException(message)
{
    public SiteTrouble Trouble => trouble;
}

/// <summary>Stores what was read: item, product and the time with this price (docs/TECHNICAL_SHOPS.md, sections 5.4 and 6).</summary>
public sealed class ShopIngestor(AppDbContext db)
{
    public const decimal LowestPrice = 0.05m, HighestPrice = 1_000_000;
    private const int MaxTitle = 300, MostAttributes = 20, LongestName = 60, LongestValue = 200;
    /// <summary>With so many goods that we know, a page can be judged as a whole.</summary>
    private const int FewestForTrouble = 10;
    /// <summary>A thing that costs more than so many times the other is not joined by its title.</summary>
    private const int MostTimes = 2;
    private static readonly decimal[] WrongFactors = [10, 100, 0.1m, 0.01m];
    private static readonly string[] SizeNames = ["ზომა", "size", "size | ზომა", "shoe size", "ფეხსაცმლის ზომა", "აირჩიეთ ზომა"];
    /// <summary>"The same as before" counts for so many days: the longest time between two looks that can be chosen (14), and a week late.</summary>
    private const int SameAsBeforeDays = 21;
    /// <summary>Any number: what is stored in shops is stored one after the other, or two of them could make the same product twice.</summary>
    internal const string OneAtATime = "select pg_advisory_xact_lock(20261204)";

    /// <summary>What one page brought, all of it or nothing. Missing in a list says nothing about a thing that we know.</summary>
    /// <param name="readOn">Code of the source, or <see cref="ShopItem.Saved"/>.</param>
    /// <param name="listKey">Null: not a list, so the things stay in the one where they were found.</param>
    /// <param name="listKind">What the list mostly brings.</param>
    /// <param name="listPage">The page of the list, kept with each thing so that "Update now" can ask it again.</param>
    /// <param name="round">The round of the list stores the page (<see cref="ShopItem.RoundSeenAt"/>). False for every other reading: updates, imports, the extension.</param>
    public async Task<ShopStored> ApplyAsync(
        string readOn, string? listKey, IReadOnlyList<ShopDraft> drafts, DateTimeOffset now, CancellationToken ct, string? listKind = null, int? listPage = null, bool round = false)
    {
        await using var transaction = await BeginAsync(db, ct);
        var page = await PageAsync(readOn, listKey, [.. drafts.Select(d => d.ExternalId).Concat(drafts.Select(d => d.VariantOf).OfType<string>()).Distinct()], now, ct, listKind);
        page.ListPage = listKey is not null && listPage is { } number ? (short)Math.Clamp(number, 0, short.MaxValue) : null;
        page.Round = round;
        if (drafts.Any(d => d.Currency != ShopMoney.Gel))
            page.Rates = await RatesAsync(page.Today, ct);
        if (ShopBrands.SitesWithMarks.Contains(readOn))
            page.Brands = await ShopBrands.OfOtherSitesAsync(db, ct);
        var goods = drafts.Select(d => WithParent(page, d)).OfType<ShopDraft>().ToList();
        if (listKey is not null)
            CheckPage(page, goods);
        await LoadProductsAsync(page, goods, ct);
        foreach (var draft in goods)
            await StoreAsync(page, draft, null, ct);
        return await FinishAsync(page, transaction, ct);
    }

    /// <summary>A price that the customer typed. Typing it again for the same product and shop goes on with its history.</summary>
    /// <param name="productId">Null: what it is, is found like everything else.</param>
    /// <returns>Null: there is a newer price of this already, and the history goes forward only.</returns>
    public async Task<(ShopItem Item, ShopStored Stored)?> TypeAsync(ShopDraft draft, long? productId, DateTimeOffset seenAt, CancellationToken ct)
    {
        await using var transaction = await BeginAsync(db, ct);
        var page = await PageAsync(ShopItem.Typed, null, [], seenAt, ct);
        var shop = page.Shops.Find(draft.ShopCode, draft.ShopName, null);
        productId ??= await SameTypedAsync(draft, ct);
        var item = productId is { } id
            ? await db.ShopItems.Include(i => i.Product).SingleOrDefaultAsync(i => i.ReadOn == ShopItem.Typed && i.ProductId == id && i.ShopCode == shop.Code, ct)
            : null;
        if (item is not null && TbilisiTime.DayOf(seenAt) < item.SeenOn)
            return null;
        draft = draft with { ExternalId = item?.ExternalId ?? Guid.NewGuid().ToString("N"), ShopCode = shop.Code };
        if (item is not null)
            await AddAsync(page, item, ct);
        await LoadProductsAsync(page, [draft], ct);
        item = await StoreAsync(page, draft, productId, ct) ?? throw new ArgumentException("This price cannot be stored.");
        return (item, await FinishAsync(page, transaction, ct));
    }

    /// <summary>Another look at one thing that says nothing but its price. What it is, stays as it is.</summary>
    /// <param name="price">Null: the customer says that it is the same as before, also for the time between. A program gives the price that it read.</param>
    /// <returns>Null: there is no such item, or somebody looked later.</returns>
    public async Task<ShopStored?> LookAsync(long itemId, decimal? price, ShopStock stock, DateTimeOffset now, CancellationToken ct)
    {
        await using var transaction = await BeginAsync(db, ct);
        if (await db.ShopItems.AsNoTracking().SingleOrDefaultAsync(i => i.Id == itemId, ct) is not { } known || known.SeenAt > now)
            return null;
        var page = await PageAsync(known.ReadOn, null, [known.ExternalId], now, ct);
        var item = page.Items[known.ExternalId];
        if (item.GoneOn is not null)
        {
            item.ListKey = null; // it is still sold, but no list has it, so no list can say that it is gone
            page.Back.Add(item.Id);
        }
        (item.Stock, item.SeenAt, item.SeenOn, item.GoneOn) = (stock, now, page.Today, null);
        if (stock != ShopStock.SoldOut)
        {
            var amount = Math.Round(price ?? item.Price, 2, MidpointRounding.AwayFromZero);
            var between = price is null ? SameAsBeforeDays : ShopQueries.CurrentDays;
            var (old, reduced) = await StillReducedAsync(page, item, amount, item.PriceFor, between, ct);
            // It has the price after its last day too, so it was no offer until then.
            var (from, until) = item.OfferUntil < page.Today || amount != item.Price ? (null, null) : (item.OfferFrom, item.OfferUntil);
            SavePrice(page, item, amount, item.PriceFor, old, reduced, from, until, false, between);
            SetUnitPrice(item);
        }
        page.Touched.Add(item.Product!);
        return await FinishAsync(page, transaction, ct);
    }

    /// <summary>A price that the customer typed or saved, for a mistake. What was read is never deleted.</summary>
    /// <returns>Its product, which is gone too when nothing else is known of it. Null: there is no such price.</returns>
    public async Task<long?> DeleteAsync(long itemId, DateTimeOffset now, CancellationToken ct)
    {
        await using var transaction = await BeginAsync(db, ct);
        if (await db.ShopItems.AsNoTracking().SingleOrDefaultAsync(i => i.Id == itemId && (i.ReadOn == ShopItem.Typed || i.ReadOn == ShopItem.Saved), ct) is not { ProductId: var id } item)
            return null;
        await db.ShopPrices.Where(p => p.ItemId == itemId).ExecuteDeleteAsync(ct);
        await db.ShopItems.Where(i => i.Id == itemId).ExecuteDeleteAsync(ct);
        var page = await PageAsync(item.ReadOn, null, [], now, ct);
        if (await db.ShopItems.AnyAsync(i => i.ProductId == id, ct))
        {
            // It can have brought its own facts and a barcode that nobody else has.
            page.Described.Add(await db.ShopProducts.Include(p => p.Items).SingleAsync(p => p.Id == id, ct));
            if (item.Barcode is not null && !await db.ShopItems.AnyAsync(i => i.ProductId == id && i.Barcode == item.Barcode, ct))
                await db.ShopProducts.Where(p => p.Id == id && p.Barcode == item.Barcode).ExecuteUpdateAsync(s => s.SetProperty(p => p.Barcode, (string?)null), ct);
        }
        else
        {
            // Nothing is left to show or to watch.
            await db.ShopTargets.Where(t => t.ProductId == id).ExecuteDeleteAsync(ct);
            await db.ShopProducts.Where(p => p.Id == id).ExecuteDeleteAsync(ct);
        }
        await FinishAsync(page, transaction, ct);
        return id;
    }

    /// <summary>The same words, brand, kind and size as something that the customer typed before.</summary>
    private async Task<long?> SameTypedAsync(ShopDraft draft, CancellationToken ct)
    {
        if (Barcode.Parse(draft.Barcode) is { } barcode)
            return await db.ShopItems.Where(i => i.ReadOn == ShopItem.Typed && i.Product!.Barcode == barcode).OrderBy(i => i.Id).Select(i => (long?)i.ProductId).FirstOrDefaultAsync(ct);
        var words = ShopText.Join(ShopText.Words(CleanTitle(ShopItem.Typed, draft, null)));
        var kind = ShopKinds.Get(draft.KindCode ?? ShopKinds.Other);
        var size = ShopSize.Of(draft.Title, draft.SizeAmount, draft.SizeUnit, kind);
        var brand = ShopIdentity.Plain(ShopBrands.Of(draft.Brand, draft.Title, kind));
        return (await db.ShopItems.AsNoTracking().Where(i => i.ReadOn == ShopItem.Typed && i.KindCode == draft.KindCode).OrderBy(i => i.Id).ToListAsync(ct))
            .FirstOrDefault(i => ShopText.Join(ShopText.Words(i.Title)) == words && (i.SizeAmount, i.SizeUnit) == (size?.Amount, size?.Unit)
                && ShopIdentity.Plain(i.Brand) == brand)?.ProductId;
    }

    /// <summary>Whoever changes goods of shops does it alone.</summary>
    /// <returns>Null: there is a transaction already.</returns>
    public static async Task<IDbContextTransaction?> BeginAsync(AppDbContext db, CancellationToken ct)
    {
        // "Save this page" looks first: it stores in a transaction of its own and takes it back.
        var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        await db.Database.ExecuteSqlRawAsync(OneAtATime, ct);
        return transaction;
    }

    private async Task<ShopStored> FinishAsync(Page page, IDbContextTransaction? transaction, CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
        foreach (var product in page.Described)
            Describe(product, [.. product.Items.OrderBy(i => i.Id)], page.Shops);
        await SaveStockAsync(page, ct);
        await db.SaveChangesAsync(ct);
        await Disappearances.BackAsync(db, page.Back, page.Today, ct);
        if (transaction is not null)
            await transaction.CommitAsync(ct);
        return new ShopStored([.. page.Touched.Select(p => p.Id)], page.New, page.Changed, page.Skipped);
    }

    private sealed class Page(string readOn, string? listKey, string? listKind, DateTimeOffset now, ShopFinder shops)
    {
        public string ReadOn => readOn;
        public string? ListKey => listKey;
        public string? ListKind => listKind;
        public DateTimeOffset Now => now;
        public DateOnly Today { get; } = TbilisiTime.DayOf(now);
        public ShopFinder Shops => shops;
        public Dictionary<string, string>? Brands { get; set; }
        public Dictionary<string, ShopItem> Items { get; } = [];
        /// <summary>Items that were gone and are seen again: their open case gets its return (docs/PLAN_0.13.md, section 5.5).</summary>
        public HashSet<long> Back { get; } = [];
        public Dictionary<ShopItem, ShopPrice> Newest { get; } = [];
        /// <summary>Everything that a thing of this page can belong to, with all its items. So no thing needs a question of its own.</summary>
        public List<ShopProduct> Known { get; } = [];
        /// <summary>What pricechek.ge calls the same as a thing here: the number of the product.</summary>
        public Dictionary<string, long> References { get; set; } = [];
        /// <summary>Shops whose goods can stand on their own site and on ekalata.gov.ge.</summary>
        public HashSet<string> OnBothSites { get; set; } = [];
        public HashSet<ShopProduct> Touched { get; } = [];
        /// <summary>Products whose facts are worked out again.</summary>
        public HashSet<ShopProduct> Described { get; } = [];
        public HashSet<ShopItem> NewStock { get; } = [];
        /// <summary>GEL for one, of the day.</summary>
        public Dictionary<string, decimal> Rates { get; set; } = [];
        /// <summary>Of the list, see <see cref="ShopItem.ListPage"/>.</summary>
        public short? ListPage { get; set; }
        /// <summary>The round of the list reads it, see <see cref="ShopItem.RoundSeenAt"/>.</summary>
        public bool Round { get; set; }
        /// <summary>A row of the data file reads it, and a round can be longer than a price is current.</summary>
        public bool ByRow { get; set; }
        /// <summary>Only of a shop that the customer added.</summary>
        public string[]? Sells { get; set; }
        /// <summary>What the customer said about categories of this site.</summary>
        public Dictionary<string, string> Kinds { get; set; } = [];
        public int New, Changed, Skipped;
    }

    private async Task<Page> PageAsync(string readOn, string? listKey, List<string> ids, DateTimeOffset now, CancellationToken ct, string? listKind = null)
    {
        var page = new Page(readOn, listKey, listKind, now, await ShopFinder.LoadAsync(db, ct));
        foreach (var row in await db.ShopItems.Include(i => i.Product).Where(i => i.ReadOn == readOn && ids.Contains(i.ExternalId))
                     .Select(i => new { Item = i, i.Product, Newest = i.Prices.OrderByDescending(p => p.FirstSeenAt).ThenByDescending(p => p.Id).FirstOrDefault() }).ToListAsync(ct))
        {
            page.Items.Add(row.Item.ExternalId, row.Item);
            if (row.Newest is not null)
                page.Newest.Add(row.Item, row.Newest);
        }
        if (await db.Sources.AsNoTracking().SingleOrDefaultAsync(s => s.Code == readOn && s.Reader != null, ct) is { } source)
            (page.ByRow, page.Sells) = (true, source.ReaderRow?.Sells);
        page.Kinds = await db.SiteKinds.Where(k => k.SourceCode == readOn).ToDictionaryAsync(k => k.SiteKind, k => k.KindCode, ct);
        return page;
    }

    private async Task<Dictionary<string, decimal>> RatesAsync(DateOnly day, CancellationToken ct) =>
        await db.ExchangeRates.Where(r => r.ValidFrom <= day && r.ValidFrom == db.ExchangeRates.Where(o => o.Currency == r.Currency && o.ValidFrom <= day).Max(o => o.ValidFrom))
            .ToDictionaryAsync(r => r.Currency, r => r.GelPerUnit, ct);

    /// <summary>A variant whose siblings cost something else is a thing of its own, and its parent is not shown beside it. All others are the parent itself.</summary>
    private static ShopDraft? WithParent(Page page, ShopDraft draft)
    {
        if (draft.VariantOf is null)
            return draft;
        if (page.Items.GetValueOrDefault(draft.VariantOf) is not { PriceFrom: true } parent)
            return null;
        if (draft.Price > 0)
        {
            parent.VariantOf = parent.ExternalId;
            page.Touched.Add(parent.Product!);
        }
        return draft with { Title = $"{parent.Title} {draft.Title}", Brand = parent.Brand, SiteKind = parent.SiteKind, Condition = parent.Condition, Url = draft.Url ?? parent.Url };
    }

    /// <summary>
    /// A selector that finds another number, or a shop that counts in tetri now, concerns many goods at once (docs/PLAN_MARKET.md, sections 3.3 and 4.6).
    /// </summary>
    private static void CheckPage(Page page, IReadOnlyList<ShopDraft> drafts)
    {
        var known = drafts.Where(d => page.Items.ContainsKey(d.ExternalId)).Select(d => (Draft: d, Item: page.Items[d.ExternalId])).ToList();
        if (known.Count < FewestForTrouble)
            return;
        if (known.Count(k => Read(page, k.Draft) is var read && IsOtherThing(k.Item, read.Barcode, read.Size, read.Title)) * 5 > drafts.Count)
            throw new SiteTroubleException(SiteTrouble.OtherThings, "Its numbers mean other goods now.");
        // What had no price at its last look says nothing here.
        var priced = known.FindAll(k => TbilisiTime.DayOf(k.Item.SeenAt) == k.Item.SeenOn);
        if (priced.Count >= FewestForTrouble
            && priced.Count(k => k.Draft.Price > 0 ? k.Draft.Currency != (k.Item.AskedIn ?? ShopMoney.Gel) : k.Draft.Stock != ShopStock.SoldOut) * 2 > priced.Count)
            throw new SiteTroubleException(SiteTrouble.NoPrices, "Most of its prices are gone, or in another currency.");
        var changed = known.Where(k => k.Draft.Price > 0 && k.Draft.PriceFor == k.Item.PriceFor).Select(k => k.Draft.Price / (k.Item.Asked ?? k.Item.Price)).Where(f => f != 1).ToList();
        if (changed.Count >= FewestForTrouble && WrongFactors.Any(w => changed.Count(f => Math.Abs(f / w - 1) < 0.01m) * 2 >= changed.Count))
            throw new SiteTroubleException(SiteTrouble.WrongPrices, "Its prices changed by the same factor of 10 or 100.");
    }

    /// <summary>Where a list page saw it, and whether that was its round.</summary>
    private static void Saw(Page page, ShopItem item)
    {
        if (page.ListPage is { } number)
            item.ListPage = number;
        if (page.Round)
            item.RoundSeenAt = page.Now;
    }

    /// <param name="Overruled">The kind of the site's category, when the title took the thing away from it (docs/PLAN_0.10.md, section 6.3).</param>
    private sealed record Facts(string Title, string? Barcode, ShopKind Kind, ShopAmount? Size, string? Brand, PriceFor PriceFor, string? FactKey, string? Overruled = null);

    /// <summary>What the page says about one thing, without a question to the database.</summary>
    private static Facts Read(Page page, ShopDraft draft)
    {
        var barcode = Barcode.Parse(draft.Barcode) ?? Barcode.OfMaker(draft.MakerCode);
        var title = CleanTitle(page.ReadOn, draft, barcode);
        var (kind, overruled) = draft.KindCode is { } code ? new ShopKindAnswer(ShopKinds.Get(code), null)
            : page.Items.GetValueOrDefault(draft.ExternalId)?.Product is { KindChosen: true } chosen ? new ShopKindAnswer(ShopKinds.Get(chosen.KindCode), null)
            : ShopKinds.Judge(page.ReadOn, draft.SiteKind, title, page.ListKind, page.Sells, draft.SiteKind is null ? null : page.Kinds.GetValueOrDefault(draft.SiteKind), PieceGel(draft));
        var size = ShopSize.Of(title, draft.SizeAmount, draft.SizeUnit, kind);
        var brand = ShopBrands.Of(draft.Brand, title, kind);
        if (brand is null && page.Brands is not null)
            brand = ShopBrands.OfMarked(title, kind, page.Brands);
        var priceFor = draft is { KindCode: null, PriceFor: PriceFor.Piece } && kind.ByWeight == true && size == new ShopAmount(1, ShopSize.Kilo) && barcode is null ? PriceFor.Kg : draft.PriceFor;
        // The titles of pricechek.ge are put together by the site, and it has put its shops together already.
        return new(title, barcode, kind, size, brand, priceFor, page.ReadOn == SourceCodes.Pricechek || !Joins(draft) ? null
            : ShopIdentity.FactKey(kind, brand, ShopFacts.Read(kind.Code, title, AttributesOf(draft), brand, page.ReadOn, draft.SiteKind), priceFor, title), overruled?.Code);
    }

    /// <summary>A device costs at least so much (docs/PLAN_0.10.md, section 6.1): only a price in lari for one piece says it.</summary>
    private static decimal? PieceGel(ShopDraft draft) => draft is { Currency: ShopMoney.Gel, PriceFor: PriceFor.Piece, PriceFrom: false } && draft.Price > 0 ? draft.Price : null;

    /// <summary>Each doubt means: it stays alone. At one shop the code of a copy is the barcode of the original.</summary>
    private static bool Joins(ShopDraft draft) => draft is { Condition: ShopCondition.New, PriceFrom: false, Currency: ShopMoney.Gel } && draft.PriceFor != PriceFor.NotSaid;

    /// <summary>All products that the goods of the page have now, or that have one of their keys.</summary>
    private async Task LoadProductsAsync(Page page, IReadOnlyCollection<ShopDraft> drafts, CancellationToken ct)
    {
        var (barcodes, codes, names, facts) = (new HashSet<string>(), new HashSet<string>(), new HashSet<string>(), new HashSet<string>());
        foreach (var draft in drafts)
        {
            var (read, item) = (Read(page, draft), page.Items.GetValueOrDefault(draft.ExternalId));
            foreach (var maker in new[] { draft.MakerCode, item?.MakerCode })
                if (CodeKeyOf(page.ReadOn, draft.ExternalId, read.Brand, maker) is { } code)
                    codes.Add(code);
            foreach (var barcode in new[] { read.Barcode, item?.Barcode }.OfType<string>())
                barcodes.Add(barcode);
            if (ShopIdentity.NameKey(read.Kind, read.Brand, read.Size, read.PriceFor, read.Title) is { } name)
                names.Add(name);
            if (read.FactKey is not null)
                facts.Add(read.FactKey);
        }
        var references = drafts.Select(d => $"{page.ReadOn}:{d.ExternalId}").ToList();
        page.References = (await db.ShopItems.Where(i => references.Contains(i.ShopRef!)).OrderBy(i => i.Id).Select(i => new { i.ShopRef, i.ProductId }).ToListAsync(ct))
            .DistinctBy(i => i.ShopRef).ToDictionary(i => i.ShopRef!, i => i.ProductId);
        var ids = page.Items.Values.Select(i => i.ProductId).Concat(page.References.Values).Distinct().ToList();
        var products = db.ShopProducts.Include(p => p.Items);
        var known = await products.Where(p => ids.Contains(p.Id)).ToListAsync(ct);
        if (barcodes.Count > 0)
            known.AddRange(await products.Where(p => barcodes.Contains(p.Barcode!)).ToListAsync(ct));
        if (codes.Count > 0)
            known.AddRange(await products.Where(p => codes.Contains(p.CodeKey!)).ToListAsync(ct));
        if (names.Count > 0)
            known.AddRange(await products.Where(p => names.Contains(p.NameKey!)).ToListAsync(ct));
        if (facts.Count > 0)
            known.AddRange(await products.Where(p => facts.Contains(p.FactKey!)).ToListAsync(ct));
        page.Known.AddRange(known.Distinct().OrderBy(p => p.Id));
        page.OnBothSites = [.. page.ReadOn == SourceCodes.Ekalata ? page.Shops.WithOwnSite()
            : await db.ShopItems.AnyAsync(i => i.ReadOn == SourceCodes.Ekalata && i.Shop!.OwnSourceCode == page.ReadOn, ct) ? page.Shops.WithOwnSite(page.ReadOn) : []];
    }

    /// <summary>The stock of a day on which it was another one than before.</summary>
    private async Task SaveStockAsync(Page page, CancellationToken ct)
    {
        if (page.NewStock.Count == 0)
            return;
        var ids = page.NewStock.Select(i => i.Id).ToList();
        var today = await db.ShopStock.Where(s => s.Day == page.Today && ids.Contains(s.ItemId)).ToDictionaryAsync(s => s.ItemId, ct);
        foreach (var item in page.NewStock)
        {
            if (!today.TryGetValue(item.Id, out var row))
                db.Add(row = new ShopStockDay { ItemId = item.Id, Day = page.Today });
            (row.Stock, row.StockCount) = (item.Stock, item.StockCount);
        }
    }

    private static void SetStock(Page page, ShopItem item, ShopStock stock, int? count, bool isNew)
    {
        if ((isNew || (item.Stock, item.StockCount) != (stock, count)) && page.ReadOn is not (ShopItem.Typed or ShopItem.Saved))
            page.NewStock.Add(item);
        (item.Stock, item.StockCount) = (stock, count);
    }

    private async Task AddAsync(Page page, ShopItem item, CancellationToken ct)
    {
        page.Items.Add(item.ExternalId, item);
        if (await db.ShopPrices.Where(p => p.ItemId == item.Id).OrderByDescending(p => p.FirstSeenAt).ThenByDescending(p => p.Id).FirstOrDefaultAsync(ct) is { } newest)
            page.Newest.Add(item, newest);
    }

    private static string CleanTitle(string readOn, ShopDraft draft, string? barcode)
    {
        var title = string.Join(' ', draft.Title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (readOn == ShopItem.Saved)
        {
            // Such a page can be of anybody, so everything that looks like a phone number goes. Codes that we know are none.
            foreach (var code in new[] { barcode, draft.Barcode, draft.MakerCode }.OfType<string>().Where(c => c.Length > 0))
                title = title.Replace(code, " ");
            title = PhoneNumbers.RedactAll(string.Join(' ', title.Split(' ', StringSplitOptions.RemoveEmptyEntries)));
        }
        else
            title = IsOfAnybody(draft) ? PhoneNumbers.RedactAll(title) : PhoneNumbers.RedactMobile(title);
        return title.Length <= MaxTitle ? title : title[..MaxTitle].TrimEnd();
    }

    /// <summary>An ad is written by a person.</summary>
    private static bool IsOfAnybody(ShopDraft draft) => draft.Condition is ShopCondition.Ad or ShopCondition.Auction;

    /// <summary>Null: skipped.</summary>
    private async Task<ShopItem?> StoreAsync(Page page, ShopDraft draft, long? productId, CancellationToken ct)
    {
        var (title, barcode, kind, size, brand, priceFor, factKey, overruled) = Read(page, draft);
        var price = Math.Round(draft.Price, 2, MidpointRounding.AwayFromZero);
        (decimal Price, string Currency)? asked = draft.Currency == ShopMoney.Gel ? null : (price, draft.Currency);
        if (asked is not null)
            price = Math.Round(price * page.Rates.GetValueOrDefault(draft.Currency), 2, MidpointRounding.AwayFromZero); // without a rate there is no price
        var item = page.Items.GetValueOrDefault(draft.ExternalId);
        ShopItem? Skip()
        {
            page.Skipped++;
            if (item is not null)
            {
                item.SeenAt = page.Now; // it is in the list, so it is not gone. But nobody saw a price of today
                Saw(page, item);
                if (draft.Stock == ShopStock.SoldOut && item.Stock != ShopStock.SoldOut)
                {
                    SetStock(page, item, ShopStock.SoldOut, draft.StockCount, isNew: false);
                    page.Touched.Add(item.Product!);
                }
            }
            return null;
        }
        if (price is < LowestPrice or > HighestPrice || title.Length == 0 || ShopKinds.IsTobacco(title))
            return Skip();
        var typed = page.ReadOn == ShopItem.Typed;
        var oldPrice = asked is null && draft.OldPrice > price && draft.OldPrice <= HighestPrice ? draft.OldPrice : null;
        // ekalata.gov.ge names a last day for normal prices too. It would stand in "Ends in the next 3 days".
        var reduced = oldPrice is not null || draft.Reduced;
        var (from, until) = reduced || typed ? (draft.OfferFrom, draft.OfferUntil) : (null, null);
        // What begins later is no price of today. The thing keeps the one it has until then.
        if (!typed && (draft.OfferFrom > page.Today || (!reduced && draft.OfferUntil < page.Today)))
            return Skip();

        if (item is not null && IsOtherThing(item, barcode, size, title))
        {
            // The number of the site means something else now. The old one keeps its history, and nobody can buy it there.
            SetStock(page, item, ShopStock.SoldOut, null, isNew: false);
            item.ExternalId = $"{item.ExternalId}~{item.Id}";
            page.Touched.Add(item.Product!);
            await db.SaveChangesAsync(ct);
            page.Items.Remove(draft.ExternalId);
            item = null;
        }
        if (draft.SaysNoOldPrice && oldPrice is null && item is not null)
        {
            var (earlier, still) = await StillReducedAsync(page, item, price, priceFor, ShopQueries.CurrentDays, ct);
            (oldPrice, reduced) = (earlier, reduced || still);
        }
        barcode ??= item?.Barcode; // a page that leaves it out changes nothing
        var makerCode = string.IsNullOrWhiteSpace(draft.MakerCode) ? item?.MakerCode : draft.MakerCode.Trim();
        var shop = page.Shops.Find(draft.ShopCode, draft.ShopName, page.ReadOn == ShopItem.Saved ? PublicAddress.Parse(draft.Url) : null);

        var isNew = item is null;
        item ??= new ShopItem { ShopCode = shop.Code, ReadOn = page.ReadOn, ExternalId = draft.ExternalId, Title = title, KindCode = kind.Code, FirstSeenAt = page.Now, Price = price, PriceFor = priceFor, Asked = asked?.Price, AskedIn = asked?.Currency };
        var before = isNew ? default : FactsOf(item);
        var attributesBefore = item.Attributes;
        item.ShopCode = shop.Code;
        (item.Title, item.KindCode, item.Brand, item.MakerCode, item.Barcode, item.SizeAmount, item.SizeUnit) =
            (title, kind.Code, brand, makerCode, barcode, size?.Amount, size?.Unit);
        if (item.GoneOn is not null)
            page.Back.Add(item.Id);
        (item.Url, item.Place, item.SeenAt, item.SeenOn, item.GoneOn) = (draft.Url ?? item.Url, draft.Place, page.Now, page.Today, null);
        SetStock(page, item, draft.Stock, draft.StockCount, isNew);
        (item.Condition, item.PriceFrom, item.PublishedOn) = (draft.Condition, draft.PriceFrom, draft.PublishedOn ?? item.PublishedOn);
        item.VariantOf = draft.VariantOf ?? (draft.PriceFrom ? item.VariantOf : null);
        if (AttributesOf(draft) is var attributes && (attributes.Count != item.Attributes.Count || attributes.Except(item.Attributes).Any())) // the database has its own order
            item.Attributes = attributes;
        (item.SiteKind, item.ShopRef, item.OverruledKind) = (draft.SiteKind ?? item.SiteKind, draft.ShopRef ?? item.ShopRef, overruled);
        item.ListKey = page.ListKey ?? item.ListKey;
        Saw(page, item);
        if (draft.Sizes.Count > 0)
            item.Sizes = [.. draft.Sizes];
        else if (kind.Sized is not null && SizesIn(item.Attributes) is { Count: > 0 } named)
            item.Sizes = named;

        var product = productId is { } id ? await db.ShopProducts.Include(p => p.Items).SingleAsync(p => p.Id == id, ct)
            : Joins(draft) ? await ProductAsync(page, item, kind, size, priceFor, factKey, price, ct) : Own(page, item, null, null, null, null);
        if (productId is not null && kind.Code != product.KindCode)
            item.KindCode = product.KindCode;
        if (draft.ForWhom is { } whom)
            product.ForWhom = product.ForWhom is { } known && known != whom && whom != ShopAudience.Children && known != ShopAudience.Children ? ShopAudience.Unisex : whom;
        var left = !isNew && item.Product != product ? item.Product : null;
        item.Product = product;
        left?.Items.Remove(item);
        if (!product.Items.Contains(item))
            product.Items.Add(item);
        if (isNew)
        {
            db.Add(item);
            page.Items.Add(draft.ExternalId, item);
            page.New++;
        }
        if (item.Stock != ShopStock.SoldOut) // nobody can buy for this price, so it is no look at it
            SavePrice(page, item, price, priceFor, oldPrice, reduced, from, until, isNew, asked: asked);
        SetUnitPrice(item);

        page.Touched.Add(product);
        if (isNew || left is not null || FactsOf(item) != before || !ReferenceEquals(item.Attributes, attributesBefore))
            page.Described.Add(product);
        if (left is not null)
        {
            page.Touched.Add(left);
            page.Described.Add(left);
            // A line of "My list" goes with the thing it was made for. A typed price gives no message, so it cannot keep a line.
            if (left.Items.TrueForAll(i => i.ReadOn == ShopItem.Typed))
                foreach (var target in await db.ShopTargets.Where(t => t.ProductId == left.Id).ToListAsync(ct))
                    target.Product = product;
        }
        return item;
    }

    private static (string, string, string?, string?, string?, decimal?, string?, ShopCondition) FactsOf(ShopItem i) =>
        (i.Title, i.KindCode, i.Brand, i.MakerCode, i.Barcode, i.SizeAmount, i.SizeUnit, i.Condition);

    private static Dictionary<string, string> AttributesOf(ShopDraft draft) =>
        draft.Attributes.Where(a => a.Key.Length is > 0 and <= LongestName && a.Value.Length is > 0 and <= LongestValue).Take(MostAttributes)
            .ToDictionary(a => a.Key, a => IsOfAnybody(draft) ? PhoneNumbers.RedactAll(a.Value) : PhoneNumbers.RedactMobile(a.Value));

    /// <summary>The shop names its sizes, and not which of them are there. The same names also mean a bed or a screen, so only clothes and shoes are asked.</summary>
    private static List<ShopItemSize> SizesIn(IReadOnlyDictionary<string, string> attributes) =>
        [.. attributes.Where(a => SizeNames.Contains(a.Key.Trim().ToLowerInvariant())).SelectMany(a => a.Value.Split([',', '|', ';'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .Distinct().Select(s => new ShopItemSize(s, null))];

    /// <summary>Another title with another barcode or another size. With the same title the maker has a new barcode, or we read the size better now.</summary>
    private static bool IsOtherThing(ShopItem item, string? barcode, ShopAmount? size, string title) =>
        item.Title != title
        && ((item.Barcode is not null && barcode is not null && item.Barcode != barcode)
            || (item.SizeAmount is not null && size is { } s && (item.SizeAmount, item.SizeUnit) != (s.Amount, s.Unit)));

    internal static void SetUnitPrice(ShopItem item)
    {
        var size = item is { SizeAmount: { } amount, SizeUnit: { } sizeUnit } ? new ShopAmount(amount, sizeUnit) : (ShopAmount?)null;
        var unit = ShopSize.IsProbablyFor100Grams(item) ? null : ShopSize.UnitPrice(item.Price, item.PriceFor, size, ShopKinds.Get(item.KindCode).Unit);
        (item.UnitPrice, item.Unit) = (unit?.Price, unit?.Unit);
    }

    /// <summary>For a page that names no old price. Only a price that is back at the old one ends a sale.</summary>
    private async Task<(decimal? OldPrice, bool Reduced)> StillReducedAsync(Page page, ShopItem item, decimal price, PriceFor priceFor, int between, CancellationToken ct)
    {
        if (page.Newest.GetValueOrDefault(item) is not { Reduced: true })
            return (null, false);
        if ((item.Price, item.PriceFor) == (price, priceFor) && item.SeenOn >= page.Today.AddDays(-between))
            return (item.OldPrice, true);
        var old = await db.ShopPrices.Where(p => p.ItemId == item.Id && p.PriceFor == priceFor && p.OldPrice != null).OrderByDescending(p => p.FirstSeenAt)
            .Select(p => p.OldPrice).FirstOrDefaultAsync(ct);
        return (null, !(price >= old));
    }

    /// <param name="asked">What the shop asks, when that is not GEL. Another rate is no other price, so the history is in its currency.</param>
    /// <param name="between">So many days without a look are known too, when the price is the same.</param>
    private static void SavePrice(
        Page page, ShopItem item, decimal price, PriceFor priceFor, decimal? oldPrice, bool reduced, DateOnly? from, DateOnly? until, bool isNew, int between = ShopQueries.CurrentDays,
        (decimal Price, string Currency)? asked = null)
    {
        var newest = page.Newest.GetValueOrDefault(item);
        (item.Price, item.PriceFor, item.OldPrice, item.OfferFrom, item.OfferUntil, item.Asked, item.AskedIn) = (price, priceFor, oldPrice, from, until, asked?.Price, asked?.Currency);
        (price, var currency) = asked ?? (price, ShopMoney.Gel);
        // The first look can be on a page that names no old price, and the next page of the same day says it.
        if (newest is { Reduced: false } && reduced && (newest.Price, newest.PriceFor) == (price, priceFor) && TbilisiTime.DayOf(newest.FirstSeenAt) == page.Today)
            newest.Reduced = true;
        var gap = newest is null ? 0 : page.Today.DayNumber - TbilisiTime.DayOf(newest.LastSeenAt).DayNumber;
        // When the rounds of a site take weeks, the same price goes on, and nobody knows the days between. A price that was looked at often ends before
        // such a gap, and one with a gap ends when the looks come often again: so known days stay known.
        if (newest is not null && (newest.Price, newest.Currency, newest.PriceFor, newest.Reduced) == (price, currency, priceFor, reduced)
            && (newest.PriceFrom, newest.Condition) == (item.PriceFrom, item.Condition)
            && (gap <= between ? gap == 0 || newest.GapDays <= ShopQueries.CurrentDays : page.ByRow && (newest.LookDays == 1 || newest.GapDays > ShopQueries.CurrentDays)))
        {
            if (gap <= ShopQueries.CurrentDays || gap > between)
                newest.GapDays = (short)Math.Max(newest.GapDays, gap);
            if (gap > 0)
                newest.LookDays++;
            (newest.LastSeenAt, newest.OldPrice, newest.OfferFrom, newest.OfferUntil) = (page.Now, oldPrice, from, until);
            return;
        }
        if (!isNew && (newest?.Price, newest?.Currency) != (price, currency))
            page.Changed++;
        item.Prices.Add(page.Newest[item] = new ShopPrice
        {
            Price = price, Currency = currency, PriceFor = priceFor, OldPrice = oldPrice, Reduced = reduced, OfferFrom = from, OfferUntil = until, FirstOfferUntil = until,
            FirstSeenAt = page.Now, LastSeenAt = page.Now, LookDays = 1, PriceFrom = item.PriceFrom, Condition = item.Condition,
        });
    }

    // ---- which product ----

    private async Task<ShopProduct> ProductAsync(Page page, ShopItem item, ShopKind kind, ShopAmount? size, PriceFor priceFor, string? factKey, decimal price, CancellationToken ct)
    {
        var codeKey = CodeKeyOf(page.ReadOn, item.ExternalId, item.Brand, item.MakerCode);
        var nameKey = page.ReadOn == SourceCodes.Pricechek ? null : ShopIdentity.NameKey(kind, item.Brand, size, priceFor, item.Title);

        // pricechek.ge names the page of the shop, so this is the same thing without any doubt.
        if (page.References.TryGetValue($"{page.ReadOn}:{item.ExternalId}", out var named))
            return page.Known.Find(p => p.Id == named)!;

        if (item.Barcode is { } barcode)
        {
            if (page.Known.Find(p => p.Barcode == barcode) is { } same)
            {
                var others = same.Items.FindAll(i => i != item && i.ReadOn != ShopItem.Typed);
                // Two sizes under one code: one of the two facts is wrong, and we do not know which. A size that the customer typed separates no shops.
                if (item.SizeAmount is not null && others.Exists(o => o.SizeAmount is not null && (o.SizeAmount, o.SizeUnit) != (item.SizeAmount, item.SizeUnit)))
                    return Own(page, item, null, null, null, null);
                if (others.Count == 0)
                    same.NameKey = nameKey; // the name that was typed can have the wrong size in it
                same.FactKey ??= factKey;
                return same;
            }
            var joined = (codeKey is null ? null : page.Known.Find(p => p.CodeKey == codeKey && p.Barcode == null))
                ?? (ByName(page, item, nameKey) is { Count: > 0 } byName && byName.Where(n => n.Product.Barcode is null).ToList() is [{ Taken: false } one] ? one.Product : null)
                ?? ByFacts(page, item, ref factKey, codeKey, price)
                ?? await OnOtherSiteAsync(page, item, ct);
            if (joined is null)
                return Own(page, item, barcode, codeKey is not null && page.Known.Exists(p => p.CodeKey == codeKey) ? null : codeKey, nameKey, factKey);
            (joined.Barcode, joined.NameKey, joined.FactKey) = (barcode, joined.NameKey ?? nameKey, joined.FactKey ?? factKey);
            return joined;
        }
        if (codeKey is not null && page.Known.Find(p => p.CodeKey == codeKey) is { } coded)
        {
            coded.FactKey ??= factKey;
            return coded;
        }
        if (ByFacts(page, item, ref factKey, codeKey, price) is { } alike)
        {
            alike.CodeKey ??= codeKey;
            return alike;
        }
        if (codeKey is not null)
            return Own(page, item, null, codeKey, nameKey, factKey);
        var found = ByName(page, item, nameKey);
        return found.Count == 0 ? await OnOtherSiteAsync(page, item, ct) ?? Own(page, item, null, null, nameKey, factKey)
            : found.Where(f => !f.Taken).ToList() is [var only] ? only.Product
            : Own(page, item, null, null, null, factKey);
    }

    /// <summary>
    /// The one product of other shops with the same brand, model and facts. More than twice as dear is another thing until the customer says that it is not,
    /// and so is what they took apart. What was put together before stays together.
    /// </summary>
    /// <param name="factKey">Null afterwards: another number of this shop has the same one, so it does not tell the two apart.</param>
    private static ShopProduct? ByFacts(Page page, ShopItem item, ref string? factKey, string? codeKey, decimal price)
    {
        if (factKey is not { } key)
            return null;
        var same = page.Known.FindAll(p => p.FactKey == key && p.Items.Count > 0);
        if (item.Product is { } own && same.Contains(own) && own.Items.Exists(i => i != item && i.ReadOn != ShopItem.Typed))
            return own;
        same.Remove(item.Product!);
        if (same.Exists(p => p.Items.Exists(i => i != item && i.ReadOn == item.ReadOn && i.ShopCode == item.ShopCode)))
        {
            factKey = null;
            return null;
        }
        return same.FindAll(p => (p.Barcode is null || item.Barcode is null || p.Barcode == item.Barcode) && (p.CodeKey is null || codeKey is null || p.CodeKey == codeKey)
            && (item.Product is null || !(p.Apart.Contains(item.Product.Id) || item.Product.Apart.Contains(p.Id))) && !ShopFacts.Differ(p.Facts, ShopFacts.Read(item).Facts)
            && p.Items.Where(i => i.ReadOn != ShopItem.Typed && i.Compares).Select(i => i.Price).Append(price).ToList() is var prices && prices.Max() <= MostTimes * prices.Min()) is [var only] ? only : null;
    }

    /// <summary>pricechek.ge has put its shops together already. The names there end with the memory or the colour, so no code is made of them.</summary>
    private static string? CodeKeyOf(string readOn, string externalId, string? brand, string? makerCode) =>
        readOn == SourceCodes.Pricechek ? $"{SourceCodes.Pricechek}:{externalId.Split('|')[0]}" : ShopIdentity.CodeKey(brand, makerCode);

    /// <summary>Taken: another number of the same shop in the same place has this name too, so the name does not tell the two apart.</summary>
    private static List<(ShopProduct Product, bool Taken)> ByName(Page page, ShopItem item, string? nameKey) => nameKey is null ? [] :
        page.Known.FindAll(p => p.NameKey == nameKey && p.Items.Count > 0).ConvertAll(p => (p, p.Items.Exists(i => i != item && i.ReadOn == item.ReadOn && i.ShopCode == item.ShopCode)));

    /// <summary>
    /// The site of a shop and ekalata.gov.ge both show what it sells. The same words, kind and size there are one thing, but not when one of the
    /// two sites has several numbers with these words: nobody knows which is meant.
    /// </summary>
    private async Task<ShopProduct?> OnOtherSiteAsync(Page page, ShopItem item, CancellationToken ct)
    {
        var own = page.Shops.Get(item.ShopCode).OwnSourceCode;
        if (own is null || own == SourceCodes.Ekalata || item.SizeAmount is null || !page.OnBothSites.Contains(item.ShopCode) || (page.ReadOn != own && page.ReadOn != SourceCodes.Ekalata))
            return null;
        var other = page.ReadOn == own ? SourceCodes.Ekalata : own;
        await db.SaveChangesAsync(ct); // what this page brought before counts too
        var same = (await db.ShopItems.Include(i => i.Product!.Items)
            .Where(i => i.Id != item.Id && i.Condition == ShopCondition.New && (i.ReadOn == other || i.ReadOn == page.ReadOn) && i.ShopCode == item.ShopCode && i.KindCode == item.KindCode && i.SizeAmount == item.SizeAmount && i.SizeUnit == item.SizeUnit).ToListAsync(ct)).FindAll(i => SaysTheSame(i, item));
        return !same.Exists(i => i.ReadOn == page.ReadOn) && same.Select(i => i.Product!).Distinct().ToList() is [var one] && (one.Barcode is null || item.Barcode is null || one.Barcode == item.Barcode) ? one : null;
    }

    internal static bool SaysTheSame(ShopItem one, ShopItem other) =>
        (one.Brand is null || other.Brand is null || ShopIdentity.Plain(one.Brand) == ShopIdentity.Plain(other.Brand))
        && ShopText.Words(ShopSize.Without(one.Title)).Order(StringComparer.Ordinal).SequenceEqual(ShopText.Words(ShopSize.Without(other.Title)).Order(StringComparer.Ordinal));

    /// <summary>
    /// A product of its own with these keys. The one it has stays when nothing else was read for it, so that its page, its line of "My list" and
    /// what was typed there stay. Only a barcode that was typed for another thing is left behind.
    /// </summary>
    private ShopProduct Own(Page page, ShopItem item, string? barcode, string? codeKey, string? nameKey, string? factKey)
    {
        if (item.Product is { } own)
        {
            var otherBarcode = own.Barcode is not null && own.Barcode != item.Barcode;
            if (!own.Items.Exists(i => i != item && (otherBarcode || i.ReadOn != ShopItem.Typed)))
            {
                (own.Barcode, own.CodeKey, own.NameKey, own.FactKey) = (barcode, codeKey, nameKey, factKey);
                return own;
            }
        }
        var product = new ShopProduct { Barcode = barcode, CodeKey = codeKey, NameKey = nameKey, FactKey = factKey, KindCode = item.KindCode, CreatedAt = page.Now };
        db.Add(product);
        page.Known.Add(product);
        return product;
    }

    /// <summary>The facts of a product are those of the item that says the most, its words are those of all.</summary>
    /// <param name="items">All of it, in the order of their numbers.</param>
    internal static void Describe(ShopProduct product, List<ShopItem> items, ShopFinder shops)
    {
        if (items.Count == 0)
            return; // everything has left it
        var read = items.Where(i => i.ReadOn != ShopItem.Typed).ToList();
        var best = (read.Count > 0 ? read : items).OrderByDescending(Known).ThenByDescending(i => shops.Get(i.ShopCode).OwnSourceCode == i.ReadOn).First();
        var kind = ShopKinds.Get(product.KindChosen ? product.KindCode : best.KindCode);
        (product.KindCode, product.Condition, product.Brand, product.ModelCode, product.SizeAmount, product.SizeUnit) =
            (kind.Code, best.Condition, best.Brand, best.MakerCode, best.SizeAmount, best.SizeUnit);
        (product.ModelKey, product.Colour, product.Detail) =
            (ShopIdentity.ModelKey(best.Brand, best.MakerCode), ShopIdentity.Colour(best.MakerCode), ShopNames.DetailOf(kind, best.Title));
        product.Facts = ShopFacts.Merge((read.Count > 0 ? read : items).Select(i => ShopFacts.Read(i, kind.Code).Facts));
        // Only of new goods, and only to propose a pair (docs/PLAN_0.10.md, section 9.1).
        product.DeviceKey = product.Condition != ShopCondition.New ? null
            : read.Where(i => i.Compares && i.Condition == ShopCondition.New).Select(i => ShopModels.Of(kind.Code, i.Brand, i.Title, i.Attributes)?.Key).FirstOrDefault(k => k is not null);
        product.SearchText = ShopText.Join(items.Select(i => i.Title).Append(best.Brand).Append(best.MakerCode).Append(best.Barcode).SelectMany(ShopText.Words)
            .Concat(ShopKinds.SearchWords(kind)).Distinct());
    }

    private static int Known(ShopItem i) =>
        new object?[] { i.Brand, i.MakerCode, i.Barcode, i.SizeAmount }.Count(x => x is not null) + (ShopKinds.IsRest(i.KindCode) ? 0 : 2);
}
