using System.Globalization;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Shops;

internal sealed class ShopViewService(AppDbContext db, ShopWords words, TimeProvider clock) : IShopViewService
{
    private const int PageSize = 50, AlikeInBlock = 2, ProductsFound = 20, KindsFound = 6, PerhapsSameFound = 5, MostOfPreview = 10_000;
    /// <summary>"Ends in the next 3 days": today and two more.</summary>
    private const int EndsSoonDays = 2;
    /// <summary>So many days after the first price a price can be judged, and so long the page says it.</summary>
    private const int DaysToJudge = 14, DaysOfNews = 30;
    /// <summary>Good price, seen fall, cheapest of several shops, cheap per unit.</summary>
    private const int WorthALook = 4;
    /// <summary>More than this are not loaded. Then the table finds gives the page and the counts.</summary>
    private const int MostRows = 3000, MostOfHome = 1000;

    private DateOnly Today => TbilisiTime.Today(clock);

    // ---- overview ----

    public async Task<ShopsDto> GetShopsAsync(bool reads, CancellationToken ct)
    {
        var current = ShopQueries.Current(Today);
        var counts = await db.ShopItems.Where(current).GroupBy(i => i.ShopCode).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var seen = await db.ShopItems.GroupBy(i => i.ShopCode).Select(g => new { g.Key, On = g.Max(i => i.SeenOn) }).ToDictionaryAsync(x => x.Key, x => x.On, ct);
        var shops = (await db.Shops.AsNoTracking().OrderBy(s => s.Name).ToListAsync(ct)).Select(s => new ShopDto(
            s.Code, s.Name, s.Url, s.PrivateUse, s.OwnSourceCode, counts.GetValueOrDefault(s.Code), seen.TryGetValue(s.Code, out var on) ? on : null));
        return new([.. ShopKinds.All.Select(await KindsAsync(ct))], [.. shops], await ReadingAsync(reads, ct), ShopSeason.IsOn(Today));
    }

    /// <summary>With the number of current prices of the kind and everything below it.</summary>
    /// <param name="only">Counts only this kind and those below it.</param>
    private async Task<Func<ShopKind, ShopKindDto>> KindsAsync(CancellationToken ct, ShopKind? only = null)
    {
        // The current prices of each product, as the table finds has them.
        var sql = new FindSql();
        var of = only is null ? "" : $" and {sql.AnyOf("kind_code", ShopKinds.WithDescendants(only.Code))}";
        var counts = await sql.ReadAsync(db, $"select kind_code, sum(prices)::int from finds where product_id is not null and {sql.Current(Today)}{of} group by 1", r => (Kind: r.GetString(0), Count: r.GetInt32(1)), ct);
        return kind => KindDto(kind, counts.Where(c => ShopKinds.WithDescendants(kind.Code).Contains(ShopKinds.Get(c.Kind).Code)).Sum(c => c.Count));
    }

    private static ShopKindDto KindDto(ShopKind k, int count) => new(k.Code, k.Name, k.Parent, k.Unit, k.Sized, k.NewYear, k.NoReader, count);

    private async Task<ShopReadingDto> ReadingAsync(bool reads, CancellationToken ct)
    {
        var first = await db.ShopItems.Where(i => i.ReadOn != ShopItem.Typed && i.ReadOn != ShopItem.Saved).MinAsync(i => (DateTimeOffset?)i.FirstSeenAt, ct) is { } at
            ? TbilisiTime.DayOf(at) : (DateOnly?)null;
        var running = await db.CollectionRuns.Where(r => r.Kind == RunKind.Shop && r.Status == RunStatus.Running).OrderByDescending(r => r.Id)
            .Select(r => db.Sources.Where(s => s.Code == r.SourceCode).Select(s => s.Name).FirstOrDefault()).FirstOrDefaultAsync(ct);
        return new(reads, first, first?.AddDays(DaysToJudge), first is { } day && Today <= day.AddDays(DaysOfNews), running);
    }

    private async Task<ShopSettings> SettingsAsync(CancellationToken ct) => (await db.Settings.AsNoTracking().SingleAsync(ct)).Shops.WithAllBlocks();

    private async Task<List<ShopRow>> LoadAsync(FindSql sql, string where, string order, int most, CancellationToken ct)
    {
        var ids = await sql.ProductsAsync(db, where, order, most, ct);
        return ids.Count == 0 ? [] : await ShopRow.LoadAsync(db, p => ids.Contains(p.Id), Today, ct);
    }

