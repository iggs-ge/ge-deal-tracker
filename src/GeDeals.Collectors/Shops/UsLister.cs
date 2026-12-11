using System.Net;
using GeDeals.Collectors.Http;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors;

/// <summary>
/// Keeps the list of US shops (docs/PLAN_0.14.md, sections 6.3 to 6.6), as steps of the one US lane after the reading of the day, through the one door
/// <see cref="UsDoor"/> with the same name and gate:
/// <list type="bullet">
/// <item>the monthly refresh (<c>UsRefresh</c>): robots.txt and <c>/meta.json</c> of a kept shop again, a month after its last check;</item>
/// <item>the check (<c>UsCheck</c>): robots.txt, <c>/meta.json</c> and one page of <c>/products.json</c> of the next candidate, in the order of the file, at most
/// 3 requests, once, and only within the share of the day that reading and the refresh leave;</item>
/// <item>the places of the groups: a shop that waits as "Group full" takes a place that frees.</item>
/// </list>
/// A refusal at any step is final. Nothing is retried with another name, address or header.
/// </summary>
internal sealed class UsLister(AppDbContext db, UsDoor door, IDnsLookup dns, TimeProvider clock) : IUsListService
{
    private const string MetaPath = "/meta.json";
    private const string FirstPage = "/products.json?limit=250&page=1";

    /// <summary>DNS lookups of one step at most, so that the lane comes back to reading soon.</summary>
    private const int DnsAStep = 40;

