using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using GeDeals.Valuation.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>The second-hand price with the database (docs/PLAN_0.9.md, section 5.5, cases 5 and 7): which ads count, and where the price is shown.</summary>
public class UsedGoodsTests(TestDatabase database) : ShopTest(database)
{
    private static readonly DateOnly Dec12 = Dec4.AddDays(8);
    private static readonly decimal[] Asked = [650, 700, 700, 720, 750, 750, 780, 800, 800, 800, 850, 900];

    /// <summary>A private ad, as yarmarka.ge has them: each its own item.</summary>
    private static ShopDraft Ad(int n, decimal price, string shop = "Yarmarka", string title = "iPhone 13 Pro 128GB") => new($"ad-{shop}-{n}", title, price)
    {
        ShopName = shop, KindCode = "phones", Brand = "apple", Condition = ShopCondition.Ad, Stock = ShopStock.InStock, Url = $"https://{shop.ToLowerInvariant()}.example.com/ad/{n}",
    };

    private static ShopDraft NewPhone(decimal price) => new("gorgia-13pro", "Apple iPhone 13 Pro 128GB (Sierra Blue)", price)
    {
        ShopCode = "gorgia", KindCode = "phones", Brand = "Apple", Stock = ShopStock.InStock, Url = "https://gorgia.ge/p/13pro",
    };

    private static ShopDraft Breezy(decimal price) => new("breezy-13pro|C", "Apple iPhone 13 Pro 128 GB, used, grade C", price)
    {
        ShopCode = "breezy", SiteKind = "smartphone", KindCode = "phones", Condition = ShopCondition.Used, Brand = "apple", Stock = ShopStock.InStock, Url = "https://breezy.ge/en/smartphone/x",
    };

    private async Task<long> SetUpAsync()
    {
        // Seen 8 days ago: no current price any more.
        await ReadAsync(SourceCodes.Pricechek, Ad(99, 100));
        GoTo(Dec12);
        await ReadAsync("gorgia", NewPhone(1_599));
        await ReadAsync(SourceCodes.Pricechek, [.. Asked.Select((p, i) => Ad(i, p))]);
        await ReadAsync(SourceCodes.Pricechek, Ad(50, 100) with { Stock = ShopStock.SoldOut }, Ad(51, 100) with { Condition = ShopCondition.Copy }, Ad(52, 100, "Partsclub"));
        await ReadAsync(SourceCodes.Breezy, Breezy(1_319));
        await using var db = NewContext();
        await db.Shops.Where(s => s.Name == "Partsclub").ExecuteUpdateAsync(s => s.SetProperty(x => x.Evidence, false));
        return (await db.ShopItems.SingleAsync(i => i.ExternalId == "gorgia-13pro")).ProductId;
    }

    [Fact]
    public async Task Only_current_ads_at_shops_that_count_make_the_price_and_shop_used_ones_stand_apart()
    {
        var product = await SetUpAsync();
        var found = (await ResellAsync(s => s.SecondHandAsync(product, default)))!;
        Assert.Equal((SecondHandState.Known, 12, 715m, 765m, 800m, 679.25m), (found.State, found.Count, found.Low, found.Middle, found.High, found.Price));
        Assert.Equal(["Yarmarka"], found.Sources);
        Assert.Equal((1_319m, 1), (found.ShopUsed!.From, found.ShopUsed.Count));
        Assert.Equal(["Breezy"], found.ShopUsed.Shops);

        // One more ad below the others, at a shop that allows private use only, changes nothing.
        await ReadAsync(SourceCodes.Pricechek, Ad(53, 100, "Private"));
        await using (var db = NewContext())
            await db.Shops.Where(s => s.Name == "Private").ExecuteUpdateAsync(s => s.SetProperty(x => x.PrivateUse, true));
        Assert.Equal(715m, (await ResellAsync(s => s.SecondHandAsync(product, default)))!.Low);

        Assert.Null(await ResellAsync(s => s.SecondHandAsync(-1, default)));
        var breezy = (await ItemAsync("breezy-13pro|C")).ProductId;
        Assert.Equal(SecondHandState.NotComparable, (await ResellAsync(s => s.SecondHandAsync(breezy, default)))!.State);
    }

