using System.Net;
using GeDeals.Collectors.Http;
using GeDeals.Core.Config;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors;

/// <summary>
/// "Update now" (docs/PLAN_0.10.md, section 7): single pages out of the order of the round, before everything else. They are stored through the ingestor only, so the
/// round is left alone: no state of a list changes, nothing is marked gone, no list is learned, and what the round proves stays its own (round_seen_at).
/// </summary>
internal sealed partial class ShopReader
{
    /// <summary>A site: so many pages at most.</summary>
    internal const int MostSitePages = 20;
    /// <summary>A search: so many products of its page, pages of one site, and sites.</summary>
    internal const int MostSearchGoods = 20, MostSearchPages = 3, MostSearchSites = 10;

    /// <summary>The site limiter waits between 1 and 1.5 times the pause.</summary>
    private const double MeanPause = 1.25;

    // ---- the plan, which asks no site ----

    /// <summary>The pages that an update would read now, site by site, and what cannot be read now with its reason.</summary>
    internal async Task<UpdatePlan> PlanUpdateAsync(UpdateScope scope, IReadOnlyList<long> productIds, string? sourceCode, string? kind, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var plan = new UpdatePlan { ProductIds = [.. productIds] };
        var ids = productIds.Take(scope == UpdateScope.Search ? MostSearchGoods : 1).ToList();
        var items = scope == UpdateScope.Site ? []
            : await db.ShopItems.AsNoTracking().Include(i => i.Shop).Where(i => ids.Contains(i.ProductId) && i.GoneOn == null && !(i.LeftOut && i.CheckedPrice == null))
                .OrderBy(i => i.Id).ToListAsync(ct);
        var codes = scope == UpdateScope.Site ? [sourceCode!] : items.Select(i => i.ReadOn).Where(r => r is not (ShopItem.Typed or ShopItem.Saved)).ToHashSet();
        var sites = await SitesAsync(codes, ct);
        var sourceNames = await db.Sources.AsNoTracking().Where(s => codes.Contains(s.Code)).ToDictionaryAsync(s => s.Code, s => s.Name, ct);
        var shopNames = (await db.Shops.AsNoTracking().Where(s => s.OwnSourceCode != null && codes.Contains(s.OwnSourceCode)).OrderBy(s => s.Code).ToListAsync(ct))
            .GroupBy(s => s.OwnSourceCode!).ToDictionary(g => g.Key, g => g.First().Name);
        string NameOf(string code) => shopNames.GetValueOrDefault(code) ?? sourceNames.GetValueOrDefault(code) ?? code;

        void NotNow(string? source, string name, UpdateReason reason, DateOnly? day, IEnumerable<long> what)
        {
            if (plan.NotNow.Find(n => n.Source == source && n.Name == name && n.Reason == reason && n.Day == day) is { } known)
                known.Items.AddRange(what.Except(known.Items));
            else
                plan.NotNow.Add(new(source, name, reason, day, [.. what]));
        }

        if (scope == UpdateScope.Site)
        {
            var code = sourceCode!;
            if (!sites.TryGetValue(code, out var site))
                NotNow(code, NameOf(code), UpdateReason.Broken, null, []);
            else if (WhyNot(site, now) is { } why)
                NotNow(code, NameOf(code), why.Reason, why.Day, []);
            else if (SiteSteps(site, kind, now) is { Count: > 0 } steps)
                plan.Sites.Add(SitePlan(site, NameOf(code), steps, now));
            else
                NotNow(code, NameOf(code), UpdateReason.NotAllowed, null, []);
        }
        else
        {
            var planned = new Dictionary<string, (ShopSite Site, List<UpdateStep> Steps)>();
            foreach (var item in items)
            {
                if (item.ReadOn is ShopItem.Typed or ShopItem.Saved)
                    NotNow(null, item.Shop?.Name ?? item.ShopCode, UpdateReason.NotRead, null, [item.Id]);
                else if (!sites.TryGetValue(item.ReadOn, out var site))
                    NotNow(item.ReadOn, NameOf(item.ReadOn), UpdateReason.Broken, null, [item.Id]);
                else if (WhyNot(site, now) is { } why)
                    NotNow(item.ReadOn, NameOf(item.ReadOn), why.Reason, why.Day, [item.Id]);
                else if (StepOf(site, item, now) is var (step, reason, day) && step is null)
                    NotNow(item.ReadOn, NameOf(item.ReadOn), reason, day, [item.Id]);
                else
                {
                    if (!planned.TryGetValue(item.ReadOn, out var entry))
                        planned[item.ReadOn] = entry = (site, []);
                    if (entry.Steps.Find(s => (s.List, s.Page, s.Product) == (step!.List, step.Page, step.Product)) is { } same)
                        same.Items.Add(item.Id);
                    else
                        entry.Steps.Add(step!);
                }
            }
            var productOf = items.ToDictionary(i => i.Id, i => i.ProductId);
            int Goods(IEnumerable<UpdateStep> steps) => steps.SelectMany(s => s.Items).Select(i => productOf[i]).Distinct().Count();
            foreach (var (site, steps) in planned.Values.OrderByDescending(p => Goods(p.Steps)).ThenBy(p => p.Site.Source.Code, StringComparer.Ordinal))
            {
                var (code, name) = (site.Source.Code, NameOf(site.Source.Code));
                if (scope == UpdateScope.Search && plan.Sites.Count >= MostSearchSites)
                {
                    NotNow(code, name, UpdateReason.Limit, null, steps.SelectMany(s => s.Items));
                    continue;
                }
                var ordered = steps.OrderByDescending(s => s.Items.Count).ThenBy(s => s.List, StringComparer.Ordinal).ThenBy(s => s.Page).ToList();
                // A search: at most 3 pages of a site. Never more than the free pages of today.
                var limit = scope == UpdateScope.Search ? MostSearchPages : int.MaxValue;
                var most = Math.Min(limit, Free(site, now, atOnce: true));
                foreach (var (left, place) in ordered.Select((s, i) => (s, i)).Skip(most))
                    NotNow(code, name, place >= limit ? UpdateReason.Limit : UpdateReason.NoPages, place >= limit ? null : TbilisiTime.DayOf(now).AddDays(1), left.Items);
                plan.Sites.Add(SitePlan(site, name, ordered.Take(most).ToList(), now));
            }
            plan.Goods = Goods(plan.Sites.SelectMany(s => s.Steps));
        }
        plan.Seconds = await SecondsAsync([.. plan.Sites.Select(s => s.Seconds)], now, ct);
        return plan;
    }

