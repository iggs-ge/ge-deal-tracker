using System.Globalization;
using GeDeals.Core.Catalog;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;

namespace GeDeals.Valuation;

/// <summary>Telegram messages in plain English. They say "good deal" only for what is proven, and no profit without costs.</summary>
internal static class AlertTexts
{
    public static string Deal(string targetName, Listing x, IReadOnlyList<Reason> reasons)
    {
        var v = x.Valuation;
        var name = ListingName.Of(x);
        var lines = new List<string>();

        if (v?.Verdict == Verdict.Buy)
            lines.Add("Good deal");
        else if (v?.Verdict == Verdict.CheckFirst)
            lines.Add("Cheap, check it first" + (Doubt(x) is { } doubt ? ": " + doubt : ""));
        lines.Add(name);
        if (v?.BelowMarketPct > 0)
            lines.Add($"{Number(v.BelowMarketPct)}% below {v.Comparables} similar ones, which ask {Range(v)}");
        lines.AddRange(reasons.Where(r => r.Signal is not (RuleSignal.GoodDeal or RuleSignal.BelowMarketPct or RuleSignal.BelowM2MedianPct)).Select(r => r.Text).Distinct());
        lines.Add(string.Join(" · ", new[] { "Price: " + Gel(x.PriceGel), SearchText.Romanize(x.City) }.Where(t => t != "")));
        if (v?.MaxBuyGel is not null)
        {
            var most = $"do not pay more than {Gel(v.MaxBuyGel)}" + (v.FirstOfferGel is null ? "" : $", first offer {Gel(v.FirstOfferGel)}");
            var mixed = v.Warnings.Contains(WarningCode.MixedBuildings);
            lines.Add(v.Warnings.Contains(WarningCode.WheelNotSaid) ? "Only if the wheel is on the left: " + most
                : v.Verdict == Verdict.Skip ? "To sell it again, " + most
                : mixed && x.Attributes.PropertyType == "land" ? "If the same may be built there: " + most
                : mixed ? "If it is in the same condition as the others: " + most + ". Take off what the repair costs"
                : "D" + most[1..]);
        }
        if (v?.NetProfitGel is not null)
            lines.Add($"About {Gel(v.NetProfitGel)} stays with you after your costs");
        lines.Add("Watch list: " + targetName);
        if (name != x.Title)
            lines.Add("Title on the site: " + x.Title);
        lines.Add(x.Url);
        return string.Join('\n', lines);
    }

    /// <param name="item">With its shop.</param>
    public static string ShopPrice(string name, ShopItem item)
    {
        var shop = item.Shop!.Name;
        var lines = new List<string>();
        if (item.Verdict == ShopVerdict.GoodPrice)
            lines.Add("Good price");
        else if (item.Verdict == ShopVerdict.CheckFirst)
            lines.Add("Check it first: is it the same thing and the same size?");
        lines.Add(name);
        lines.Add($"{Lari(item.Price)}{item.PriceFor switch { PriceFor.Kg => " for 1 kg", PriceFor.Litre => " for 1 l", PriceFor.M2 => " for 1 m²", PriceFor.Set => " for a set", _ => "" }}"
            + (item.OfferUntil is { } until ? $", until {until.ToString("d MMMM", CultureInfo.InvariantCulture)}" : ""));
        if (item is { PriceFor: PriceFor.Piece, UnitPrice: { } unitPrice })
            lines.Add($"{Lari(unitPrice)} per {item.Unit switch { ShopSize.Litre => "litre", ShopSize.Kilo => "kilo", ShopSize.M2 => "m²", _ => "piece" }}");
        lines.Add(item.Place switch
        {
            ShopPlace.OnlineOnly => $"{shop}, online only",
            ShopPlace.BranchOnly => $"{shop}, only in a branch",
            ShopPlace.ChainOffer => $"{shop}. Offer of the chain, read on ekalata.gov.ge. Not every branch may have it",
            ShopPlace.SeenOnPricechek => $"At {shop}, seen on pricechek.ge",
            _ => $"{shop}, online price",
        });
        lines.Add("Title on the site: " + item.Title);
        if (item.Url is not null)
            lines.Add(item.Url);
        return string.Join('\n', lines);
    }

    public static string LookAgain(string name, ShopItem item) => string.Join('\n', new[]
    {
        "Please look again", name, $"{Lari(item.Price)} at {item.Shop!.Name} on {item.SeenOn.ToString("d MMMM", CultureInfo.InvariantCulture)}. The app cannot read this price.", item.Url,
    }.OfType<string>());

    public static string Remind(string name, DateOnly today) => $"You wanted to look in {today.ToString("MMMM", CultureInfo.InvariantCulture)}\n{name}";

    private static string Lari(decimal value) => value.ToString(value == decimal.Truncate(value) ? "#,0" : "#,0.00", CultureInfo.InvariantCulture) + " GEL";

    /// <summary>The first thing to find out.</summary>
    private static string? Doubt(Listing x)
    {
        var warnings = x.Valuation!.Warnings;
        return warnings.Contains(WarningCode.SuspiciousPrice) ? "the price is suspiciously low"
            : warnings.Contains(WarningCode.MixedBuildings) ? x.Attributes.PropertyType switch
            {
                "land" => "we do not know what may be built there",
                "commercial" or "hotel" => "we do not know in what state it is",
                _ => "we do not know the condition of the building",
            }
            : warnings.Contains(WarningCode.AlikeByTitle) ? "similar ones were found only by their titles"
            : warnings.Contains(WarningCode.WheelNotSaid) ? "we do not know on which side the wheel is. Cars with the wheel on the right cost less"
            : warnings.Contains(WarningCode.DetailNotSaid) ? "the listing does not say a detail that decides the price"
            : warnings.Contains(WarningCode.UnknownMileage) ? "we do not know the mileage"
            : warnings.Contains(WarningCode.OldAd) ? "it has been for sale for a long time"
            : warnings.Contains(WarningCode.MaybeGone) ? "we have not seen it for some days"
            : null;
    }

    private static string Range(ListingValuation v) =>
        (v.MarketLowGel == v.MarketHighGel ? "" : v.MarketLowGel?.ToString("#,0", CultureInfo.InvariantCulture) + "-") + Gel(v.MarketHighGel);

    private static string Gel(decimal? value) => RuleSignals.Gel(value);

    private static string? Number(decimal? value) => value?.ToString("0.#", CultureInfo.InvariantCulture);

    /// <param name="site">As the customer knows it: "ss.ge".</param>
    /// <param name="detail">A short technical text without personal data, as in collection_runs.</param>
    public static string Health(string site, string code, string? detail) => code switch
    {
        "refused" => $"{site} refused to answer. {Stopped}",
        "rateLimited" => $"{site} said that we read too much. {Stopped}",
        "forbidden" => $"The rules of {site} for programs (robots.txt) do not allow our reading any more. {Stopped}",
        "empty" => $"{site} gave no listings. It may have changed.",
        _ => $"{site} could not be read several times. {detail}".TrimEnd(),
    };

    private const string Stopped = "We stopped reading it. To go on, press \"Continue reading\" in Settings, Sites.";
}