    [Fact]
    public async Task Used_ones_and_ads_are_never_ideas()
    {
        await SetUpAsync();
        var ideas = await ResellAsync(s => s.GetIdeasAsync(new(), default));
        var products = await ReadAsync(db => db.ShopProducts.Where(p => p.Condition != ShopCondition.New).Select(p => p.Id).ToListAsync());
        Assert.DoesNotContain(ideas.Ideas.Concat(ideas.ToCheck), i => products.Contains(i.Line.ProductId));
    }

    [Fact]
    public async Task An_idea_carries_the_second_hand_price_as_a_line_and_the_calculator_offers_it()
    {
        var product = await SetUpAsync();
        await ReadAsync("domino", NewPhone(1_899) with { ExternalId = "domino-13pro", ShopCode = "domino", Url = "https://domino.com.ge/p/13pro" });
        var idea = Assert.Single((await ResellAsync(s => s.GetIdeasAsync(new(), default))).Ideas, i => i.Line.ProductId == product);
        Assert.Equal((SecondHandState.Known, 679.25m), (idea.SecondHand!.State, idea.SecondHand.Price));
        Assert.NotEqual(ResellReason.Used, idea.Evidence[0].Code); // a line, never the reason

        var sum = await ResellAsync(s => s.CalculateAsync(new(product, Categories.Electronics, 1, 1_599), default));
        var used = Assert.Single(sum.Choices, c => c.Code == ResellReason.Used);
        Assert.Equal((679.25m, "Yarmarka"), (used.AmountGel, used.Source));
    }

    [Fact]
    public async Task A_purchase_gets_a_price_to_ask()
    {
        var product = await SetUpAsync();
        var flip = new Flip
        {
            Title = "iPhone 13 Pro", Category = Categories.Electronics, BuyPriceGel = 600, BoughtAt = Dec12, ShopProductId = product, Pieces = 1, SellingFeePct = 5,
            ActualCosts = [new() { Name = "Transport", AmountGel = 10 }], CreatedAt = Time.GetUtcNow(),
        };
        var secondHands = await ResellAsync(s => s.SecondHandsAsync([product], default));
        var dto = FlipResults.ToDto([flip], Dec12, null, secondHands).Items.Single();
        Assert.Equal((642.11m, 765m, 116.75m, 35.29m), (dto.BreakEvenGel, dto.AskGel, dto.AskLeftOverGel, dto.CarefulLeftOverGel));

        var dear = FlipResults.ToDto(new Flip { Title = "x", Category = Categories.Electronics, BuyPriceGel = 1_299, BoughtAt = Dec12, ShopProductId = product, Pieces = 1, SellingFeePct = 5,
            ActualCosts = [new() { Name = "Transport", AmountGel = 10 }] }, Dec12, null, secondHands[product]);
        Assert.Equal(-582.25m, dear.AskLeftOverGel);

        var other = FlipResults.ToDto(flip, Dec12);
        Assert.Equal((null, null), (other.SecondHand, other.AskGel));
    }

    [Fact]
    public async Task A_purchase_still_sold_new_at_its_price_gets_a_price_to_ask()
    {
        var product = await SetUpAsync();
        await ReadAsync("gorgia", NewPhone(600));
        var flip = new Flip
        {
            Title = "iPhone 13 Pro", Category = Categories.Electronics, BuyPriceGel = 600, BoughtAt = Dec12, ShopProductId = product, Pieces = 1, SellingFeePct = 5,
            ActualCosts = [new() { Name = "Transport", AmountGel = 10 }], CreatedAt = Time.GetUtcNow(),
        };
        var secondHands = await ResellAsync(s => s.SecondHandsAsync([product], default));
        var dto = FlipResults.ToDto([flip], Dec12, null, secondHands).Items.Single();
        Assert.Equal((SecondHandState.Known, 765m, 116.75m, 35.29m), (dto.SecondHand!.State, dto.AskGel, dto.AskLeftOverGel, dto.CarefulLeftOverGel));
    }
}