    public async Task<ShopHomeDto> GetHomeAsync(bool reads, CancellationToken ct)
    {
        var settings = await SettingsAsync(ct);
        var filter = new ShopFilter(settings);
        var sql = new FindSql();
        var wanted = FindSql.And(["product_id is not null", sql.Current(Today), filter.Sql(sql)]);
        bool Fits(ShopRow row, ShopItem item) => item.StateOf(Today) == ShopState.Current && filter.WantsShop(item) && filter.SizeOf(row.Product, item) == ShopFilter.Result.Shown;

        ShopHomeBlockDto Block(ShopBlock block, int total) => new(block.Code, block.Value, block.Rows, total, [], [], null, [], []);
        async Task<ShopHomeBlockDto> LinesAsync(ShopBlock block, string where, Func<ShopItem, bool> takes, string order)
        {
            var rows = await LoadAsync(sql, where, FindService.OrderOf(order), MostOfHome, ct);
            var cheap = await CheapAsync(order, rows, ct);
            var found = Order(Collapse(rows.Select(r => Found(r, r.Best(i => Fits(r, i) && takes(i)), null, cheap)), order), order).ToList();
            // As in the list: above so many goods a product is counted for each line.
            var total = rows.Count < MostOfHome ? found.Count : (int)await sql.CountAsync(db,
                await sql.CountUpToAsync(db, where, FindService.MostCounted + 1, ct) > FindService.MostCounted ? "count(*)" : "count(distinct coalesce(model_key, id::text))", where, ct);
            return Block(block, total) with { Lines = [.. (block.Code == "worthALook" ? Mixed(found) : found).Take(block.Rows).Select(ToLine)] };
        }

        var blocks = new List<ShopHomeBlockDto>();
        var targets = settings.Blocks.Any(b => b is { Shown: true, Code: "myList" or "cheaper" }) ? await GetTargetsAsync(null, ct) : [];
        foreach (var block in settings.Blocks.Where(b => b.Shown))
        {
            switch (block.Code)
            {
                case "myList":
                    blocks.Add(Block(block, targets.Count) with { Targets = [.. targets.Where(t => t.Active).OrderByDescending(t => t.Reached).Take(block.Rows)] });
                    break;
                case "cheaper":
                    var cheaper = targets.Where(MyListCounts.IsCheaper).ToList();
                    blocks.Add(Block(block, cheaper.Count) with { Targets = [.. cheaper.Take(block.Rows)] });
                    break;
                case "newYear" when ShopSeason.IsOn(Today):
                    if (await NewYearAsync(sql, wanted, settings.Shops, ct) is var season && season.Parts.Sum(p => p.PriceCount) is > 0 and var total)
                        blocks.Add(Block(block, total) with { NewYear = season });
                    break;
                case "ideas":
                    var ideas = await ResellIdeas.FindAsync(db, await LoadAsync(sql, FindSql.And([wanted, ResellIdeas.Candidate]), ResellIdeas.Order, ResellIdeas.MostRows, ct), settings, Today, ct);
                    // Up to the money of the niches, so that a 500 GEL reseller does not see generators first.
                    var money = settings.Niches.Money;
                    var affordable = ideas.Ideas.FindAll(i => i.Line.Price.Price <= money);
                    blocks.Add(Block(block, affordable.Count) with { Value = money.ToString(CultureInfo.InvariantCulture), Ideas = [.. affordable.Take(block.Rows)] });
                    break;
                case "toSell":
                    var open = await FlipService.ToSellAsync(db, Today, ct);
                    blocks.Add(Block(block, open.Count) with { Flips = [.. open.Take(block.Rows)] });
                    break;
                case "worthALook":
                    blocks.Add(await LinesAsync(block, FindSql.And([wanted, $"rank <= {WorthALook}"]), i => i.Rank <= WorthALook, "best"));
                    break;
                case "endsSoon":
                    blocks.Add(await LinesAsync(block, FindSql.And([wanted, "offer_pct is not null", $"offer_until <= {sql.Add(Today.AddDays(EndsSoonDays))}"]),
                        i => ShopQueries.BelievableOld(i.Price, i.OldPrice) is not null && i.OfferUntil <= Today.AddDays(EndsSoonDays) && i.Verdict != ShopVerdict.CheckFirst, "ends"));
                    break;
                case "kind" when ShopKinds.Find(block.Value) is { } kind:
                    // The customer chose it, so "What I want to see" hides nothing here but shops and sizes.
                    blocks.Add(await LinesAsync(block, FindSql.And(["product_id is not null", sql.Current(Today), filter.Sql(sql, onlyShopsAndSizes: true), sql.AnyOf("kind_code", ShopKinds.WithDescendants(kind.Code))]), _ => true, "best"));
                    break;
                case "search" when settings.SavedSearches.Any(s => s.Name == block.Value):
                case "secondHand":
                case "brief":
                case "dataToday":
                    blocks.Add(Block(block, 0)); // the web app asks for these
                    break;
            }
        }
        blocks.RemoveAll(b => b is { Code: "worthALook" or "endsSoon", Total: 0 });
        return new(blocks, await ReadingAsync(reads, ct), filter.HidesAnything, settings.HintClosed);
    }

    /// <summary>The best two of a kind and of a shop, and the others after them: three mainboards of one shop are one piece of news.</summary>
    private static IEnumerable<Line> Mixed(List<Line> lines)
    {
        var first = new List<Line>();
        foreach (var line in lines)
            if (first.Count(f => f.Row.Kind == line.Row.Kind) < AlikeInBlock && first.Count(f => f.Item.ShopCode == line.Item.ShopCode) < AlikeInBlock)
                first.Add(line);
        return first.Concat(lines.Except(first));
    }

    public async Task<ShopNewYearDto> GetNewYearAsync(bool mine, CancellationToken ct)
    {
        var settings = mine ? await SettingsAsync(ct) : new();
        var sql = new FindSql();
        return await NewYearAsync(sql, FindSql.And(["product_id is not null", sql.Current(Today), new ShopFilter(settings).Sql(sql)]), settings.Shops, ct);
    }

    /// <param name="shops">Only their prices count. Empty: all.</param>
    private async Task<ShopNewYearDto> NewYearAsync(FindSql sql, string wanted, string[] shops, CancellationToken ct)
    {
        var parts = new List<ShopPartDto>();
        var prices = shops.Length == 0 ? "prices" : $"(select count(*) from unnest(shops) s where s = any({sql.Add(shops)}))";
        foreach (var part in ShopSeason.Parts)
        {
            var counts = (await sql.ReadAsync(db, $"select kind_code, sum({prices})::int from finds where {FindSql.And([wanted, ShopSeason.Sql(sql, part, Today)])} group by 1", r => (r.GetString(0), r.GetInt32(1)), ct)).ToDictionary();
            parts.Add(new(part, counts.Values.Sum(),
                [.. ShopKinds.All.Where(k => counts.GetValueOrDefault(k.Code) > 0 || (k.NewYear == part && !ShopKinds.Children(k.Code).Any())).Select(k => KindDto(k, counts.GetValueOrDefault(k.Code)))]));
        }
        return new(ShopSeason.IsOn(Today), ShopSeason.NewYearsEve(Today), ShopSeason.FirstPart(Today), parts);
    }

    // ---- one list for all screens ----

    /// <param name="Products">With other colours of the same model.</param>
    /// <param name="Cheap">Far below the middle of its kind (<c>finds.cheap_for_kind</c>): last in "Best first", as in the table finds.</param>
    private sealed record Line(ShopRow Row, ShopItem Item, ShopSection Section, int Products, bool Cheap = false);

    /// <param name="unit">In which the list is compared. Null: in none.</param>
    /// <param name="cheap">Products far too cheap for their kind, see <see cref="CheapAsync"/>.</param>
    private Line? Found(ShopRow row, ShopItem? item, string? unit, IReadOnlySet<long>? cheap = null) => item is null ? null : new(row, item, item.StateOf(Today) switch
    {
        ShopState.Current => unit is null ? ShopSection.Current
            : item.UnitPrice is null || item.CheckSize ? ShopSection.NoSize
            : item.Unit == unit ? ShopSection.Current : ShopSection.OtherUnit,
        ShopState.SoldOut => ShopSection.SoldOut,
        _ => ShopSection.Old,
    }, 1, cheap?.Contains(row.Product.Id) == true);

