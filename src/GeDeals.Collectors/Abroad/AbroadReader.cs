using GeDeals.Collectors.Http;
using GeDeals.Core.Abroad;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GeDeals.Collectors.Abroad;

/// <summary>
/// Reads "What to look for in the USA" through the official APIs, one call at a time per source, through the one door <see cref="SiteClient"/>
/// (docs/PLAN_0.11.md, sections 4.2 and 6.2). A source is read only when its market and itself are on, its rules are answered "They allow it", it is approved
/// where it needs that, the owner's key is set and it is not stopped. Its answer is read into offers; nothing of a seller is taken.
/// </summary>
internal sealed class AbroadReader(
    AppDbContext db, SiteClient client, KeyStore keys, IEnumerable<IAbroadApi> apis, TimeProvider clock, ILogger<AbroadReader> logger) : IAbroadReader
{
    public async Task<bool> NextAsync(CancellationToken ct)
    {
        if (keys.IsCopy) // a copy never uses a key
            return false;
        var settings = await SettingsAsync(ct);
        var now = clock.GetUtcNow();
        var sources = (await db.Sources.AsNoTracking().Where(s => s.Enabled && s.BlockedAt == null && s.Market != MarketCodes.Georgia).InMarketsOn(settings).ToListAsync(ct))
            .Where(s => AbroadCatalog.Find(s.Code) is not null && apis.Any(a => a.SourceCode == s.Code) && keys.IsSet(s.Code)
                && AbroadCatalog.KeyState(s, settings, true).Waits is null)
            .ToList();
        if (sources.Count == 0)
            return false;
        var markets = sources.Select(s => s.Market).Distinct().ToList();
        var searches = await db.AbroadSearches.AsNoTracking().Where(s => !s.Paused && markets.Contains(s.Market)).OrderBy(s => s.Id).ToListAsync(ct);
        var today = TbilisiTime.DayOf(now);
        var used = (await db.SourceUsage.AsNoTracking().Where(u => u.Day == today).ToListAsync(ct)).ToLookup(u => u.SourceCode);
        var due = (from source in sources
                   let info = AbroadCatalog.Find(source.Code)!
                   where DailyPages.Free(source.Code, source.DailyPageLimit, used[source.Code].ToDictionary(u => u.Kind, u => u.Pages), RunKind.Api, now) > 0
                   from search in searches
                   where search.Market == source.Market && (search.SourceCode is null || search.SourceCode == source.Code)
                   let last = search.ReadAt.TryGetValue(source.Code, out var at) ? at : (DateTimeOffset?)null
                   where last is null || now >= last.Value.AddHours(info.ReadEveryHours)
                   orderby last ?? DateTimeOffset.MinValue, search.Id
                   select (Source: source, Search: search)).ToList();
        foreach (var (source, search) in due)
        {
            var wanted = (await WantedAsync([search], ct))[search.Id];
            var api = apis.Single(a => a.SourceCode == source.Code);
            if (!api.Can(wanted))
            {
                await MarkReadAsync(search.Id, source.Code, now, ct); // nothing to ask there: it waits its time as if it was read
                continue;
            }
            await ReadAsync(source, search.Id, api, wanted, ct);
            return true;
        }
        return false;
    }

    /// <summary>One call. Its run says what happened; no answer, no address and no key are written down.</summary>
    private async Task ReadAsync(Source source, int searchId, IAbroadApi api, AbroadWanted wanted, CancellationToken ct)
    {
        var run = new CollectionRun { Kind = RunKind.Api, SourceCode = source.Code, StartedAt = clock.GetUtcNow(), Status = RunStatus.Running };
        db.CollectionRuns.Add(run);
        await db.SaveChangesAsync(ct);
        try
        {
            var answer = await api.SearchAsync(client, keys.Get(source.Code) ?? throw new SourceOffException("Needs your key."), wanted, false, ct);
            run.PagesFetched = 1;
            if (answer.Status != System.Net.HttpStatusCode.OK)
                throw new SiteErrorException($"HTTP {(int)answer.Status}.");
            var offers = api.Read(answer.Body);
            (run.NewCount, run.RemovedCount) = await KeepAsync(source, searchId, wanted, api, offers, run.StartedAt, ct);
            (run.ItemsSeen, run.Status, run.StopReason, run.Complete) = (offers.Count, RunStatus.Ok, StopReason.EndOfResults, true);
            logger.LogInformation("Search {Search} on {Source}: {Offers} offers", searchId, source.Code, offers.Count);
        }
        catch (DailyLimitException)
        {
            (run.Status, run.StopReason) = (RunStatus.Partial, StopReason.DailyLimit);
        }
        catch (Exception e) when (e is SiteBlockedException or SourceOffException or SiteWaitsException)
        {
            (run.Status, run.StopReason, run.Error) = (RunStatus.Blocked, StopReason.Blocked, e.Message);
        }
        catch (Exception e) when (e is SiteErrorException or System.Text.Json.JsonException)
        {
            // Only the source, the status and the field: an answer can hold seller data (section 6.4).
            (run.Status, run.StopReason, run.Error) = (RunStatus.Failed, StopReason.Error, e is SiteErrorException ? e.Message : "The answer is no JSON of the API.");
            logger.LogWarning("Search {Search} on {Source} failed: {Error}", searchId, source.Code, run.Error);
        }
        run.FinishedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        if (run.Status != RunStatus.Blocked && run.StopReason != StopReason.DailyLimit)
            await MarkReadAsync(searchId, source.Code, run.StartedAt, ct);
    }

    private async Task MarkReadAsync(int searchId, string source, DateTimeOffset at, CancellationToken ct)
    {
        if (await db.AbroadSearches.SingleOrDefaultAsync(s => s.Id == searchId, ct) is not { } search)
            return; // removed meanwhile
        search.ReadAt = new(search.ReadAt) { [source] = at };
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Keeps the offers of one answer as short copies (docs/PLAN_0.11.md, sections 6.2 and 6.3), each with the kind, model and codes that PAIRS needs. What
    /// this line found before on this source and the source does not answer now goes: it is no longer offered there, or not in this order. Each line has its own
    /// copy: an item that two lines find is in both, each with its own place.
    /// </summary>
    /// <returns>Offers new to the table, and offers of this line deleted.</returns>
    private async Task<(int New, int Gone)> KeepAsync(Source source, int searchId, AbroadWanted wanted, IAbroadApi api, IReadOnlyList<AbroadOfferDraft> drafts, DateTimeOffset now, CancellationToken ct)
    {
        var info = AbroadCatalog.Find(source.Code)!;
        // Only dollars: the landed price counts dollars, and eBay is asked for them. An offer that has ended is not kept at all.
        var kept = drafts.Where(d => d.Currency == "USD" && !(d.EndsAt <= now)).DistinctBy(d => d.ExternalId).ToList();
        var ids = kept.Select(d => d.ExternalId).ToList();
        var held = await db.AbroadOffers.Where(o => o.SourceCode == source.Code && o.SearchId == searchId).ToListAsync(ct);
        var gone = held.Where(o => !ids.Contains(o.ExternalId)).ToList();
        db.AbroadOffers.RemoveRange(gone);

        var today = TbilisiTime.DayOf(now);
        var rate = await db.ExchangeRates.AsNoTracking().Where(r => r.Currency == "USD" && r.ValidFrom <= today).OrderByDescending(r => r.ValidFrom)
            .Select(r => (decimal?)r.GelPerUnit).FirstOrDefaultAsync(ct);
        var chosen = await db.SiteKinds.AsNoTracking().Where(k => k.SourceCode == source.Code).ToDictionaryAsync(k => k.SiteKind, k => k.KindCode, ct);
        var added = 0;
        foreach (var draft in kept)
        {
            var offer = held.Find(o => o.ExternalId == draft.ExternalId);
            if (offer is null)
            {
                offer = new AbroadOffer { SourceCode = source.Code, ExternalId = draft.ExternalId, Market = source.Market, Title = "", Currency = "", Url = "", UsKey = "" };
                db.AbroadOffers.Add(offer);
                added++;
            }
            // In lari for one piece, so that a case for a phone at 9 $ is no phone (ShopKinds.Judge, section 6.2).
            var kind = ShopKinds.Judge(source.Code, draft.SiteKind, draft.Title, null, null, draft.SiteKind is null ? null : chosen.GetValueOrDefault(draft.SiteKind),
                rate is { } r ? Math.Round(draft.Price * r, 2) : null).Kind;
            var gtin = draft.Upc is { Length: 12 } upc && upc.All(char.IsAsciiDigit) ? "0" + upc
                : draft.Upc is { Length: 13 } ean && ean.All(char.IsAsciiDigit) ? ean
                : api is EbayApi && wanted.Barcode is { } asked ? asked // eBay's own matching of the barcode it was asked for
                : null;
            var device = ShopModels.Of(kind.Code, draft.Manufacturer, draft.Title)?.Key;
            (offer.Title, offer.Condition, offer.Price, offer.Currency, offer.Shipping) = (draft.Title, draft.Condition, draft.Price, draft.Currency, draft.Shipping);
            (offer.DeliveryFrom, offer.DeliveryTo, offer.EndsAt, offer.Url, offer.SiteKind) = (draft.DeliveryFrom, draft.DeliveryTo, draft.EndsAt, draft.Url, draft.SiteKind);
            (offer.KindCode, offer.DeviceKey, offer.Gtin13, offer.MakerKey) = (kind.Code, device, gtin, ShopIdentity.ModelKey(draft.Manufacturer, draft.ModelNumber));
            offer.UsKey = gtin is not null ? "gtin:" + gtin : draft.Epid is { Length: > 0 } epid ? "ebay-epid:" + epid : device is not null ? "device:" + device : $"{source.Code}:{draft.ExternalId}";
            (offer.WeightKg, offer.BoxCm, offer.SearchId, offer.SourceRank, offer.ReadAt) = (draft.WeightKg, draft.BoxCm, searchId, draft.Rank, now);
            (offer.ShowUntil, offer.DeleteAt) = (Earlier(now.AddHours(info.ShownHours), draft.EndsAt), Earlier(now.AddHours(info.KeptHours), draft.EndsAt));
        }
        await db.SaveChangesAsync(ct);
        return (added, gone.Count);
    }

    private static DateTimeOffset Earlier(DateTimeOffset at, DateTimeOffset? or) => or is { } other && other < at ? other : at;

    public async Task<int> CleanAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var due = db.AbroadOffers.Where(o => o.DeleteAt <= now || o.EndsAt <= now);
        var counts = await due.GroupBy(o => o.SourceCode).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        if (counts.Count == 0)
            return 0;
        var deleted = await due.ExecuteDeleteAsync(ct);
        // Counted per source and Tbilisi day for Data health (docs/PLAN_0.11.md, section 9): our bookkeeping, nothing of an offer.
        var today = TbilisiTime.DayOf(now);
        foreach (var source in counts)
            await db.Sources.Where(s => s.Code == source.Key).ExecuteUpdateAsync(x => x
                .SetProperty(s => s.OffersDeleted, s => s.OffersDeletedOn == today ? s.OffersDeleted + source.Count : source.Count)
                .SetProperty(s => s.OffersDeletedOn, today), ct);
        logger.LogInformation("Offers abroad deleted by their licence: {Count}", deleted);
        return deleted;
    }

    public async Task<KeyTestDto> TestKeyAsync(string source, CancellationToken ct)
    {
        var api = apis.SingleOrDefault(a => a.SourceCode == source) ?? throw new ArgumentException("No API for this source.", nameof(source));
        var (outcome, message) = (KeyTestOutcome.NotTried, (string?)null);
        if (keys.Get(source) is not { } key)
            message = "No key is saved.";
        else if ((await KeyStateAsync(source, ct)).Waits is { } waits)
            message = waits switch
            {
                KeyWait.MarketOff => "Its market is switched off.",
                KeyWait.Rules => "Read its rules first.",
                KeyWait.Approval => "Choose the approval first.",
                KeyWait.Robots => "Answer about robots.txt first.",
                _ => "It is stopped. Continue reading first.",
            };
        else
        {
            try
            {
                var answer = await api.SearchAsync(client, key, null, true, ct);
                (outcome, message) = answer.Status == System.Net.HttpStatusCode.OK ? (KeyTestOutcome.Works, "Your key works. 1 call used.")
                    : (KeyTestOutcome.NoAnswer, $"The API answered HTTP {(int)answer.Status}.");
            }
            catch (KeyRefusedException e)
            {
                (outcome, message) = (KeyTestOutcome.Refused, e.Message);
            }
            catch (Exception e) when (e is SiteBlockedException or SourceOffException or SiteWaitsException)
            {
                message = e.Message;
            }
            catch (DailyLimitException)
            {
                message = "No call is left today. Try again tomorrow.";
            }
            catch (SiteErrorException e)
            {
                (outcome, message) = (KeyTestOutcome.NoAnswer, e.Message);
            }
        }
        // The source, the outcome and our own words: never the key, and never the address, which can hold it.
        logger.LogInformation("Key test of {Source}: {Outcome}. {Message}", source, outcome, message);
        return new KeyTestDto(await KeyStateAsync(source, ct), outcome, message);
    }

    public async Task<KeyStateDto> KeyStateAsync(string source, CancellationToken ct) =>
        AbroadCatalog.KeyState(await db.Sources.AsNoTracking().SingleAsync(s => s.Code == source, ct), await SettingsAsync(ct), keys.IsSet(source));

    public async Task<IReadOnlyDictionary<int, IReadOnlyDictionary<string, string?>>> AsksAsync(IReadOnlyList<AbroadSearch> searches, CancellationToken ct)
    {
        var wanted = await WantedAsync(searches, ct);
        return searches.ToDictionary(s => s.Id, s => (IReadOnlyDictionary<string, string?>)AbroadCatalog.Sources
            .Where(i => i.Market == s.Market && (s.SourceCode is null || s.SourceCode == i.Code))
            .ToDictionary(i => i.Code, i => apis.SingleOrDefault(a => a.SourceCode == i.Code) is { } api && api.Can(wanted[s.Id]) ? Asks(api, wanted[s.Id]) : null));
    }

    /// <summary>In words, what is sent: never more, and never the key.</summary>
    private static string Asks(IAbroadApi api, AbroadWanted wanted) => api switch
    {
        BestBuyApi when AbroadWanted.Upc(wanted.Barcode) is { } upc => "UPC " + upc,
        BestBuyApi when wanted.Code is { } code => $"model {code} by {wanted.Brand}",
        EbayApi when wanted.Barcode is { } barcode => "barcode " + barcode,
        EbayApi when wanted.Code is { } code => $"{wanted.Brand} {code}",
        _ => wanted.Words ?? "",
    };

    /// <summary>The codes, model and one title of the products of these lines.</summary>
    private async Task<Dictionary<int, AbroadWanted>> WantedAsync(IReadOnlyList<AbroadSearch> searches, CancellationToken ct)
    {
        var ids = searches.Select(s => s.ProductId).OfType<long>().Distinct().ToList();
        var products = await db.ShopProducts.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var titles = (await db.ShopItems.AsNoTracking().Where(i => ids.Contains(i.ProductId) && !i.LeftOut).Select(i => new { i.ProductId, i.Title }).ToListAsync(ct))
            .GroupBy(i => i.ProductId).ToDictionary(g => g.Key, g => g.Select(i => i.Title).OrderBy(t => t.Length).ThenBy(t => t, StringComparer.Ordinal).First());
        return searches.ToDictionary(s => s.Id, s =>
        {
            var product = s.ProductId is { } id ? products.GetValueOrDefault(id) : null;
            var title = product is null ? null : titles.GetValueOrDefault(product.Id);
            var model = product is { DeviceKey: not null } && title is not null ? ShopModels.Of(product.KindCode, product.Brand, title)?.Shown : null;
            return AbroadWanted.Of(s, product, model, title, s.KindCode is { } kind ? ShopKinds.Find(kind)?.Name : null);
        });
    }

    private async Task<AppSettings> SettingsAsync(CancellationToken ct) => (await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct))?.Data ?? new AppSettings();
}
