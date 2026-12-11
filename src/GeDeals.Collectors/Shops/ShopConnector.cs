using GeDeals.Collectors.Http;
using GeDeals.Core.Shops;

namespace GeDeals.Collectors;

/// <summary>One list of a shop. Where its reading is, stands in shop_lists.</summary>
/// <param name="Key">Stays the same for ever: the part of the address that names it.</param>
/// <param name="Kind">What it mostly brings, a code of shop-kinds.json. Null: everything.</param>
/// <param name="Rank">Order on the first days. Lower is earlier.</param>
/// <param name="LastPage">More is not read.</param>
/// <param name="Daily">Again every day, before the others go on.</param>
/// <param name="EveryDays">It is not due again earlier.</param>
/// <param name="OnlyWhenChosen">Nobody reads it without a wish of the customer. All such lists of a site share its pages.</param>
/// <param name="OfProduct">The page of one product, so it is no list in which other things could be missing.</param>
/// <param name="Partial">The site shows only some of its goods here, so what is missing can still be there.</param>
/// <param name="GoesOn">Another list has the pages after the last one.</param>
/// <param name="OnlyPrice">The page of one product, of which only the price and the stock are taken, see <see cref="ProductPage"/>.</param>
internal sealed record ShopList(
    string Key, string? Kind, int Rank, int LastPage = 1, int FirstPage = 1, bool Daily = false, int EveryDays = 1, bool OnlyWhenChosen = false,
    bool OfProduct = false, bool Partial = false, bool GoesOn = false, bool OnlyPrice = false);

/// <param name="TotalPages">As the page says it.</param>
/// <param name="Skipped">Cards without a price or with a form that cannot be read.</param>
internal sealed record ShopPage(IReadOnlyList<ShopDraft> Drafts, bool HasNext = false, int? TotalPages = null, int Skipped = 0)
{
    /// <summary>The page is full and there is no next one, so there is probably more. A list that is longer than we read is cut too, without this.</summary>
    public bool Cut { get; init; }
    /// <summary>The site does not filter here, so the next pages are asked without it.</summary>
    public bool NoFilter { get; init; }
    /// <summary>Pages in the shops themselves, by the name of the shop. When given, only prices of shops that we know or that have such a page are stored: another name can be one of a person.</summary>
    public IReadOnlyDictionary<string, string?>? ShopLinks { get; init; }
    /// <summary>So many goods the shop says that it has in this list.</summary>
    public int? Goods { get; init; }
    /// <summary>Everything that stood on the page, also what is left out.</summary>
    public int? Cards { get; init; }
    public int Seen => Cards ?? Drafts.Count + Skipped;
    /// <summary>The list says itself that it has no goods: an empty category, not a changed page.</summary>
    public bool Empty { get; init; }
    /// <summary>Lists that this page taught us.</summary>
    public IReadOnlyList<ShopList> NewLists { get; init; } = [];
}

/// <summary>What one shop needs. A draft has no field for a picture, a description or a person, so none can be stored.</summary>
internal interface IShopConnector
{
    string SourceCode { get; }

    IReadOnlyList<ShopList> Lists { get; }

    /// <summary>Its pages name more lists, see <see cref="ShopPage.NewLists"/>. They are kept in shop_lists.</summary>
    bool Learns => false;

    /// <summary>A list that a page named earlier.</summary>
    ShopList LearnedList(string key, string? kind) => new(key, kind, Lists.Max(l => l.Rank) + 1);

    /// <summary>The page of one product. Null: the site has none, or it would prove nothing.</summary>
    /// <param name="url">Of the product on this site.</param>
    ShopList? ListOf(string url) => null;

    /// <summary>Begins with "/". The host is the one of the source.</summary>
    string PathOf(ShopList list, int page);

    /// <summary>Throws FormatException when the form of the page is not known.</summary>
    ShopPage Read(ShopList list, int page, string body);

    /// <summary>For a shop that says in the head of its answer how many pages there are.</summary>
    ShopPage Read(ShopList list, int page, SiteAnswer answer) => Read(list, page, answer.Page);

    /// <summary>Where its values stand, when it needs no code. Null: a reader in code.</summary>
    ShopRow? Row => null;
}