    /// <summary>Only "Best first" asks it.</summary>
    private async Task<IReadOnlySet<long>?> CheapAsync(string order, List<ShopRow> rows, CancellationToken ct)
    {
        if (order != "best" || rows.Count == 0)
            return null;
        var ids = rows.ConvertAll(r => r.Product.Id);
        return (await db.Finds.Where(f => f.CheapForKind && ids.Contains(f.ProductId!.Value)).Select(f => f.ProductId!.Value).ToListAsync(ct)).ToHashSet();
    }

    /// <summary>A jacket in 12 colours is one line. Food has no models.</summary>
    private static IEnumerable<Line> Collapse(IEnumerable<Line?> lines, string order) => lines.OfType<Line>()
        .GroupBy(l => l.Row is { Kind.Unit: null, Product.ModelKey: { } model } ? model : "#" + l.Row.Product.Id)
        .Select(g => Order(g, order).First() with { Products = g.Count() });

    private static IEnumerable<Line> Order(IEnumerable<Line> lines, string order)
    {
        var sections = lines.OrderBy(l => l.Section);
        return (order switch
        {
            "unit" => sections.ThenBy(l => l.Item.IsFarFromKind ? decimal.MaxValue : l.Item.UnitPrice ?? decimal.MaxValue),
            "ends" => sections.ThenBy(l => l.Item.OfferUntil ?? DateOnly.MaxValue).ThenBy(l => l.Item.Rank),
            "difference" => sections.ThenByDescending(l => Difference(l.Row) ?? -1),
            "discount" => sections.ThenByDescending(l => ShopQueries.BelievableOld(l.Item.Price, l.Item.OldPrice) is { } old && l.Item.ReadOn != SourceCodes.Pricechek ? ShopVerdicts.Below(l.Item.Price, old) : -1),
            "best" => sections.ThenBy(l => l.Cheap).ThenBy(l => l.Item.Rank).ThenByDescending(l => l.Item.RankPct),
            _ => sections,
        }).ThenBy(l => l.Item.Price).ThenBy(l => l.Row.Product.Id);
    }

    private static decimal? Difference(ShopRow row) => row.Resell() is { } r ? ShopVerdicts.Below(r.Cheapest.Price, r.Next.Price) : null;

    public async Task<ShopPricesDto> GetPricesAsync(ShopPriceQuery query, CancellationToken ct)
    {
        var settings = await SettingsAsync(ct);
        var filter = new ShopFilter(settings);
        var asksWords = ShopText.Words(query.Q).Length > 0;
        var kind = ShopKinds.Find(query.Kind);
        var kinds = kind is null ? null : ShopKinds.WithDescendants(kind.Code).ToList();
        var asked = kind is not null || asksWords || query.Model is not null;
        var onlyCurrent = !asked || query.Offers || query.ValidOn is not null;
        var mine = query.Mine ?? !asked;
        var sql = new FindSql();
        // The list of a kind compares its prices, and a used phone is no cheaper phone. Other conditions are in /finds.
        var among = FindSql.And(["product_id is not null", kinds is null ? null : $"{sql.AnyOf("kind_code", kinds)} and condition = '{ShopCondition.New}'", query.Model is null ? null : $"product_id in (select id from shop_products where model_key = {sql.Add(query.Model)})",
            onlyCurrent ? sql.Current(Today) : null, query.Part is null ? null : ShopSeason.Sql(sql, query.Part, Today), query.For is { } whom ? FindService.ForSql(whom) : null,
            query.ProductIds is { } only ? $"product_id = any({sql.Add(only.ToArray())})" : null]);

        List<ShopRow> rows = [];
        if (asksWords && ShopSuggest.IsLink(query.Q!))
            rows = ShopSuggest.LinkKey(query.Q!) is { } key ? await LoadAsync(sql, FindSql.And([among, sql.Link(key)]), "product_id + 0", 1, ct) : []; // see ShopSuggest.LinkOfAsync
        else
            foreach (var spelling in asksWords ? SearchText.Spellings(query.Q!) : [""])
            {
                var where = FindSql.And([among, asksWords ? sql.Words(WordsOf(spelling)) : null]);
                var ids = await sql.ProductsAsync(db, where, "product_id", MostRows + 1, ct);
                if (ids.Count > MostRows)
                    return await ManyAsync(sql, where, query, kind, onlyCurrent, mine, filter, ct);
                rows = await ShopRow.LoadAsync(db, p => ids.Contains(p.Id), Today, ct);
                if (asksWords)
                    rows = Named(spelling, rows, r => r.Product).Found;
                if (rows.Count > 0)
                    break;
            }

        var ofShops = query.Shop?.Split(ShopPriceQuery.Or);
        bool Offer(ShopItem i) => ShopQueries.BelievableOld(i.Price, i.OldPrice) is not null && i.StateOf(Today) == ShopState.Current;
        bool Fits(ShopItem i) =>
            (ofShops is null || ofShops.Contains(i.ShopCode)) && (query.PriceFor is null || i.PriceFor == query.PriceFor)
            && (query.Min is null || i.Price >= query.Min) && (query.Max is null || i.Price <= query.Max)
            && (!query.Offers || Offer(i)) && (!onlyCurrent || i.StateOf(Today) == ShopState.Current);

        var (hidden, noKnownSize) = (0, 0);
        var shown = new List<(ShopRow Row, Func<ShopItem, bool> Takes)>();
        var ofBrands = query.Brand?.Split(ShopPriceQuery.Or).Select(ShopBrands.Same).ToArray();
        foreach (var row in rows.Where(r => ofBrands is null || Array.Exists(ofBrands, same => same(r.Product.Brand))))
        {
            if (!row.Items.Exists(Fits))
                continue;
            if (mine && !(filter.Wants(row.Product) && row.Items.Exists(i => Fits(i) && filter.WantsShop(i))))
            {
                hidden++;
                continue;
            }
            bool Takes(ShopItem i) => Fits(i) && (!mine || filter.WantsShop(i));
            var sizes = row.Items.Where(Takes).Select(i => SizeFits(query.Size, mine, filter, row.Product, i)).ToList();
            if (sizes.Contains(ShopFilter.Result.Shown))
                shown.Add((row, i => Takes(i) && SizeFits(query.Size, mine, filter, row.Product, i) == ShopFilter.Result.Shown));
            else if (sizes.Contains(ShopFilter.Result.NoKnownSize))
                noKnownSize++;
            else if (query.Size is null or "my")
                hidden++;
        }

        var offers = shown.SelectMany(s => s.Row.Items.Where(i => s.Takes(i) && Offer(i))).ToList();
        var day = query.ValidOn ?? (ShopSeason.IsOn(Today) ? ShopSeason.NewYearsEve(Today) : null);
        var valid = day is { } until && offers.Exists(o => o.OfferUntil is not null)
            ? new ShopValidDto(until, offers.Count(o => o.OfferUntil >= until), offers.Count(o => o.OfferUntil < until), offers.Count(o => o.OfferUntil is null)) : null;

        var order = query.Order ?? (kind?.Unit is null ? "best" : "unit");
        // Dates, discounts and differences have nothing to do with a size.
        var unit = order is "unit" ? kind?.Unit : null;
        var cheap = await CheapAsync(order, rows, ct);
        var found = shown.Select(s => Found(s.Row, s.Row.Best(i => s.Takes(i) && (query.ValidOn is null || (Offer(i) && i.OfferUntil >= query.ValidOn))), unit, cheap));
        var lines = Order(query.Model is null ? Collapse(found, order) : found.OfType<Line>(), order).ToList();
        ShopLineDto InSize(Line line)
        {
            var dto = ToLine(line);
            return dto with { Price = dto.Price with { Facts = FactsInSize(dto.Price.Facts, line, i => SizeFits(query.Size, mine, filter, line.Row.Product, i) != ShopFilter.Result.Hidden) } };
        }
        var current = shown.SelectMany(s => s.Row.Items.Where(i => s.Takes(i) && i.StateOf(Today) == ShopState.Current)).ToList();
        var all = rows.SelectMany(r => r.Items.Where(i => i.StateOf(Today) == ShopState.Current).Select(i => (r.Product, Item: i))).ToList();
        return new(
            kind is null ? null : (await KindsAsync(ct, kind))(kind), lines.Count, current.Count, current.Select(i => i.ShopCode).Distinct().Count(),
            current.Count == 0 ? null : current.Max(i => i.SeenOn), [.. lines.Skip((query.Page - 1) * PageSize).Take(PageSize).Select(InSize)], query.Page, PageSize,
            lines.Count(l => l.Section == ShopSection.NoSize), lines.Count(l => l.Section is ShopSection.Old or ShopSection.SoldOut), noKnownSize, hidden, valid,
            Options(all.Select(x => (x.Item.ShopCode, x.Item.Shop!.Name))), ShopBrands.Counted(all.Select(x => (x.Product.Brand, 1))),
            Options(all.SelectMany(x => ShopSuggest.SizesOf(x.Product, x.Item)).Select(s => (s, s))),
            null, []); // the endpoint asks the plan of the reading
    }

