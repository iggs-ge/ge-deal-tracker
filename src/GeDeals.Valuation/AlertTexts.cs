using System.Globalization;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Valuation;

/// <summary>Telegram messages in plain Georgian or English. They say "good deal" only for what is proven, and no profit without costs.</summary>
internal static class AlertTexts
{
    public static string Deal(string targetName, Listing x, IReadOnlyList<Reason> reasons, string language)
    {
        var ka = language == "ka";
        string T(string georgian, string english) => ka ? georgian : english;
        var v = x.Valuation;
        var lines = new List<string?>();

        if (v?.Verdict == Verdict.Buy)
            lines.Add(T("კარგი შეთავაზება", "Good deal"));
        else if (v?.Verdict == Verdict.CheckFirst)
            lines.Add(T("იაფია, ჯერ შეამოწმე", "Cheap, check it first") + (Doubt(x, ka) is { } doubt ? ": " + doubt : ""));
        lines.Add(x.Title);
        if (v?.BelowMarketPct > 0)
            lines.Add(T($"{Number(v.BelowMarketPct)}%-ით იაფია, ვიდრე {v.Comparables} მსგავსი. ისინი ითხოვენ {Range(v)}", $"{Number(v.BelowMarketPct)}% below {v.Comparables} similar ones, they ask {Range(v)}"));
        lines.AddRange(reasons.Where(r => r.Signal is not (RuleSignal.GoodDeal or RuleSignal.BelowMarketPct or RuleSignal.BelowM2MedianPct)).Select(r => Why(r, ka)).Distinct());
        lines.Add(string.Join(" · ", new[] { T("ფასი: ", "Price: ") + Gel(x.PriceGel), x.City }.Where(t => !string.IsNullOrEmpty(t))));
        if (v?.MaxBuyGel is not null)
        {
            var most = T($"მაქსიმუმ გადაიხადე {Gel(v.MaxBuyGel)}", $"do not pay more than {Gel(v.MaxBuyGel)}")
                       + (v.FirstOfferGel is null ? "" : T($", დაიწყე {Gel(v.FirstOfferGel)}-ით", $", first offer {Gel(v.FirstOfferGel)}"));
            var mixed = v.Warnings.Contains(WarningCode.MixedBuildings);
            lines.Add(v.Verdict == Verdict.Skip ? T("გადასაყიდად ", "To sell it again, ") + most
                : mixed && x.Attributes.PropertyType == "land" ? T("თუ იქ იმავეს აშენება შეიძლება: ", "If the same may be built there: ") + most
                : mixed ? T("თუ იმავე მდგომარეობაშია, როგორშიც სხვები: ", "If it is in the same condition as the others: ") + most + T(". რემონტის ფასი გამოაკელი", ". Take off what the repair costs")
                : ka ? most : "D" + most[1..]);
        }
        if (v?.NetProfitGel is not null)
            lines.Add(T($"ხარჯების შემდეგ დაგრჩება დაახლოებით {Gel(v.NetProfitGel)}", $"About {Gel(v.NetProfitGel)} stay for you after costs"));
        lines.Add(T("სია: ", "Watch list: ") + targetName);
        lines.Add(x.Url);
        return string.Join('\n', lines.Where(l => l is not null));
    }

    /// <summary>The first thing to find out.</summary>
    private static string? Doubt(Listing x, bool ka)
    {
        var warnings = x.Valuation!.Warnings;
        string T(string georgian, string english) => ka ? georgian : english;
        return warnings.Contains(WarningCode.SuspiciousPrice) ? T("ფასი საეჭვოდ დაბალია", "the price is suspiciously low")
            : warnings.Contains(WarningCode.MixedBuildings) ? x.Attributes.PropertyType switch
            {
                "land" => T("არ ვიცით, რისი აშენება შეიძლება იქ", "we do not know what may be built there"),
                "commercial" or "hotel" => T("არ ვიცით, რა მდგომარეობაშია", "we do not know in what state it is"),
                _ => T("არ ვიცით, რა მდგომარეობაშია შენობა", "we do not know the condition of the building"),
            }
            : warnings.Contains(WarningCode.AlikeByTitle) ? T("მსგავსები მხოლოდ სათაურით ვიპოვეთ", "similar ones were found only by their titles")
            : warnings.Contains(WarningCode.DetailNotSaid) ? T("განცხადებაში არ წერია დეტალი, რომელზეც ფასია დამოკიდებული", "the ad does not say a detail that decides the price")
            : warnings.Contains(WarningCode.UnknownMileage) ? T("გარბენი არ ვიცით", "we do not know the mileage")
            : warnings.Contains(WarningCode.OldAd) ? T("დიდი ხანია იყიდება", "it has been for sale for long")
            : warnings.Contains(WarningCode.MaybeGone) ? T("რამდენიმე დღეა არ გვინახავს", "we have not seen it for some days")
            : null;
    }

    private static string Why(Reason r, bool ka) => !ka ? r.Text : r.Signal switch
    {
        RuleSignal.BelowSiteEstimate => $"საიტის შეფასებაზე იაფია, რომელიც {Gel(r.Threshold)}-დან იწყება",
        RuleSignal.PriceDropCount => $"ფასმა დაიკლო {Number(r.Value)}-ჯერ {r.Days} დღეში",
        RuleSignal.PriceDropPct => $"ფასმა დაიკლო {Number(r.Value)}%-ით {r.Days} დღეში",
        RuleSignal.MaxDaysOnMarket => $"მსგავსები იხსნება დაახლოებით {Number(r.Value)} დღეში",
        RuleSignal.FirstSeenWithinHours => "ახალი განცხადებაა",
        RuleSignal.SellerType => r.Seller == SellerType.Dealer ? "ყიდის კომპანია" : "ყიდის კერძო პირი",
        RuleSignal.MinNetProfitGel => $"ხარჯების შემდეგ რჩება დაახლოებით {Gel(r.Value)}",
        _ => r.Text,
    };

    private static string Range(ListingValuation v) =>
        (v.MarketLowGel == v.MarketHighGel ? "" : v.MarketLowGel?.ToString("#,0", CultureInfo.InvariantCulture) + "-") + Gel(v.MarketHighGel);

    private static string Gel(decimal? value) => RuleSignals.Gel(value);

    private static string? Number(decimal? value) => value?.ToString("0.#", CultureInfo.InvariantCulture);

    /// <param name="detail">A short technical text without personal data, as in collection_runs.</param>
    public static string Health(string source, string code, string? detail, string language)
    {
        var text = (code, language == "ka") switch
        {
            ("refused", true) => "საიტმა წვდომა შეგვიზღუდა. სანამ არ განაახლებ, აღარაფერს ვკითხავთ.",
            ("refused", false) => "the site refused access. Nothing more is requested from it until you continue it.",
            ("rateLimited", true) => "საიტმა გვთხოვა, ნელა წავიკითხოთ. სანამ არ განაახლებ, აღარაფერს ვკითხავთ.",
            ("rateLimited", false) => "the site asked us to slow down. Nothing more is requested from it until you continue it.",
            ("empty", true) => "საიტიდან უცებ აღარაფერი მოდის. შეიძლება მისი ფორმატი შეიცვალა.",
            ("empty", false) => "the site suddenly returned no listings. Its format may have changed.",
            (_, true) => "წაკითხვა ვერ მოხერხდა.",
            _ => "collecting failed.",
        };
        return $"{source}: {text} {(code == "failed" ? detail : null)}".TrimEnd();
    }
}
