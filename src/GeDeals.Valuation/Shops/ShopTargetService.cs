using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Shops;

/// <summary>"Tell me when" (docs/TECHNICAL_SHOPS.md, section 10). The rule is for the line, not for one thing at one shop.</summary>
internal sealed class ShopTargetService(AppDbContext db, AlertDispatcher dispatcher, TimeProvider clock) : IShopTargetService
{
    private const string Fall = "fall", Look = "look", Month = "month";
    /// <summary>Less is no news: a shop that changes one tetri would send a message each day.</summary>
    private const decimal FallPart = 0.01m, FallGel = 0.05m;

    public async Task EvaluateAsync(CancellationToken ct)
    {
        var (now, today) = (clock.GetUtcNow(), TbilisiTime.Today(clock));
        var alerts = new List<Alert>();
        foreach (var target in await db.ShopTargets.Where(t => t.Active).OrderBy(t => t.Id).ToListAsync(ct))
        {
            var rows = await ShopFit.RowsAsync(db, target, today, ct);
            var fit = ShopFit.Of(target, rows);
            var told = target.AnyFall ? HasFallen(target, fit, today)
                : fit.Reached && fit.Best is { } best && (!target.Reached || best.Price < target.Told.MaxBy(t => t.At)?.Price) && !await IsSameOfferAsync(target, best, ct);
            target.Reached = fit.Reached;
            target.StartPrice ??= fit.Best?.Price;
            if (told)
            {
                var (item, price) = fit.Best!.Value;
                var was = target.PerUnit ? null : target.Told.MaxBy(t => t.At)?.Price ?? target.StartPrice; // a price per unit is no price of the thing
                Remember(target, item, price, now);
                var name = ShopNames.Display(item.Product!, item.Title);
                var alert = New(target, target.AnyFall ? Fall : null, item, AlertTexts.ShopPrice(name, item));
                alert.PhoneText = PhoneText.MyList(name, item, was, now);
                alerts.Add(alert);
            }
            if (await ReminderAsync(target, rows, today, ct) is { } reminder)
                alerts.Add(reminder);
        }
        var limit = (await db.Settings.AsNoTracking().SingleAsync(ct)).Data.TelegramMaxPerRun;
        await dispatcher.SaveAndSendAsync(alerts, limit, ct);
    }

    public async Task StartAsync(ShopTarget target, CancellationToken ct)
    {
        var rows = await ShopFit.RowsAsync(db, target, TbilisiTime.Today(clock), ct);
        var fit = ShopFit.Of(target, rows);
        (target.Reached, target.Told) = (fit.Reached, []);
        var now = fit.Best?.Price ?? ShopFit.OfCustomer(target, rows)?.Price;
        if (target is { Id: > 0, StartPrice: null, ProductId: { } product } && rows is [var row])
        {
            // Another shop or measure was chosen. It begins with the first day that we know of this choice. Which sizes were there on earlier days nobody knows.
            var first = target.SizeName is not null && target.ShopCode is null ? null
                : TrackHistory.Of(target, row, await db.ShopPrices.AsNoTracking().Where(p => p.Item!.ProductId == product).OrderBy(p => p.FirstSeenAt).ThenBy(p => p.Id).ToListAsync(ct)).Points.FirstOrDefault();
            target.StartPrice = first?.Price ?? now;
            var began = first?.Day ?? TbilisiTime.Today(clock);
            if (target.StartPrice is not null && began > TbilisiTime.DayOf(target.CreatedAt))
                target.CreatedAt = TbilisiTime.StartOfDayUtc(began);
        }
        target.StartPrice ??= now;
        if ((fit.Reached || target.AnyFall) && fit.Best is { } best)
            Remember(target, best.Item, best.Price, clock.GetUtcNow());
    }

    private Alert New(ShopTarget target, string? code, ShopItem? item, string text) => new()
    {
        Kind = AlertKind.ShopPrice, Code = code, ShopTargetId = target.Id, ShopItemId = item?.Id, CreatedAt = clock.GetUtcNow(), Text = text,
    };