    /// <summary>
    /// The same list when it is too long to load: the page is sorted and everything is counted in the table finds. A product counts as one line with its
    /// cheapest price, also when the filters would show a dearer one.
    /// </summary>
    private async Task<ShopPricesDto> ManyAsync(FindSql sql, string among, ShopPriceQuery query, ShopKind? kind, bool onlyCurrent, bool mine, ShopFilter filter, CancellationToken ct)
    {
        var known = await words.GetAsync(db, Today, ct);
        var (current, sized) = (sql.Current(Today), sql.AnyOf("kind_code", ShopKinds.All.Where(k => k.Sized is not null).Select(k => k.Code)));
        var asked = FindSql.And([among,
            query.Brand is { } brand ? sql.AnyOf("brand", brand.Split(ShopPriceQuery.Or).SelectMany(b => known.SpellingsOf(b).Append(b))) : null,
            query.Shop is { } shop ? sql.Overlaps("shops", shop.Split(ShopPriceQuery.Or)) : null,
            query.PriceFor is { } priceFor ? $"exists (select from shop_items i where i.product_id = finds.product_id and i.price_for = '{priceFor}')" : null,
            query.Min is { } min ? $"price >= {sql.Add(min)}" : null, query.Max is { } max ? $"price <= {sql.Add(max)}" : null,
            query.Offers ? "offer_pct is not null" : null]);
        var size = query.Size is null ? null : query.Size == "my" ? filter.SizesSql(sql) : FindService.SizeSql(sql, query.Size);
        var shown = FindSql.And([asked, size, mine ? filter.Sql(sql) : null]);
        var listed = query.ValidOn is { } on ? FindSql.And([shown, "offer_pct is not null", $"offer_until >= {sql.Add(on)}"]) : shown;

        var order = query.Order ?? (kind?.Unit is null ? "best" : "unit");
        var unit = order is "unit" ? kind?.Unit : null;
        var hits = await FindService.PageAsync(db, sql, listed, (onlyCurrent ? "" : $"({current}) desc, ") + FindService.OrderOf(order, unit), query.Page, ct);
        var ids = hits.ConvertAll(h => h.ProductId!.Value);
        var rows = (await ShopRow.LoadAsync(db, p => ids.Contains(p.Id), Today, ct)).ToDictionary(r => r.Product.Id);
        var ofShops = query.Shop?.Split(ShopPriceQuery.Or);
        var lines = hits.Where(h => rows.ContainsKey(h.ProductId!.Value)).Select(h => (Hit: h, Row: rows[h.ProductId!.Value]))
            .Select(x => Found(x.Row, x.Row.Best(i => ofShops?.Contains(i.ShopCode) != false && SizeFits(query.Size, mine, filter, x.Row.Product, i) == ShopFilter.Result.Shown) ?? x.Row.Best(_ => true), unit)! with { Products = x.Hit.Colours });

        // Above so many goods, as in the table finds, the filters have no counts and a product is counted for each line: else 500,000 goods need seconds.
        var few = await sql.CountUpToAsync(db, FindSql.And([among, current]), FindService.MostCounted + 1, ct) <= FindService.MostCounted;
        var products = few ? "count(distinct coalesce(model_key, id::text))" : "count(*)";
        async Task<IReadOnlyList<ShopOptionDto>> OptionsAsync(string value, string from) => !few ? [] :
            Options((await sql.ReadAsync(db, $"select {value}, count(*)::int from finds{from} where {FindSql.And([among, current])} group by 1", r => (Value: r.GetString(0), Count: r.GetInt32(1)), ct)));
        IReadOnlyList<ShopOptionDto> Options(List<(string Value, int Count)> values) => [.. values.Select(v => new ShopOptionDto(v.Value, v.Value, v.Count)).OrderByDescending(o => o.Count).ThenBy(o => o.Name, StringComparer.Ordinal)];
        var names = await db.Shops.ToDictionaryAsync(s => s.Code, s => s.Name, ct);
        var day = query.ValidOn ?? (ShopSeason.IsOn(Today) ? ShopSeason.NewYearsEve(Today) : null);
        var offer = FindSql.And([shown, current, "offer_pct is not null"]);
        var until = day is { } d ? sql.Add(d) : null;
        // All numbers in one pass over the goods of the question: each is a part of them.
        string[] numbers = [$"{products} filter (where {listed})", $"sum(prices) filter (where {FindSql.And([shown, current])})",
            unit is null ? "0" : $"count(*) filter (where {FindSql.And([shown, current, "unit_price is null"])})", onlyCurrent ? "0" : $"{products} filter (where {FindSql.And([shown, $"not ({current})"])})",
            size is null && !mine ? "0" : $"count(*) filter (where {FindSql.And([asked, sized, "sizes = '{}'", size is null ? $"not coalesce({filter.SizesSql(sql)}, false)" : $"not coalesce({size}, false)"])})",
            mine ? $"count(*) filter (where {asked})" : "0", mine ? $"count(*) filter (where {shown})" : "0",
            until is null ? "0" : $"count(*) filter (where {offer} and offer_until >= {until})", until is null ? "0" : $"count(*) filter (where {offer} and offer_until < {until})",
            until is null ? "0" : $"count(*) filter (where {offer} and offer_until is null)", $"max(seen_on) filter (where {FindSql.And([shown, current])})"];
        (int[] n, DateOnly? last) = (await sql.ReadAsync(db, $"select {string.Join(", ", numbers)} from finds where {among}", r =>
            (Enumerable.Range(0, numbers.Length - 1).Select(i => r.IsDBNull(i) ? 0 : Convert.ToInt32(r.GetValue(i), CultureInfo.InvariantCulture)).ToArray(),
                r.IsDBNull(numbers.Length - 1) ? (DateOnly?)null : r.GetFieldValue<DateOnly>(numbers.Length - 1)), ct))[0];
        var valid = day is { } validOn ? new ShopValidDto(validOn, n[7], n[8], n[9]) : null;
        var brands = !few ? [] : await sql.ReadAsync(db, $"select brand, count(*)::int from finds where {FindSql.And([among, current])} group by 1", r => (r.IsDBNull(0) ? null : r.GetString(0), r.GetInt32(1)), ct);
        return new(
            kind is null ? null : (await KindsAsync(ct, kind))(kind), n[0], n[1],
            await sql.SellersAsync(db, FindSql.And([shown, current]), ct), last, [.. lines.Select(ToLine)], query.Page, PageSize,
            n[2], n[3], n[4], mine ? n[5] - n[6] - n[4] : 0, valid is { Until: 0, EndsBefore: 0 } ? null : valid,
            [.. (await OptionsAsync("s", ", unnest(shops) s")).Select(o => o with { Name = names.GetValueOrDefault(o.Value, o.Value) })], ShopBrands.Counted(brands), await OptionsAsync("s", ", unnest(sizes) s"),
            null, []);
    }