    public async Task<bool> NextAsync(CancellationToken ct)
    {
        var row = await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct);
        var settings = row?.Data ?? new AppSettings();
        var now = clock.GetUtcNow();
        if (!UsShops.On(settings) || UsLane.Waits(row?.UsLane ?? new(), now) is not null)
            return false;
        await FillAsync(settings, ct);
        var (today, hour) = await door.SentAsync(now, ct);
        if (DailyPages.UsFree(today, hour) == 0)
            return false;
        try
        {
            if (await RefreshDueAsync(ct) is { } kept)
            {
                await RefreshAsync(kept, ct);
                return true;
            }
            if (await UsBudget.TodayAsync(db, now, ct) is var budget && budget.Checks >= budget.Share)
                return false;
            if (await NextCandidateAsync(ct) is not { } candidate)
                return false;
            return await CheckAsync(candidate, settings, ct);
        }
        catch (Exception e) when (e is UsWaitsException or SourceOffException or DailyLimitException)
        {
            // The lane may not send now; the host keeps its place and is asked when it may.
            return false;
        }
    }

    // ---- the monthly refresh ----

    private Task<UsShop?> RefreshDueAsync(CancellationToken ct) =>
        UsBudget.Refreshing(db, TbilisiTime.Today(clock)).AsNoTracking().OrderBy(s => s.NextCheckOn).ThenBy(s => s.Id).FirstOrDefaultAsync(ct);

    /// <summary>robots.txt and <c>/meta.json</c> again. A shop drops out on a refusal, a robots.txt change, another country or currency, or fewer products.</summary>
    private async Task RefreshAsync(UsShop shop, CancellationToken ct)
    {
        var today = TbilisiTime.Today(clock);
        try
        {
            await door.AllowsAsync(shop.Host, [MetaPath, FirstPage], ct);
            var answer = await door.SendAsync(shop.Host, MetaPath, RunKind.Check, ct);
            if (answer.Status != HttpStatusCode.OK || UsList.Meta(answer.Body) is not { } meta)
            {
                await DropAsync(shop, UsShopState.NotShopify, "Not a Shopify shop any more: /meta.json is not there", today.AddDays(UsList.LookAgainDays), ct);
                return;
            }
            if (UsList.Judge(meta) is { } no)
            {
                await DropAsync(shop, no.State, no.Reason, no.State == UsShopState.TooSmall ? today.AddDays(UsList.LookAgainDays) : null, ct);
                return;
            }
            await db.UsShops.Where(s => s.Id == shop.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.ProductsCount, meta.ProductsCount).SetProperty(x => x.Name, meta.Name ?? shop.Name)
                .SetProperty(x => x.CheckedOn, today).SetProperty(x => x.NextCheckOn, today.AddMonths(1)), ct);
        }
        catch (UsRobotsForbidException)
        {
            await DropAsync(shop, UsShopState.RobotsForbids, null, today.AddDays(UsList.LookAgainDays), ct);
        }
        catch (SiteBlockedException)
        {
            await DropAsync(shop, null, null, null, ct); // the door marked it and stopped its source
        }
        catch (Exception e) when (e is SiteErrorException or FormatException)
        {
            // No usable answer: asked again tomorrow; it stays kept.
            await db.UsShops.Where(s => s.Id == shop.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.NextCheckOn, today.AddDays(1)), ct);
        }
    }

    /// <summary>A kept shop that drops out: its source is off and its items stay, growing old with their ages. Its place goes to the next of its group.</summary>
    /// <param name="state">Null: the door has marked it.</param>
    private async Task DropAsync(UsShop shop, UsShopState? state, string? reason, DateOnly? lookAgainOn, CancellationToken ct)
    {
        var today = TbilisiTime.Today(clock);
        if (state is { } to)
            await db.UsShops.Where(s => s.Id == shop.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.State, to).SetProperty(x => x.Reason, reason ?? shop.Reason), ct);
        await db.UsShops.Where(s => s.Id == shop.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.CheckedOn, today).SetProperty(x => x.NextCheckOn, lookAgainOn).SetProperty(x => x.NextPage, 1), ct);
        await db.Sources.Where(s => s.Code == shop.SourceCode).ExecuteUpdateAsync(s => s.SetProperty(x => x.Enabled, false), ct);
    }

    // ---- the check ----

    /// <summary>The next candidate in the order of the file; a host that was forbidden or too small comes back after 90 days. Refused hosts never.</summary>
    private Task<UsShop?> NextCandidateAsync(CancellationToken ct)
    {
        var today = TbilisiTime.Today(clock);
        return db.UsShops.AsNoTracking()
            .Where(s => !s.OffByOwner && ((s.State == UsShopState.Waiting && (s.NextCheckOn == null || s.NextCheckOn <= today))
                || ((s.State == UsShopState.RobotsForbids || s.State == UsShopState.TooSmall) && s.NextCheckOn != null && s.NextCheckOn <= today)))
            .OrderBy(s => s.Rank == null).ThenBy(s => s.Rank).ThenBy(s => s.Id).FirstOrDefaultAsync(ct);
    }

    /// <returns>False: the DNS lookup failed, nothing was sent, and the host still waits.</returns>
    private async Task<bool> CheckAsync(UsShop first, AppSettings settings, CancellationToken ct)
    {
        var today = TbilisiTime.Today(clock);
        UsShop? shop = first;
        if (first.DnsCheck)
        {
            // Way B: only hosts at Shopify's addresses are asked at all. A lookup is no request to the shop.
            for (var i = 0; i < DnsAStep && shop is { DnsCheck: true }; i++)
            {
                if (await LookUpAsync(shop!.Host, ct) is not { } addresses)
                    return false;
                if (Array.Exists(addresses, UsList.IsShopifyAddress))
                {
                    await db.UsShops.Where(s => s.Id == shop.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.DnsCheck, false), ct);
                    shop.DnsCheck = false;
                    break;
                }
                await EndAsync(shop, UsShopState.NotShopify, addresses.Length == 0 ? "No address (DNS check)" : "Not at a Shopify address (DNS check)", null, ct);
                shop = await NextCandidateAsync(ct);
            }
            if (shop is null or { DnsCheck: true })
                return true;
        }
        await CheckOneAsync(shop, settings, today, ct);
        return true;
    }

    private async Task CheckOneAsync(UsShop shop, AppSettings settings, DateOnly today, CancellationToken ct)
    {
        try
        {
            // 1. robots.txt: our name or everybody may read /meta.json and /products.json.
            await door.AllowsAsync(shop.Host, [MetaPath, FirstPage], ct);
            // 2. /meta.json: Shopify, the USA, dollars, ships in the USA, at least 50 products. City and province are never read into anything.
            var answer = await door.SendAsync(shop.Host, MetaPath, RunKind.Check, ct);
            if (await MovedAsync(shop, answer.MovedTo, ct))
                return;
            if (answer.Status != HttpStatusCode.OK && (int)answer.Status is >= 400 and < 500)
            {
                await EndAsync(shop, UsShopState.NotShopify, $"No /meta.json (HTTP {(int)answer.Status}): not a Shopify shop", null, ct);
                return;
            }
            if (UsList.Meta(answer.Page) is not { } meta)
            {
                await EndAsync(shop, UsShopState.NotShopify, "/meta.json is not Shopify's: not a Shopify shop", null, ct);
                return;
            }
            var sellsUsed = UsConditions.SellsUsed(meta.Name) || UsConditions.SellsUsed(meta.Description);
            await db.UsShops.Where(s => s.Id == shop.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Name, meta.Name).SetProperty(x => x.Country, meta.Country)
                .SetProperty(x => x.Currency, meta.Currency).SetProperty(x => x.ProductsCount, meta.ProductsCount).SetProperty(x => x.ShipsToUs, meta.ShipsToUs)
                .SetProperty(x => x.SellsUsed, sellsUsed), ct);
            if (UsList.Judge(meta) is { } no)
            {
                await EndAsync(shop, no.State, no.Reason, no.State == UsShopState.TooSmall ? today.AddDays(UsList.LookAgainDays) : null, ct);
                return;
            }
            // 3. One page of /products.json: the group, and how many variants give grams.
            var page = await door.SendAsync(shop.Host, FirstPage, RunKind.Check, ct);
            if (await MovedAsync(shop, page.MovedTo, ct))
                return;
            if (page.Status != HttpStatusCode.OK && (int)page.Status is >= 400 and < 500)
            {
                await EndAsync(shop, UsShopState.NotShopify, $"No /products.json (HTTP {(int)page.Status}): not a Shopify shop", null, ct);
                return;
            }
            var drafts = UsProducts.Read(page.Page);
            if (drafts.Count == 0)
            {
                await EndAsync(shop, UsShopState.TooSmall, "No product with a price on its first page", today.AddDays(UsList.LookAgainDays), ct);
                return;
            }
            var grams = UsList.GramsShare(page.Body);
            if (UsList.GroupOf(drafts, meta.Description) is not { } group)
            {
                await EndAsync(shop, UsShopState.OtherGoods, "None of its goods is of a type of shop you resell", null, ct, grams: grams);
                return;
            }
            if (await KeptAsync(group.Code, ct) >= Most(settings, group))
            {
                await EndAsync(shop, UsShopState.GroupFull, $"{group.Name} has its most shops", null, ct, group.Code, grams);
                return;
            }
            await EndAsync(shop, UsShopState.Ok, null, today.AddMonths(1), ct, group.Code, grams);
            await KeepAsync(shop.Id, ct);
        }
        catch (UsRobotsForbidException)
        {
            await EndAsync(shop, null, null, today.AddDays(UsList.LookAgainDays), ct);
        }
        catch (SiteBlockedException)
        {
            await EndAsync(shop, null, null, null, ct); // refused, a password page or never read: the door marked it, for good
        }
        catch (UsMovedException e)
        {
            await MovedAsync(shop, e.To, ct); // robots.txt already sends us to the main host
        }
        catch (Exception e) when (e is SiteErrorException or FormatException)
        {
            // No usable answer today: asked again tomorrow, also when only robots.txt failed. Given up after 3 such days.
            if (shop.CheckTries + 1 >= UsList.MostTries)
                await EndAsync(shop, UsShopState.NotShopify, $"No usable answer on {UsList.MostTries} days", null, ct);
            else
                await db.UsShops.Where(s => s.Id == shop.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.CheckTries, x => x.CheckTries + 1)
                    .SetProperty(x => x.State, UsShopState.Waiting).SetProperty(x => x.NextCheckOn, today.AddDays(1)), ct);
        }
    }

    /// <returns>Empty: the name has no address. Null: the lookup failed (offline, resolver down), so nothing is known of the host.</returns>
    private async Task<IPAddress[]?> LookUpAsync(string host, CancellationToken ct)
    {
        try
        {
            return await dns.AddressesAsync(host, ct);
        }
        catch (System.Net.Sockets.SocketException e) when (e.SocketErrorCode is System.Net.Sockets.SocketError.HostNotFound or System.Net.Sockets.SocketError.NoData)
        {
            return [];
        }
        catch (System.Net.Sockets.SocketException)
        {
            return null;
        }
    }

    /// <summary>It sends us to another host: that host waits for the check as a candidate of its own, in the same place of the file. Never followed now.</summary>
    private async Task<bool> MovedAsync(UsShop shop, Uri? movedTo, CancellationToken ct)
    {
        if (movedTo is not { } moved)
            return false;
        var to = moved.IdnHost.ToLowerInvariant();
        if (to == shop.Host)
        {
            await EndAsync(shop, UsShopState.NotShopify, $"/meta.json sends us to {moved.AbsolutePath}: not a Shopify shop", null, ct);
            return true;
        }
        await EndAsync(shop, UsShopState.Moved, $"Moved to {to}", null, ct);
        if (UsShops.IsNeverRead(to))
            return true;
        // Known under either name (with or without "www."), apart from this host itself: it is not added again, so a shop that refused is never asked.
        var names = UsShops.NamesOf(to);
        if (!await db.UsShops.AnyAsync(s => s.Id != shop.Id && names.Contains(s.Host), ct))
        {
            db.UsShops.Add(new UsShop { Host = to, State = UsShopState.Waiting, Rank = shop.Rank, FromList = shop.FromList, AddedAt = clock.GetUtcNow() });
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
        }
        return true;
    }

    /// <summary>The end of a check: the state, when it may be looked at again, and what the first page said.</summary>
    /// <param name="state">Null: the door has marked it already.</param>
    private async Task EndAsync(UsShop shop, UsShopState? state, string? reason, DateOnly? nextCheckOn, CancellationToken ct, string? group = null, decimal? grams = null)
    {
        var today = TbilisiTime.Today(clock);
        if (state is { } to)
            await db.UsShops.Where(s => s.Id == shop.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.State, to).SetProperty(x => x.Reason, reason), ct);
        await db.UsShops.Where(s => s.Id == shop.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.CheckedOn, today).SetProperty(x => x.NextCheckOn, nextCheckOn)
            .SetProperty(x => x.CheckTries, 0).SetProperty(x => x.DnsCheck, false).SetProperty(x => x.GroupCode, x => group ?? x.GroupCode)
            .SetProperty(x => x.GramsShare, x => grams ?? x.GramsShare), ct);
        // A kept shop that fails a later check stops being read.
        if (state is not UsShopState.Ok && shop.SourceCode is { } code)
            await db.Sources.Where(s => s.Code == code).ExecuteUpdateAsync(s => s.SetProperty(x => x.Enabled, false), ct);
    }

    // ---- the places of the groups ----

    private static int Most(AppSettings settings, UsGroup group) => settings.UsShops.Groups.GetValueOrDefault(group.Code)?.Most ?? group.Most;

    private Task<int> KeptAsync(string group, CancellationToken ct) => db.UsShops.CountAsync(s => s.State == UsShopState.Ok && s.GroupCode == group, ct);

    /// <summary>A shop that waits as "Group full" takes a place that freed, in the order of the file. Places of a thin group are not given to another.</summary>
    private async Task FillAsync(AppSettings settings, CancellationToken ct)
    {
        var kept = await db.UsShops.Where(s => s.State == UsShopState.Ok && s.GroupCode != null).GroupBy(s => s.GroupCode!).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        var waiting = await db.UsShops.Where(s => s.State == UsShopState.GroupFull && !s.OffByOwner).Select(s => s.GroupCode).Distinct().ToListAsync(ct);
        foreach (var group in UsShops.Groups.Where(g => waiting.Contains(g.Code)))
        {
            var free = Most(settings, group) - kept.GetValueOrDefault(group.Code);
            if (free <= 0)
                continue;
            var waits = await db.UsShops.Where(s => s.State == UsShopState.GroupFull && !s.OffByOwner && s.GroupCode == group.Code)
                .OrderBy(s => s.Rank == null).ThenBy(s => s.Rank).ThenBy(s => s.Id).Take(free).Select(s => new { s.Id, s.CheckedOn }).ToListAsync(ct);
            foreach (var (id, checkedOn) in waits.Select(w => (w.Id, w.CheckedOn)))
            {
                // The monthly refresh, a month after its check: at once when that check is older.
                DateOnly? next = (checkedOn ?? TbilisiTime.Today(clock)).AddMonths(1);
                await db.UsShops.Where(s => s.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.State, UsShopState.Ok).SetProperty(x => x.Reason, (string?)null)
                    .SetProperty(x => x.NextCheckOn, next), ct);
                await KeepAsync(id, ct);
            }
        }
    }

    /// <summary>
    /// A shop that passed gets its source of market US and reader shopify-us, never a shops row, and is read from its next turn on. A source of the same
    /// code (the host with or without "www.") is taken over and switched on again, unless that shop refused us: then this name refused us too, and the
    /// source stays stopped (a refused shop is never asked again, under any of its names).
    /// </summary>
    private async Task KeepAsync(int id, CancellationToken ct)
    {
        var shop = await db.UsShops.AsNoTracking().SingleAsync(s => s.Id == id, ct);
        var code = UsShops.CodeOf(shop.Host);
        var names = UsShops.NamesOf(shop.Host);
        var refusedAs = await db.UsShops.AsNoTracking()
            .Where(s => s.Id != id && names.Contains(s.Host) && (s.State == UsShopState.Refused || s.State == UsShopState.PasswordPage || s.State == UsShopState.NeverRead))
            .Select(s => new { s.State, s.Reason }).FirstOrDefaultAsync(ct);
        var blocked = await db.Sources.AsNoTracking().Where(s => s.Code == code && s.BlockedAt != null && (s.BlockedKind == StopKind.Refused || s.BlockedKind == StopKind.RateLimited))
            .Select(s => new { s.BlockedReason }).FirstOrDefaultAsync(ct);
        if (refusedAs is not null || blocked is not null)
        {
            var (state, reason) = refusedAs is { } r ? (r.State, r.Reason) : (UsShopState.Refused, blocked!.BlockedReason ?? "Refused us");
            await db.UsShops.Where(s => s.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.State, state).SetProperty(x => x.Reason, reason)
                .SetProperty(x => x.NextCheckOn, (DateOnly?)null), ct);
            return;
        }
        await db.UsShops.Where(s => s.SourceCode == code && s.Id != id).ExecuteUpdateAsync(s => s.SetProperty(x => x.SourceCode, (string?)null), ct);
        await DatabaseSeeder.SaveRowsAsync(db, [UsShops.RowOf(shop.Host, shop.Name ?? shop.Host)], ct);
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
        await db.Sources.Where(s => s.Code == code).ExecuteUpdateAsync(s => s.SetProperty(x => x.Enabled, true).SetProperty(x => x.BlockedAt, (DateTimeOffset?)null)
            .SetProperty(x => x.BlockedReason, (string?)null), ct);
        await db.UsShops.Where(s => s.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.SourceCode, code), ct);
        await DatabaseSeeder.LoadUsRowsAsync(db, ct);
    }
}
