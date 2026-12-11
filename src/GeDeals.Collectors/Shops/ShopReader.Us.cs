using System.Net;
using GeDeals.Collectors.Http;
using GeDeals.Core.Config;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors;

/// <summary>
/// The US branch of the shop reader (docs/PLAN_0.14.md, section 5.3): US Shopify shops, one at a time through <see cref="UsDoor"/>, into us_items and
/// us_prices in dollars. It skips every path of Georgian shop items: no list state, stock check, disappearance, product join or verdict.
/// </summary>
internal sealed partial class ShopReader
{
    /// <summary>The Tbilisi day whose old US items were deleted last, so that it happens once a day.</summary>
    private static DateOnly _sweptOn;

    public async Task<string?> NextUsAsync(CancellationToken ct)
    {
        var row = await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct);
        var settings = row?.Data ?? new AppSettings();
        var now = clock.GetUtcNow();
        if (!UsShops.On(settings) || UsLane.Waits(row?.UsLane ?? new(), now) is not null)
            return null;
        var (today, start) = (TbilisiTime.DayOf(now), TbilisiTime.StartOfDayUtc(TbilisiTime.DayOf(now)));
        if (_sweptOn != today)
        {
            await UsShopIngestor.DeleteOldAsync(db, today, ct);
            _sweptOn = today;
        }
        var sent = await db.UsHours.AsNoTracking().Where(h => h.Hour >= start && h.Hour < start.AddDays(1)).Select(h => new { h.Hour, h.Requests }).ToListAsync(ct);
        if (DailyPages.UsFree(sent.Sum(h => h.Requests), sent.Where(h => h.Hour == UsDoor.HourOf(now)).Sum(h => h.Requests)) == 0)
            return null;
        var groupsOff = settings.UsShops.Groups.Where(g => !g.Value.On).Select(g => g.Key).ToList();
        var dueBefore = today.AddDays(-UsShops.RoundDays);
        var full = db.SourceUsage.Where(u => u.Day == today && u.Kind == RunKind.Shop && u.Pages >= UsShops.PagesADay).Select(u => u.SourceCode);
        // A shop whose robots.txt or page failed today waits until tomorrow, even in the middle of its round.
        var failed = db.CollectionRuns.Where(r => r.Kind == RunKind.Shop && r.StartedAt >= start && r.StopReason == StopReason.Error).Select(r => r.SourceCode);
        // A round that goes on comes first; then the shop whose round is oldest. A shop asked today goes on only with a round that is not done.
        return await db.UsShops.AsNoTracking()
            .Where(s => s.State == UsShopState.Ok && s.Currency == "USD" && !s.OffByOwner && s.SourceCode != null && (s.GroupCode == null || !groupsOff.Contains(s.GroupCode))
                && (s.NextPage > 1 || s.RoundDoneOn == null || s.RoundDoneOn <= dueBefore)
                && (s.LastReadAt == null || s.LastReadAt < start || s.NextPage > 1) && !full.Contains(s.SourceCode) && !failed.Contains(s.SourceCode))
            .Join(db.Sources.Where(x => x.Enabled && x.BlockedAt == null && x.Reader == UsShops.Reader), s => s.SourceCode, x => x.Code, (s, x) => s)
            .OrderByDescending(s => s.NextPage > 1).ThenBy(s => s.RoundDoneOn != null).ThenBy(s => s.RoundDoneOn).ThenBy(s => s.Rank == null).ThenBy(s => s.Rank).ThenBy(s => s.Id)
            .Select(s => s.SourceCode).FirstOrDefaultAsync(ct);
    }

    /// <summary>Pages of one US shop, at most those of its day, from where its round stands.</summary>
    private async Task<int?> ReadUsAsync(string code, CancellationToken ct)
    {
        // Prices are stored as dollars: a shop in another currency is never read.
        if (await db.UsShops.AsNoTracking().SingleOrDefaultAsync(s => s.SourceCode == code, ct) is not { Currency: "USD" } shop)
            return null;
        var run = new CollectionRun { Kind = RunKind.Shop, SourceCode = code };
        await reader.RunAsync(run, async () =>
        {
            var settings = (await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct))?.Data ?? new AppSettings();
            var today = TbilisiTime.Today(clock);
            var rate = await db.ExchangeRates.AsNoTracking().Where(r => r.Currency == "USD" && r.ValidFrom <= today).OrderByDescending(r => r.ValidFrom)
                .Select(r => (decimal?)r.GelPerUnit).FirstOrDefaultAsync(ct);
            var row = UsShops.RowOf(shop.Host, shop.Name ?? shop.Host);
            var path = row.Lists![0].Path;
            var ingestor = new UsShopIngestor(db);
            HashSet<string>? firstPage = null;
            for (var i = 0; i < UsShops.PagesADay; i++)
            {
                var page = shop.NextPage;
                var answer = await door.SendAsync(shop.Host, path.Replace("{n}", page.ToString(System.Globalization.CultureInfo.InvariantCulture)), RunKind.Shop, ct);
                run.PagesFetched++;
                run.FirstPage ??= page;
                run.LastPage = page;
                var now = clock.GetUtcNow();
                if (answer.MovedTo is { } moved && moved.IdnHost != shop.Host)
                {
                    // Still a shop, maybe on its www name or a new domain: that host is checked as a candidate of its own, never followed now.
                    var to = moved.IdnHost.ToLowerInvariant();
                    await OffAsync(shop, UsShopState.Moved, $"Moved to {to}", ct);
                    // Known under either name (with or without "www."), apart from this host: not added again, so a shop that refused is never asked.
                    var names = UsShops.NamesOf(to);
                    if (!UsShops.IsNeverRead(to) && !await db.UsShops.AnyAsync(s => s.Id != shop.Id && names.Contains(s.Host), ct))
                    {
                        db.UsShops.Add(new UsShop { Host = to, State = UsShopState.Waiting, GroupCode = shop.GroupCode, Rank = shop.Rank, FromList = shop.FromList, AddedAt = now });
                        await db.SaveChangesAsync(ct);
                        db.ChangeTracker.Clear();
                    }
                    run.Finish(RunStatus.Ok, StopReason.Blocked, $"Moved to {to}");
                    return;
                }
                if (answer.Status is HttpStatusCode.NotFound or HttpStatusCode.Gone)
                {
                    const string reason = "Not a Shopify shop any more: /products.json is not there";
                    await OffAsync(shop, UsShopState.NotShopify, reason, ct);
                    run.Finish(RunStatus.Ok, StopReason.Blocked, reason);
                    return;
                }
                var drafts = UsProducts.Read(answer.Page);
                var count = UsProducts.Count(answer.Body);
                var ids = drafts.Select(d => d.ExternalId).ToHashSet();
                // Whether page 2 works is not sure: one that repeats page 1, or is empty while the shop says it has more, means only 250 can be read.
                var onlyFirst = page == 2 && (firstPage is not null && ids.SetEquals(firstPage) || (count == 0 && shop.ProductsCount > UsShops.PageSize));
                if (page == 1)
                    firstPage = ids;
                var stored = onlyFirst ? new UsStored(0, 0, 0, 0)
                    : await ingestor.ApplyAsync(code, "https://" + shop.Host, shop.SellsUsed, drafts, rate, settings.UsShops.LeftOutKinds, now, ct);
                db.ChangeTracker.Clear();
                var ended = onlyFirst || count < UsShops.PageSize;
                (shop.NextPage, shop.LastReadAt) = (ended ? 1 : page + 1, now);
                shop.RoundStartedOn = page == 1 ? today : shop.RoundStartedOn ?? today;
                if (ended)
                    shop.RoundDoneOn = today;
                shop.OnlyFirstPage |= onlyFirst;
                await db.UsShops.Where(s => s.Id == shop.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.NextPage, shop.NextPage).SetProperty(x => x.LastReadAt, shop.LastReadAt)
                    .SetProperty(x => x.RoundStartedOn, shop.RoundStartedOn).SetProperty(x => x.RoundDoneOn, shop.RoundDoneOn).SetProperty(x => x.OnlyFirstPage, shop.OnlyFirstPage), ct);
                (run.ItemsSeen, run.NewCount, run.ChangedCount) = (run.ItemsSeen + stored.Seen, run.NewCount + stored.New, run.ChangedCount + stored.Changed);
                if (ended)
                {
                    run.Finish(RunStatus.Ok, StopReason.EndOfResults, onlyFirst ? "Only the first 250 products can be read." : null);
                    return;
                }
            }
            run.Finish(RunStatus.Ok, StopReason.PageCap);
        }, ct);
        // The run is written. That it was asked counts even when it failed, so a broken shop is not asked again and again today; a wait of the lane is no reading.
        if (run.StopReason == StopReason.DailyLimit)
            return run.Id;
        DateTimeOffset? at = clock.GetUtcNow();
        await db.UsShops.Where(s => s.Id == shop.Id && (s.LastReadAt == null || s.LastReadAt < at)).ExecuteUpdateAsync(s => s.SetProperty(x => x.LastReadAt, at), ct);
        return run.Id;
    }

    /// <summary>A shop that is no Shopify shop any more, or moved: off, and shown so in Data health.</summary>
    private async Task OffAsync(UsShop shop, UsShopState state, string reason, CancellationToken ct)
    {
        await db.UsShops.Where(s => s.Id == shop.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.State, state).SetProperty(x => x.Reason, reason).SetProperty(x => x.NextPage, 1), ct);
        await db.Sources.Where(s => s.Code == shop.SourceCode).ExecuteUpdateAsync(s => s.SetProperty(x => x.Enabled, false), ct);
    }
}
