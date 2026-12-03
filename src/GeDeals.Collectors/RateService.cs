using System.Globalization;
using System.Text.Json.Nodes;
using GeDeals.Collectors.Http;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors;

internal sealed class RateService(AppDbContext db, SiteClient client, TimeProvider clock) : IRateService
{
    private static readonly string[] Currencies = ["USD", "EUR"];

    public async Task RefreshAsync(CancellationToken ct)
    {
        if (!await db.Sources.AnyAsync(s => s.Code == SourceCodes.Nbg && s.Enabled && s.BlockedAt == null, ct))
            return;
        var run = new CollectionRun { Kind = RunKind.Rates, SourceCode = SourceCodes.Nbg, StartedAt = clock.GetUtcNow() };
        db.Add(run);
        await db.SaveChangesAsync(ct);
        try
        {
            // Without a date the bank answers with tomorrow's rate in the evening.
            var url = "https://nbg.gov.ge/gw/api/ct/monetarypolicy/currencies/en/json/?"
                + string.Concat(Currencies.Select(c => $"currencies={c}&")) + $"date={TbilisiTime.Today(clock):yyyy-MM-dd}";
            var answer = await client.SendAsync(SourceCodes.Nbg, RunKind.Rates, () => new HttpRequestMessage(HttpMethod.Get, url), ct);
            run.PagesFetched = 1;
            var rates = Parse(answer.Page);
            if (Currencies.Except(rates.Select(r => r.Currency)).Any())
                throw new FormatException("A currency is missing.");
            foreach (var rate in rates)
            {
                if (await db.ExchangeRates.FindAsync([rate.Currency, rate.ValidFrom], ct) is { } known)
                {
                    known.GelPerUnit = rate.GelPerUnit;
                    continue;
                }
                db.Add(rate);
                run.NewCount++;
            }
            run.ItemsSeen = rates.Count;
            run.Finish(RunStatus.Ok, StopReason.EndOfResults);
        }
        catch (Exception e)
        {
            run.Finish(e, ct);
            if (ct.IsCancellationRequested)
                throw;
        }
        finally
        {
            run.FinishedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(CancellationToken.None);
        }
    }

    internal static List<ExchangeRate> Parse(string json) =>
        JsonNode.Parse(json).Objects().SelectMany(day => day["currencies"].Objects()).Select(c =>
            c["code"].Text() is { } code && c["rate"].Number() is > 0 and var rate && c["quantity"].Number() is > 0 and var quantity
            && c["validFromDate"].Text() is { Length: >= 10 } from
                ? new ExchangeRate
                {
                    Currency = code,
                    ValidFrom = DateOnly.ParseExact(from[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    GelPerUnit = Math.Round(rate / quantity, 6),
                }
                : throw new FormatException("A rate could not be read.")).ToList();
}