    /// <summary>The kinds of the lists of a site, for an update of one kind.</summary>
    internal async Task<IReadOnlyList<ShopOptionDto>> UpdateKindsAsync(string code, CancellationToken ct) =>
        (await LoadAsync(ct, code)).SingleOrDefault() is { } site
            ? [.. site.Lists.Where(l => !l.OfProduct).Select(l => l.Kind).OfType<string>().GroupBy(k => k).Select(g => new ShopOptionDto(g.Key, ShopKinds.Find(g.Key)?.Name ?? g.Key, g.Count()))
                .OrderBy(o => o.Name, StringComparer.OrdinalIgnoreCase)]
            : [];

    /// <summary>A few sites one by one: everything at once reads every list of every site.</summary>
    private async Task<Dictionary<string, ShopSite>> SitesAsync(IReadOnlyCollection<string> codes, CancellationToken ct)
    {
        var sites = new List<ShopSite>();
        if (codes.Count > MostSearchSites)
            sites = await LoadAsync(ct);
        else
            foreach (var code in codes)
                sites.AddRange(await LoadAsync(ct, code));
        return sites.Where(s => codes.Contains(s.Source.Code)).ToDictionary(s => s.Source.Code);
    }

    private static int Free(ShopSite site, DateTimeOffset now, bool atOnce) =>
        DailyPages.Free(site.Source.Code, site.Source.DailyPageLimit, site.Used, RunKind.Shop, now, atOnce);

