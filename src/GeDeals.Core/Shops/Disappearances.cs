using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Core.Shops;

/// <summary>
/// Writes goods that disappear as events with their return, and the rounds of each list (docs/PLAN_0.13.md, sections 5.2 and 5.5). Reads no site; what
/// is counted is decided later by <c>GoneCount</c>, which also checks the trouble of the site.
/// </summary>
public static class Disappearances
{
    /// <summary>Rule 2: noticed gone at most so many days after it was last seen, and its list read at least that often.</summary>
    public const int NoticeDays = 3;
    /// <summary>Rule 6: seen again within so many days of being noticed gone, it came back; a case counts once so many days have passed.</summary>
    public const int BackDays = 14;
    /// <summary>Rule 5: only lists with at least so many live goods can rotate.</summary>
    public const int RotatingFewest = 30;
    /// <summary>Rule 5: a list flagged in 2 of its last 3 rounds stays flagged so long.</summary>
    public const int FlagDays = 60;

    /// <summary>Rule 4: they say only that a shop is no longer listed on their page.</summary>
    public static readonly IReadOnlyList<string> Aggregators = [SourceCodes.Pricechek, SourceCodes.Ekalata];

    /// <summary>Rule 5: more than 30% of at least 30 live goods gone in one round, and at least a third of those seen again in the next round.</summary>
    public static bool Rotates(int live, int gone, int back) => live >= RotatingFewest && gone * 10 > live * 3 && gone > 0 && back * 3 >= gone;

    /// <summary>
    /// Rule 5 for a whole list: some round in the <see cref="FlagDays"/> before <paramref name="day"/> was rotating together with at least one of the two
    /// settled rounds before it.
    /// </summary>
    /// <param name="rounds">Of one list, any order.</param>
    public static bool IsFlagged(IEnumerable<ListRound> rounds, DateOnly day)
    {
        var settled = rounds.Where(r => r.Rotating is not null && r.RoundDoneOn <= day).OrderBy(r => r.RoundDoneOn).ToList();
        for (var at = 0; at < settled.Count; at++)
            if (settled[at].RoundDoneOn > day.AddDays(-FlagDays) && settled[Math.Max(0, at - 2)..(at + 1)].Count(r => r.Rotating == true) >= 2)
                return true;
        return false;
    }

    /// <summary>
    /// Rule 1: the first round we kept of a list. Goods first seen on or before it were on sale already when we began. Per list, so a list the site gets
    /// later does not change the cases of its other lists. Null: no round yet.
    /// </summary>
    /// <param name="rounds">Of one list.</param>
    public static DateOnly? ListStart(IEnumerable<ListRound> rounds) => rounds.Select(r => (DateOnly?)r.RoundDoneOn).Min();

