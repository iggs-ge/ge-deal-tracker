using System.Globalization;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Shops;

/// <summary>The cheapest daily price of a product at shops since its first own price (<see cref="TrackHistory"/>: a point where it changes, and the last known day).</summary>
/// <param name="RecentLooks">How often an item of it was read in the last 14 days, the most of one item.</param>
internal sealed record ShopDays(IReadOnlyList<ShopPointDto> Points, int RecentLooks)
{
    public static readonly ShopDays None = new([], 0);

    /// <summary>The price of the last point on or before that day. Null before the first.</summary>
    public decimal? On(DateOnly day) => Points.LastOrDefault(p => p.Day <= day)?.Price;

    public DateOnly? First => Points.Count == 0 ? null : Points[0].Day;

    /// <summary>The cheapest daily price of every day from first to last.</summary>
    public IEnumerable<decimal> Between(DateOnly first, DateOnly last) =>
        Points.Where(p => p.Day > first && p.Day <= last).Select(p => (decimal?)p.Price).Prepend(On(first)).OfType<decimal>();
}

/// <summary>"Hold or sell" (docs/PLAN_0.9.md, section 6): facts with their day for each purchase with pieces left. No line says "sell now" or "hold".</summary>
internal static class FlipHold
{
    public const string BreakEvenCode = "breakEven", SellByCode = "sellBy";
    /// <summary>The numbers of 0.8 for our own history (ResellIdeas).</summary>
    private const int Window = 14, FewestLooks = 3;
    private const decimal Move = 0.03m;

    /// <returns>Null for a plan and for what is sold. <see cref="FlipHoldDto.Order"/> is 0 until <see cref="Ranked"/>.</returns>
    public static FlipHoldDto? Of(Flip x, DateOnly today, ShopNowDto? shopNow, ShopDays days)
    {
        var left = FlipResults.PiecesLeft(x);
        if (x.Planned || left <= 0)
            return null;
        var tiedUp = FlipResults.TiedUp(x);
        var bought = days.On(x.BoughtAt) ?? MarketMath.Round(x.BuyPriceGel / x.Pieces);
        var line = Math.Min(ResaleMath.BreakEven(x.Pieces, tiedUp, x.SellingFeePct), bought);
        var now = days.On(today);
        var ago = days.On(today.AddDays(-Window));
        var known = days.First is { } first && first <= today.AddDays(-Window) && days.RecentLooks >= FewestLooks && ago is not null && now is not null;
        var direction = known ? DirectionOf(ago!.Value, now!.Value) : HoldDirection.TooEarly;
        DateOnly? judgeOn = !known && days.First?.AddDays(Window) is { } on && on > today ? on : null;
        return new(
            bought, line, shopNow?.Price < line,
            now < bought && days.Between(x.BoughtAt, today.AddDays(-1)).All(p => now <= p),
            direction, known ? ago : null, now, judgeOn,
            x.SellBy?.DayNumber - today.DayNumber, today.DayNumber - x.BoughtAt.DayNumber, MarketMath.Round(tiedUp * left / x.Pieces), 0);
    }

    public static HoldDirection DirectionOf(decimal from, decimal to) =>
        from <= 0 ? HoldDirection.TooEarly : (to - from) / from >= Move ? HoldDirection.Rising : (to - from) / from <= -Move ? HoldDirection.Falling : HoldDirection.Steady;

    /// <summary>Past the day he gave; shops below the line; falling; fewest days left; the longest held.</summary>
    public static Dictionary<int, FlipHoldDto> Ranked(IEnumerable<(int Id, FlipHoldDto Hold)> holds) =>
        holds.OrderByDescending(h => h.Hold.DaysLeft < 0).ThenByDescending(h => h.Hold.BelowLine).ThenByDescending(h => h.Hold.Direction == HoldDirection.Falling)
            .ThenBy(h => h.Hold.DaysLeft ?? int.MaxValue).ThenByDescending(h => h.Hold.DaysHeld).ThenBy(h => h.Id)
            .Select((h, i) => (h.Id, Hold: h.Hold with { Order = i + 1 })).ToDictionary(h => h.Id, h => h.Hold);