    /// <summary>Why nothing of this site is read now. Null: it can be.</summary>
    private static (UpdateReason Reason, DateOnly? Day)? WhyNot(ShopSite site, DateTimeOffset now)
    {
        var source = site.Source;
        if (!source.Enabled)
            return (source.WaitsForRules ? UpdateReason.Rules : UpdateReason.Off, null);
        if (source.BlockedAt is { } blocked)
            return (source.BlockedKind == StopKind.Forbidden ? UpdateReason.Forbidden : UpdateReason.Refused, TbilisiTime.DayOf(blocked));
        if (source.WaitsForRobots)
            return (UpdateReason.Robots, source.TroubleSince);
        if (source.Trouble == SiteTrouble.PageChanged)
            return (UpdateReason.PageChanged, source.TroubleSince);
        return Free(site, now, atOnce: true) == 0 ? (UpdateReason.NoPages, TbilisiTime.DayOf(now).AddDays(1)) : null;
    }

    /// <summary>The page of one item: its own page where the reader has one, else the page of its list where it was seen last.</summary>
    private static (UpdateStep? Step, UpdateReason Reason, DateOnly? Day) StepOf(ShopSite site, ShopItem item, DateTimeOffset now)
    {
        var connector = site.Connector;
        // The price on a page is for one piece, as for the pages of "My list".
        if (item.Url is { } url && connector.ListOf(url) is { OfProduct: true } own && (!own.OnlyPrice || item.PriceFor == PriceFor.Piece))
            return Allows(site, own.OnlyPrice ? ProductPage.PathOf(own) : connector.PathOf(own, own.FirstPage))
                ? (new(own.Key, own.FirstPage, true, [item.Id]), default, null) : (null, UpdateReason.NotAllowed, null);
        if (item.ListKey is not { } key || item.ListPage is not { } page)
            return (null, UpdateReason.NotLearned, item.ListKey is { } of && ListFor(site, of) is { } known
                ? ShopPlan.DayOf(site, l => l.Key == of, TbilisiTime.DayOf(now)) ?? ShopPlan.ListDueOn(site, known, now) : ShopPlan.NextOn(site, now));
        if (ListFor(site, key) is not { } list)
            return (null, UpdateReason.Closed, null);
        return AllowsAt(site, list, connector.PathOf(list, page)) ? (new(list.Key, page, false, [item.Id]), default, null) : (null, UpdateReason.NotAllowed, null);
    }

    /// <summary>A site: what the round would read next, in its order and from where each list stands, or only the lists of one kind. The round does not move.</summary>
    private static List<UpdateStep> SiteSteps(ShopSite site, string? kind, DateTimeOffset now)
    {
        var (steps, most) = (new List<UpdateStep>(), Math.Min(MostSitePages, Free(site, now, atOnce: true)));
        foreach (var list in ShopPlan.Ordered(site, TbilisiTime.DayOf(now)).Where(l => !l.OfProduct && (kind is null || (l.Kind is { } of && Touches(of, kind)))))
        {
            var state = site.States.GetValueOrDefault(list.Key);
            var last = Math.Min(state?.TotalPages ?? list.LastPage, list.LastPage);
            for (var page = state?.NextPage is { } next && next <= last ? next : list.FirstPage; page <= last && steps.Count < most; page++)
                if (AllowsAt(site, list, site.Connector.PathOf(list, page)))
                    steps.Add(new(list.Key, page, false, []));
            if (steps.Count >= most)
                break;
        }
        return steps;
    }

    /// <summary>What the last robots.txt said. Without one the reading asks it first.</summary>
    private static bool Allows(ShopSite site, string path) =>
        site.Source.RobotsText is not { } text || Robots.Parse(text, SiteValues.ReaderName.Split('/')[0]).Allows(path);

    /// <summary>At the address that is asked: a list that moved for good on its site is asked at its new one.</summary>
    private static bool AllowsAt(ShopSite site, ShopList list, string path) => Allows(site, new Uri(AddressOf(site, list, path)).PathAndQuery);

    /// <summary>A list of the round, or one that is not chosen now. Null: closed, or sent to another site.</summary>
    private static ShopList? ListFor(ShopSite site, string key)
    {
        if (site.Lists.FirstOrDefault(l => l.Key == key) is { } list)
            return list;
        if (site.States.GetValueOrDefault(key)?.IsOut(site.Source.BaseUrl) == true)
            return null;
        var plain = key.EndsWith(WithoutFilter, StringComparison.Ordinal) ? key[..^WithoutFilter.Length] : key;
        if (site.Connector.Lists.FirstOrDefault(l => l.Key == plain && !l.OfProduct) is { } known)
            return known with { Key = key };
        return site.Connector.Learns && site.States.TryGetValue(key, out var state) && !key.StartsWith(ProductPage.Key + "/", StringComparison.Ordinal)
            ? site.Connector.LearnedList(key, state.KindCode) : null;
    }

