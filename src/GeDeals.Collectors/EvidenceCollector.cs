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
/// Official sources behind the suggestions (docs/TECHNICAL.md, section 4.14). Only the US vehicle data is asked:
/// the recalls service refused a request and the file of the price index was never seen (docs/research/external-evidence.md).
/// </summary>
internal sealed class EvidenceCollector(AppDbContext db, SiteClient client, PageReader reader, TimeProvider clock) : IEvidenceCollector
{
    private const int VinsPerDay = 20;

    /// <summary>The rest of a VIN is the serial number of one car. It never leaves the app.</summary>
    private const int VinPartLength = 11;

    /// <summary>0 no error, 6 incomplete VIN (always, we send a part of it), 14 some characters say nothing. Others mean: not sure which car.</summary>
    private static readonly string[] FineCodes = ["0", "6", "14"];

    public async Task<CollectionResult> RefreshAsync(CancellationToken ct)
    {
        if (!(await reader.UsableSourcesAsync(ct)).ContainsKey(SourceCodes.Nhtsa))
            return new CollectionResult([], 0, 0, 0);
        var today = TbilisiTime.Today(clock);
        var askedToday = await db.SourceUsage.Where(u => u.SourceCode == SourceCodes.Nhtsa && u.Day == today).SumAsync(u => u.Pages, ct);
        var parts = (await VinPartsAsync(ct)).Take(Math.Max(0, VinsPerDay - askedToday)).ToList();
        if (parts.Count == 0)
            return new CollectionResult([], 0, 0, 0);
        var run = new CollectionRun { Kind = RunKind.Evidence, SourceCode = SourceCodes.Nhtsa };
        await reader.RunAsync(run, async () =>
        {
            foreach (var part in parts)
                await DecodeAsync(run, part, ct);
            run.Finish(RunStatus.Ok, StopReason.EndOfResults);
        }, ct);
        return new CollectionResult([run.Id], run.NewCount, 0, 0);
    }

    /// <summary>Cars the customer may pay for and that were never asked about: bought, entered, with a deal, or with good advice.</summary>
    private async Task<List<string>> VinPartsAsync(CancellationToken ct)
    {
        var collected = await db.Listings.Where(l => l.Category == Categories.Cars && l.Vin != null)
            .Select(l => new
            {
                l.Id, l.Vin, Bought = db.Flips.Any(f => f.ListingId == l.Id),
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
