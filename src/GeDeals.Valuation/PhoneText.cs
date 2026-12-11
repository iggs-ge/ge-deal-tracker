using System.Globalization;
using GeDeals.Core.Catalog;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Valuation;

/// <summary>
/// The texts that go to the phone (docs/PLAN_0.13.md, section 7.1), apart from the texts in the app. Plain text. Only what he chose: never seller data,
/// his buying prices, break-even, money totals, profit, receipts or keys. Every price says when it was seen. Links go to the shop's page; the app's own
/// address works only on this PC, so a message says "on your PC" instead.
/// </summary>
internal static class PhoneText
{
    private static readonly CultureInfo En = CultureInfo.InvariantCulture;

    public static string Lari(decimal value) => value.ToString(value == decimal.Truncate(value) ? "#,0" : "#,0.00", En) + " ₾";

    /// <summary>"seen 2 h ago".</summary>
    public static string Seen(DateTimeOffset seen, DateTimeOffset now)
    {
        var ago = now - seen;
        return ago < TimeSpan.FromMinutes(1) ? "seen just now"
            : ago < TimeSpan.FromHours(1) ? $"seen {(int)ago.TotalMinutes} min ago"
            : ago < TimeSpan.FromDays(1) ? $"seen {(int)ago.TotalHours} h ago"
            : (int)ago.TotalDays is var days && days == 1 ? "seen 1 day ago" : $"seen {(int)ago.TotalDays} days ago";
    }

    /// <summary>"seen today", for a price known by its day only.</summary>
    public static string SeenOn(DateOnly day, DateOnly today) => (today.DayNumber - day.DayNumber) switch
    {
        <= 0 => "seen today",
        1 => "seen yesterday",
        var days => $"seen {days} days ago",
    };

    private static string Link(string? url) => url is { Length: > 0 } ? " " + url : "";

    /// <summary>A line of My list: "TV Samsung 55": 1,299 ₾ at Zoommer (was 1,449 ₾), seen 2 h ago. https://…"</summary>
    /// <param name="item">With its shop.</param>
    /// <param name="was">The price told before, or the price when the line began.</param>
    public static string MyList(string name, ShopItem item, decimal? was, DateTimeOffset now) =>
        $"{name}: {Lari(item.Price)} at {item.Shop!.Name}{(was is { } before && before != item.Price ? $" (was {Lari(before)})" : "")}, {Seen(item.SeenAt, now)}.{Link(item.Url)}";

    /// <param name="item">With its shop.</param>
    public static string LookAgain(string name, ShopItem item, DateTimeOffset now) =>
        $"Please look again: {name}, {Lari(item.Price)} at {item.Shop!.Name}, {Seen(item.SeenAt, now)}. The app cannot read this price.{Link(item.Url)}";

    /// <summary>A drop of a saved search: "Nike Air 189 ₾ at Megasport (was 229 ₾), seen 3 h ago. https://…"</summary>
    public static string Drop(string name, decimal price, decimal was, string shop, DateTimeOffset seen, string? url, DateTimeOffset now) =>
        $"{name} {Lari(price)} at {shop} (was {Lari(was)}), {Seen(seen, now)}.{Link(url)}";

    /// <summary>A new chance: the price to buy, where, when seen, and what it is compared with. Not his budget, not what is left over.</summary>
    public static string Chance(string name, decimal price, string shop, DateTimeOffset? seen, string compared, string? url, DateTimeOffset now) =>
        $"Good price: {name} {Lari(price)} at {shop}{(seen is { } at ? ", " + Seen(at, now) : "")}. {compared}{Link(url)}";

    /// <summary>A second-hand deal: what and where, never the most to pay or what stays with him.</summary>
    public static string Deal(Listing x, DateTimeOffset now) =>
        $"{(x.Valuation?.Verdict == Verdict.Buy ? "Good deal" : "Cheap, check it first")}: {ListingName.Of(x)}, {Lari(x.PriceGel ?? 0)}, {Seen(x.LastSeen, now)}.{Link(x.Url)}";

    /// <summary>"Your brief of 11 Dec is ready: 3 chances, 2 purchases need you. Open it on your PC."</summary>
    public static string Brief(DateOnly day, int chances, int holdings) =>
        $"Your brief of {day.ToString("d MMM", En)} is ready: {chances} {(chances == 1 ? "chance" : "chances")}, {holdings} {(holdings == 1 ? "purchase needs" : "purchases need")} you. Open it on your PC.";

    /// <summary>Shops below what he needs: their price and its age, never his break-even or buying price.</summary>
    public static string HoldBelow(string title, decimal shopPrice, DateOnly seenOn, DateOnly today) =>
        $"Hold or sell: Shops now ask {Lari(shopPrice)} for {title} ({SeenOn(seenOn, today)}), below what you need. Your numbers are in the app.";

    public static string HoldPastDay(string title) => $"Hold or sell: the day you gave for {title} has passed. Your numbers are in the app.";

    /// <summary>The daily line: "3 sites stopped since yesterday: Mydepo, … Open Data health on your PC."</summary>
    public static string Sites(IReadOnlyList<string> names) =>
        $"{names.Count} {(names.Count == 1 ? "site" : "sites")} stopped since yesterday: {string.Join(", ", names)}. Open Data health on your PC.";
}