    private static UpdateSitePlan SitePlan(ShopSite site, string name, List<UpdateStep> steps, DateTimeOffset now)
    {
        var free = Free(site, now, atOnce: true);
        return new()
        {
            Source = site.Source.Code, Name = name, State = UpdateState.Waiting, Steps = steps, Free = free, Reserved = free - Free(site, now, atOnce: false),
            Limit = site.Source.DailyPageLimit, Seconds = SecondsOf(site.Source.MinSecondsBetweenRequests, steps.Count),
        };
    }

    private static int SecondsOf(decimal pause, int pages) => (int)Math.Ceiling(pages * Math.Max(SiteLimiter.MinSeconds, (double)pause) * MeanPause);

    /// <summary>Sites are read side by side in the lanes: the longest one, and the wait for a free lane when all of them read.</summary>
    private async Task<int> SecondsAsync(IReadOnlyList<int> sites, DateTimeOffset now, CancellationToken ct)
    {
        if (sites.Count == 0)
            return 0;
        var lanes = Math.Max(1, (await SettingsAsync(ct)).Lanes);
        var since = now.AddHours(-1);
        var running = await db.CollectionRuns.AsNoTracking().Where(r => r.Kind == RunKind.Shop && r.Status == RunStatus.Running && r.StartedAt > since)
            .Join(db.Sources, r => r.SourceCode, s => s.Code, (r, s) => new { r.StartedAt, s.MinSecondsBetweenRequests }).ToListAsync(ct);
        // A run reads at most PagesAtOnce pages.
        var ready = Enumerable.Repeat(0.0, Math.Max(0, lanes - running.Count))
            .Concat(running.Select(r => Math.Max(0, SecondsOf(r.MinSecondsBetweenRequests, PagesAtOnce) - (now - r.StartedAt).TotalSeconds)).Order()).Take(lanes).ToList();
        var end = 0.0;
        foreach (var seconds in sites.OrderDescending())
        {
            var lane = ready.IndexOf(ready.Min());
            ready[lane] += seconds;
            end = Math.Max(end, ready[lane]);
        }
        return (int)Math.Ceiling(end);
    }

    // ---- the lanes ----

    /// <summary>A site that an open update waits for. "Do it first tomorrow" is planned again when its time has come.</summary>
    private async Task<string?> NextUpdateAsync(IReadOnlyCollection<string> busy, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var open = await db.ShopUpdates.AsNoTracking().Where(u => (u.State == UpdateState.Waiting || u.State == UpdateState.Reading) && (u.NotBefore == null || u.NotBefore <= now))
            .OrderBy(u => u.Id).ToListAsync(ct);
        if (open.Count == 0)
            return null;
        var codes = open.SelectMany(u => u.Plan.Sites.Select(s => s.Source)).Concat(busy).ToHashSet();
        var lanes = (await db.Sources.AsNoTracking().Where(s => codes.Contains(s.Code)).ToListAsync(ct)).ToDictionary(s => s.Code, s => ConnectorOf(s)?.Row?.Lane);
        var taken = busy.Select(b => lanes.GetValueOrDefault(b)).OfType<string>().ToHashSet();
        foreach (var known in open)
        {
            var update = known;
            if (update is { State: UpdateState.Waiting, NotBefore: not null })
            {
                var plan = await PlanUpdateAsync(update.Scope, update.Plan.ProductIds, update.SourceCode, update.KindCode, ct);
                if (await ShopUpdateStore.ChangeAsync(db, update.Id, u =>
                    {
                        if (u is not { State: UpdateState.Waiting })
                            return;
                        (plan.Name, u.Plan, u.State) = (u.Plan.Name, plan, UpdateState.Reading);
                        u.Settle(now);
                    }, ct) is not { IsOpen: true } planned)
                    continue;
                update = planned;
                foreach (var code in planned.Plan.Sites.Select(s => s.Source).Where(c => !lanes.ContainsKey(c)))
                    lanes[code] = await db.Sources.AsNoTracking().Where(s => s.Code == code).SingleOrDefaultAsync(ct) is { } source ? ConnectorOf(source)?.Row?.Lane : null;
            }
            if (update.Plan.Sites.FirstOrDefault(s => s.State == UpdateState.Waiting && !busy.Contains(s.Source) && (lanes.GetValueOrDefault(s.Source) is not { } lane || !taken.Contains(lane))) is { } site)
                return site.Source;
        }
        return null;
    }

