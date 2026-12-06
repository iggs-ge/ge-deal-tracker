using System.Text.Json.Nodes;
using GeDeals.Collectors.Http;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors;

/// <summary>
/// Official sources behind the suggestions (docs/TECHNICAL.md, section 4.14). The US vehicle data and the
/// price index of Geostat are asked. The recalls service refused a request (docs/research/external-evidence.md).
/// </summary>
internal sealed class EvidenceCollector(AppDbContext db, SiteClient client, PageReader reader, TimeProvider clock) : IEvidenceCollector
{
    private const int VinsPerDay = 20;

    /// <summary>The rest of a VIN is the serial number of one car. It never leaves the app.</summary>
    private const int VinPartLength = 11;

    /// <summary>0 no error, 6 incomplete VIN (always, we send a part of it), 14 some characters say nothing. Others mean: not sure which car.</summary>
    private static readonly string[] FineCodes = ["0", "6", "14"];

    private const string IndexKey = "rppi:tbilisi";

    /// <summary>What a run at Geostat was for stands in its category. The property index has none.</summary>
    private const string AveragesRun = "country-prices", ChangesRun = "country-changes";
    /// <summary>The numbers of a month come in the first days of the next one.</summary>
    private const int MonthAgainDays = 3;

    public async Task<CollectionResult> RefreshAsync(CancellationToken ct)
    {
        var usable = await reader.UsableSourcesAsync(ct);
        var runs = new List<CollectionRun>();
        if (usable.ContainsKey(SourceCodes.Nhtsa) && await DecodeVinsAsync(ct) is { } vins)
            runs.Add(vins);
        if (usable.ContainsKey(SourceCodes.Geostat) && await IndexDueAsync(ct))
            runs.Add(await ReadIndexAsync(ct));
        if (usable.ContainsKey(SourceCodes.Geostat) && await ChangesDueAsync(ct))
            runs.Add(await ReadChangesAsync(ct));
        if (usable.TryGetValue(SourceCodes.Geostat, out var geostat) && await AveragesDueAsync(ct))
            runs.Add(await ReadAveragesAsync(geostat, ct));
        return new CollectionResult([.. runs.Select(r => r.Id)], runs.Sum(r => r.NewCount), 0, 0);
    }

    // ---- price index of Geostat ----

    /// <summary>Not before the quarter after the stored one is over. Then every week until it is there, and on the next day when nobody answered.</summary>
    private async Task<bool> IndexDueAsync(CancellationToken ct)
    {
        var today = TbilisiTime.Today(clock);
        var stored = await db.ExternalFacts.Where(f => f.Key == IndexKey).MaxAsync(f => (string?)f.Period, ct);
        if (stored is not null && today < ExternalFact.EndOfQuarter(stored).AddDays(1).AddMonths(3))
            return false;
        return await MayAskAgainAsync(null, 7, ct);
    }

    private async Task<bool> MayAskAgainAsync(string? what, int days, CancellationToken ct)
    {
        var last = await db.CollectionRuns.AsNoTracking().Where(r => r.SourceCode == SourceCodes.Geostat && r.CategoryCode == what).OrderByDescending(r => r.Id).FirstOrDefaultAsync(ct);
        return last is null or { Status: RunStatus.Interrupted } || TbilisiTime.Today(clock) >= TbilisiTime.DayOf(last.StartedAt).AddDays(last.PagesFetched > 0 ? days : 1);
    }

    /// <summary>The addresses of the files change with each quarter, so the page that links them is read first.</summary>
    private Task<CollectionRun> ReadIndexAsync(CancellationToken ct)
    {
        var run = new CollectionRun { Kind = RunKind.Evidence, SourceCode = SourceCodes.Geostat };
        return reader.RunAsync(run, async () =>
        {
            var page = (await AskAsync(PriceIndex.Page)).Page;
            var today = TbilisiTime.Today(clock);
            var year = PriceIndex.Latest((await AskAsync(PriceIndex.YearFile(page))).Spreadsheet, PriceIndex.YearBasis, today);
            if (!await db.ExternalFacts.AnyAsync(f => f.Key == IndexKey && f.Period == year.Period, ct)) // published numbers are final
            {
                var quarter = PriceIndex.Latest((await AskAsync(PriceIndex.QuarterFile(page))).Spreadsheet, PriceIndex.QuarterBasis, today);
                if (quarter.Period != year.Period)
                    throw new FormatException("The files are about different quarters.");
                db.Add(new ExternalFact
                {
                    SourceCode = SourceCodes.Geostat, Key = IndexKey, Period = year.Period, Url = PriceIndex.Page, FetchedAt = clock.GetUtcNow(),
                    Values = new() { ["changeYearPct"] = year.ChangePct, ["changeQuarterPct"] = quarter.ChangePct },
                });
                await db.SaveChangesAsync(ct);
                (run.ItemsSeen, run.NewCount) = (1, 1);
            }
            run.Finish(RunStatus.Ok, StopReason.EndOfResults);
        }, ct);

        Task<SiteAnswer> AskAsync(string url) => this.AskAsync(run, url, ct);
    }

