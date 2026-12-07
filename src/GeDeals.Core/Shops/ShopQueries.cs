using System.Linq.Expressions;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Core.Shops;

/// <summary>How old a price may be. Days are Tbilisi days, so time alone changes an answer only at midnight.</summary>
public static class ShopQueries
{
    /// <summary>A price seen today or on one of so many days before counts.</summary>
    public const int CurrentDays = 7;

    /// <summary>Only such prices count for "cheapest", verdicts, messages and the home page.</summary>
    public static Expression<Func<ShopItem, bool>> Current(DateOnly today)
    {
        var since = today.AddDays(-CurrentDays);
        return i => i.VariantOf != i.ExternalId && i.Stock != ShopStock.SoldOut && i.GoneOn == null && i.SeenOn >= since && (i.OfferUntil == null || i.OfferUntil >= today);
    }

    /// <summary>Not <see cref="ShopItem.IsTwin"/>.</summary>
    public static readonly Expression<Func<ShopItem, bool>> NoTwin = i => !i.LeftOut || i.CheckedPrice != null;

    /// <summary>An old price of the shop that is more than so many times the price is not shown and is no discount (docs/PLAN_0.10.md, section 5.2).</summary>
    public const int MostOldTimes = 5;

    /// <summary>What the shop says that it was, when that can be believed.</summary>
    public static decimal? BelievableOld(decimal price, decimal? old) => old is { } said && said <= MostOldTimes * price ? said : null;

    /// <summary>The shop names an old price that is not believed, so it is not shown.</summary>
    public static bool OldNotBelieved(decimal price, decimal? old) => old is not null && BelievableOld(price, old) is null;

    /// <summary>The same question with its reason.</summary>
    public static ShopState StateOf(ShopStock stock, DateOnly seenOn, DateOnly? offerUntil, DateOnly? goneOn, DateOnly today) =>
        stock == ShopStock.SoldOut ? ShopState.SoldOut
            : offerUntil < today ? ShopState.Ended
            : goneOn is not null ? ShopState.Gone
            : seenOn < today.AddDays(-CurrentDays) ? ShopState.Old
            : ShopState.Current;

    public static ShopState StateOf(this ShopItem item, DateOnly today) => StateOf(item.Stock, item.SeenOn, item.OfferUntil, item.GoneOn, today);
}

/// <summary>Why a price counts or not. Ended: what it costs since then is not known. Gone: the site does not offer it any more.</summary>
public enum ShopState { Current, Ended, Gone, Old, SoldOut }
