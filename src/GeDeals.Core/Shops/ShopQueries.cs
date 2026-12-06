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
