using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Shops;

/// <summary>
/// Price drops of saved searches (docs/PLAN_0.13.md, section 7.2). After each run of the job Changes, the new drops (like for like, never "check first")
/// are matched to each saved search whose path is a list of shop goods: its filters become the query of /shops/prices, narrowed to the products of the new
/// drops, so one query per search per run. One alert per search, at most 3 drops listed, cheapest first. Only while "Price drops" is switched on, only
/// drops written after it was, and not a drop already sent for a line of My list that day.
/// </summary>
internal sealed class SavedSearchDrops(AppDbContext db, IShopViewService view, AlertDispatcher dispatcher, TimeProvider clock) : ISavedSearchDrops
{
    public const int MostListed = 3;
    private const int MostPages = 10;

    public async Task<int> TellAsync(long afterId, CancellationToken ct)
    {
        var row = await db.Settings.AsNoTracking().SingleAsync(ct);
        var phone = row.Data.Phone;
        if (!phone.Kinds.Contains(PhoneKind.Drops) || phone.OnSince is not { } since)
            return 0;
        var searches = row.Shops.SavedSearches.Select(s => (Search: s, Query: QueryOf(s.Path))).Where(s => s.Query is not null).ToList();
        if (searches.Count == 0)
            return 0;
        var now = clock.GetUtcNow();
        var drops = await db.PriceChanges.AsNoTracking()
            .Where(c => c.Id > afterId && c.ChangeGel < 0 && !c.CheckFirst && c.WrittenAt >= since && c.Item!.Price == c.NewPrice)
            .Select(c => new Drop(c.ItemId, c.Item!.ProductId, c.Item.Product!.ModelKey, c.Item.ShopCode, c.Item.Shop!.Name, c.Item.Title, c.Item.Url, c.Item.SeenAt, c.OldPrice, c.NewPrice))
            .ToListAsync(ct);
        if (drops.Count == 0)
            return 0;
        // A drop that a line of My list sent today is not sent again.
        var start = TbilisiTime.StartOfDayUtc(TbilisiTime.Today(clock));
        var items = drops.ConvertAll(d => (long?)d.ItemId);
        var sent = (await db.Alerts.AsNoTracking().Where(a => a.ShopTargetId != null && a.Status == AlertStatus.Sent && a.CreatedAt >= start && items.Contains(a.ShopItemId))
            .Select(a => a.ShopItemId!.Value).ToListAsync(ct)).ToHashSet();
        drops.RemoveAll(d => sent.Contains(d.ItemId));
        if (drops.Count == 0)
            return 0;
        var ids = drops.Select(d => d.ProductId).Distinct().ToList();
        var products = await db.ShopProducts.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);

        var alerts = new List<Alert>();
        foreach (var (search, query) in searches)
        {
            var lines = new List<(long Product, string? Model)>();
            var narrowed = query! with { Page = 1, ProductIds = ids };
            for (var page = 1; page <= MostPages; page++)
            {
                var answer = await view.GetPricesAsync(narrowed with { Page = page }, ct);
                lines.AddRange(answer.Lines.Select(l => (l.ProductId, l.ModelKey)));
                if (page * answer.PageSize >= answer.Total)
                    break;
            }
            var shops = query!.Shop?.Split(ShopPriceQuery.Or);
            var found = drops.Where(d => lines.Exists(l => l.Product == d.ProductId || (d.ModelKey is not null && l.Model == d.ModelKey))
                                         && (shops is null || shops.Contains(d.ShopCode)) && (query.Min is null || d.NewPrice >= query.Min) && (query.Max is null || d.NewPrice <= query.Max))
                .OrderBy(d => d.NewPrice).ThenBy(d => d.ItemId).ToList();
            if (found.Count == 0)
                continue;
            var listed = found.Take(MostListed).Select(d =>
                PhoneText.Drop(products.TryGetValue(d.ProductId, out var product) ? ShopNames.Display(product, d.Title) : d.Title, d.NewPrice, d.OldPrice, d.ShopName, d.SeenAt, d.Url, now));
            var more = found.Count - MostListed;
            var text = string.Join('\n', [$"Saved search '{search.Name}':", .. listed, .. more > 0 ? [$"And {more} more in the app."] : Array.Empty<string>()]);
            alerts.Add(new Alert { Kind = AlertKind.ShopPrice, Code = PhoneKinds.SavedSearch, ShopItemId = found[0].ItemId, CreatedAt = now, Text = text });
        }
        if (alerts.Count > 0)
            await dispatcher.SaveAndSendAsync(alerts, row.Data.TelegramMaxPerRun, ct);
        return alerts.Count;
    }

    private static string Unescape(string text) => Uri.UnescapeDataString(text.Replace('+', ' '));

    private sealed record Drop(long ItemId, long ProductId, string? ModelKey, string ShopCode, string ShopName, string Title, string? Url, DateTimeOffset SeenAt, decimal OldPrice, decimal NewPrice);

    /// <summary>A list of shop goods: /shops/find or /shops/kind/{code}, with the filters as the web app sends them. Null: any other list (second-hand, resell, offers),
    /// or one with a condition or a fact chosen.</summary>
    public static ShopPriceQuery? QueryOf(string path)
    {
        var at = path.IndexOf('?');
        var (place, search) = at < 0 ? (path, "") : (path[..at], path[at..]);
        string? kind;
        if (place.TrimEnd('/') == "/shops/find")
            kind = null;
        else if (place.StartsWith("/shops/kind/", StringComparison.Ordinal) && place["/shops/kind/".Length..].Trim('/') is { Length: > 0 } code && !code.Contains('/'))
            kind = Uri.UnescapeDataString(code);
        else
            return null;
        var values = search.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=', 2))
            .GroupBy(p => Unescape(p[0])).ToDictionary(g => g.Key, g => g.First() is [_, var value] ? Unescape(value) : "");
        string? Get(string key) => values.GetValueOrDefault(key)?.Trim() is { Length: > 0 } text ? text : null;
        // The Find page also filters by condition and by facts, which /shops/prices does not know: such a search would send drops outside it.
        if (Get("condition") is not null || values.Keys.Any(k => k.StartsWith("f.", StringComparison.Ordinal)))
            return null;
        kind ??= Get("kind");
        if (kind is not null && ShopKinds.Find(kind) is null)
            return null;
        var q = Get("q");
        decimal? Amount(string key) => decimal.TryParse(Get(key), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var value) && value > 0 ? value : null;
        return new ShopPriceQuery(
            Kind: kind, Q: q, Shop: Get("shop"), Brand: Get("brand"), Size: Get("size") is "any" ? null : Get("size"),
            For: Enum.TryParse<ShopAudience>(Get("for"), true, out var whom) ? whom : null, PriceFor: Enum.TryParse<PriceFor>(Get("priceFor"), true, out var unit) ? unit : null,
            Min: Amount("min"), Max: Amount("max"), Offers: Get("offers") == "1", Mine: kind is null && q is null ? Get("mine") != "0" : null);
    }
}
