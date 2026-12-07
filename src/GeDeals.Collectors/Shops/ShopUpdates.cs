using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors;

/// <summary>"Update now" as the screens see it (docs/PLAN_0.10.md, section 7.4). Calls no site: the lanes read the pages, see <see cref="ShopReader"/>.</summary>
internal sealed class ShopUpdates(AppDbContext db, ShopReader reader, TimeProvider clock) : IShopUpdateService
{
    /// <summary>Waiting or read now, at most.</summary>
    public const int MostOpen = 5;

    /// <summary>The same update is not asked again within this time.</summary>
    private static readonly TimeSpan SameAgain = TimeSpan.FromMinutes(10);

    public async Task<UpdatePlanDto> EstimateAsync(UpdateAsk ask, CancellationToken ct)
    {
        var plan = await reader.PlanUpdateAsync(ask.Scope, ask.ProductIds, ask.Source, ask.Kind, ct);
        var kinds = ask is { Scope: UpdateScope.Site, Source: { } code } ? await reader.UpdateKindsAsync(code, ct) : [];
        return new([.. plan.Sites.Select(s => new UpdateSiteDto(s.Source, s.Name, s.Steps.Count, s.Free, s.Reserved, s.Limit, s.Seconds, ItemsOf(s)))],
            [.. plan.NotNow.Select(ToDto)], plan.Sites.Sum(s => s.Steps.Count), plan.Seconds, plan.Goods, kinds);
    }

    public async Task<(UpdateDto? Update, UpdateRefusedDto? Refused)> AskAsync(UpdateAsk ask, bool tomorrow, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var old = now.AddDays(-ShopUpdate.KeptDays);
        await db.ShopUpdates.Where(u => u.AskedAt < old).ExecuteDeleteAsync(ct);

        long? productId = ask.Scope == UpdateScope.Product ? ask.ProductIds[0] : null;
        var since = now - SameAgain;
        var recent = await db.ShopUpdates.AsNoTracking()
            .Where(u => u.AskedAt > since && u.Scope == ask.Scope && u.ProductId == productId && u.SourceCode == ask.Source && u.KindCode == ask.Kind)
            .OrderByDescending(u => u.Id).ToListAsync(ct);
        if (recent.Find(u => u.Find?.Query == ask.Find) is { } earlier)
            return (null, new(UpdateRefusal.Same, earlier.Id, earlier.AskedAt));
        if (await db.ShopUpdates.CountAsync(u => u.State == UpdateState.Waiting || u.State == UpdateState.Reading, ct) >= MostOpen)
            return (null, new(UpdateRefusal.Full, null, null));

        var plan = await reader.PlanUpdateAsync(ask.Scope, ask.ProductIds, ask.Source, ask.Kind, ct);
        if (plan.Sites.Count == 0 && !tomorrow)
            return (null, new(UpdateRefusal.Nothing, null, null));
        plan.Name = ask.Name;
        var update = new ShopUpdate
        {
            AskedAt = now, Scope = ask.Scope, ProductId = productId, Find = ask.Find is { } query ? new(query) : null, SourceCode = ask.Source, KindCode = ask.Kind,
            Plan = plan, State = UpdateState.Waiting, NotBefore = tomorrow ? TbilisiTime.StartOfDayUtc(TbilisiTime.DayOf(now).AddDays(1)) : null,
        };
        db.Add(update);
        await db.SaveChangesAsync(ct);
        return (ToDto(update), null);
    }

    public async Task<UpdateDto?> GetAsync(int id, CancellationToken ct) =>
        await db.ShopUpdates.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, ct) is { } update ? ToDto(update) : null;

    public async Task<IReadOnlyList<UpdateDto>> ActiveAsync(CancellationToken ct) =>
        [.. (await db.ShopUpdates.AsNoTracking().Where(u => u.State == UpdateState.Waiting || u.State == UpdateState.Reading).OrderBy(u => u.Id).ToListAsync(ct)).Select(ToDto)];

    public async Task<UpdateDto?> StopAsync(int id, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var update = await ShopUpdateStore.ChangeAsync(db, id, u =>
        {
            if (!u.IsOpen)
                return;
            foreach (var site in u.Plan.Sites.Where(s => s.State == UpdateState.Waiting))
                (site.State, site.Reason) = (UpdateState.Nothing, UpdateReason.Stopped);
            // A site that is read now ends after its page, and keeps what it read: then it is Partly.
            (u.State, u.FinishedAt) = (u.Plan.Sites.Exists(s => s.Read > 0) ? UpdateState.Partly : UpdateState.Nothing, now);
        }, ct);
        return update is null ? null : ToDto(update);
    }

    private static List<long> ItemsOf(UpdateSitePlan site) => [.. site.Steps.SelectMany(s => s.Items).Distinct()];

    private static UpdateNotNowDto ToDto(UpdateNotNow n) => new(n.Source, n.Name, n.Reason, n.Day, n.Items);

    private static UpdateDto ToDto(ShopUpdate u) => new(
        u.Id, u.Scope, u.State, [.. u.Plan.Sites.Select(s => new UpdateSiteStateDto(s.Source, s.Name, s.State, s.Steps.Count, s.Read, s.Reason, s.Day, ItemsOf(s), s.Found))],
        [.. u.Plan.NotNow.Select(ToDto)], u.AskedAt, u.FinishedAt, u.NotBefore, u.ProductId, u.Find?.Query, u.SourceCode, u.KindCode, u.Plan.Name, u.Plan.Goods, u.Plan.Seconds);
}