    /// <summary>
    /// The end of a round of one list: its row with the goods still live, and the round before it settled with how many of its gone goods this round saw
    /// again (rule 5). A list found rotating leaves the cases of that round out.
    /// </summary>
    public static async Task RoundEndedAsync(AppDbContext db, string source, string listKey, DateOnly day, CancellationToken ct)
    {
        var live = await db.ShopItems.CountAsync(i => i.ReadOn == source && i.ListKey == listKey && i.GoneOn == null, ct);
        if (await db.ListRounds.FindAsync([source, listKey, day], ct) is { } row)
            row.LiveItems = live;
        else
            db.ListRounds.Add(new ListRound { SourceCode = source, ListKey = listKey, RoundDoneOn = day, LiveItems = live });
        var before = await db.ListRounds.Where(r => r.SourceCode == source && r.ListKey == listKey && r.RoundDoneOn < day).OrderByDescending(r => r.RoundDoneOn).FirstOrDefaultAsync(ct);
        if (before is { Rotating: null })
        {
            var cases = await db.ItemDisappearances.Where(d => d.SourceCode == source && d.ListKey == listKey && d.RoundOn == before.RoundDoneOn).ToListAsync(ct);
            before.GoneItems = cases.Count;
            before.BackNextRound = cases.Count(c => c.BackOn <= day);
            before.Rotating = Rotates(before.LiveItems, before.GoneItems, before.BackNextRound.Value);
            decimal? share = before.LiveItems > 0 ? Math.Round((decimal)before.GoneItems / before.LiveItems, 4) : null;
            foreach (var x in cases)
            {
                x.RoundShare = share;
                if (before.Rotating == true && x.WhyLeftOut is null)
                    x.WhyLeftOut = GoneWhy.RotatingList;
            }
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// One row for each item that was just marked gone on <paramref name="day"/>, with the reason it cannot count as far as is known now. Saved with the
    /// next <c>SaveChanges</c> of the caller, in its transaction.
    /// </summary>
    public static async Task AddAsync(AppDbContext db, IReadOnlyList<ShopItem> gone, DateOnly day, DateTimeOffset now, CancellationToken ct)
    {
        if (gone.Count == 0)
            return;
        var sources = gone.Select(i => i.ReadOn).Distinct().ToList();
        var states = (await db.ShopLists.AsNoTracking().Where(l => sources.Contains(l.SourceCode)).Select(l => new { l.SourceCode, l.Key, l.RoundDoneOn }).ToListAsync(ct))
            .ToDictionary(l => (l.SourceCode, l.Key), l => l.RoundDoneOn);
        var rounds = (await db.ListRounds.Where(r => sources.Contains(r.SourceCode)).ToListAsync(ct)).ToLookup(r => r.SourceCode);
        foreach (var item in gone)
        {
            var mine = rounds[item.ReadOn].ToList();
            var roundOn = item.ListKey is { } key ? states.GetValueOrDefault((item.ReadOn, key)) : null;
            var firstSeen = TbilisiTime.DayOf(item.FirstSeenAt);
            var why = Aggregators.Contains(item.ReadOn) ? GoneWhy.Aggregator
                : ListStart(mine.Where(r => r.ListKey == item.ListKey)) is not { } start || firstSeen <= start ? GoneWhy.StartedBefore
                : day.DayNumber - item.SeenOn.DayNumber > NoticeDays ? GoneWhy.RareReads
                : IsFlagged(mine.Where(r => r.ListKey == item.ListKey), day) ? GoneWhy.RotatingList
                : null;
            db.ItemDisappearances.Add(new ItemDisappearance
            {
                ItemId = item.Id, ProductId = item.ProductId, KindCode = item.KindCode, SourceCode = item.ReadOn, ListKey = item.ListKey,
                FirstSeenOn = firstSeen, LastSeenOn = item.SeenOn, GoneOn = day, RoundOn = roundOn, WhyLeftOut = why, WrittenAt = now,
            });
            if (roundOn is { } on && item.ListKey is { } list)
            {
                if (await db.ListRounds.FindAsync([item.ReadOn, list, on], ct) is not { } round)
                {
                    var live = await db.ShopItems.CountAsync(i => i.ReadOn == item.ReadOn && i.ListKey == list && i.GoneOn == null, ct);
                    db.ListRounds.Add(round = new ListRound { SourceCode = item.ReadOn, ListKey = list, RoundDoneOn = on, LiveItems = live });
                }
                round.GoneItems++;
            }
        }
    }

    /// <summary>A look took the mark away: the open case of each item gets its return (rule 6).</summary>
    public static async Task BackAsync(AppDbContext db, IReadOnlyCollection<long> items, DateOnly day, CancellationToken ct)
    {
        if (items.Count == 0)
            return;
        await db.ItemDisappearances.Where(d => items.Contains(d.ItemId) && d.BackOn == null).ExecuteUpdateAsync(s => s.SetProperty(d => d.BackOn, (DateOnly?)day), ct);
        // A case this context already holds would hide the return from a later question of the same run.
        foreach (var entry in db.ChangeTracker.Entries<ItemDisappearance>().Where(e => items.Contains(e.Entity.ItemId) && e.Entity.BackOn is null).ToList())
        {
            // Unchanged for EF: the database has it already. (Setting IsModified to false would put the old value back.)
            entry.Property(d => d.BackOn).OriginalValue = day;
            entry.Property(d => d.BackOn).CurrentValue = day;
        }
    }

    /// <summary>
    /// At the first start of 0.13 (in the migration <c>Version013Gone</c>): the last round of every list as its first row, and one case for every item
    /// gone then, marked as written later. Running it again adds nothing. Earlier returns are lost.
    /// </summary>
    public const string BackfillSql = """
        insert into list_rounds (source_code, list_key, round_done_on, live_items, gone_items)
        select l.source_code, l.key, l.round_done_on,
               (select count(*) from shop_items i where i.read_on = l.source_code and i.list_key = l.key and i.gone_on is null), 0
        from shop_lists l join sources s on s.code = l.source_code
        where l.round_done_on is not null
        on conflict do nothing;

        insert into item_disappearances (item_id, product_id, kind_code, source_code, list_key, first_seen_on, last_seen_on, gone_on, round_on, why_left_out, backfilled, written_at)
        select i.id, i.product_id, i.kind_code, i.read_on, i.list_key, (i.first_seen_at at time zone 'UTC' + interval '4 hours')::date, i.seen_on, i.gone_on,
               case when l.round_done_on <= i.gone_on then l.round_done_on end,
               case when i.read_on in ('pricechek', 'ekalata') then 'aggregator' when i.gone_on - i.seen_on > 3 then 'rare_reads' end,
               true, now()
        from shop_items i left join shop_lists l on l.source_code = i.read_on and l.key = i.list_key
        where i.gone_on is not null and not exists (select 1 from item_disappearances d where d.item_id = i.id and d.back_on is null);

        update list_rounds r set gone_items = (select count(*) from item_disappearances d
            where d.source_code = r.source_code and d.list_key = r.list_key and d.round_on = r.round_done_on);
        """;
}
