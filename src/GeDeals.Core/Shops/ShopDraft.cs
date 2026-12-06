using GeDeals.Core.Model;

namespace GeDeals.Core.Shops;

/// <summary>
/// What a reader hands over for one thing at one shop, as it stands on the site. There is no field for a picture, a description or a person,
/// so none can be stored.
/// </summary>
/// <param name="ExternalId">The number of the site. It must stay the same from one reading to the next.</param>
/// <param name="Price">0: the thing is there and has no price that counts. It is seen, and nothing else.</param>
/// <param name="Title">As on the site. A barcode at its end is taken off and given as <see cref="Barcode"/>.</param>
/// <param name="PriceFor">As the site says it. Piece when it says nothing.</param>
public sealed record ShopDraft(string ExternalId, string Title, decimal Price, PriceFor PriceFor = PriceFor.Piece)
{
    /// <summary>Code of the shop, or the word that the site has for it ("ori-nabiji"). Null: only the name or the address is known.</summary>
    public string? ShopCode { get; init; }
    public string? ShopName { get; init; }
    public string? Url { get; init; }
    public decimal? OldPrice { get; init; }
    /// <summary>This kind of page never names one. So it can end no sale, as long as the price stays below the old one that another page said.</summary>
    public bool SaysNoOldPrice { get; init; }
    /// <summary>Reduced, but the old price is only a word of the shop on another site, so it is not stored.</summary>
    public bool Reduced { get; init; }
    public DateOnly? OfferFrom { get; init; }
    public DateOnly? OfferUntil { get; init; }
    /// <summary>Category of the site: its slug, number or name.</summary>
    public string? SiteKind { get; init; }
    /// <summary>Chosen by the customer. Nothing is guessed then.</summary>
    public string? KindCode { get; init; }
    public string? Brand { get; init; }
    public string? MakerCode { get; init; }
    /// <summary>The same thing on the site of the shop itself: source and number, "alta:49161".</summary>
    public string? ShopRef { get; init; }
    public string? Barcode { get; init; }
    /// <summary>A field of the site, used when the title says no size.</summary>
    public decimal? SizeAmount { get; init; }
    public string? SizeUnit { get; init; }
    public ShopPlace Place { get; init; }
    public ShopStock Stock { get; init; }
    public ShopAudience? ForWhom { get; init; }
    public IReadOnlyList<ShopItemSize> Sizes { get; init; } = [];
    public ShopCondition Condition { get; init; }
    /// <summary>The price of the cheapest of its variants, and others cost more.</summary>
    public bool PriceFrom { get; init; }
    /// <summary>Number of the parent. Then <see cref="Title"/> is only what separates this variant from the others: "100 ml".</summary>
    public string? VariantOf { get; init; }
    public int? StockCount { get; init; }
    /// <summary>Of <see cref="Price"/>. EUR and USD are converted when they are stored.</summary>
    public string Currency { get; init; } = ShopMoney.Gel;
    /// <summary>The short fields of the shop.</summary>
    public IReadOnlyDictionary<string, string> Attributes { get; init; } = new Dictionary<string, string>();
    public DateOnly? PublishedOn { get; init; }
}
