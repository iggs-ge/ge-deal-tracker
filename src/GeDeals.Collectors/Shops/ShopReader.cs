using System.Net;
using GeDeals.Collectors.Http;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors;

/// <summary>Reads the shops in slices of a few pages of one site (docs/TECHNICAL_SHOPS.md, section 8).</summary>
internal sealed partial class ShopReader(AppDbContext db, SiteClient client, UsDoor door, PageReader reader, IEnumerable<IShopConnector> connectors, RawStore raw, TimeProvider clock) : IShopReader
{
    /// <summary>In a key of shop_lists: the filter for lower prices is not there.</summary>
    public const string WithoutFilter = ":all";

    private const int PagesAtOnce = 20;

    /// <summary>Days of runs that the plan looks at.</summary>
    private const int RunDays = 14;

    /// <summary>With fewer goods than this a shop can change a lot without being broken.</summary>
    private const int FewestToCompare = 10, FewestForStock = 20;

    /// <summary>After so many pages one after the other that do not work, the list begins again.</summary>
    private const int MostLeftOut = 3;

    /// <summary>All that are read. The order on the first day comes from the rank of their lists.</summary>
    public static readonly IShopConnector[] Sites =
    [
        new EkalataConnector(), new NabijiConnector(), new DressupConnector(), ProductCardConnector.Europroduct, ProductCardConnector.Zgapari,
        CsCartConnector.Domino, CsCartConnector.Gorgia, new PricechekConnector(), new TopsportConnector(), new BiblusiConnector(),
        new AltaConnector(), new BabyhouseConnector(), new BreezyConnector(),
    ];

