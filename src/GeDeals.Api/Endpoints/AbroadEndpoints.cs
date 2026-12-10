using System.Globalization;
using GeDeals.Api.Worker;
using GeDeals.Core.Abroad;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>Markets, the owner's keys of sources abroad, and what to look for abroad (docs/PLAN_0.11.md, section 4).</summary>
internal static class AbroadEndpoints
{
    private const int LongestKey = 200, LongestWords = 100, ShortestWords = 2;
    private const decimal LowestPrice = 5, HighestPrice = 1_000_000;

    public static void MapAbroad(this RouteGroupBuilder api)
    {
        api.MapGet("/markets", MarketsAsync);
        api.MapGet("/keys", KeysAsync);
        api.MapPut("/keys/{source}", SaveKeyAsync);
        api.MapPost("/keys/{source}/test", TestKeyAsync);
        api.MapDelete("/keys/{source}", RemoveKeyAsync);
        api.MapGet("/abroad/searches", SearchesAsync);
        api.MapPost("/abroad/searches", AddSearchAsync);
        api.MapPut("/abroad/searches/{id:int}", PauseSearchAsync);
        api.MapDelete("/abroad/searches/{id:int}", RemoveSearchAsync);
        api.MapPost("/abroad/searches/{id:int}/now", SearchNowAsync);
        api.MapAbroadOffers();
        api.MapAbroadPairs();
    }

    private static async Task<AppSettings> SettingsAsync(AppDbContext db, CancellationToken ct) => (await db.Settings.AsNoTracking().SingleAsync(ct)).Data;

    private static async Task<List<MarketDto>> MarketsAsync(AppDbContext db, KeyStore keys, CancellationToken ct)
    {
        var settings = await SettingsAsync(db, ct);
        var free = AbroadCatalog.NoMarket;
        var sources = await db.Sources.AsNoTracking().Where(s => !free.Contains(s.Code) && s.Look == null)
            .Select(s => new { s.Code, s.Market, On = s.Enabled && s.BlockedAt == null }).ToListAsync(ct);
        return [.. AbroadCatalog.Markets.Select(m =>
        {
            var of = sources.Where(s => s.Market == m.Code).ToList();
            return new MarketDto(m.Code, m.Name, m.Currency, settings.Markets.Contains(m.Code), m.Home, of.Count, of.Count(s => s.On),
                of.Count(s => AbroadCatalog.Find(s.Code) is not null && keys.IsSet(s.Code)));
        })];
    }

    private static async Task<List<SourceKeyDto>> KeysAsync(AppDbContext db, KeyStore keys, CancellationToken ct)
    {
        var settings = await SettingsAsync(db, ct);
        var codes = AbroadCatalog.Sources.Select(s => s.Code).ToList();
        var rows = await db.Sources.AsNoTracking().Where(s => codes.Contains(s.Code)).ToDictionaryAsync(s => s.Code, ct);
        return [.. AbroadCatalog.Sources.Where(s => rows.ContainsKey(s.Code)).Select(s => new SourceKeyDto(s.Code, s.Name, AbroadCatalog.KeyState(rows[s.Code], settings, keys.IsSet(s.Code))))];
    }

    /// <summary>What must come before a key: the real app, the answer about the rules, the approval (section 4.1).</summary>
    private static async Task<(AbroadSourceInfo? Info, Source? Row, IResult? Refusal)> BeforeKeyAsync(string source, AppDbContext db, KeyStore keys, CancellationToken ct)
    {
        if (AbroadCatalog.Find(source) is not { } info || await db.Sources.SingleOrDefaultAsync(s => s.Code == source, ct) is not { } row)
            return (null, null, Results.NotFound());
        if (keys.IsCopy)
            return (info, row, Validation.Conflict("copy", "This is a copy: keys are set only in the real app."));
        if (row.RulesAnswer != RulesAnswer.Read)
            return (info, row, Validation.Conflict("rulesFirst", "Read its rules first, and say that they allow it."));
        if (!AbroadCatalog.Approved(source, await SettingsAsync(db, ct)))
            return (info, row, Validation.Conflict("approvalFirst", $"Say first that {info.Name} approved your access."));
        return (info, row, null);
    }