    /// <summary>Of each product: its daily cheapest price since the first own price, and its looks in the last 14 days.</summary>
    public static async Task<IReadOnlyDictionary<long, ShopDays>> DaysAsync(AppDbContext db, IReadOnlyCollection<long> productIds, DateOnly today, CancellationToken ct)
    {
        if (productIds.Count == 0)
            return new Dictionary<long, ShopDays>();
        var rows = await ShopRow.LoadAsync(db, p => productIds.Contains(p.Id), today, ct);
        var periods = (await db.ShopPrices.AsNoTracking().Where(p => productIds.Contains(p.Item!.ProductId)).OrderBy(p => p.FirstSeenAt).ThenBy(p => p.Id).ToListAsync(ct))
            .ToLookup(p => p.ItemId);
        var recent = TbilisiTime.StartOfDayUtc(today.AddDays(-Window));
        return rows.ToDictionary(r => r.Product.Id, r =>
        {
            // The same shops as "Shops now" (ResellService.ShopsNowAsync with evidence).
            var own = r.Items.Where(i => i.Verdict != ShopVerdict.CheckFirst && i.Shop is { Evidence: true, PrivateUse: false }).SelectMany(i => periods[i.Id]).OrderBy(p => p.FirstSeenAt).ThenBy(p => p.Id).ToList();
            var all = TrackHistory.Of(new ShopTarget { ProductId = r.Product.Id }, r, own, known: true);
            return new ShopDays(all.Points, TrackHistory.Of(new ShopTarget { ProductId = r.Product.Id, CreatedAt = recent }, r, own).DaysSeen);
        });
    }

    /// <param name="last">The last message breakEven of this purchase.</param>
    public static Alert? BreakEven(Flip x, FlipHoldDto hold, ShopNowDto? shopNow, ShopDays days, DateOnly today, Alert? last)
    {
        if (!hold.BelowLine || shopNow is null)
            return null;
        if (last is not null)
        {
            var told = TbilisiTime.DayOf(last.CreatedAt);
            // Again only after a day at or above the line.
            if (told >= today || !Enumerable.Range(1, Math.Max(0, today.DayNumber - told.DayNumber - 1)).Any(n => days.On(told.AddDays(n)) >= hold.Line))
                return null;
        }
        var breakEven = ResaleMath.BreakEven(x.Pieces, FlipResults.TiedUp(x), x.SellingFeePct);
        return New(x, BreakEvenCode, $"Shops now ask {Lari(shopNow.Price)}, less than your break-even {Lari(breakEven)} and less than on the day you bought ({Lari(hold.BoughtDayPrice)}). {FlipResults.PiecesLeft(x)} left.");
    }

    /// <param name="told">A message sellBy of this purchase was made already.</param>
    public static Alert? SellBy(Flip x, FlipHoldDto hold, bool told) =>
        told || hold.DaysLeft >= 0 || x.SellBy is not { } day ? null
            : New(x, SellByCode, $"The day you gave was {day.ToString("d MMMM", CultureInfo.InvariantCulture)}. {FlipResults.PiecesLeft(x)} left, {Lari(hold.TiedUpLeft)} tied up for {hold.DaysHeld} {(hold.DaysHeld == 1 ? "day" : "days")}.");

    private static Alert New(Flip x, string code, string text) => new() { Kind = AlertKind.ShopPrice, Code = code, FlipId = x.Id, Text = $"{x.Title}\n{text}" };

    private static string Lari(decimal value) => value.ToString(value == decimal.Truncate(value) ? "#,0" : "#,0.00", CultureInfo.InvariantCulture) + " GEL";
}

/// <summary>My plans and purchases with the facts of "Hold or sell", and its messages.</summary>
internal sealed class FlipService(AppDbContext db, AlertDispatcher dispatcher, TimeProvider clock) : IFlipService
{
    private DateOnly Today => TbilisiTime.Today(clock);

    public async Task<FlipsDto> ListAsync(CancellationToken ct)
    {
        var flips = await db.Flips.AsNoTracking().ToListAsync(ct);
        var (now, days) = await PricesAsync(db, Today, flips, ct);
        var products = flips.Select(f => f.ShopProductId).OfType<long>().Distinct().ToList();
        var secondHands = await new ResellService(db, clock).SecondHandsAsync(products, ct);
        return FlipResults.ToDto(flips, Today, now, secondHands, Holds(Today, flips, now, days));
    }

    public async Task<FlipDto?> OneAsync(int id, CancellationToken ct) => (await ListAsync(ct)).Items.SingleOrDefault(x => x.Id == id);