    public async Task<string?> NextAsync(IReadOnlyCollection<string> busy, CancellationToken ct)
    {
        var settings = await SettingsAsync(ct);
        if (busy.Count >= settings.Lanes)
            return null;
        // Every shop is Georgian: with Georgia switched off none is read, also not for "Update now" (docs/PLAN_0.11.md, section 4.2).
        if ((await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct))?.Data.Markets.Contains(MarketCodes.Georgia) == false)
            return null;
        // "Update now" comes before everything else (docs/PLAN_0.10.md, section 7.2).
        return await NextUpdateAsync(busy, ct) ?? ShopPlan.Next(await LoadAsync(ct), busy, settings.FirstGroups, clock.GetUtcNow())?.Source.Code;
    }

    private async Task<ShopSettings> SettingsAsync(CancellationToken ct) => (await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct))?.Shops ?? new();

    public async Task<IReadOnlyDictionary<string, ShopRound>> RoundsAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return (await LoadAsync(ct)).ToDictionary(s => s.Source.Code, s => ShopPlan.RoundOf(s) with
        {
            Looks = ShopPlan.NextLooks(s, now), NextOn = ShopPlan.NextOn(s, now), IdeasDoneOn = ShopPlan.IdeasDoneOn(s, TbilisiTime.DayOf(now)),
        });
    }

    public async Task<ShopPlannedDto?> PlannedAsync(string kindCode, CancellationToken ct)
    {
        var kinds = ShopKinds.WithDescendants(kindCode).ToHashSet();
        if (await db.ShopItems.AnyAsync(i => kinds.Contains(i.KindCode), ct))
            return null;
        var today = TbilisiTime.Today(clock);
        var first = (await LoadAsync(ct)).Select(s => (s.Source, Day: ShopPlan.DayOf(s, l => l.Kind is not null && Touches(l.Kind, kindCode), today)))
            .Where(x => x.Day is not null).OrderBy(x => x.Day).FirstOrDefault();
        return first.Day is { } day
            ? new(await db.Shops.Where(s => s.OwnSourceCode == first.Source.Code).Select(s => s.Name).FirstOrDefaultAsync(ct) ?? first.Source.Name, day) : null;
    }

    public async Task<IReadOnlyList<ShopCutDto>> CutAsync(string kindCode, CancellationToken ct)
    {
        var names = await db.Shops.Where(s => s.OwnSourceCode != null).ToDictionaryAsync(s => s.OwnSourceCode!, s => s.Name, ct);
        return [.. (await LoadAsync(ct)).SelectMany(s => s.Lists.Where(l => l.Kind is not null && Touches(l.Kind, kindCode) && s.States.GetValueOrDefault(l.Key) is { Cut: true })
            .Select(l => new ShopCutDto(names.GetValueOrDefault(s.Source.Code) ?? s.Source.Name, l.LastPage, s.States[l.Key].TotalPages is { } all && all > l.LastPage ? all : null)))];
    }

    public async Task<int?> ReadAsync(string code, ICollection<long> products, CancellationToken ct)
    {
        // A US shop goes its own way: no product of it is judged with Georgian prices (docs/PLAN_0.14.md, section 5.3).
        if (await db.Sources.AsNoTracking().AnyAsync(s => s.Code == code && s.Reader == UsShops.Reader, ct))
            return await ReadUsAsync(code, ct);
        if (await ReadUpdateAsync(code, products, ct) is { } update)
            return update;
        async Task<(ShopSite Site, ShopList List, int Page)?> NextAsync() =>
            (await LoadAsync(ct, code)).SingleOrDefault() is { } site && ShopPlan.NextOf(site, clock.GetUtcNow()) is var (list, page) ? (site, list, page) : null;
        if (await NextAsync() is not { } first)
            return null;
        SweepFailed();
        var run = new CollectionRun { Kind = RunKind.Shop, SourceCode = code };
        await reader.RunAsync(run, async () =>
        {
            try
            {
                (ShopSite Site, ShopList List, int Page)? next = first;
                if (await CheckRulesAsync(first.Site.Source, ct))
                {
                    run.PagesFetched++;
                    next = await NextAsync();
                }
                for (var i = 0; i < PagesAtOnce && next is { } now; i++)
                {
                    await ReadAsync(run, now.Site, now.List, now.Page, products, ct);
                    next = await NextAsync();
                }
                await SaveTroubleAsync(code, null, ct);
                run.Finish(RunStatus.Ok, next is null ? StopReason.EndOfResults : StopReason.PageCap);
            }
            catch (Exception e) when (TroubleOf(e) is { } trouble && !ct.IsCancellationRequested)
            {
                await SaveTroubleAsync(code, trouble, ct);
                throw;
            }
        }, ct);
        return run.Id;
    }

    private static SiteTrouble? TroubleOf(Exception e) => e switch
    {
        SiteTroubleException trouble => trouble.Trouble,
        FormatException or System.Text.Json.JsonException => SiteTrouble.PageChanged,
        SiteErrorException => SiteTrouble.NoAnswer,
        _ => null,
    };

    /// <param name="trouble">Null: this run has found none. What only a whole round can tell stays until then.</param>
    private async Task SaveTroubleAsync(string code, SiteTrouble? trouble, CancellationToken ct)
    {
        DateOnly? today = TbilisiTime.Today(clock);
        var sources = db.Sources.Where(s => s.Code == code);
        if (trouble is not null)
            await sources.Where(s => s.Trouble != trouble).ExecuteUpdateAsync(s => s.SetProperty(x => x.Trouble, trouble).SetProperty(x => x.TroubleSince, today), ct);
        else if (!await db.ShopLists.AnyAsync(l => l.SourceCode == code && l.FailedAt != null, ct))
            await ClearAsync(sources.Where(s => s.Trouble != SiteTrouble.FewCards && s.Trouble != SiteTrouble.SoldOut));
        else
            await ClearAsync(sources.Where(s => s.Trouble == SiteTrouble.NoAnswer)); // a list that never works does not mean that the shop is closed

        Task ClearAsync(IQueryable<Source> which) => which.ExecuteUpdateAsync(s => s.SetProperty(x => x.Trouble, (SiteTrouble?)null).SetProperty(x => x.TroubleSince, (DateOnly?)null), ct);
    }

    /// <summary>
    /// Once a month the rules of the shop are read again. When they speak more of programs, copying or personal use than before, nothing is read until a
    /// person has looked (docs/PLAN_MARKET.md, section 3.4).
    /// </summary>
    /// <returns>The page was asked.</returns>
    private async Task<bool> CheckRulesAsync(Source source, CancellationToken ct)
    {
        var today = TbilisiTime.Today(clock);
        if (source.TermsUrl is null || source.TermsReadOn > today.AddDays(-SiteLook.Days)
            || PublicAddress.Parse(source.TermsUrl) is not { } page || !RulesPage.SameHost(page.IdnHost, new Uri(source.BaseUrl).IdnHost)
            || !await client.AllowsAsync(source.Code, page.PathAndQuery, ct))
            return false;
        int? words = null;
        try
        {
            var answer = await client.SendAsync(source.Code, RunKind.Shop, () => SiteValues.GetAsReader(page.AbsoluteUri), ct);
            // Sent home, or elsewhere only for a while: that page is not the rules (docs/PLAN_0.10.md, section 4.1).
            if (answer.ReadAt is not { } at || (!ShopMoves.IsHome(at) && answer.ForGood))
                words = RulesPage.Read(answer.Page).Words;
        }
        catch (SiteErrorException)
        {
            // It is not there now. That is no reason to leave the prices.
        }
        var known = source.TermsWords;
        await db.Sources.Where(s => s.Code == source.Code).ExecuteUpdateAsync(s => s.SetProperty(x => x.TermsReadOn, today).SetProperty(x => x.TermsWords, words ?? known), ct);
        if (words > known)
            await client.BlockAsync(source.Code, StopKind.Forbidden, "Its rules speak more of programs, copying or personal use than before. Please read them.", ct);
        return true;
    }

    private async Task ReadAsync(CollectionRun run, ShopSite site, ShopList list, int page, ICollection<long> products, CancellationToken ct)
    {
        var connector = site.Connector;
        var asked = clock.GetUtcNow();
        var path = list.OnlyPrice ? ProductPage.PathOf(list) : connector.PathOf(list, page);
        var address = AddressOf(site, list, path);
        ShopPage? read = null;
        SiteAnswer? answer = null;
        try
        {
            if (list.OfProduct && !await client.AllowsAsync(run.SourceCode, path, ct))
                return; // the rules are new, and from now on the plan knows it
            answer = await client.SendAsync(run.SourceCode, RunKind.Shop, () => SiteValues.GetAsReader(address), ct);
            run.PagesFetched++;
            var move = await MoveAsync(run, site, list, page, answer, ct);
            if (move == Move.Out)
                return;
            // A category that the shop has closed, or that it sends to its home page or to another list. It is asked again in the next round.
            var gone = move == Move.Empty || answer.Status is HttpStatusCode.NotFound or HttpStatusCode.Gone;
            read = gone ? new ShopPage([]) : await ReadPageAsync(connector, list, page, answer, ct);
            if (read.Skipped > read.Seen - read.Skipped)
                throw new FormatException("Most cards cannot be read.");
            if (list.OfProduct)
                await StoreProductAsync(run, site.Looks.First(l => l.List.Key == list.Key), read, gone, products, ct);
            else
                await StoreAsync(run, connector, list, page, read, asked, gone, products, ct);
            if (gone)
                Note(run, $"{list.Key}, page {page}: {(move == Move.Empty ? $"sent to {Shown(answer.ReadAt ?? answer.MovedTo!)}{(answer.NotAllowed ? ", which robots.txt does not allow" : "")}" : $"HTTP {(int)answer.Status}")}.");
            if (read.NoFilter)
                Note(run, $"{list.Key} has no filter for lower prices.");
            if (read.Skipped > 0)
                Note(run, $"{list.Key}, page {page}: {read.Skipped} cards could not be read.");
        }
        catch (Exception e) when (e is not (SiteBlockedException or SourceOffException or DailyLimitException or RobotsErrorException or SiteWaitsException) && !ct.IsCancellationRequested)
        {
            db.ChangeTracker.Clear();
            var leftOut = await FailedAsync(run.SourceCode, list, page, ct);
            Note(run, $"{list.Key}, page {page}{(leftOut ? ", left out in this round" : "")}:{(read is { Skipped: > 0 } ? $" only {read.Seen - read.Skipped} of {read.Seen} cards could be read." : "")}");
            if (list.OfProduct && answer is not null && e is FormatException or SiteErrorException)
                Note(run, e.Message); // one page that we do not understand says nothing about the lists of the site
            else
            {
                if (answer is not null && TroubleOf(e) == SiteTrouble.PageChanged && !SellsAds(connector))
                    await KeepFailedAsync(run.SourceCode, answer.Body);
                throw;
            }
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    /// <summary>A list that moved for good on its own site is asked there at once (docs/PLAN_0.10.md, section 4.1).</summary>
    private static string AddressOf(ShopSite site, ShopList list, string path) =>
        !list.OfProduct && site.States.GetValueOrDefault(list.Key)?.MovedTo is { } movedTo && !ShopMoves.OnOtherSite(site.Source.BaseUrl, movedTo)
            ? ShopMoves.Direct(site.Connector.PathOf(list, list.FirstPage), path, movedTo) ?? site.Source.BaseUrl + path : site.Source.BaseUrl + path;

    /// <summary>A failed answer that cannot be kept is no reason to lose the error of the page.</summary>
    private async Task KeepFailedAsync(string source, string body)
    {
        try
        {
            await raw.SaveFailedAsync(source, body, clock.GetUtcNow(), CancellationToken.None);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // nothing: the page is asked again in the next round
        }
    }

    /// <summary>At every run, so that no kept answer stays longer than 7 days, of whichever site.</summary>
    private void SweepFailed()
    {
        try
        {
            raw.SweepFailed(clock.GetUtcNow());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // nothing: the next run tries again
        }
    }

    /// <summary>A board of ads has pages of private sellers, whose answers are never kept.</summary>
    private static bool SellsAds(IShopConnector connector) => connector.Row is { } row
        && (row.Condition is ShopRowCondition.Ad or ShopRowCondition.Auction || Array.Exists(row.Lists ?? [], l => l.Condition is ShopRowCondition.Ad or ShopRowCondition.Auction));

    private enum Move { None, Empty, Out }

    /// <summary>
    /// What a redirect of the site means for the list (docs/PLAN_0.10.md, section 4.1). Only the first page of a list moves it, and only for good (301, 308):
    /// a new address on the same site is kept and asked from then on, the home page or another list closes it, another site leaves it out until the customer
    /// decides. A later page or a redirect for a while that ends on the home page or another list is no page of this list.
    /// </summary>
    private async Task<Move> MoveAsync(CollectionRun run, ShopSite site, ShopList list, int page, SiteAnswer answer, CancellationToken ct)
    {
        var first = page == list.FirstPage && !list.OfProduct;
        if (answer.NotAllowed)
        {
            if (first) // a list that we chose: a person should look at what has changed there
                await client.BlockAsync(run.SourceCode, StopKind.Forbidden, $"robots.txt does not allow {Uri.UnescapeDataString(answer.ReadAt!.PathAndQuery)}", ct);
            return Move.Empty;
        }
        if (answer.ReadAt is null && answer.MovedTo is { } elsewhere && (int)answer.Status is >= 300 and < 400) // another site, or http: never followed
        {
            if (!first || answer.Status is not (HttpStatusCode.MovedPermanently or HttpStatusCode.PermanentRedirect))
                return list.OfProduct ? Move.None : Move.Empty;
            var state = await StateAsync(run.SourceCode, list, ct);
            if (state.MovedTo != elsewhere.AbsoluteUri)
                (state.MovedTo, state.MovedAt) = (elsewhere.AbsoluteUri, clock.GetUtcNow());
            await db.SaveChangesAsync(ct);
            Note(run, $"{list.Key} sends us to {Shown(elsewhere)}, so it is left out until you decide.");
            return Move.Out;
        }
        if (answer.ReadAt is not { } target)
        {
            if (first && site.States.GetValueOrDefault(list.Key) is { MovedTo: null, MovedAt: not null })
            {
                (await StateAsync(run.SourceCode, list, ct)).MovedAt = null; // it is back: that day it was sent home, the site was in maintenance
                await db.SaveChangesAsync(ct);
            }
            return Move.None;
        }
        var ends = ShopMoves.IsHome(target) || (!list.OfProduct && ShopMoves.IsOther(target, OtherLists(site, list)));
        if (!first || !answer.ForGood)
            return ends ? Move.Empty : Move.None;
        var row = await StateAsync(run.SourceCode, list, ct);
        var today = TbilisiTime.Today(clock);
        // A site in maintenance can send every page home for good for some hours, so one day of it closes nothing: that page is empty, and the day is kept
        // in MovedAt without MovedTo. Sent there again on a later day, the list is closed.
        var closes = ends && row is { MovedTo: null, MovedAt: { } seen } && TbilisiTime.DayOf(seen) < today;
        if (closes)
        {
            row.ClosedOn = today;
            Note(run, $"{list.Key} is closed: the site sends it to {Shown(target)}.");
        }
        else if (ends)
            (row.MovedTo, row.MovedAt) = (null, row is { MovedTo: null, MovedAt: { } before } ? before : clock.GetUtcNow());
        else if (row.MovedTo != target.AbsoluteUri)
            (row.MovedTo, row.MovedAt) = (target.AbsoluteUri, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return closes ? Move.Out : ends ? Move.Empty : Move.None;
    }

    /// <summary>The first pages of the other lists of the round: a page sent to one of them is no page of this list.</summary>
    private static List<string> OtherLists(ShopSite site, ShopList list) =>
        [.. site.Lists.Where(l => l.Key != list.Key && !l.OfProduct).Select(l => site.Connector.PathOf(l, l.FirstPage))];

    /// <summary>An address in a note: the path on the same site, else the whole one.</summary>
    private static string Shown(Uri address) => Uri.UnescapeDataString(address.Scheme == "https" ? address.IdnHost + address.PathAndQuery : address.AbsoluteUri);

    /// <summary>A captcha in place of the page comes with HTTP 200 too. A page that can be read is none, whatever else is on it.</summary>
    private async Task<ShopPage> ReadPageAsync(IShopConnector connector, ShopList list, int page, SiteAnswer answer, CancellationToken ct)
    {
        try
        {
            var read = list.OnlyPrice ? ProductPage.Read(list, answer.Page) : connector.Read(list, page, answer);
            // After the first page no goods can also mean the end of the list. But that page still has the numbers of the others.
            return read is { Seen: 0, HasNext: false, TotalPages: null } && SiteClient.IsChallenge(answer.Body)
                ? throw new FormatException("The page has nothing of the list.") : read;
        }
        // The page of another product can have a form with a captcha too.
        catch (FormatException) when (SiteClient.IsChallenge(answer.Body) && !(list.OnlyPrice && answer.Body.Contains("application/ld+json")))
        {
            await client.BlockAsync(connector.SourceCode, StopKind.Refused, "Challenge page (HTTP 200).", ct);
            throw;
        }
    }

    /// <summary>
    /// The page is asked again. When the list has failed on an earlier day too, the page is left out, so that the others still get their prices.
    /// The first page is always asked again: without it there is nothing to go on with.
    /// </summary>
    private async Task<bool> FailedAsync(string source, ShopList list, int page, CancellationToken ct)
    {
        var (now, state) = (clock.GetUtcNow(), await StateAsync(source, list, ct));
        var leaveOut = page > list.FirstPage && state.FailedAt is { } failed && TbilisiTime.DayOf(failed) < TbilisiTime.DayOf(now);
        state.FailedAt = now;
        if (leaveOut)
        {
            state.RoundBeganAt = null;
            var ended = ++state.LeftOut >= MostLeftOut || page >= Math.Min(state.TotalPages ?? list.LastPage, list.LastPage);
            state.NextPage = ended ? list.FirstPage : page + 1;
            if (ended)
                (state.RoundDoneOn, state.WholeBeganAt) = (TbilisiTime.DayOf(now), null);
        }
        await db.SaveChangesAsync(ct);
        return leaveOut;
    }

    private static void Note(CollectionRun run, string text) => run.Error = run.Error is null ? text : $"{run.Error} {text}";

    /// <summary>The prices of the page and the place where the reading goes on: both or none.</summary>
    /// <param name="closed">The page is not there (404), which proves nothing about the others.</param>
    private async Task StoreAsync(CollectionRun run, IShopConnector connector, ShopList list, int page, ShopPage read, DateTimeOffset asked, bool closed, ICollection<long> products, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var key = read.NoFilter ? list.Key + WithoutFilter : list.Key;
        var drafts = read.Drafts;
        var state = await StateAsync(run.SourceCode, list with { Key = key }, ct);
        var repeats = connector.Row is not null && read.TotalPages is null && page > list.FirstPage && await WasSeenAsync(run.SourceCode, key, drafts, state.RoundBeganAt ?? TbilisiTime.StartOfDayUtc(TbilisiTime.DayOf(now)), ct);
        var stored = await new ShopIngestor(db).ApplyAsync(run.SourceCode, key, drafts, now, ct, list.Kind, page, round: true);

        var ended = !read.HasNext || page >= list.LastPage || repeats;
        var firstRound = state.RoundDoneOn is null;
        var missing = read.Seen == 0 && page <= state.TotalPages; // there were goods, or the page before said so
        var emptyAsBefore = read.Empty && state.TotalPages is null or 0; // a category that says it is empty and had no goods: read completely
        var cut = read.Cut || (!list.GoesOn && (read.TotalPages > list.LastPage || (read.HasNext && page >= list.LastPage)));
        (state.KindCode, state.FailedAt, state.LeftOut, state.Cut) = (list.Kind, null, 0, cut || (!ended && state.Cut));
        state.TotalPages = read.Empty ? 0 : read.TotalPages ?? (ended ? Math.Max(1, read.Seen == 0 || repeats ? page - 1 : page) : state.TotalPages);
        state.NextPage = ended ? list.FirstPage : page + 1;
        if (page == list.FirstPage)
            (state.RoundBeganAt, state.RoundCards) = (asked, 0);
        state.RoundCards += repeats ? 0 : read.Seen;
        if (closed || missing || read.Skipped > 0)
            state.RoundBeganAt = null; // a card that cannot be read, or that did not come, can be any of the things that we know
        if (ended)
        {
            state.RoundDoneOn = TbilisiTime.DayOf(now);
            var whole = !state.Cut && !list.Partial && state.RoundBeganAt is { } began
                && (read.Seen > 0 || emptyAsBefore || await db.ShopItems.AnyAsync(i => i.ReadOn == run.SourceCode && i.ListKey == key && i.RoundSeenAt >= began, ct));
            var few = whole && state.WholeCards >= FewestToCompare && state.RoundCards * 2 < state.WholeCards;
            if (whole)
            {
                state.WholeCards = state.RoundCards; // so the second round like this one proves it
                await SaveFewAsync(run.SourceCode, few, ct);
            }
            if (whole && !few)
                // A thing can move to a page that was read already. In a round of several days only the second one proves that it is not there.
                (state.ProofBeganAt, state.WholeBeganAt) = (TbilisiTime.DayOf(state.RoundBeganAt!.Value) == TbilisiTime.DayOf(now) ? state.RoundBeganAt : state.WholeBeganAt, state.RoundBeganAt);
            else
                state.WholeBeganAt = null;
            state.RoundBeganAt = null;
        }
        if (read.NewLists.Count > 0)
        {
            var known = await db.ShopLists.Where(l => l.SourceCode == run.SourceCode).Select(l => l.Key).ToListAsync(ct);
            foreach (var learned in read.NewLists.Where(l => l.Key != key).ExceptBy(known, l => l.Key))
                await StateAsync(run.SourceCode, learned, ct);
        }
        await db.SaveChangesAsync(ct);
        if (ended)
        {
            // The round's own row first, so the goods it lost belong to it (docs/PLAN_0.13.md, section 5.5).
            await Disappearances.RoundEndedAsync(db, run.SourceCode, key, TbilisiTime.DayOf(now), ct);
            Add(products, await GoneAsync(run.SourceCode, now, ct));
        }
        if (page == list.FirstPage && read.Goods is { } goods && connector.Row is { HasCopies: false } && connector.Lists.Count(l => l.Key != "variants") == 1)
            await db.Sources.Where(s => s.Code == run.SourceCode && s.SiteGoods != goods).ExecuteUpdateAsync(s => s.SetProperty(x => x.SiteGoods, goods), ct);
        if (ended && firstRound && connector.Row is not null)
            await CheckStockAsync(run.SourceCode, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        Add(products, stored.ProductIds);
        run.ItemsSeen += drafts.Count;
        run.NewCount += stored.New;
        run.ChangedCount += stored.Changed;
    }

    private static void Add(ICollection<long> products, IEnumerable<long> more)
    {
        foreach (var id in more)
            products.Add(id);
    }

    /// <summary>
    /// Some sites answer with the last page, or the first one, when there are no more. Only what the round itself saw counts: a page that "Update now" read ahead
    /// of it is no repeat (docs/PLAN_0.10.md, section 7.2).
    /// </summary>
    private async Task<bool> WasSeenAsync(string source, string key, IReadOnlyList<ShopDraft> drafts, DateTimeOffset since, CancellationToken ct)
    {
        var ids = drafts.Where(d => d.Price > 0).Select(d => d.ExternalId).Distinct().ToList();
        return ids.Count > 0 && await db.ShopItems.CountAsync(i => i.ReadOn == source && i.ListKey == key && i.RoundSeenAt >= since && ids.Contains(i.ExternalId), ct) == ids.Count;
    }

    private async Task SaveFewAsync(string code, bool few, CancellationToken ct)
    {
        DateOnly? today = TbilisiTime.Today(clock);
        if (few)
            await db.Sources.Where(s => s.Code == code).ExecuteUpdateAsync(s => s.SetProperty(x => x.Trouble, SiteTrouble.FewCards).SetProperty(x => x.TroubleSince, today), ct);
        else
            await db.Sources.Where(s => s.Code == code && s.Trouble == SiteTrouble.FewCards)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Trouble, (SiteTrouble?)null).SetProperty(x => x.TroubleSince, (DateOnly?)null), ct);
    }

    /// <summary>After the first round of everything: a shop where hardly anything is in stock is perhaps not kept up to date, so nothing is concluded from its prices.</summary>
    private async Task CheckStockAsync(string code, CancellationToken ct)
    {
        if ((await LoadAsync(ct, code)).Single() is var site && site.Lists.Any(l => site.States.GetValueOrDefault(l.Key)?.RoundDoneOn is null))
            return;
        var said = db.ShopItems.Where(i => i.ReadOn == code && i.Stock != ShopStock.Unknown);
        var (all, there) = (await said.CountAsync(ct), await said.CountAsync(i => i.Stock != ShopStock.SoldOut, ct));
        if (all < FewestForStock || there * 5 >= all || await db.Shops.Where(s => s.OwnSourceCode == code && s.Evidence).ExecuteUpdateAsync(s => s.SetProperty(x => x.Evidence, false), ct) == 0)
            return;
        DateOnly? today = TbilisiTime.Today(clock);
        await db.Sources.Where(s => s.Code == code).ExecuteUpdateAsync(s => s.SetProperty(x => x.Trouble, SiteTrouble.SoldOut).SetProperty(x => x.TroubleSince, today), ct);
    }

    /// <summary>What the page of one product says. When it is not there on two days, nobody can buy it there any more.</summary>
    private async Task StoreProductAsync(CollectionRun run, ShopLook look, ShopPage read, bool closed, ICollection<long> products, CancellationToken ct)
    {
        var (now, ingestor) = (clock.GetUtcNow(), new ShopIngestor(db));
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var state = await StateAsync(run.SourceCode, look.List, ct);
        (state.RoundDoneOn, state.FailedAt, state.TotalPages) = (TbilisiTime.DayOf(now), null, 1);
        if (closed)
        {
            var items = db.ShopItems.Where(i => look.Items.Contains(i.Id));
            if (state.ProofBeganAt is not { } first || await items.AnyAsync(i => i.SeenAt > first, ct))
                state.ProofBeganAt = now;
            else if (TbilisiTime.DayOf(first) < TbilisiTime.DayOf(now))
                Add(products, await GoneAsync(items, now, ct));
        }
        else
        {
            state.ProofBeganAt = null;
            var drafts = read.ShopLinks is { } links ? await OfShopsAsync(read.Drafts, links, ct) : read.Drafts;
            var stored = new List<ShopStored>();
            if (!look.List.OnlyPrice)
                stored.Add(await ingestor.ApplyAsync(run.SourceCode, null, drafts, now, ct));
            else
                foreach (var item in look.Items)
                    if (await ingestor.LookAsync(item, drafts[0].Price, drafts[0].Stock, now, ct) is { } one)
                        stored.Add(one);
            if (!look.List.OnlyPrice)
                Add(products, await GoneFromPageAsync(run.SourceCode, read, drafts, now, ct));
            Add(products, stored.SelectMany(s => s.ProductIds));
            run.ItemsSeen += drafts.Count;
            run.NewCount += stored.Sum(s => s.New);
            run.ChangedCount += stored.Sum(s => s.Changed);
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    /// <summary>What none of the lists of this site had, when all of them were read completely since then. Its history stays.</summary>
    private async Task<IReadOnlyList<long>> GoneAsync(string source, DateTimeOffset now, CancellationToken ct)
    {
        var site = (await LoadAsync(ct, source)).Single();
        var lists = site.Lists.ToList();
        var proofs = lists.ConvertAll(l => site.States.GetValueOrDefault(l.Key)?.ProofBeganAt);
        if (proofs.Count == 0 || proofs.Contains(null))
            return [];
        var (since, keys) = (proofs.Min(), lists.ConvertAll(l => l.Key));
        return await GoneAsync(db.ShopItems.Where(i => i.ReadOn == source && i.SeenAt < since && keys.Contains(i.ListKey!)), now, ct);
    }

    /// <summary>The page of a product on pricechek.ge names every shop that has it. One that is missing there now does not have it any more.</summary>
    private async Task<IReadOnlyList<long>> GoneFromPageAsync(string source, ShopPage read, IReadOnlyList<ShopDraft> drafts, DateTimeOffset now, CancellationToken ct)
    {
        if (read.Skipped > 0 || drafts.Count == 0 || drafts[0].ExternalId.Split('|') is not [var number, _])
            return [];
        return await GoneAsync(db.ShopItems.Where(i => i.ReadOn == source && i.SeenAt < now && i.ExternalId.StartsWith(number + "|")), now, ct);
    }

    /// <summary>Marks them gone, and keeps each as a case with its reasons (docs/PLAN_0.13.md, section 5.5), in the same transaction.</summary>
    private async Task<IReadOnlyList<long>> GoneAsync(IQueryable<ShopItem> items, DateTimeOffset now, CancellationToken ct)
    {
        var gone = await items.Where(i => i.GoneOn == null).ToListAsync(ct);
        foreach (var item in gone)
            item.GoneOn = TbilisiTime.DayOf(now);
        await Disappearances.AddAsync(db, gone, TbilisiTime.DayOf(now), now, ct);
        return [.. gone.Select(i => i.ProductId)];
    }

    /// <summary>A shop without an address gets the one that its own page has, when no other shop has it.</summary>
    private async Task<IReadOnlyList<ShopDraft>> OfShopsAsync(IReadOnlyList<ShopDraft> drafts, IReadOnlyDictionary<string, string?> links, CancellationToken ct)
    {
        var shops = await ShopFinder.LoadAsync(db, ct);
        var result = new List<ShopDraft>();
        foreach (var draft in drafts)
        {
            var page = PublicAddress.Parse(links.GetValueOrDefault(draft.ShopName!));
            var owner = page is null ? null : shops.Known(null, null, page);
            if (shops.Known(null, draft.ShopName, null) is { } shop)
            {
                result.Add(draft);
                if (shop.Url is null && page is not null && owner is null)
                    shop.Url = "https://" + page.IdnHost;
            }
            else if (page is not null)
                result.Add(draft with { ShopCode = owner?.Code });
        }
        return result;
    }

    private async Task<ShopListState> StateAsync(string source, ShopList list, CancellationToken ct)
    {
        if (await db.ShopLists.FindAsync([source, list.Key], ct) is not { } state)
            db.Add(state = new ShopListState { SourceCode = source, Key = list.Key, KindCode = list.Kind, NextPage = list.FirstPage });
        return state;
    }

    // ---- what the plan needs ----

    internal IShopConnector? ConnectorOf(Source source)
    {
        if (source.ReaderRow is null)
            return connectors.FirstOrDefault(c => c.SourceCode == source.Code);
        try
        {
            return new ShopSystemConnector(ShopSites.Complete(source.ReaderRow));
        }
        catch (Exception e) when (e is FormatException or System.Text.Json.JsonException)
        {
            return null; // a kind or a system that this version does not have
        }
    }

    /// <param name="only">A single site.</param>
    internal async Task<List<ShopSite>> LoadAsync(CancellationToken ct, string? only = null)
    {
        var today = TbilisiTime.Today(clock);
        var start = TbilisiTime.StartOfDayUtc(today);
        // Only Georgian shops: a US shop is read by its own branch (docs/PLAN_0.14.md, section 5.5).
        var sources = await db.Sources.AsNoTracking().Where(s => (only == null || s.Code == only) && s.Look == null && s.Market == MarketCodes.Georgia && (s.Reader != null || SourceCodes.Shops.Contains(s.Code))).ToListAsync(ct);
        var states = (await db.ShopLists.AsNoTracking().Where(l => only == null || l.SourceCode == only).ToListAsync(ct)).ToLookup(s => s.SourceCode);
        var used = (await db.SourceUsage.AsNoTracking().Where(u => u.Day == today && (only == null || u.SourceCode == only)).ToListAsync(ct)).ToLookup(u => u.SourceCode);
        // The runs of "Update now" are no part of the round. Their pages count in the pages of the day, but they move no day of the round (ReadEveryDays).
        // The longest round is 7 days: runs of the last 14 are enough, and the index on (source_code, started_at) serves them (docs/PLAN_0.14.md, section 5.5).
        var runsSince = start.AddDays(-RunDays);
        var runs = db.CollectionRuns.Where(r => r.Kind == RunKind.Shop && r.UpdateId == null && r.StartedAt >= runsSince && (only == null || r.SourceCode == only));
        var asked = (await runs.Where(r => r.PagesFetched > 0 && r.StartedAt < start).GroupBy(r => r.SourceCode).Select(g => new { g.Key, At = g.Max(r => r.StartedAt) })
            .ToListAsync(ct)).ToDictionary(x => x.Key, x => TbilisiTime.DayOf(x.At));
        var askedToday = (await runs.Where(r => r.PagesFetched > 0 && r.StartedAt >= start).Select(r => r.SourceCode).Distinct().ToListAsync(ct)).ToHashSet();
        var lastRuns = await runs.GroupBy(r => r.SourceCode).Select(g => new { g.Key, At = g.Max(r => r.StartedAt) }).ToDictionaryAsync(x => x.Key, x => x.At, ct);
        var ofToday = (await runs.Where(r => r.StartedAt >= start).OrderByDescending(r => r.Id).Select(r => new { r.SourceCode, r.Status }).ToListAsync(ct)).ToLookup(r => r.SourceCode, r => r.Status);

        var settings = await SettingsAsync(ct);
        var targets = await db.ShopTargets.AsNoTracking().Where(t => t.Active).Select(t => new { t.ProductId, t.KindCode, t.ShopCode }).ToListAsync(ct);
        var kinds = settings.Kinds.Concat(targets.Select(t => t.KindCode).OfType<string>()).Distinct().ToList();
        var watched = targets.Select(t => t.ProductId).OfType<long>().ToList();
        var items = (await db.ShopItems.AsNoTracking().Where(i => watched.Contains(i.ProductId) && !i.LeftOut && (only == null || i.ReadOn == only)).OrderBy(i => i.Id).ToListAsync(ct))
            .Where(i => targets.Exists(t => t.ProductId == i.ProductId && (t.ShopCode is null || t.ShopCode == i.ShopCode))).ToLookup(i => i.ReadOn);
        var fallen = only is null or SourceCodes.Pricechek ? await FallenAsync(settings, today, ct) : [];

        return [.. sources.Select(s => (Source: s, Connector: ConnectorOf(s)!)).Where(x => x.Connector is not null).Select(x =>
        {
            var (source, connector) = x;
            var rows = states[source.Code].ToDictionary(s => s.Key);
            // A closed list, or one that the site sends elsewhere, is no part of the round: its address is not asked, and it holds back nothing that is gone.
            var lists = ListsOf(connector, rows, l => l.Kind is not null && kinds.Exists(k => Touches(l.Kind, k))).Where(l => rows.GetValueOrDefault(l.Key)?.IsOut(source.BaseUrl) != true).ToList();
            var looks = LooksOf(connector, source, rows, [.. items[source.Code]], source.Code == SourceCodes.Pricechek ? fallen : []);
            var withPage = looks.Where(l => l is { Tracked: true, Allowed: true }).SelectMany(l => l.Items).ToHashSet();
            var tracked = items[source.Code].Where(i => !withPage.Contains(i.Id)).Select(i => i.ListKey).OfType<string>().ToHashSet();
            var keys = lists.Where(l => l.Kind is not null && kinds.Exists(k => Touches(l.Kind, k))).Select(l => l.Key).Concat(tracked).ToHashSet();
            return new ShopSite(source, lists, rows, used[source.Code].ToDictionary(u => u.Kind, u => u.Pages),
                asked.TryGetValue(source.Code, out var day) ? day : null, lastRuns.TryGetValue(source.Code, out var at) ? at : null,
                ofToday[source.Code].TakeWhile(s => s == RunStatus.Failed).Count(), keys) { Looks = looks, Tracked = tracked, AskedToday = askedToday.Contains(source.Code), Connector = connector };
        })];
    }

    /// <param name="Items">On pricechek.ge, the cheapest first.</param>
    private sealed record Fallen(List<ShopItem> Items, decimal Fall, bool AtOtherShop);

    /// <summary>Goods whose price on pricechek.ge has fallen so far that the prices of all shops are worth a look (docs/PLAN_0.8.md, section 4.2).</summary>
    private async Task<List<Fallen>> FallenAsync(ShopSettings settings, DateOnly today, CancellationToken ct)
    {
        var since = today.AddDays(-ShopQueries.CurrentDays);
        var read = db.ShopItems.AsNoTracking().Where(i => i.ReadOn == SourceCodes.Pricechek && i.GoneOn == null && !i.LeftOut && i.Stock != ShopStock.SoldOut && !i.Shop!.PrivateUse);
        var products = read.Where(i => i.OldPrice != null && i.SeenOn >= since).Select(i => i.ProductId);
        return [.. (await read.Where(i => products.Contains(i.ProductId)).ToListAsync(ct)).GroupBy(i => i.ProductId).Select(g =>
        {
            var items = g.OrderBy(i => i.Price).ThenBy(i => i.Id).ToList();
            var fall = items.Where(i => i.SeenOn >= since && i.OldPrice is { } earlier && settings.IsLarge(i.Price, earlier)).Select(i => i.OldPrice!.Value - i.Price).DefaultIfEmpty().Max();
            return new Fallen(items, fall, items.Find(i => i.ShopCode != items[0].ShopCode) is { } next && settings.IsLarge(items[0].Price, next.Price));
        }).Where(f => f.Fall > 0)];
    }

    /// <summary>Each page once, also when several lines of "My list" mean it.</summary>
    private static List<ShopLook> LooksOf(IShopConnector connector, Source source, Dictionary<string, ShopListState> rows, List<ShopItem> tracked, List<Fallen> fallen)
    {
        var robots = source.RobotsText is null ? null : Robots.Parse(source.RobotsText, SiteValues.ReaderName.Split('/')[0]);
        // The price on a page is for one piece, and nobody has seen what stands there for a price per m² or kilo.
        var pages = tracked.Select(i => (Item: i, List: i.Url is null ? null : connector.ListOf(i.Url))).Where(x => x.List is { } list && (!list.OnlyPrice || x.Item.PriceFor == PriceFor.Piece));
        var looks = pages.GroupBy(x => x.List!.Key).Select(g => Look(g.First().List!, [.. g.Select(x => x.Item)]) with { Tracked = true }).ToList();
        looks.AddRange(fallen.Select(f => (Fallen: f, List: f.Items.Select(i => i.Url is null ? null : connector.ListOf(i.Url)).FirstOrDefault(l => l is not null)))
            .Where(x => x.List is not null).DistinctBy(x => x.List!.Key).ExceptBy(looks.Select(l => l.List.Key), x => x.List!.Key)
            .Select(x => Look(x.List!, x.Fallen.Items) with { Fall = x.Fallen.Fall, AtOtherShop = x.Fallen.AtOtherShop, Doubtful = x.Fallen.Items.Exists(i => i.Verdict == ShopVerdict.CheckFirst) }));
        return looks;

        ShopLook Look(ShopList list, List<ShopItem> items)
        {
            var state = rows.GetValueOrDefault(list.Key);
            var path = list.OnlyPrice ? ProductPage.PathOf(list) : connector.PathOf(list, list.FirstPage);
            DateOnly? goneSince = state?.ProofBeganAt is { } began && items.TrueForAll(i => i.SeenAt <= began) ? TbilisiTime.DayOf(began) : null;
            return new(list, [.. items.Select(i => i.Id)], list.OnlyPrice ? items.Min(i => i.SeenOn) : state?.RoundDoneOn)
            {
                InList = list.OnlyPrice && items.TrueForAll(i => i.GoneOn is null) ? items[0].ListKey : null, Allowed = robots?.Allows(path) ?? true,
                GoneSince = goneSince, Closed = goneSince is not null && items.TrueForAll(i => i.GoneOn is not null),
            };
        }
    }

    private static IEnumerable<ShopList> ListsOf(IShopConnector connector, Dictionary<string, ShopListState> rows, Func<ShopList, bool> chosen)
    {
        var shared = connector.Lists.Count(l => l.OnlyWhenChosen && chosen(l));
        foreach (var list in connector.Lists.Where(l => !l.OnlyWhenChosen || chosen(l)))
            yield return list with
            {
                Key = rows.ContainsKey(list.Key + WithoutFilter) ? list.Key + WithoutFilter : list.Key,
                LastPage = list.OnlyWhenChosen ? Math.Max(1, list.LastPage / shared) : list.LastPage,
            };
        if (connector.Learns)
            foreach (var row in rows.Values.Where(r => !r.Key.StartsWith(ProductPage.Key + "/", StringComparison.Ordinal) && !connector.Lists.Any(l => l.Key == r.Key)).OrderBy(r => r.Key, StringComparer.Ordinal))
                yield return connector.LearnedList(row.Key, row.KindCode);
    }

    /// <summary>One of the two is the other or below it. But a list of kind "other" has what nobody could name, and that is no promise of tyres.</summary>
    internal static bool Touches(string list, string kind) => list == kind || (list != ShopKinds.Other && ShopKinds.WithDescendants(list).Contains(kind)) || ShopKinds.WithDescendants(kind).Contains(list);
}
