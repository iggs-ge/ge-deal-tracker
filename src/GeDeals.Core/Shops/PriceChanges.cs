using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Core.Shops;

/// <summary>
/// The job Changes (docs/PLAN_0.12.md, section 9.1): finds the changes of shop prices in the periods written since it last looked and adds them to
/// price_changes. It reads by id: every write to shop_prices holds one advisory lock until its commit (<see cref="ShopIngestor"/>), so ids become
/// visible in the order they were given, and nothing below the highest id read can come later.
/// </summary>
public static class PriceChanges
{
    /// <summary>A change of more than this, either way, is often a wrong match or another size: "Check it first".</summary>
    public const decimal CheckFirstPct = 40;

    /// <summary>Reads the periods above <paramref name="mark"/> and writes their like changes. A period read twice adds nothing.</summary>
    /// <param name="mark">The highest id of shop_prices read before. Null after a start of the app: the highest new period in the table.</param>
    /// <returns>The rows added, and the new mark: the highest id read, also when no change was found.</returns>
    public static async Task<(int Added, long Mark)> FindAsync(AppDbContext db, long? mark, DateTimeOffset now, CancellationToken ct)
    {
        var from = mark ?? await db.PriceChanges.MaxAsync(c => (long?)c.NewPriceId, ct) ?? 0;
        var to = await db.ShopPrices.MaxAsync(p => (long?)p.Id, ct) ?? 0;
        if (to <= from)
            return (0, from);
        // The previous period of the same item, by the day it was first seen. Like with like only, in lari, never a "from" price, never one the owner
        // typed or saved. Days are Tbilisi days (UTC+4, no summer time).
        var added = await db.Database.ExecuteSqlInterpolatedAsync($"""
            insert into price_changes (item_id, old_price_id, new_price_id, old_price, new_price, change_gel, change_pct, old_last_day, new_first_day,
                                       check_first, offer_started, offer_ended, written_at)
            select n.item_id, o.id, n.id, o.price, n.price, n.price - o.price, round((n.price - o.price) * 100 / o.price, 2),
                   (o.last_seen_at at time zone interval '4 hours')::date, (n.first_seen_at at time zone interval '4 hours')::date,
                   abs(n.price - o.price) * 100 > {CheckFirstPct} * o.price, n.reduced, coalesce(o.reduced and o.old_price = n.price, false), {now}
            from shop_prices n
            join shop_items i on i.id = n.item_id
            cross join lateral (
                select p.* from shop_prices p
                where p.item_id = n.item_id and (p.first_seen_at, p.id) < (n.first_seen_at, n.id)
                order by p.first_seen_at desc, p.id desc
                limit 1) o
            where n.id > {from} and n.id <= {to}
              and i.read_on <> {ShopItem.Typed} and i.read_on <> {ShopItem.Saved}
              and n.currency = {ShopMoney.Gel} and not n.price_from
              and o.price_for = n.price_for and o.currency = n.currency and o.price_from = n.price_from and o.condition = n.condition
              and o.price > 0 and o.price <> n.price
            on conflict (new_price_id) do nothing
            """, ct);
        return (added, to);
    }
}