    /// <summary>The pages of the oldest open update for this site, in a run of their own.</summary>
    /// <returns>The number of the run. Null: no update waits for this site.</returns>
    private async Task<int?> ReadUpdateAsync(string code, ICollection<long> products, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var waiting = await db.ShopUpdates.AsNoTracking().Where(u => (u.State == UpdateState.Waiting || u.State == UpdateState.Reading) && (u.NotBefore == null || u.NotBefore <= now))
            .OrderBy(u => u.Id).ToListAsync(ct);
        UpdateSitePlan? plan = null;
        var begun = await ShopUpdateStore.ChangeAsync(db, waiting.Find(u => u.Plan.Sites.Exists(s => s.Source == code && s.State == UpdateState.Waiting) && !(u is { State: UpdateState.Waiting, NotBefore: not null }))?.Id ?? 0, u =>
        {
            plan = u.Plan.Sites.Find(s => s.Source == code && s.State == UpdateState.Waiting);
            if (!u.IsOpen || plan is null)
                return;
            (plan.State, u.State) = (UpdateState.Reading, UpdateState.Reading);
        }, ct);
        if (begun is null || plan is not { State: UpdateState.Reading })
            return null;

        var run = new CollectionRun { Kind = RunKind.Shop, SourceCode = code, UpdateId = begun.Id };
        var (read, extra, missing, found) = (0, 0, new HashSet<long>(), new HashSet<long>());
        UpdateReason? reason = null;
        DateOnly? day = null;
        var ended = false;
        try
        {
            await reader.RunAsync(run, async () =>
            {
                if ((await LoadAsync(ct, code)).SingleOrDefault() is not { } site)
                {
                    reason = UpdateReason.Broken;
                    run.Finish(RunStatus.Ok, StopReason.Error, "Its reader does not work with this version.");
                    return;
                }
                var steps = new Queue<UpdateStep>(plan.Steps);
                var ended = new HashSet<string>(); // lists of a site update that have no more pages
                while (steps.TryDequeue(out var step))
                {
                    if (ended.Contains(step.List))
                        continue;
                    if (await ShopUpdateStore.StateAsync(db, begun.Id, ct) is not (UpdateState.Waiting or UpdateState.Reading))
                    {
                        reason = UpdateReason.Stopped;
                        break;
                    }
                    try
                    {
                        var result = await ReadStepAsync(run, site, step, products, ct);
                        read += result.Asked ? 1 : 0;
                        found.UnionWith(result.Found);
                        missing.ExceptWith(result.Found);
                        var lost = step.Items.Except(result.Found).ToList();
                        if (result.Reason is { } why)
                            (reason, day) = (why, why == UpdateReason.NotThere ? DueOn(site, step, now) : null);
                        else if (lost.Count > 0)
                        {
                            // Not on its page any more: once the next page, when one is free. Its list decides in its round whether it is gone.
                            missing.UnionWith(lost);
                            if (!step.Product && result.HasNext && extra == 0 && await client.FreeAsync(site.Source, RunKind.Shop, atOnce: true, ct) > 0)
                            {
                                extra++;
                                var next = new UpdateStep(step.List, step.Page + 1, false, lost);
                                steps.Enqueue(next);
                                await ShopUpdateStore.ChangeAsync(db, begun.Id, u => u.Plan.Sites.Find(s => s.Source == code)?.Steps.Add(next), ct);
                            }
                        }
                        if (!step.Product && step.Items.Count == 0 && !result.HasNext)
                            ended.Add(step.List);
                    }
                    catch (Exception e) when (e is (SiteErrorException and not RobotsErrorException) or FormatException or System.Text.Json.JsonException && !ct.IsCancellationRequested)
                    {
                        // One page that we do not understand stops nothing: the round finds out about the site.
                        db.ChangeTracker.Clear();
                        read++;
                        reason = UpdateReason.Failed;
                        Note(run, $"{step.List}, page {step.Page}: {e.Message}");
                    }
                    catch (Exception e) when (e is SiteBlockedException or SourceOffException or DailyLimitException or SiteWaitsException or RobotsErrorException && !ct.IsCancellationRequested)
                    {
                        db.ChangeTracker.Clear();
                        reason = e switch
                        {
                            SiteBlockedException => await db.Sources.Where(s => s.Code == code).Select(s => s.BlockedKind).SingleOrDefaultAsync(ct) == StopKind.Forbidden ? UpdateReason.Forbidden : UpdateReason.Refused,
                            SourceOffException => UpdateReason.Off,
                            DailyLimitException => UpdateReason.NoPages,
                            SiteWaitsException => UpdateReason.Robots,
                            _ => UpdateReason.Failed,
                        };
                        day = reason == UpdateReason.NoPages ? TbilisiTime.DayOf(clock.GetUtcNow()).AddDays(1) : reason is UpdateReason.Forbidden or UpdateReason.Refused ? TbilisiTime.DayOf(clock.GetUtcNow()) : null;
                        run.Finish(e, ct);
                        return;
                    }
                    finally
                    {
                        await ShopUpdateStore.ChangeAsync(db, begun.Id, u =>
                        {
                            if (u.Plan.Sites.Find(s => s.Source == code) is { } mine)
                                (mine.Read, mine.Found) = (read, [.. found]);
                        }, CancellationToken.None);
                    }
                }
                if (missing.Count > 0 && reason is null)
                    (reason, day) = (UpdateReason.NotThere, DueOn(site, plan.Steps.Find(s => s.Items.Exists(missing.Contains)) ?? plan.Steps[0], now));
                run.Finish(RunStatus.Ok, steps.Count == 0 ? StopReason.EndOfResults : StopReason.Interrupted);
            }, ct);
            ended = true;
        }
        finally
        {
            // Also when the lanes close for the daily copy or the app stops: the site would else stay "Reading" for good.
            await ShopUpdateStore.ChangeAsync(db, begun.Id, u =>
            {
                if (u.Plan.Sites.Find(s => s.Source == code) is not { } mine)
                    return;
                (mine.Read, mine.Found) = (read, [.. found]);
                if (ended)
                {
                    (mine.Reason, mine.Day) = (reason ?? mine.Reason, day ?? mine.Day);
                    mine.State = read == 0 ? UpdateState.Nothing : reason is null or UpdateReason.NotThere ? UpdateState.Done : UpdateState.Partly;
                }
                else
                    u.CutOff(mine);
                u.Settle(clock.GetUtcNow());
            }, CancellationToken.None);
        }
        return run.Id;
    }