    /// <param name="size">"my", a size of clothes and shoes that must be in stock, or an amount: "2 l".</param>
    private static ShopFilter.Result SizeFits(string? size, bool mine, ShopFilter filter, ShopProduct product, ShopItem item) =>
        size is null ? mine ? filter.SizeOf(product, item) : ShopFilter.Result.Shown
            : size == "my" ? filter.SizeOf(product, item)
            : ShopSuggest.SizesOf(product, item).Contains(size, StringComparer.OrdinalIgnoreCase) ? ShopFilter.Result.Shown
            : ShopKinds.Get(product.KindCode).Sized is not null && item.Sizes.Count == 0 ? ShopFilter.Result.NoKnownSize
            : ShopFilter.Result.Hidden;

    /// <summary>A cheaper shop does not help when it does not have the size.</summary>
    /// <param name="fits">Also when nobody knows the sizes.</param>
    private static IReadOnlyList<ShopFact> FactsInSize(IReadOnlyList<ShopFact> facts, Line line, Func<ShopItem, bool> fits)
    {
        bool HasSize(ShopFact fact) => line.Row.Main.Find(i => i.ShopCode == fact.Shop && i.PriceFor == line.Item.PriceFor) is not { } other || fits(other);
        return [.. facts.Where(f => f.Code != ShopFactCode.DoubtfulOther || HasSize(f))
            .Select(f => f.Code == ShopFactCode.CheaperAt && !HasSize(f) ? f with { Code = ShopFactCode.CheaperNotInSize } : f)];
    }

    private static IReadOnlyList<ShopOptionDto> Options(IEnumerable<(string Value, string Name)> values) =>
        [.. values.GroupBy(v => v.Value).Select(g => new ShopOptionDto(g.Key, g.First().Name, g.Count())).OrderByDescending(o => o.Count).ThenBy(o => o.Name, StringComparer.Ordinal)];

    private static ShopLineDto ToLine(Line line) => ToLine(line.Row, line.Item, line.Section, line.Products);

    internal static ShopLineDto ToLine(ShopRow row, ShopItem item, ShopSection section = ShopSection.Current, int products = 1)
    {
        var product = row.Product;
        return new(product.Id, ShopNames.Display(product, item.Title), item.Title, row.IsOwnWords(item), product.KindCode, row.Kind.Name, product.Brand, product.SizeAmount, product.SizeUnit, product.ForWhom,
            products > 1 ? product.ModelKey : null, products, section, ToPrice(row, item, []), ShopsOf(row), Difference(row),
            product.Condition, FactsOf(row.Kind, product.Facts), item.PriceFrom, item.Asked, item.AskedIn, null, null);
    }

    /// <summary>In the order of the kind, the most important first.</summary>
    internal static IReadOnlyList<FindFactDto> FactsOf(ShopKind kind, IReadOnlyDictionary<string, object> facts) =>
        [.. (ShopFacts.Of(kind.Code)?.Facts ?? []).Where(facts.ContainsKey).Select(f => new FindFactDto(f, ShopFacts.All[f].En, ShopFacts.Plain(facts[f]), ShopFacts.Text(f, facts[f])))];