    private async Task<SiteAnswer> AskAsync(CollectionRun run, string url, CancellationToken ct)
    {
        var answer = await client.SendAsync(SourceCodes.Geostat, RunKind.Evidence, () => SiteValues.GetAsReader(url), ct);
        run.PagesFetched++;
        return answer;
    }

    // ---- prices of the whole country, by Geostat ----

    /// <summary>Nothing newer can be there.</summary>
    private string LastMonth => ConsumerPrices.Period(TbilisiTime.Today(clock).AddMonths(-1));

    private async Task<bool> ChangesDueAsync(CancellationToken ct)
    {
        var stored = await db.ExternalFacts.Where(f => f.Key.StartsWith(ExternalFact.PriceChanges)).MaxAsync(f => (string?)f.Period, ct);
        return string.CompareOrdinal(stored, LastMonth) < 0 && await MayAskAgainAsync(ChangesRun, MonthAgainDays, ct);
    }

    /// <summary>One file has all years. It takes the place of what was read before.</summary>
    private Task<CollectionRun> ReadChangesAsync(CancellationToken ct)
    {
        var run = new CollectionRun { Kind = RunKind.Evidence, SourceCode = SourceCodes.Geostat, CategoryCode = ChangesRun };
        return reader.RunAsync(run, async () =>
        {
            var file = ConsumerPrices.ChangesFile((await AskAsync(run, ConsumerPrices.Page, ct)).Page);
            var goods = ConsumerPrices.Changes((await AskAsync(run, file, ct)).Spreadsheet);
            var newest = goods.Values.SelectMany(g => g.Keys).Max(StringComparer.Ordinal)!;
            if (string.CompareOrdinal(newest, LastMonth) > 0)
                throw new FormatException("The month is not over.");
            var now = clock.GetUtcNow();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.ExternalFacts.Where(f => f.SourceCode == SourceCodes.Geostat && f.Key.StartsWith(ExternalFact.PriceChanges)).ExecuteDeleteAsync(ct);
            db.AddRange(goods.Select(g => new ExternalFact
            {
                SourceCode = SourceCodes.Geostat, Key = ExternalFact.PriceChanges + g.Key, Period = newest, Url = ConsumerPrices.Page, FetchedAt = now, Values = g.Value,
            }));
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            run.ItemsSeen = goods.Count;
            run.Finish(RunStatus.Ok, StopReason.EndOfResults);
        }, ct);
    }

    private async Task<bool> AveragesDueAsync(CancellationToken ct)
    {
        var stored = await AverageMonthsAsync(ct);
        // The newest comes first, so the first one is there when all are. The older ones come on the next days.
        var all = stored.Contains(ConsumerPrices.Period(ConsumerPrices.FirstMonth));
        return !(all && stored.Contains(LastMonth)) && await MayAskAgainAsync(AveragesRun, all ? MonthAgainDays : 1, ct);
    }

    private async Task<HashSet<string>> AverageMonthsAsync(CancellationToken ct) =>
        [.. await db.ExternalFacts.Where(f => f.Key == ExternalFact.AveragePrices).Select(f => f.Period).ToListAsync(ct)];

    private Task<CollectionRun> ReadAveragesAsync(Source source, CancellationToken ct)
    {
        var run = new CollectionRun { Kind = RunKind.Evidence, SourceCode = SourceCodes.Geostat, CategoryCode = AveragesRun };
        return reader.RunAsync(run, async () =>
        {
            var latest = ConsumerPrices.Latest(Json.ParseObject((await AskAsync(run, ConsumerPrices.Api + "latest-period", ct)).Page));
            var stored = await AverageMonthsAsync(ct);
            for (var month = latest; month >= ConsumerPrices.FirstMonth && await client.FreeAsync(source, RunKind.Evidence, false, ct) > 0; month = month.AddMonths(-1))
                if (!stored.Contains(ConsumerPrices.Period(month)))
                {
                    var prices = ConsumerPrices.Averages(JsonNode.Parse((await AskAsync(run, ConsumerPrices.AveragesUrl(month), ct)).Page));
                    if (prices.Count == 0 && month == latest)
                        throw new FormatException("The prices are missing.");
                    db.Add(new ExternalFact
                    {
                        SourceCode = SourceCodes.Geostat, Key = ExternalFact.AveragePrices, Period = ConsumerPrices.Period(month), Url = ConsumerPrices.Page, FetchedAt = clock.GetUtcNow(),
                        Values = prices, // an old month without any is stored too, so nobody asks for it again
                    });
                    await db.SaveChangesAsync(ct);
                    (run.ItemsSeen, run.NewCount) = (run.ItemsSeen + 1, run.NewCount + 1);
                }
            run.Finish(RunStatus.Ok, StopReason.EndOfResults);
        }, ct);
    }