    /// <summary>When the round reads the list of this page again.</summary>
    private static DateOnly? DueOn(ShopSite site, UpdateStep step, DateTimeOffset now) =>
        !step.Product && ListFor(site, step.List) is { } list ? ShopPlan.ListDueOn(site, list, now) : ShopPlan.NextOn(site, now);

    /// <param name="Asked">A request was sent.</param>
    /// <param name="Found">The items of the step that the page had.</param>
    /// <param name="HasNext">A list page: there is a page after it.</param>
    /// <param name="Reason">Why the page brought nothing.</param>
    private sealed record StepResult(bool Asked, IReadOnlyCollection<long> Found, bool HasNext, UpdateReason? Reason);

    /// <summary>One page, stored through the ingestor only. A refusal still stops the site, as every request does.</summary>
    private async Task<StepResult> ReadStepAsync(CollectionRun run, ShopSite site, UpdateStep step, ICollection<long> products, CancellationToken ct)
    {
        var connector = site.Connector;
        var known = await db.ShopItems.AsNoTracking().Where(i => step.Items.Contains(i.Id)).Select(i => new { i.Id, i.ExternalId, i.Url }).ToListAsync(ct);
        var list = step.Product ? known.Select(i => i.Url is null ? null : connector.ListOf(i.Url)).FirstOrDefault(l => l?.Key == step.List) : ListFor(site, step.List);
        if (list is null)
            return new(false, [], false, step.Product ? UpdateReason.NotThere : UpdateReason.Closed);
        var path = list.OnlyPrice ? ProductPage.PathOf(list) : connector.PathOf(list, step.Page);
        var address = AddressOf(site, list, path);
        // Not a list that we chose: a forbidden page stops nothing (docs/PLAN_0.10.md, section 7.2). The address that is asked, also when its list moved.
        if (!await client.AllowsAsync(site.Source.Code, new Uri(address).PathAndQuery, ct))
            return new(false, [], false, UpdateReason.NotAllowed);
        var answer = await client.SendAsync(site.Source.Code, RunKind.Shop, () => SiteValues.GetAsReader(address), ct, atOnce: true);
        run.PagesFetched++;
        // Sent home, to another list, to another site or to a page that robots.txt forbids, or closed: this page has nothing, as in the round (MoveAsync).
        // The round decides what that means.
        var empty = answer.NotAllowed || (answer.ReadAt is null && answer.MovedTo is not null)
            || (answer.ReadAt is { } at && (ShopMoves.IsHome(at) || (!list.OfProduct && ShopMoves.IsOther(at, OtherLists(site, list)))))
            || answer.Status is HttpStatusCode.NotFound or HttpStatusCode.Gone;
        var page = empty ? new ShopPage([]) : await ReadPageAsync(connector, list, step.Page, answer, ct);
        if (page.Skipped > page.Seen - page.Skipped)
            throw new FormatException("Most cards cannot be read.");
        var (now, ingestor) = (clock.GetUtcNow(), new ShopIngestor(db));
        var stored = new List<ShopStored>();
        if (page.Drafts.Count > 0)
        {
            if (!step.Product)
                stored.Add(await ingestor.ApplyAsync(site.Source.Code, page.NoFilter ? list.Key + WithoutFilter : list.Key, page.Drafts, now, ct, list.Kind, step.Page));
            else if (!list.OnlyPrice)
                stored.Add(await ingestor.ApplyAsync(site.Source.Code, null, page.ShopLinks is { } links ? await OfShopsAsync(page.Drafts, links, ct) : page.Drafts, now, ct));
            else
                foreach (var item in known)
                    if (await ingestor.LookAsync(item.Id, page.Drafts[0].Price, page.Drafts[0].Stock, now, ct) is { } one)
                        stored.Add(one);
        }
        db.ChangeTracker.Clear();
        Add(products, stored.SelectMany(s => s.ProductIds));
        (run.ItemsSeen, run.NewCount, run.ChangedCount) = (run.ItemsSeen + page.Drafts.Count, run.NewCount + stored.Sum(s => s.New), run.ChangedCount + stored.Sum(s => s.Changed));
        var ids = page.Drafts.Select(d => d.ExternalId).ToHashSet();
        var found = list.OnlyPrice && page.Drafts.Count > 0 ? known.ConvertAll(i => i.Id) : known.Where(i => ids.Contains(i.ExternalId)).Select(i => i.Id).ToList();
        var hasNext = page.HasNext || page.TotalPages > step.Page;
        return new(true, found, hasNext, step.Product && found.Count == 0 && known.Count > 0 ? UpdateReason.NotThere : null);
    }
}

/// <summary>Writes an update row one at a time: two lanes can read two of its sites at once.</summary>
internal static class ShopUpdateStore
{
    /// <returns>Null: there is no such update.</returns>
    public static async Task<ShopUpdate?> ChangeAsync(GeDeals.Core.Data.AppDbContext db, int id, Action<ShopUpdate> change, CancellationToken ct)
    {
        if (id == 0)
            return null;
        db.ChangeTracker.Clear();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if ((await db.ShopUpdates.FromSql($"select * from shop_updates where id = {id} for update").ToListAsync(ct)).SingleOrDefault() is not { } update)
            return null;
        change(update);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        db.ChangeTracker.Clear();
        return update;
    }

    public static Task<UpdateState> StateAsync(GeDeals.Core.Data.AppDbContext db, int id, CancellationToken ct) =>
        db.ShopUpdates.Where(u => u.Id == id).Select(u => u.State).SingleAsync(ct);
}