    public async Task TellAsync(CancellationToken ct)
    {
        var flips = await db.Flips.AsNoTracking().Where(f => !f.Planned).ToListAsync(ct);
        flips.RemoveAll(f => FlipResults.PiecesLeft(f) <= 0);
        if (flips.Count == 0)
            return;
        var (now, days) = await PricesAsync(db, Today, flips, ct);
        var ids = flips.ConvertAll(f => (int?)f.Id);
        var told = (await db.Alerts.AsNoTracking().Where(a => ids.Contains(a.FlipId) && (a.Code == FlipHold.BreakEvenCode || a.Code == FlipHold.SellByCode)).ToListAsync(ct))
            .ToLookup(a => (a.FlipId!.Value, a.Code));
        var alerts = new List<Alert>();
        foreach (var flip in flips.OrderBy(f => f.Id))
        {
            var (shopNow, shopDays) = Of(flip, now, days);
            if (FlipHold.Of(flip, Today, shopNow, shopDays) is not { } hold)
                continue;
            if (flip.ShopProductId is not null
                && FlipHold.BreakEven(flip, hold, shopNow, shopDays, Today, told[(flip.Id, FlipHold.BreakEvenCode)].MaxBy(a => a.CreatedAt)) is { } breakEven)
            {
                breakEven.PhoneText = PhoneText.HoldBelow(flip.Title, shopNow!.Price, shopNow.SeenOn, Today);
                alerts.Add(breakEven);
            }
            if (FlipHold.SellBy(flip, hold, told[(flip.Id, FlipHold.SellByCode)].Any()) is { } sellBy)
            {
                sellBy.PhoneText = PhoneText.HoldPastDay(flip.Title);
                alerts.Add(sellBy);
            }
        }
        if (alerts.Count == 0)
            return;
        foreach (var alert in alerts)
            alert.CreatedAt = clock.GetUtcNow();
        var limit = (await db.Settings.AsNoTracking().SingleAsync(ct)).Data.TelegramMaxPerRun;
        await dispatcher.SaveAndSendAsync(alerts, limit, ct);
    }

    /// <summary>The block "To sell" of Home: purchases with pieces left, in the order of "Hold or sell".</summary>
    internal static async Task<List<FlipDto>> ToSellAsync(AppDbContext db, DateOnly today, CancellationToken ct)
    {
        var flips = await db.Flips.AsNoTracking().Where(f => !f.Planned).ToListAsync(ct);
        flips.RemoveAll(f => FlipResults.PiecesLeft(f) <= 0);
        var (now, days) = await PricesAsync(db, today, flips, ct);
        return [.. FlipResults.ToDto(flips, today, now, holds: Holds(today, flips, now, days)).Items.OrderBy(x => x.Hold!.Order)];
    }

    private static async Task<(IReadOnlyDictionary<long, ShopNowDto> Now, IReadOnlyDictionary<long, ShopDays> Days)> PricesAsync(
        AppDbContext db, DateOnly today, IReadOnlyCollection<Flip> flips, CancellationToken ct)
    {
        var products = flips.Where(f => !f.Planned && FlipResults.PiecesLeft(f) > 0).Select(f => f.ShopProductId).OfType<long>().Distinct().ToList();
        var all = flips.Select(f => f.ShopProductId).OfType<long>().Distinct().ToList();
        return (await ResellService.ShopsNowAsync(db, all, today, ct, evidence: true), await FlipHold.DaysAsync(db, products, today, ct));
    }

    private static (ShopNowDto? Now, ShopDays Days) Of(Flip flip, IReadOnlyDictionary<long, ShopNowDto> now, IReadOnlyDictionary<long, ShopDays> days) =>
        flip.ShopProductId is { } id ? (now.GetValueOrDefault(id), days.GetValueOrDefault(id) ?? ShopDays.None) : (null, ShopDays.None);

    private static Dictionary<int, FlipHoldDto> Holds(DateOnly today, IEnumerable<Flip> flips, IReadOnlyDictionary<long, ShopNowDto> now, IReadOnlyDictionary<long, ShopDays> days) =>
        FlipHold.Ranked(flips.Select(f => (f.Id, Hold: Of(f, now, days) is var (shopNow, shopDays) ? FlipHold.Of(f, today, shopNow, shopDays) : null))
            .Where(h => h.Hold is not null).Select(h => (h.Id, h.Hold!)));
}