    private static async Task<IResult> SaveKeyAsync(string source, KeyInputDto input, AppDbContext db, KeyStore keys, IAbroadReader reader, JobQueue queue, CancellationToken ct)
    {
        var (info, row, refusal) = await BeforeKeyAsync(source, db, keys, ct);
        if (refusal is not null)
            return refusal;
        var check = new Validation();
        foreach (var field in info!.KeyFields)
            check.Check(input.Fields.GetValueOrDefault(field.Name)?.Trim() is { Length: > 0 and <= LongestKey } value && !value.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)),
                field.Name, $"Paste the {field.Label} without spaces.");
        foreach (var unknown in input.Fields.Keys.Where(k => !info.KeyFields.Any(f => f.Name == k)))
            check.Check(false, unknown, "This source has no such field.");
        if (check.Failed)
            return check.Problem();

        await keys.SetAsync(source, info.KeyFields.ToDictionary(f => f.Name, f => input.Fields[f.Name].Trim()), ct);
        // A new key: what was said of the old one goes, and so does a stop because the old one was refused (section 6.4).
        (row!.KeyWorkedAt, row.KeyError) = (null, null);
        if (row.Trouble == SiteTrouble.KeyRefused)
            (row.BlockedAt, row.BlockedReason, row.BlockedKind, row.RetryAfter, row.Trouble, row.TroubleSince) = (null, null, null, null, null, null);
        await db.SaveChangesAsync(ct);
        queue.Wake();
        if (row.BlockedAt is not null)
            return Validation.Conflict("stopped", row.BlockedReason ?? "It is stopped.");
        return Results.Ok(await reader.TestKeyAsync(source, ct));
    }

    private static async Task<IResult> TestKeyAsync(string source, AppDbContext db, KeyStore keys, IAbroadReader reader, CancellationToken ct)
    {
        var (_, row, refusal) = await BeforeKeyAsync(source, db, keys, ct);
        if (refusal is not null)
            return refusal;
        if (!keys.IsSet(source))
            return Validation.Conflict("noKey", "Save your key first.");
        if (row!.BlockedAt is not null && row.Trouble != SiteTrouble.KeyRefused)
            return Validation.Conflict("stopped", row.BlockedReason ?? "It is stopped.");
        return Results.Ok(await reader.TestKeyAsync(source, ct));
    }

    /// <summary>Without its key a source is not read, so it is switched off too.</summary>
    private static async Task<IResult> RemoveKeyAsync(string source, AppDbContext db, KeyStore keys, CancellationToken ct)
    {
        if (AbroadCatalog.Find(source) is null || await db.Sources.SingleOrDefaultAsync(s => s.Code == source, ct) is not { } row)
            return Results.NotFound();
        if (keys.IsCopy)
            return Validation.Conflict("copy", "This is a copy: keys are set only in the real app.");
        await keys.RemoveAsync(source, ct);
        (row.Enabled, row.KeyWorkedAt, row.KeyError) = (false, null, null);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    // ---- What to look for ----

    private static async Task<IResult> SearchesAsync(AppDbContext db, KeyStore keys, IAbroadReader reader, string? market, CancellationToken ct)
    {
        market ??= MarketCodes.Usa;
        if (AbroadCatalog.Market(market) is not { Home: false })
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["market"] = ["Choose a market abroad."] });
        var settings = await SettingsAsync(db, ct);
        var searches = await db.AbroadSearches.AsNoTracking().Where(s => s.Market == market)
            .OrderBy(s => s.MadeBy == SearchMadeBy.Ideas).ThenByDescending(s => s.Id).ToListAsync(ct);
        return Results.Ok(new AbroadSearchesDto(market, settings.Markets.Contains(market), settings.AbroadIdeaProducts,
            await ReadableAsync(db, keys, market, settings, ct), await ToDtosAsync(db, reader, searches, ct)));
    }

    /// <summary>Sources of the market that can read now: on, rules answered, approved, with a key, not stopped.</summary>
    internal static async Task<List<string>> ReadableAsync(AppDbContext db, KeyStore keys, string market, AppSettings settings, CancellationToken ct) =>
        [.. (await db.Sources.AsNoTracking().Where(s => s.Market == market && s.Enabled && s.BlockedAt == null).OrderBy(s => s.Code).ToListAsync(ct))
            .Where(s => AbroadCatalog.Find(s.Code) is not null && keys.IsSet(s.Code) && AbroadCatalog.KeyState(s, settings, true).Waits is null).Select(s => s.Code)];

    private static async Task<List<AbroadSearchDto>> ToDtosAsync(AppDbContext db, IAbroadReader reader, List<AbroadSearch> searches, CancellationToken ct)
    {
        var asks = await reader.AsksAsync(searches, ct);
        var ids = searches.Select(s => s.ProductId).OfType<long>().ToList();
        var titles = (await db.ShopItems.AsNoTracking().Where(i => ids.Contains(i.ProductId) && !i.LeftOut).Select(i => new { i.ProductId, i.Title }).ToListAsync(ct))
            .GroupBy(i => i.ProductId).ToDictionary(g => g.Key, g => g.Select(i => i.Title).OrderBy(t => t.Length).ThenBy(t => t, StringComparer.Ordinal).First());
        return searches.ConvertAll(s => new AbroadSearchDto(
            s.Id, s.Market, s.MadeBy,
            s.ProductId is { } product ? titles.GetValueOrDefault(product) ?? $"Product {product}"
                : s.KindCode is { } kind ? string.Join(", ", new[] { ShopKinds.Find(kind)?.Name ?? kind, s.Brand }.OfType<string>()) : s.Words ?? "",
            s.SourceCode, s.ProductId, s.KindCode, s.Brand, s.Words, [.. s.Conditions.Select(Enum.Parse<AbroadCondition>)], s.MaxUsd, s.Paused, s.WeightKg, s.BoxCm,
            [.. asks[s.Id].Select(a => AbroadCatalog.Find(a.Key) is { } info
                ? new SearchReadDto(a.Key, info.Name, a.Value, s.ReadAt.TryGetValue(a.Key, out var at) ? at : null, s.ReadAt.TryGetValue(a.Key, out var last) ? last.AddHours(info.ReadEveryHours) : null)
                : null).OfType<SearchReadDto>()],
            s.CreatedAt));
    }

    private static async Task<IResult> AddSearchAsync(AbroadSearchInputDto input, AppDbContext db, IAbroadReader reader, JobQueue queue, TimeProvider clock, CancellationToken ct)
    {
        var market = MarketCodes.Usa;
        var check = new Validation();
        var ways = new[] { input.ProductId is not null, input.Kind is not null, input.Words is not null }.Count(w => w);
        check.Check(ways == 1, "productId", "Choose one: a product, a kind with a brand, or words.");
        check.Check(input.Kind is null || ShopKinds.Find(input.Kind) is not null, "kind", "This kind does not exist.");
        check.OptionalText(input.Brand, "brand", LongestWords);
        check.Check(input.Brand is null || input.Kind is not null, "brand", "A brand goes with a kind.");
        check.Check(input.Words is null || input.Words.Trim().Length is >= ShortestWords and <= LongestWords, "words", $"Enter {ShortestWords} to {LongestWords} characters.");
        check.Check(input.Conditions is null || (input.Conditions.Count > 0 && input.Conditions.Distinct().Count() == input.Conditions.Count), "conditions", "Choose at least one condition.");
        check.Range(input.MaxUsd, LowestPrice, HighestPrice, "maxUsd");
        check.Check(input.Source is null || AbroadCatalog.Find(input.Source)?.Market == market, "source", "Choose a source of this market.");
        if (input.ProductId is { } id)
            check.Check(await db.ShopProducts.AnyAsync(p => p.Id == id, ct), "productId", "This product does not exist.");
        if (check.Failed)
            return check.Problem();

        var (brand, words) = (input.Brand?.Trim() is { Length: > 0 } b ? b : null, input.Words?.Trim());
        var same = await db.AbroadSearches.Where(s => s.Market == market && s.SourceCode == input.Source).ToListAsync(ct);
        if (input.ProductId is { } productId && same.Find(s => s.ProductId == productId) is { } known)
        {
            // From the ideas before: now the owner's own line, which stays when the product is no idea any more.
            known.MadeBy = SearchMadeBy.Product;
            await db.SaveChangesAsync(ct);
            return Results.Ok((await ToDtosAsync(db, reader, [known], ct)).Single());
        }
        if (same.Exists(s => (input.Kind is not null && s.KindCode == input.Kind && string.Equals(s.Brand, brand, StringComparison.OrdinalIgnoreCase))
            || (words is not null && string.Equals(s.Words, words, StringComparison.OrdinalIgnoreCase))))
            return Validation.Conflict("exists", "This is on the list already.");
        var search = new AbroadSearch
        {
            Market = market, SourceCode = input.Source, ProductId = input.ProductId, KindCode = input.Kind, Brand = brand, Words = words,
            Conditions = [.. (input.Conditions ?? [AbroadCondition.New]).Select(c => c.ToString())], MaxUsd = input.MaxUsd,
            MadeBy = input.ProductId is not null ? SearchMadeBy.Product : input.Kind is not null ? SearchMadeBy.Kind : SearchMadeBy.Words, CreatedAt = clock.GetUtcNow(),
        };
        db.Add(search);
        await db.SaveChangesAsync(ct);
        queue.Wake();
        return Results.Created($"/api/abroad/searches/{search.Id}", (await ToDtosAsync(db, reader, [search], ct)).Single());
    }

    private static async Task<IResult> PauseSearchAsync(int id, AbroadSearchUpdateDto input, AppDbContext db, IAbroadReader reader, JobQueue queue, CancellationToken ct)
    {
        if (await db.AbroadSearches.SingleOrDefaultAsync(s => s.Id == id, ct) is not { } search)
            return Results.NotFound();
        search.Paused = input.Paused;
        await db.SaveChangesAsync(ct);
        queue.Wake();
        return Results.Ok((await ToDtosAsync(db, reader, [search], ct)).Single());
    }

    private static async Task<IResult> RemoveSearchAsync(int id, AppDbContext db, CancellationToken ct)
    {
        if (await db.AbroadSearches.SingleOrDefaultAsync(s => s.Id == id, ct) is not { } search)
            return Results.NotFound();
        if (search.MadeBy == SearchMadeBy.Ideas)
            return Validation.Conflict("fromIdeas", "This line comes from your Georgian ideas and would come back. Pause it, or choose fewer idea products.");
        db.Remove(search);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    /// <summary>
    /// "Read now" (section 4.5): what would stop it, or the line is made due at once on every source that has calls left today, and the lane reads it next.
    /// </summary>
    private static async Task<IResult> SearchNowAsync(int id, AppDbContext db, KeyStore keys, IAbroadReader reader, JobQueue queue, TimeProvider clock, CancellationToken ct)
    {
        if (await db.AbroadSearches.SingleOrDefaultAsync(s => s.Id == id, ct) is not { } search)
            return Results.NotFound();
        if (search.Paused)
            return Validation.Conflict("paused", "This line is paused. Go on with it first.");
        var settings = await SettingsAsync(db, ct);
        if (!settings.Markets.Contains(search.Market))
            return Validation.Conflict("marketOff", "Switch this market on first.");
        var readable = (await ReadableAsync(db, keys, search.Market, settings, ct)).Where(s => search.SourceCode is null || s == search.SourceCode).ToList();
        if (readable.Count == 0)
            return Validation.Conflict("noSource", "No source of this market can be read now: each needs its rules answered, your key, and to be switched on.");
        var now = clock.GetUtcNow();
        var today = TbilisiTime.DayOf(now);
        var used = (await db.SourceUsage.AsNoTracking().Where(u => u.Day == today && readable.Contains(u.SourceCode)).ToListAsync(ct)).ToLookup(u => u.SourceCode);
        var limits = await db.Sources.AsNoTracking().Where(s => readable.Contains(s.Code)).ToDictionaryAsync(s => s.Code, s => s.DailyPageLimit, ct);
        var free = readable.Where(s => DailyPages.Free(s, limits[s], used[s].ToDictionary(u => u.Kind, u => u.Pages), RunKind.Api, now) > 0).ToList();
        if (free.Count == 0)
        {
            var day = today.AddDays(1);
            return Results.Problem($"The calls of today are used. It can be read from {day.ToString("d MMM", CultureInfo.InvariantCulture)}.", statusCode: StatusCodes.Status409Conflict,
                extensions: new Dictionary<string, object?> { ["code"] = "noCalls", ["day"] = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) });
        }
        search.ReadAt = new(search.ReadAt.Where(r => !free.Contains(r.Key)));
        await db.SaveChangesAsync(ct);
        queue.Wake();
        return Results.Accepted($"/api/abroad/searches/{search.Id}", (await ToDtosAsync(db, reader, [search], ct)).Single());
    }
}
