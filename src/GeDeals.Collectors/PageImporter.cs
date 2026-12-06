using System.Globalization;
using System.Text.Json.Nodes;
using GeDeals.Collectors.Http;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GeDeals.Collectors;

/// <summary>
/// "Save this page" (docs/TECHNICAL.md, section 4.15): listings of a page that the user has open. Nothing here asks a site, and stops, limits and
/// the progress of readings are neither read nor changed. What is not clear is left out with its reason, never guessed.
/// </summary>
internal sealed class PageImporter(AppDbContext db, PageReader reader, IEnumerable<ISiteConnector> connectors, TimeProvider clock) : IPageImportService
{
    private const string Reload = "reload", NotInList = "notInList", NoPrice = "noPrice", SeveralPrices = "severalPrices", UnclearPrice = "unclearPrice", Rate = "rate",
        NotForSale = "notForSale", UnknownModel = "unknownModel", OtherLanguage = "otherLanguage", Unreadable = "unreadable";

    /// <summary>The sites convert at a rate of their own.</summary>
    private const decimal SameInOtherCurrency = 0.03m;

    private static readonly (string Host, string SourceCode)[] Sites =
    [
        ("ss.ge", SourceCodes.SsGe), ("myhome.ge", SourceCodes.MyHome), ("autopapa.ge", SourceCodes.AutoPapa), ("mymarket.ge", SourceCodes.MyMarket),
        ("myparts.ge", SourceCodes.MyParts), ("myauto.ge", SourceCodes.MyAuto),
    ];

    public string? SourceOf(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var page) && page is { Scheme: "https", IsDefaultPort: true }
            ? Sites.FirstOrDefault(s => page.Host == s.Host || page.Host.EndsWith("." + s.Host, StringComparison.Ordinal)).SourceCode : null;

