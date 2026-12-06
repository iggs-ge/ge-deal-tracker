using GeDeals.Core.Catalog;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Valuation.Tests;

/// <summary>Made-up listings. The rate is 2.5 GEL for 1 USD.</summary>
internal static class Samples
{
    public const decimal Rate = 2.5m;
    public static readonly DateTimeOffset Now = new(2027, 3, 10, 12, 0, 0, TimeSpan.Zero);
    private static long _nextId = 1000;

    /// <summary>The real category tree. No brands are known from stored listings.</summary>
    public static readonly Kinds Known = new(new CategoryTree(CategorySeed.Flatten().Select(n => n.Node)), []);
    public static readonly AppSettings Settings = new();

    public static Listing Car(decimal? priceGel, int year = 2016, Action<Listing>? change = null) =>
        New(Categories.Cars, SourceCodes.MyAuto, priceGel, new ListingAttributes
        {
            Make = "Toyota", Model = "Prius", Year = year, Engine = 1.8m, Fuel = "hybrid", Gearbox = "automatic", CustomsCleared = true,
            Mileage = 150_000, RightHandDrive = false,
        }, "cars", change);

    public static Listing Flat(decimal? priceGel, decimal area = 50, Action<Listing>? change = null) =>
        New(Categories.RealEstate, SourceCodes.MyHome, priceGel, new ListingAttributes
        {
            PropertyType = "flat", District = "ვაკე", Rooms = 2, BuildingStatus = "new", Floor = 5,
        }, "flats", x => { x.AreaM2 = area; change?.Invoke(x); });

    /// <summary>What ss.ge gives: no building status, and no private sellers.</summary>
    public static Listing SsGeFlat(decimal? priceGel, decimal area = 50, Action<Listing>? change = null) => Flat(priceGel, area, x =>
    {
        (x.SourceCode, x.SellerType) = (SourceCodes.SsGe, SellerType.Unknown);
        x.Attributes = x.Attributes with { BuildingStatus = null };
        change?.Invoke(x);
    });

    public static Listing Part(decimal? priceGel, Action<Listing>? change = null) =>
        New(Categories.Parts, SourceCodes.MyParts, priceGel, new ListingAttributes
        {
            PartType = "ფარი", Make = "Toyota", Model = "Prius", Condition = "used",
        }, "car-parts", x => { (x.Title, x.SellerType) = ("ფარი Toyota Prius", SellerType.Unknown); change?.Invoke(x); });

    public static Listing Phone(decimal? priceGel, Action<Listing>? change = null) =>
        New(Categories.Electronics, SourceCodes.MyMarket, priceGel, new ListingAttributes
        {
            Brand = "Apple", Model = "iPhone 13", StorageGb = 128, Condition = "used",
        }, "phones", change);

    /// <summary>A plot, a shop or a hotel. Different areas of one size, so that none is a copy of another.</summary>
    public static Listing Property(string type, decimal? priceGel, decimal area, Action<Listing>? change = null) =>
        Flat(priceGel, area, x =>
        {
            x.CategoryCode = CategoryTree.PropertyTypes[type];
            x.Attributes = new() { PropertyType = type, District = "ვაკე" };
            change?.Invoke(x);
        });

    /// <summary>Goods of the kind "general": anything that is no car, home, device or car part.</summary>
    public static Listing Goods(string node, string title, decimal? priceGel, ListingAttributes? attributes = null, Action<Listing>? change = null) =>
        New(Categories.General, SourceCodes.MyMarket, priceGel, attributes ?? new() { Condition = "used" }, node, x => { x.Title = title; change?.Invoke(x); });

    private static Listing New(string category, string source, decimal? priceGel, ListingAttributes attributes, string node, Action<Listing>? change)
    {
        var id = Interlocked.Increment(ref _nextId);
        var x = new Listing
        {
            Id = id, SourceCode = source, ExternalId = id.ToString(), Url = "https://example.test/" + id, Title = "Sample " + id,
            Category = category, CategoryCode = node, DealType = DealType.Sale, SellerType = SellerType.Private, City = "თბილისი", Attributes = attributes,
            FirstSeen = Now.AddDays(-20), LastSeen = Now.AddHours(-1), MarketSeenAt = Now.AddHours(-1), Status = ListingStatus.Active,
        };
        x.Price = x.PriceGel = priceGel;
        x.Currency = priceGel is null ? null : "GEL";
        x.PriceUsd = priceGel / Rate;
        change?.Invoke(x);
        x.SearchText = SearchText.Of(x);
        return x;
    }

    /// <summary>Removed <paramref name="daysOnMarket"/> days after it was first seen, one day ago.</summary>
    public static Action<Listing> Removed(double daysOnMarket) => x =>
    {
        x.Status = ListingStatus.Removed;
        x.RemovedAt = Now.AddDays(-1);
        x.FirstSeen = Now.AddDays(-1 - daysOnMarket);
    };

    public static void Each(IEnumerable<Listing> listings, Action<Listing> change)
    {
        foreach (var x in listings)
            change(x);
    }

    /// <summary>The calculation for one family, with groups assigned as the service does it.</summary>
    public static FamilyMarket Market(IEnumerable<Listing> listings, AppSettings? settings = null)
    {
        var all = listings.ToList();
        var groups = new Dictionary<string, ProductGroup>();
        foreach (var x in all)
        {
            var key = Grouping.For(x, Known)!;
            if (!groups.TryGetValue(key.Key, out var group))
                groups.Add(key.Key, group = new ProductGroup { Category = x.Category, Key = key.Key, FamilyKey = key.Family, Ordinal = key.Ordinal, Name = key.Name });
            x.Group = group;
        }
        Assert.Single(groups.Values.Select(g => g.FamilyKey).Distinct());
        return new FamilyMarket(all, Now, settings ?? Settings);
    }

    public static CostProfile Profile(params CostItem[] costs) =>
        new() { Category = Categories.Cars, Costs = [.. costs], CostsSet = true, NegotiationPct = 5 };

    public static CostItem Fixed(decimal gel, string? source = null) =>
        new() { Name = "Fixed", Type = CostType.Fixed, Value = gel, SellSourceCode = source };
}