    /// <summary>Below everything that it cost since it began, as far as it was told. At most once a day.</summary>
    private static bool HasFallen(ShopTarget target, ShopFit fit, DateOnly today)
    {
        if (fit.Best is not { } best)
            return false;
        if (target.StartPrice is null && target.Told.Count == 0)
            return true; // there was no price yet
        var lowest = target.Told.Select(t => t.Price).Append(target.StartPrice ?? decimal.MaxValue).Min();
        return lowest - best.Price >= Math.Max(FallPart * lowest, FallGel) && !target.Told.Exists(t => TbilisiTime.DayOf(t.At) == today && t.At > target.CreatedAt);
    }

    /// <summary>"Look again" once for each look, and "in August" once in that month.</summary>
    private async Task<Alert?> ReminderAsync(ShopTarget target, List<ShopRow> rows, DateOnly today, CancellationToken ct)
    {
        Task<bool> ToldAsync(string code, DateTimeOffset since) => db.Alerts.AnyAsync(a => a.ShopTargetId == target.Id && a.Code == code && a.CreatedAt >= since, ct);
        var items = target.ProductId is null ? [] : rows.SelectMany(r => r.Items).Where(i => target.ShopCode is null || i.ShopCode == target.ShopCode).ToList();
        if (TrackHistory.LookOn(target, items) <= today && items.MaxBy(i => i.SeenAt) is { } seen && !await ToldAsync(Look, seen.SeenAt))
        {
            var alert = New(target, Look, seen, AlertTexts.LookAgain(ShopNames.Display(seen.Product!, seen.Title), seen));
            alert.PhoneText = PhoneText.LookAgain(ShopNames.Display(seen.Product!, seen.Title), seen, clock.GetUtcNow());
            return alert;
        }
        var first = new DateOnly(today.Year, today.Month, 1);
        if (target.RemindMonth == today.Month && TbilisiTime.DayOf(target.CreatedAt) < first && !await ToldAsync(Month, TbilisiTime.StartOfDayUtc(first)))
            return New(target, Month, null, AlertTexts.Remind(rows is [var row] && target.ProductId is not null ? ShopNames.Display(row.Product, row.Items[0].Title) : ShopKinds.Get(target.KindCode ?? ShopKinds.Other).Name, today));
        return null;
    }

    /// <summary>It was told, and did not cost more since then. So a site that could not be read for some days brings nothing new.</summary>
    private async Task<bool> IsSameOfferAsync(ShopTarget target, (ShopItem Item, decimal Price) best, CancellationToken ct) =>
        target.Told.Find(t => t.ItemId == best.Item.Id && t.Price == best.Price) is { } told
        && !await db.ShopPrices.AnyAsync(p => p.ItemId == best.Item.Id && p.Price > best.Item.Price && p.LastSeenAt > told.At, ct);

    private static void Remember(ShopTarget target, ShopItem item, decimal price, DateTimeOffset now) =>
        target.Told = [.. target.Told.Where(t => t.ItemId != item.Id), new(item.Id, price, now)];
}