    private static int ShopsOf(ShopRow row) => row.Main.Select(i => i.ShopCode).Distinct().Count();

    private static ShopPriceDto ToPrice(ShopRow row, ShopItem i, IReadOnlyList<ShopOtherSiteDto> others)
    {
        var state = i.StateOf(row.Today);
        var fromPricechek = i.ReadOn == SourceCodes.Pricechek;
        return new(i.Id, i.ShopCode, i.Shop!.Name, i.Shop.PrivateUse, i.Price, i.PriceFor, i.UnitPrice, i.Unit, i.CheckSize,
            fromPricechek ? null : ShopQueries.BelievableOld(i.Price, i.OldPrice), ShopVerdicts.Earlier(i, row.Items), i.OfferFrom, i.OfferUntil, i.SeenOn, i.ReadOn == ShopItem.Saved ? i.SeenOn : null,
            state == ShopState.Current, state, i.Place, i.Stock, i.Sizes, state == ShopState.Current ? i.Verdict : null, i.Facts, i.Url, LinkOf(i), i.GoneOn,
            ShopVerdicts.IsOther(i, row.Items) ? ShopAnswer.Other : ShopVerdicts.IsRight(i, row.Items) ? ShopAnswer.Right : null, others,
            i.PriceFrom, i.Asked, i.AskedIn, i.StockCount, i.Condition, !fromPricechek && ShopQueries.OldNotBelieved(i.Price, i.OldPrice), i.SeenAt, i.Title);
    }

    private static ShopLinkTo LinkOf(ShopItem i) =>
        i.Url is null ? ShopLinkTo.None : i.ReadOn switch { SourceCodes.Ekalata => ShopLinkTo.Ekalata, SourceCodes.Pricechek => ShopLinkTo.Pricechek, _ => ShopLinkTo.Shop };

    // ---- one product ----

    public async Task<ShopProductDto?> GetProductAsync(long id, CancellationToken ct)
    {
        if ((await ShopRow.LoadAsync(db, p => p.Id == id, Today, ct)).FirstOrDefault() is not { } row)
            return null;
        var product = row.Product;
        var best = row.Best(_ => true)!;
        var cheapest = best.StateOf(Today) == ShopState.Current ? best : null;

        // Another site that also names a price of this shop stands below the price of the shop. A typed price is never mixed with a read one.
        var prices = row.Items.GroupBy(i => (i.ShopCode, i.PriceFor, Typed: i.ReadOn == ShopItem.Typed)).Select(g =>
        {
            var first = row.Best(g.Contains)!;
            return (Item: first, Dto: ToPrice(row, first, [.. g.Where(i => i != first).OrderByDescending(i => i.SeenOn).ThenBy(i => i.Id)
                .Select(i => new ShopOtherSiteDto(i.Id, i.Price, i.PriceFor, i.Place, i.StateOf(Today), i.SeenOn, i.OfferUntil, i.Url, LinkOf(i)))]));
        }).OrderByDescending(p => p.Dto.Current).ThenBy(p => p.Item.Price).ThenBy(p => p.Item.Id).Select(p => p.Dto).ToList();

        var ids = row.Items.ConvertAll(i => i.Id);
        var periods = (await db.ShopPrices.AsNoTracking().Where(p => ids.Contains(p.ItemId) && p.Currency == ShopMoney.Gel).OrderBy(p => p.FirstSeenAt).ThenBy(p => p.Id).ToListAsync(ct)).ToLookup(p => p.ItemId);
        var history = row.Items.Where(i => periods[i.Id].Any()).OrderBy(i => i.Shop!.Name, StringComparer.Ordinal).ThenBy(i => i.Id).Select(i => new ShopHistoryDto(
            i.Id, i.ShopCode, i.Shop!.Name, i.Place, [.. periods[i.Id].Select(p => new ShopPeriodDto(
                p.Price, p.PriceFor, UsualPrice.First(p), UsualPrice.Last(p), p.Reduced, i.ReadOn == SourceCodes.Pricechek ? null : ShopQueries.BelievableOld(p.Price, p.OldPrice), p.LookDays, p.PriceFrom, p.Condition, p.GapDays))]));
        var usual = cheapest is null ? null : UsualPrice.Of([.. periods[cheapest.Id]]);

        var resell = row.Resell() is { } r
            ? new ShopResellDto(r.Next.Price, r.Next.Shop!.Name, r.Next.Price - r.Cheapest.Price, ShopVerdicts.Below(r.Cheapest.Price, r.Next.Price)) : null;
        var store = row.Kind.Keeps != true ? ShopStoreState.DoesNotKeep
            : cheapest is null || cheapest.Verdict == ShopVerdict.CheckFirst ? ShopStoreState.NoPrice
            : usual is null ? ShopStoreState.NoUsualPrice
            : cheapest.Price < usual.Price ? ShopStoreState.Ok
            // Perhaps it is cheaper: another shop asks less, and somebody must look whether it is the same thing.
            : row.Main.Exists(i => i.Verdict == ShopVerdict.CheckFirst && i.PriceFor == cheapest.PriceFor && i.Price < usual.Price) ? ShopStoreState.NoPrice
            : ShopStoreState.NotCheaper;

        var (soldOutSince, soldOutWhenFirstSeen) = cheapest is null && prices.Find(p => p.State == ShopState.SoldOut) is { } soldOut ? await SoldOutAsync(row.Items.Find(i => i.Id == soldOut.ItemId)!, ct) : (null, false);

        return new(product.Id, ShopNames.Display(product, best.Title), best.Title, row.IsOwnWords(best), product.KindCode, row.Kind.Name, product.Brand, product.ModelCode, product.Colour, product.Detail, product.Barcode,
            product.SizeAmount, product.SizeUnit, product.ForWhom, cheapest is null ? null : ToPrice(row, cheapest, []), ShopsOf(row), prices, [.. history],
            usual is null ? null : new(usual.Price, usual.Days), resell, row.ResellState(), store == ShopStoreState.Ok ? new(usual!.Price - cheapest!.Price, cheapest.OfferUntil) : null, store,
            await ColoursAsync(product, ct), await OtherSizesAsync(product, ct),
            await db.ShopTargets.Where(t => t.ProductId == id).OrderBy(t => t.Id).Select(t => (int?)t.Id).FirstOrDefaultAsync(ct), row.Items.TrueForAll(i => i.Shop!.PrivateUse),
            (await UsedGoods.LoadAsync(db, Today, ct)).Of(product, best.Title), await CountryPrices.OfAsync(db, row.Kind, best.Unit, ct),
            product.Condition, FactsOf(row.Kind, product.Facts), product.KindChosen, await PerhapsSameAsync(product, ct), soldOutSince, soldOutWhenFirstSeen, JoinedByTitles(row));
    }

