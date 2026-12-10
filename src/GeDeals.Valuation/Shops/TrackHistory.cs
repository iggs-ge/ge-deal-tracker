using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Valuation.Shops;

/// <summary>What a followed product cost since it began, and when somebody looks again (docs/PLAN_0.8.md, sections 6.2 and 6.3).</summary>
/// <param name="Points">A new one where the price changes, and the last known day. Around days nobody looked: the last day before them, and the next one marked AfterGap.</param>
internal sealed record TrackHistory(IReadOnlyList<ShopPointDto> Points, int DaysSeen)
{
    public static readonly TrackHistory Empty = new([], 0);

    /// <summary>The first day with it.</summary>
    public ShopPointDto? Lowest => Points.MinBy(p => p.Price);
    public ShopPointDto? Highest => Points.MaxBy(p => p.Price);

    /// <param name="periods">Of all items of the product, the oldest first.</param>
    /// <param name="known">From the first price that we know, also before the customer began. Else from the day the customer began.</param>
    public static TrackHistory Of(ShopTarget target, ShopRow row, IReadOnlyList<ShopPrice> periods, bool known = false)
    {
        var items = row.Items.FindAll(i => (target.ShopCode is null || i.ShopCode == target.ShopCode) && !ShopVerdicts.IsOther(i, row.Items));
        if (items.Exists(i => i.ReadOn != ShopItem.Typed))
            items.RemoveAll(i => i.ReadOn == ShopItem.Typed);
        if (items.Count == 0)
            return Empty;
        // Only prices for the same are compared. A size does not change, so the price per unit moves with the price.
        var unit = items.GroupBy(i => i.PriceFor).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;
        var measure = items.ToDictionary(i => i.Id, i => !target.PerUnit ? 1 : i.UnitPrice / i.Price);
        var now = items.ToDictionary(i => i.Id, i => (i.PriceFrom, i.Condition));
        var began = TbilisiTime.DayOf(target.CreatedAt);
        var start = known ? DateOnly.MinValue : began;
        var days = new SortedDictionary<DateOnly, decimal>();
        var looks = new Dictionary<long, int>();
        foreach (var period in periods.Where(p => p.PriceFor == unit && p.Currency == ShopMoney.Gel && UsualPrice.IsKnown(p) && measure.GetValueOrDefault(p.ItemId) is not null
            && now[p.ItemId] == (p.PriceFrom, p.Condition) && UsualPrice.Last(p) >= start))
        {
            var price = MarketMath.Round(period.Price * measure[period.ItemId]!.Value);
            var from = UsualPrice.First(period) > start ? UsualPrice.First(period) : start;
            for (var day = from; day <= UsualPrice.Last(period); day = day.AddDays(1))
                days[day] = days.TryGetValue(day, out var other) ? Math.Min(other, price) : price;
            looks[period.ItemId] = looks.GetValueOrDefault(period.ItemId) + Math.Min(period.LookDays, UsualPrice.Last(period).DayNumber - from.DayNumber + 1);
        }
        if (target.StartPrice is { } first)
            days.TryAdd(began, first); // nobody looked on that day
        var points = new List<ShopPointDto>();
        (DateOnly Day, decimal Price)? before = null;
        foreach (var (day, price) in days)
        {
            if (before is { } last && last.Day.AddDays(1) != day)
            {
                // Nobody looked between them: the last day before the gap ends the line, and the next one begins it again.
                if (points[^1].Day != last.Day)
                    points.Add(new(last.Day, last.Price));
                points.Add(new(day, price, AfterGap: true));
            }
            else if (points.Count == 0 || points[^1].Price != price || day == days.Keys.Last())
                points.Add(new(day, price));
            before = (day, price);
        }
        return new(points, Math.Max(looks.Values.DefaultIfEmpty().Max(), days.Count > 0 ? 1 : 0));
    }

    /// <summary>Nobody reads these again. The customer looks.</summary>
    public static bool OnlyCustomer(IReadOnlyCollection<ShopItem> items) => items.Count > 0 && items.All(i => i.ReadOn is ShopItem.Typed or ShopItem.Saved);

    public static DateOnly? LookOn(ShopTarget target, IReadOnlyCollection<ShopItem> items) =>
        target.LookAgainDays is { } days && OnlyCustomer(items) ? items.Max(i => i.SeenOn).AddDays(days) : null;

    /// <param name="stopped">Sites that refused, or that the customer switched off.</param>
    public static (TrackState? State, DateOnly? NextOn) StateOf(ShopTarget target, ShopRow row, IReadOnlySet<string> stopped, IReadOnlyDictionary<string, ShopRound>? rounds)
    {
        var (items, today) = (row.Items.FindAll(i => target.ShopCode is null || i.ShopCode == target.ShopCode), row.Today);
        if (items.Count == 0)
            return (TrackState.NotInOffers, null);
        if (OnlyCustomer(items))
            return (LookOn(target, items), items.Max(i => i.SeenOn)) switch
            {
                (_, var seen) when seen == today => (TrackState.ReadToday, LookOn(target, items)),
                ({ } look, _) when look <= today => (TrackState.YouMustLook, look),
                (var look, _) => (TrackState.Waiting, look),
            };
        var read = items.Where(i => i.ReadOn is not (ShopItem.Typed or ShopItem.Saved)).OrderByDescending(i => i.StateOf(today) == ShopState.Current).ThenByDescending(i => i.SeenOn).ToList();
        if (read.Find(i => !stopped.Contains(i.ReadOn)) is not { } item)
            return (TrackState.SiteStopped, null);
        var round = rounds?.GetValueOrDefault(item.ReadOn);
        var page = round?.Looks.GetValueOrDefault(item.Id);
        if (page?.GoneSince is not null)
            return (TrackState.PageGone, page.On);
        if (item.StateOf(today) is ShopState.Gone or ShopState.Ended)
            return page?.On is { } again ? (TrackState.Waiting, again) : (TrackState.NotInOffers, null); // its own page can say more than the list
        var next = page?.On ?? (round?.Days is { } days ? item.SeenOn.AddDays(days) : null);
        return item.SeenOn == today ? (TrackState.ReadToday, next)
            : page?.On is null && (item.ReadOn == SourceCodes.Biblusi || next < today.AddDays(-1)) // it was not in its list when its turn came
            ? (page is { NotAllowed: true } ? TrackState.NotAllowed : TrackState.OnlyInLists, null)
            : (TrackState.Waiting, next < today ? today : next);
    }
}