/// <summary>What fits a line of "My list" now.</summary>
/// <param name="Best">The cheapest. With a good price: the cheapest of the good ones, or of all when there is none.</param>
/// <param name="Price">In the measure of the line: each, or per unit.</param>
internal readonly record struct ShopFit(List<ShopItem> Items, (ShopItem Item, decimal Price)? Best, bool Reached)
{
    private const int MostRows = 2000;

    /// <summary>The products of a line, with all their prices. Of a whole kind those that can be the answer come first: the good or the cheap ones that can be bought today.</summary>
    public static async Task<List<ShopRow>> RowsAsync(AppDbContext db, ShopTarget target, DateOnly today, CancellationToken ct, int most = MostRows)
    {
        if (target.ProductId is { } id)
            return await ShopRow.LoadAsync(db, p => p.Id == id, today, ct);
        var kinds = ShopKinds.WithDescendants(target.KindCode!).ToList();
        var (amount, unit, whom) = (target.SizeAmount, target.SizeUnit, target.ForWhom);
        var sql = new FindSql();
        var where = FindSql.And([sql.AnyOf("kind_code", kinds), $"condition = '{ShopCondition.New}'", amount is null ? null : sql.Overlaps("sizes", [ShopSize.Text(amount.Value, unit!)]),
            whom is null ? null : FindService.ForSql(whom.Value), target.ShopCode is null ? null : sql.Overlaps("shops", [target.ShopCode])]);
        if (target.Brand is not null)
            where = FindSql.And([where, sql.AnyOf("brand", (await sql.ReadAsync(db, $"select distinct brand from finds where {where} and brand is not null", r => r.GetString(0), ct)).Where(b => ShopBrands.Same(target.Brand)(b)))]);
        var ids = await sql.ProductsAsync(db, where, $"({sql.Current(today)}) desc, {(target.GoodPrice ? "rank, " : target.PerUnit ? "unit_price nulls last, " : "")}price, id", most, ct);
        var rows = await ShopRow.LoadAsync(db, p => ids.Contains(p.Id) && (amount == null || (p.SizeAmount == amount && p.SizeUnit == unit))
            && (whom == null || p.ForWhom == whom || (whom != ShopAudience.Children && p.ForWhom == ShopAudience.Unisex)), today, ct);
        return rows;
    }

    /// <summary>What the customer typed or saved says nothing about "reached": they know it. But it is the price of a product that nobody reads.</summary>
    public static ShopItem? OfCustomer(ShopTarget target, IReadOnlyList<ShopRow> rows) =>
        target is { ProductId: not null, PerUnit: false } && rows is [var row] && TrackHistory.OnlyCustomer(row.Items) && row.Best(i => target.ShopCode is null || i.ShopCode == target.ShopCode) is { } item
            && item.StateOf(row.Today) == ShopState.Current ? item : null;

    /// <param name="rows">Of <see cref="RowsAsync"/>.</param>
    public static ShopFit Of(ShopTarget target, IReadOnlyList<ShopRow> rows)
    {
        var kind = ShopKinds.Get(target.KindCode ?? rows.FirstOrDefault()?.Product.KindCode ?? ShopKinds.Other);
        // Without the saved ones first: a saved price would hide what was read about the same shop.
        var items = rows.SelectMany(r => ShopVerdicts.OnePerShop(r.Items.FindAll(i => i.ReadOn != ShopItem.Saved), i => i, ShopRow.IsOwnSite, r.Today)).Where(i =>
            // For one product only its price per unit is wrong, not its price.
            // A whole kind means new goods. Those that are used are followed one by one.
            (target.ProductId is not null || (i.Compares && i.Shop!.Evidence && i.Condition == ShopCondition.New))
            // Far from its kind it may be another thing or a wrong price, until the customer says it is right (docs/PLAN_0.10.md, section 5.2).
            && (!i.CheckSize || (target.ProductId is not null && !target.PerUnit)) && !i.IsFarFromKind && (target.ShopCode is null || i.ShopCode == target.ShopCode)
            && (target.SizeName is not { } size || i.Sizes.Any(s => s.InStock == true && s.Name.Equals(size, StringComparison.OrdinalIgnoreCase)))).ToList();
        var each = target.ProductId is not null && items.Select(i => i.PriceFor).Distinct().ToList() is [var only] ? only
            : kind.ByWeight == true ? PriceFor.Kg : PriceFor.Piece;
        // What is no litre has no price per litre, and is never compared with one.
        var measured = target.GoodPrice ? items : items.FindAll(i => target.PerUnit ? i.UnitPrice is not null && i.Unit == kind.Unit : i.PriceFor == each);
        decimal Price(ShopItem i) => target.PerUnit ? i.UnitPrice!.Value : i.Price;

        var good = target.GoodPrice ? measured.FindAll(i => i.Verdict == ShopVerdict.GoodPrice) : [];
        // Two with the same price: the one that was told already, so that nothing is told twice.
        var best = (good.Count > 0 ? good : measured).OrderBy(Price).ThenByDescending(i => target.Told.Exists(t => t.ItemId == i.Id && t.Price == Price(i))).ThenBy(i => i.Id).FirstOrDefault();
        return new(measured, best is null ? null : (best, Price(best)), best is not null && (target.GoodPrice ? good.Count > 0 : Price(best) <= target.Amount));
    }
}
