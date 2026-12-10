using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Worker;

/// <summary>
/// "Products of my Georgian ideas" of "What to look for in the USA" (docs/PLAN_0.11.md, section 4.1): the products of My list first, then of the current
/// Georgian ideas, the dearest first, at most the number of the settings. Lines that the owner made stay; a line of this way that he gave a weight stays too.
/// </summary>
internal sealed class AbroadIdeas(TimeProvider clock)
{
    private static readonly TimeSpan Every = TimeSpan.FromHours(6);

    private DateTimeOffset? _at;
    private int? _count;

    /// <summary>Every 6 hours, and at once when the number of the settings changed.</summary>
    public async Task SyncIfDueAsync(AppDbContext db, IResellService resell, CancellationToken ct)
    {
        var settings = (await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct))?.Data ?? new AppSettings();
        if (!settings.Markets.Contains(MarketCodes.Usa) || (clock.GetUtcNow() < _at + Every && _count == settings.AbroadIdeaProducts))
            return;
        await SyncAsync(db, resell, settings.AbroadIdeaProducts, ct);
        (_at, _count) = (clock.GetUtcNow(), settings.AbroadIdeaProducts);
    }

    /// <returns>The products that are looked for in this way now.</returns>
    public async Task<IReadOnlyList<long>> SyncAsync(AppDbContext db, IResellService resell, int most, CancellationToken ct)
    {
        var wanted = await db.ShopTargets.AsNoTracking().Where(t => t.Active && t.ProductId != null).OrderBy(t => t.Id).Select(t => t.ProductId!.Value).ToListAsync(ct);
        // One answer with all ideas: each page would work the whole list out again, and the dearest must be of all ideas, not of the pages read.
        var ideas = await resell.GetIdeasAsync(new ResellQuery(PageSize: int.MaxValue), ct);
        List<long> chosen = [.. wanted.Concat(ideas.Ideas.OrderByDescending(i => i.Line.Price.Price).Select(i => i.Line.ProductId)).Distinct().Take(most)];

        var searches = await db.AbroadSearches.Where(s => s.Market == MarketCodes.Usa && s.ProductId != null).ToListAsync(ct);
        db.RemoveRange(searches.Where(s => s.MadeBy == SearchMadeBy.Ideas && !chosen.Contains(s.ProductId!.Value) && s.WeightKg is null && s.BoxCm is null));
        var now = clock.GetUtcNow();
        db.AddRange(chosen.Where(p => !searches.Exists(s => s.ProductId == p)).Select(p => new AbroadSearch
        {
            Market = MarketCodes.Usa, ProductId = p, MadeBy = SearchMadeBy.Ideas, CreatedAt = now,
        }));
        await db.SaveChangesAsync(ct);
        return chosen;
    }
}