    // ---- US vehicle data ----

    private async Task<CollectionRun?> DecodeVinsAsync(CancellationToken ct)
    {
        var today = TbilisiTime.Today(clock);
        var askedToday = await db.SourceUsage.Where(u => u.SourceCode == SourceCodes.Nhtsa && u.Day == today).SumAsync(u => u.Pages, ct);
        var parts = (await VinPartsAsync(ct)).Take(Math.Max(0, VinsPerDay - askedToday)).ToList();
        if (parts.Count == 0)
            return null;
        var run = new CollectionRun { Kind = RunKind.Evidence, SourceCode = SourceCodes.Nhtsa };
        return await reader.RunAsync(run, async () =>
        {
            foreach (var part in parts)
                await DecodeAsync(run, part, ct);
            run.Finish(RunStatus.Ok, StopReason.EndOfResults);
        }, ct);
    }

    /// <summary>Cars the customer may pay for and that were never asked about: bought, entered, with a deal, or with good advice.</summary>
    private async Task<List<string>> VinPartsAsync(CancellationToken ct)
    {
        var collected = await db.Listings.Where(l => l.Category == Categories.Cars && l.Vin != null)
            .Select(l => new
            {
                l.Id, l.Vin, Bought = db.Flips.Any(f => f.ListingId == l.Id && !f.Planned),
                Advised = db.Deals.Any(d => d.ListingId == l.Id)
                    || db.ListingValuations.Any(v => v.ListingId == l.Id && (v.Verdict == Verdict.Buy || v.Verdict == Verdict.CheckFirst)),
            })
            .Where(l => l.Bought || l.Advised).OrderByDescending(l => l.Bought).ThenByDescending(l => l.Id).Select(l => l.Vin).ToListAsync(ct);
        var entered = (await db.DealChecks.AsNoTracking().ToListAsync(ct)).Select(c => c.Input.Vin);
        var known = (await db.ExternalFacts.Where(f => f.SourceCode == SourceCodes.Nhtsa).Select(f => f.Key).ToListAsync(ct)).ToHashSet();
        return entered.Concat(collected).Select(Scrubber.Vin).OfType<string>().Select(vin => vin[..VinPartLength]).Distinct()
            .Where(part => !known.Contains(Key(part))).ToList();
    }

    private static string Key(string vinPart) => "vin:" + vinPart;

    private async Task DecodeAsync(CollectionRun run, string vinPart, CancellationToken ct)
    {
        var answer = await client.SendAsync(SourceCodes.Nhtsa, RunKind.Evidence, () =>
            SiteValues.GetAsReader($"https://vpic.nhtsa.dot.gov/api/vehicles/DecodeVinValues/{vinPart}*?format=json"), ct);
        run.PagesFetched++;
        var car = Json.ParseObject(answer.Page)["Results"].Objects().FirstOrDefault() ?? throw new FormatException("Results is missing.");
        var now = clock.GetUtcNow();
        db.Add(new ExternalFact
        {
            SourceCode = SourceCodes.Nhtsa, Key = Key(vinPart), Period = $"{TbilisiTime.DayOf(now):yyyy-MM-dd}", Values = Values(car),
            Url = "https://vpic.nhtsa.dot.gov/decoder/", FetchedAt = now,
        });
        run.ItemsSeen++;
        run.NewCount++;
        db.Update(run);
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }

    private static Dictionary<string, string> Values(JsonObject car)
    {
        var codes = car["ErrorCode"].Text()?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];
        if (codes.Except(FineCodes).Any() || string.IsNullOrWhiteSpace(car["Make"].Text()))
            return [];
        return new (string Key, string Field)[]
            {
                ("make", "Make"), ("model", "Model"), ("year", "ModelYear"), ("engine", "DisplacementL"), ("body", "BodyClass"),
            }
            .Select(v => (v.Key, Value: car[v.Field].Text())).Where(v => !string.IsNullOrWhiteSpace(v.Value)).ToDictionary(v => v.Key, v => v.Value!);
    }
}