    /// <summary>Two shops or more, and one of them is there by its title only (docs/PLAN_0.10.md, section 9.3).</summary>
    private static bool JoinedByTitles(ShopRow row)
    {
        var read = row.Items.Where(i => i.ReadOn is not (ShopItem.Typed or ShopItem.Saved)).ToList();
        return read.Select(i => i.ShopCode).Distinct().Count() > 1 && read.Exists(i => !ShopRow.Sure(row.Product, i));
    }

    /// <summary>
    /// A sold-out item has no price period on purpose. Since the first sold-out day after its last day in stock; never in stock: since the day we first saw it,
    /// which says nothing about a sale (docs/PLAN_0.10.md, section 5.3).
    /// </summary>
    private async Task<(DateOnly? Since, bool WhenFirstSeen)> SoldOutAsync(ShopItem item, CancellationToken ct)
    {
        var days = await db.ShopStock.AsNoTracking().Where(s => s.ItemId == item.Id).OrderBy(s => s.Day).Select(s => new { s.Day, s.Stock }).ToListAsync(ct);
        if (days.FindLast(d => d.Stock != ShopStock.SoldOut) is not { } inStock)
            return (TbilisiTime.DayOf(item.FirstSeenAt), true);
        return (days.Find(d => d.Stock == ShopStock.SoldOut && d.Day > inStock.Day)?.Day ?? item.SeenOn, false);
    }

    private async Task<IReadOnlyList<ShopLineDto>> PerhapsSameAsync(ShopProduct product, CancellationToken ct) => product.FactKey is not { } key ? []
        : [.. (await ShopRow.LoadAsync(db, p => p.FactKey == key && p.Id != product.Id && !p.Apart.Contains(product.Id) && !product.Apart.Contains(p.Id), Today, ct))
            .Select(r => Found(r, r.Best(_ => true), null)).OfType<Line>().OrderBy(l => l.Section).ThenBy(l => l.Item.Price).Take(PerhapsSameFound).Select(ToLine)];

    private async Task<IReadOnlyList<ShopVariantDto>> ColoursAsync(ShopProduct product, CancellationToken ct) =>
        product.ModelKey is not { } model ? []
            : [.. (await ShopRow.LoadAsync(db, p => p.ModelKey == model && p.Id != product.Id, Today, ct)).Select(ToVariant).OrderBy(v => v.Colour ?? v.Name, StringComparer.Ordinal)];

    /// <summary>The same brand, kind and words, only the size is another one.</summary>
    private async Task<IReadOnlyList<ShopVariantDto>> OtherSizesAsync(ShopProduct product, CancellationToken ct)
    {
        if (product.NameKey?.Split('|') is not [var brand, var kind, _, var words])
            return [];
        var (start, end) = ($"{brand}|{kind}|", "|" + words);
        return [.. (await ShopRow.LoadAsync(db, p => p.NameKey!.StartsWith(start) && p.NameKey.EndsWith(end) && p.Id != product.Id, Today, ct))
            .OrderBy(r => r.Product.SizeAmount).ThenBy(r => r.Product.Id).Select(ToVariant)];
    }

    private ShopVariantDto ToVariant(ShopRow row)
    {
        var best = row.Best(_ => true)!;
        var isCurrent = best.StateOf(Today) == ShopState.Current;
        return new(row.Product.Id, ShopNames.Display(row.Product, best.Title), row.Product.Colour, isCurrent ? best.Price : null, isCurrent ? best.UnitPrice : null, isCurrent ? best.Unit : null);
    }

    // ---- search ----

    /// <summary>
    /// What has all words of the question. "Milk 1 l" means an amount, because titles write it as "1000მლ". When nothing has this amount, it is a word
    /// like the others: "galaxy 5g".
    /// </summary>
    /// <returns>Also the words that are no size.</returns>
    private static (List<T> Found, string[] Words) Named<T>(string question, List<T> all, Func<T, ShopProduct> product)
    {
        if (ShopSize.Parse(question) is { } size && ShopText.Words(ShopSize.Without(question)) is { Length: > 0 } rest
            && all.FindAll(x => (product(x).SizeAmount, product(x).SizeUnit) == (size.Amount, size.Unit) && ShopText.Has(product(x).SearchText, rest)) is { Count: > 0 } sized)
            return (sized, rest);
        var said = ShopText.Words(question);
        return (all.FindAll(x => ShopText.Has(product(x).SearchText, said)), said);
    }

    public async Task<ShopSearchDto> SearchAsync(string question, CancellationToken ct)
    {
        var first = await (await words.GetAsync(db, Today, ct)).AnswerAsync(db, question, ct);
        if (ShopSuggest.IsLink(question.Trim()))
            return new([], [], first);
        var found = new ShopSearchDto([], [], null);
        foreach (var spelling in SearchText.Spellings(ShopText.Joined(question)))
            if ((found = await FindAsync(spelling, ct)) is not { Kinds: [], Products: [] })
                break;
        return found with { FirstAnswer = first };
    }

    public async Task<IReadOnlyList<ShopLineDto>> PerhapsSameAsync(string name, ShopProductDto typed, CancellationToken ct)
    {
        // All spellings: the same words that the customer typed before must not hide those of the shops.
        var rows = new Dictionary<long, ShopRow>();
        foreach (var spelling in SearchText.Spellings(name))
        {
            var sql = new FindSql();
            foreach (var row in Named(spelling, await LoadAsync(sql, FindSql.And([sql.Current(Today), sql.Words(WordsOf(spelling))]), "price, id", MostOfHome, ct), r => r.Product).Found
                .Where(r => r.Product.Id != typed.Id && (typed.SizeAmount is null || r.Product.SizeAmount is null || (r.Product.SizeAmount, r.Product.SizeUnit) == (typed.SizeAmount, typed.SizeUnit))))
                rows.TryAdd(row.Product.Id, row);
        }
        var lines = rows.Values.Select(r => Found(r, r.Best(_ => true), null)).Where(l => l?.Section == ShopSection.Current);
        return [.. Order(Collapse(lines, "price"), "price").Take(PerhapsSameFound).Select(ToLine)];
    }