    public async Task<PageImportResult> ImportAsync(PageImportInputDto input, CancellationToken ct)
    {
        var source = SourceOf(input.Url) ?? throw new ArgumentException("Not a site that can be saved from.", nameof(input));
        var connector = connectors.Single(c => c.SourceCode == source);
        var now = clock.GetUtcNow();
        now = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond)); // as the database stores it: the window sends it back
        RateTable rates;
        try
        {
            rates = await RateTable.LoadAsync(db, TbilisiTime.DayOf(now), ct);
        }
        catch (SiteErrorException)
        {
            return new(null, PageImportProblem.NoRate, []);
        }

        var ids = input.Items.Select(i => i.Id).ToList();
        var known = await db.Listings.AsNoTracking().Where(l => l.SourceCode == source && ids.Contains(l.ExternalId)).ToDictionaryAsync(l => l.ExternalId, ct);
        var catalog = await reader.CatalogAsync(connector, ct);
        var models = source == SourceCodes.MyAuto ? await ModelsAsync(ct) : null;
        var skipped = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var read = new List<ListingDraft>();
        foreach (var item in input.Items.DistinctBy(i => i.Id))
        {
            var (draft, reason) = models is null ? FromData(connector, catalog, item, rates) : FromCard(item, known.GetValueOrDefault(item.Id), models, rates, now);
            if (draft is not null)
                read.Add(draft);
            else
                skipped[reason!] = skipped.GetValueOrDefault(reason!) + 1;
        }

        // Beside listings that fit, a card without data is an advertisement of the site. When nothing fits, the data is old.
        if (read.Count == 0 && skipped.Remove(NotInList, out var old))
            skipped[Reload] = skipped.GetValueOrDefault(Reload) + old;

        var detected = IsPriceAddress(input.Url) || IsPriceOrder([.. read.Select(d => rates.Convert(d.Price!.Value, d.Currency!).Gel)]);
        var pricePage = detected ? true : input.PricePage;
        if (input.Store && pricePage is null)
            return new(null, PageImportProblem.NotAnswered, []);
        if (read.Count == 0)
            return new(new PageImportDto(source, false, [], skipped, pricePage, detected), null, []);

        var settings = await reader.SettingsAsync(ct);
        var run = new CollectionRun { Kind = RunKind.Import, SourceCode = source, StartedAt = now, FinishedAt = now, Status = RunStatus.Ok, ItemsSeen = read.Count };
        List<Sighting> sightings;
        // The first look is the same work, taken back: what the customer sees is what will be stored.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            db.Add(run);
            var drafts = await reader.PlacedAsync(source, read, null, ct);
            sightings = await reader.StoreAsync(
                run, catalog, drafts, rates, settings.HeartbeatHours, now, pricePage is true ? SeenBy.UserByPrice : SeenBy.User, ct);
            await db.SaveChangesAsync(ct);
            if (input.Store)
                await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.DeadlockDetected })
        {
            return new(null, PageImportProblem.Busy, []);
        }

        return new(
            new PageImportDto(source, input.Store, [.. sightings.Select(s => Answer(s.Listing, known.GetValueOrDefault(s.Listing.ExternalId), input.Store, now.AddDays(-settings.ComparableWindowDays)))], skipped, pricePage, detected),
            null, input.Store ? [.. sightings.Select(s => s.Listing.Category).Distinct().Order(StringComparer.Ordinal)] : []);
    }

    private static PageImportListingDto Answer(Listing x, Listing? before, bool stored, DateTimeOffset window)
    {
        var state = before is null ? PageImportState.New : (before.Price, before.Currency) == (x.Price, x.Currency) ? PageImportState.Unchanged : PageImportState.Changed;
        var old = state == PageImportState.Changed ? before : null;
        return new(stored ? x.Id : before?.Id, x.ExternalId, ListingName.Of(x), x.Title, x.Price!.Value, x.Currency!, state, old?.Price, old?.Currency,
            (stored ? x : before) is { } now ? Count(now, window) : new(x.ExternalId, false, null));
    }

    private static PageImportCountDto Count(Listing x, DateTimeOffset window) =>
        new(x.ExternalId, x.MarketSeenAt >= window, x.MarketSeenAt >= window && x.MarketSeenBefore.Length > 0 ? x.MarketSeenAt : null);

    // ---- the answer about the sorting was wrong ----

    public async Task<PageImportTakenBack> TakeBackAsync(PageImportTakeBackDto input, CancellationToken ct)
    {
        var source = SourceOf(input.Url) ?? throw new ArgumentException("Not a site that can be saved from.", nameof(input));
        var ids = input.Items.Select(i => i.Id).ToArray();
        // One statement: a listing that is seen at this moment keeps the newer date.
        var categories = await db.Database.SqlQueryRaw<string>(
            """
            update listings l set market_seen_at = market_seen_before[cardinality(market_seen_before)], market_seen_before = trim_array(market_seen_before, 1)
            from (select distinct * from unnest(@ids, @times) as v(id, saved_at)) v
            where l.source_code = @source and l.external_id = v.id and l.market_seen_at = v.saved_at and cardinality(l.market_seen_before) > 0
            returning l.category as "Value"
            """,
            new NpgsqlParameter("ids", ids), new NpgsqlParameter("times", input.Items.Select(i => i.SavedAt.ToUniversalTime()).ToArray()), new NpgsqlParameter("source", source)).ToListAsync(ct);
        var window = clock.GetUtcNow().AddDays(-(await reader.SettingsAsync(ct)).ComparableWindowDays);
        var listings = await db.Listings.AsNoTracking().Where(l => l.SourceCode == source && ids.Contains(l.ExternalId)).ToListAsync(ct);
        return new([.. listings.Select(l => Count(l, window))], [.. categories.Distinct().Order(StringComparer.Ordinal)]);
    }

    // ---- a listing with data inside the page ----

    /// <summary>The data says what the price is, the visible card proves that the data is of now: these sites change the list without loading the page again.</summary>
    private static (ListingDraft?, string? Reason) FromData(ISiteConnector connector, SiteCatalog catalog, PageImportItemDto item, RateTable rates)
    {
        if (item.Data is null)
            return (null, NotInList);
        ListingDraft? draft;
        try
        {
            draft = connector.ReadPageItem(item.Data) is { } scrubbed ? connector.Normalize(scrubbed, catalog) : null;
        }
        catch (Exception e) when (e is FormatException or ArgumentException or InvalidOperationException or OverflowException)
        {
            return (null, Unreadable); // the page decides what is in there
        }
        if (draft is null || draft.DealType != DealType.Sale)
            return (null, NotForSale);
        if (draft.ExternalId != item.Id || draft.Currency is not (null or "GEL" or "USD" or "EUR") || draft.SitePath.Any(c => !c.Id.All(char.IsAsciiDigit)))
            return (null, Unreadable);
        // The app reads the sites in Georgian. "Tbilisi" would be another city than "თბილისი", and a false change of the listing.
        var names = string.Concat(draft.SitePath.Select(c => c.Name).Append(draft.City).Append(draft.Attributes.PartType));
        if (names.Length > 0 && !names.Any(c => c is >= 'ა' and <= 'ჰ'))
            return (null, OtherLanguage);
        if (draft is not { Price: { } price, Currency: { } currency })
            return (null, NoPrice);
        var shown = item.Shown.Where(a => a is { Amount: not null, Per: null }).ToList();
        // Only the lowest one: beside a new price the card can show the old one, crossed out, and old data has that one.
        var lowest = shown.GroupBy(a => a.Currency).ToDictionary(g => g.Key, g => g.Min(a => a.Amount!.Value));
        var confirmed = lowest.TryGetValue(currency, out var same) ? Math.Abs(same - price) < 1 : lowest.Any(a => IsSame(a.Value, a.Key, price, currency, rates));
        return confirmed ? (draft, null) : (null, Reload);
    }

    private static bool IsSame(decimal a, string currencyA, decimal b, string currencyB, RateTable rates)
    {
        var (x, y) = (rates.Convert(a, currencyA).Gel, rates.Convert(b, currencyB).Gel);
        return Math.Abs(x - y) <= SameInOtherCurrency * y;
    }

    // ---- a listing that has only its visible card: myauto.ge ----

    private static (ListingDraft?, string? Reason) FromCard(PageImportItemDto item, Listing? known, ILookup<string, (string Make, string Model)> models, RateTable rates, DateTimeOffset now)
    {
        if (known is { DealType: not DealType.Sale })
            return (null, NotForSale);
        var shown = item.Shown.Where(a => a.Per != PageImportPer.M2).ToList();
        if (shown.Count == 0)
            return (null, NoPrice);
        if (shown.Any(a => a.Per == PageImportPer.Time))
            return (null, Rate);
        if (shown.Any(a => a.Amount is null))
            return (null, UnclearPrice);
        if (shown.Distinct().Count() > 1)
            return (null, SeveralPrices);
        if (SiteValues.Price(shown[0].Amount) is not { } price)
            return (null, NoPrice);
        if (item.Facts is not { Title: { } title } facts)
            return (null, Unreadable);

        if (Car(title, models) is not var (make, model, titleYear))
            return (null, UnknownModel);
        if ((titleYear ?? facts.Year) is not { } year || (facts.Year ?? year) != year || year < 1950 || year > TbilisiTime.DayOf(now).Year + 1)
            return (null, Unreadable);

        // The card says less than the site's own data. A save never empties a field and never makes a false version.
        var said = known?.Attributes ?? new ListingAttributes();
        if (known is not null && SearchText.Normalize(said.Make) == SearchText.Normalize(make) && SearchText.Normalize(said.Model) == SearchText.Normalize(model))
            (make, model) = (said.Make!, said.Model!);
        var currency = shown[0].Currency;
        if (known is { Price: { } before, Currency: { } currencyBefore } && currencyBefore != currency && IsSame(price, currency, before, currencyBefore, rates))
            (price, currency) = (before, currencyBefore); // only the display was switched
        return (new ListingDraft
        {
            ExternalId = item.Id,
            Url = MyAutoConnector.Url(item.Id),
            Title = MyAutoConnector.Title(make, model, year), // no text of the ad
            Category = Categories.Cars,
            DealType = DealType.Sale,
            SellerType = known?.SellerType ?? SellerType.Unknown,
            City = known?.City,
            Vin = known?.Vin,
            Attributes = said with
            {
                Make = make, Model = model, Year = year, Engine = facts.Engine is { } engine ? Math.Round(engine, 1) : said.Engine, Fuel = facts.Fuel ?? said.Fuel,
                Gearbox = facts.Gearbox ?? said.Gearbox, Mileage = facts.Mileage ?? said.Mileage, CustomsCleared = facts.CustomsCleared ?? said.CustomsCleared,
                RightHandDrive = facts.RightHandDrive ?? said.RightHandDrive,
            },
            SiteOrderDate = known?.SiteOrderDate,
            SitePostedDate = known?.SitePostedDate,
            Price = price,
            Currency = currency,
            Views = known?.Views,
            Promoted = known?.Promoted ?? false,
            EstimateGel = known?.SiteEstimateGel,
            EstimateMinGel = known?.SiteEstimateMinGel,
            EstimateMaxGel = known?.SiteEstimateMaxGel,
        }, null);
    }

    /// <summary>Every known car model by "make model" in plain letters. The spelling of myauto.ge comes first.</summary>
    private async Task<ILookup<string, (string Make, string Model)>> ModelsAsync(CancellationToken ct)
    {
        var stored = await db.CatalogOptions.AsNoTracking().Where(o => o.Category == Categories.Cars && o.Field == "model" && o.ParentValue != "")
            .OrderBy(o => o.SourceCode != SourceCodes.MyAuto).ThenBy(o => o.Id).Select(o => new { o.ParentValue, o.Value }).ToListAsync(ct);
        return stored.Select(o => (Make: o.ParentValue, Model: o.Value))
            .Concat(AutoPapaData.Options.Where(o => o.Field == "model").Select(o => (o.Make, Model: o.Value)))
            .ToLookup(o => SearchText.Normalize($"{o.Make} {o.Model}"));
    }

    /// <summary>"Toyota Prius 2016" and "2016 Toyota Prius". Exactly a known make and model: "Prius Plus" is not "Prius". "Peugeot 2008" is a model.</summary>
    internal static (string Make, string Model, int? Year)? Car(string title, ILookup<string, (string Make, string Model)> models)
    {
        var words = SearchText.Words(title);
        return Find(words, null) ?? (words.Length == 0 ? null : Find(words[..^1], Year(words[^1])) ?? Find(words[1..], Year(words[0])));

        (string, string, int?)? Find(string[] name, int? year) =>
            (year is not null || name.Length == words.Length)
            && models[string.Join(' ', name)].FirstOrDefault(m => MyAutoData.Makes.Values.Contains(m.Make, StringComparer.OrdinalIgnoreCase)) is { Make: not null } car
                ? (car.Make, car.Model, year) : null;

        static int? Year(string word) => word.Length == 4 && int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out var year) && year is >= 1950 and < 2100 ? year : null;
    }

    // ---- a page that was sorted or filtered by price ----

    /// <summary>
    /// The address says it: a price or discount with a value, a sorting by price, or the numbers that mean such a sorting on the TNET sites
    /// (docs/research/georgian-sites.md).
    /// </summary>
    internal static bool IsPriceAddress(string url) =>
        new Uri(url).Query.TrimStart('?').Split('&').Select(p => p.Split('=', 2)).Where(p => p.Length == 2 && p[1] is not ("" or "0")).Any(p =>
        {
            var (name, value) = (p[0].ToLowerInvariant(), p[1].ToLowerInvariant());
            var sorts = name.Contains("sort") || name.Contains("order");
            return name.Contains("price") || name.Contains("discount") || (sorts && (value.Contains("price") || value.Contains("discount")))
                || (name is "sortid" or "sortorder" && value is "3" or "4") || (name == "sortid" && value == "7");
        });

    /// <summary>
    /// The prices go up or down: at least 5 neighbours with different prices, 80% of them in one direction. Works without knowing the address of
    /// a site. By chance it happens on short pages only, and then the save only helps less.
    /// </summary>
    internal static bool IsPriceOrder(IReadOnlyList<decimal> prices)
    {
        var steps = prices.Skip(1).Zip(prices, (next, price) => Math.Sign(next - price)).Where(s => s != 0).ToList();
        return steps.Count >= 5 && Math.Max(steps.Count(s => s > 0), steps.Count(s => s < 0)) >= 0.8 * steps.Count;
    }
}