    /// <summary>What every hit of <see cref="Named"/> has in its text.</summary>
    private static string[] WordsOf(string question) =>
        ShopSize.Parse(question) is not null && ShopText.Words(ShopSize.Without(question)) is { Length: > 0 } rest ? rest : ShopText.Words(question);

    private async Task<ShopSearchDto> FindAsync(string question, CancellationToken ct)
    {
        if (ShopText.Words(question).Length == 0)
            return new([], [], null);

        var sql = new FindSql();
        var (named, said) = Named(question, await LoadAsync(sql, sql.Words(WordsOf(question)), $"({sql.Current(Today)}) desc, rank, rank_pct desc, price, id", MostOfHome, ct), r => r.Product);

        var known = await words.GetAsync(db, Today, ct);
        int Count(ShopKind kind, string? brand) => known.CountOf(kind.Code, brand, null);
        ShopKindHitDto Hit(ShopKind kind, string? brand) => new(kind.Code, kind.Name, Count(kind, brand), brand, kind.NoReader);

        // "Coca cola" is a brand. "Apple juice" is none, because no juice is of Apple.
        var brand = ShopBrands.Find(said);
        var rest = brand is null ? said : ShopBrands.Without(said, brand);
        IEnumerable<ShopKind> ofBrand = brand is null ? [] : rest.Length > 0 ? ShopKinds.Search(rest) : ShopKinds.All.Where(k => !ShopKinds.Children(k.Code).Any()).OrderByDescending(k => Count(k, brand));
        var kinds = ofBrand.Select(k => Hit(k, brand)).Where(h => h.PriceCount > 0).ToList();
        if (kinds.Count == 0)
            kinds = [.. ShopKinds.Search(said).Select(k => Hit(k, null))];

        var cheap = await CheapAsync("best", named, ct);
        var products = Order(Collapse(named.Select(r => Found(r, r.Best(_ => true), null, cheap)), "best"), "best")
            .Take(ProductsFound).Select(ToLine).ToList();

        return new([.. kinds.Take(KindsFound)], products, null);
    }

    public async Task<ShopSuggestDto> SuggestAsync(string? question, ShopSuggestFor wanted, string? kind, ShopAudience? whom, CancellationToken ct) =>
        await (await words.GetAsync(db, Today, ct)).FindAsync(db, question, wanted, kind, whom, ct);

    // ---- my list ----

    public async Task<IReadOnlyList<ShopTargetDto>> GetTargetsAsync(IReadOnlyDictionary<string, ShopRound>? rounds, CancellationToken ct)
    {
        var stopped = (await db.Sources.Where(s => s.BlockedAt != null || !s.Enabled).Select(s => s.Code).ToListAsync(ct)).ToHashSet();
        var result = new List<ShopTargetDto>();
        foreach (var target in await db.ShopTargets.AsNoTracking().Include(t => t.Shop).OrderBy(t => t.Id).ToListAsync(ct))
        {
            var rows = await ShopFit.RowsAsync(db, target, Today, ct);
            var fit = ShopFit.Of(target, rows);
            var seen = rows.SelectMany(r => r.Items).Where(i => i.ReadOn != ShopItem.Typed && (target.ShopCode is null || i.ShopCode == target.ShopCode)).Select(i => (DateOnly?)i.SeenOn).Max();
            var kind = ShopKinds.Get(target.KindCode ?? rows.FirstOrDefault()?.Product.KindCode ?? ShopKinds.Other);
            var row = target.ProductId is null ? null : rows.FirstOrDefault();
            var best = row?.Best(_ => true);
            var history = row is null ? TrackHistory.Empty
                : TrackHistory.Of(target, row, await db.ShopPrices.AsNoTracking().Where(p => p.Item!.ProductId == row.Product.Id).OrderBy(p => p.FirstSeenAt).ThenBy(p => p.Id).ToListAsync(ct), known: true);
            var (state, next) = row is null ? (null, null) : TrackHistory.StateOf(target, row, stopped, rounds);
            var now = Now(fit, rows) ?? (ShopFit.OfCustomer(target, rows) is { } own ? ToLine(row!, own) : null);
            result.Add(new(target.Id, target.ProductId, target.KindCode, best is null ? kind.Name : ShopNames.Display(row!.Product, best.Title), best?.Title, best is not null && row!.IsOwnWords(best),
                target.Brand, target.SizeAmount, target.SizeUnit, target.SizeName, target.ForWhom, target.ShopCode, target.Shop?.Name, target.GoodPrice, target.Amount, target.PerUnit, kind.Unit,
                target.Active, target.CreatedAt, now, fit.Reached, seen, target.AnyFall, target.LookAgainDays, target.RemindMonth, target.StartPrice,
                history.Lowest?.Price, history.Lowest?.Day, history.Highest?.Price, history.Highest?.Day, history.DaysSeen, history.Points, state, next));
        }
        return result;
    }

    public async Task<ShopTargetPreviewDto> PreviewAsync(ShopTarget target, CancellationToken ct)
    {
        var rows = await ShopFit.RowsAsync(db, target, Today, ct, MostOfPreview);
        var fit = ShopFit.Of(target, rows);
        var prices = fit.Items.Select(i => target.PerUnit ? i.UnitPrice!.Value : i.Price).Order().ToList();
        return new(fit.Items.Count, Now(fit, rows), fit.Reached,
            [.. ShopBrands.Counted(fit.Items.Select(i => (rows.Find(r => r.Product.Id == i.ProductId)!.Product.Brand, 1))).Select(b => b.Name)],
            prices.Count == 0 ? null : prices[0], prices.Count == 0 ? null : MarketMath.Round(MarketMath.Median(prices)), prices.Count == 0 ? null : prices[^1]);
    }

    private static ShopLineDto? Now(ShopFit fit, List<ShopRow> rows) =>
        fit.Best is { Item: var item } ? ToLine(rows.Find(r => r.Product.Id == item.ProductId)!, item) : null;
}
