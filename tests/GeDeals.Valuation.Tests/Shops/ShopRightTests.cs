using GeDeals.Core.Contracts;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using GeDeals.Valuation.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Tests.Shops;

/// <summary>Wrong data put right, as the screens show it (docs/PLAN_0.10.md, sections 5.2, 5.3 and 5.5).</summary>
public class ShopRightTests(TestDatabase database) : ShopTest(database)
{
    private static ShopDraft Laptop(string shop, int number, decimal price) =>
        new($"{shop}-laptop-{number}", $"Laptop model {number}", price) { ShopCode = shop, KindCode = "laptops", MakerCode = $"LT{number:000}", Brand = "Acer", Stock = ShopStock.InStock };

    /// <summary>40 laptops of one shop around 2,400 ₾, so that the kind has a middle.</summary>
    private async Task LaptopsAsync()
    {
        await ReadAsync("gorgia", [.. Enumerable.Range(1, 40).Select(n => Laptop("gorgia", n, 2000 + 20 * n))]);
        await JudgeAllAsync();
    }

    private async Task<Core.Dtos.ShopProductDto?> ProductAsync()
    {
        var id = (await ItemAsync("gorgia-milk-1")).ProductId;
        return await ViewAsync(v => v.GetProductAsync(id, default));
    }

    [Fact]
    public async Task A_price_far_from_its_kind_is_a_question_and_no_idea_and_no_reference()
    {
        await LaptopsAsync();
        // The same laptop at two shops: the far one is no cheapest and no reason to buy the other.
        await ReadAsync("alta", Laptop("alta", 50, 20));
        await ReadAsync("domino", Laptop("domino", 50, 1500));
        await ReadAsync("domino", Laptop("domino", 99, 883_530));

        var cheap = await ItemAsync("alta-laptop-50");
        Assert.Equal(ShopVerdict.CheckFirst, cheap.Verdict);
        var far = Assert.Single(cheap.Facts, f => f.Code == ShopFactCode.FarFromKind);
        Assert.InRange(far.Price!.Value, 2400, 2420);
        Assert.InRange(far.Count!.Value, 40, 42);
        var dear = await ItemAsync("domino-laptop-99");
        Assert.True(dear is { Verdict: ShopVerdict.CheckFirst, IsFarFromKind: true });
        var other = await ItemAsync("domino-laptop-50");
        Assert.DoesNotContain(other.Facts, f => f.Code is ShopFactCode.CheaperAt or ShopFactCode.FarFromKind);

        var ideas = await ResellAsync(s => s.GetIdeasAsync(new(), default));
        Assert.DoesNotContain(ideas.Ideas.Concat(ideas.ToCheck), i => i.Line.Price.ItemId == cheap.Id || i.Line.Price.ItemId == dear.Id);
    }

    /// <summary>"Other" and a kind with kinds below it hold every kind of thing: a washer-dryer and insulating tape have no common middle.</summary>
    [Theory]
    [InlineData("other")]
    [InlineData("tech")]
    public async Task A_kind_of_the_rest_has_no_middle_to_be_far_from(string kind)
    {
        ShopDraft Thing(string shop, int number, decimal price) => Laptop(shop, number, price) with { KindCode = kind, Title = $"Thing model {number}" };
        await ReadAsync("gorgia", [.. Enumerable.Range(1, 40).Select(n => Thing("gorgia", n, 30 + n))]);
        await ReadAsync("domino", Thing("domino", 98, 0.25m), Thing("domino", 99, 9_094));
        await JudgeAllAsync();

        Assert.Equal([kind], await ReadAsync(db => db.ShopProducts.Select(p => p.KindCode).Distinct().ToListAsync()));
        foreach (var id in new[] { "domino-laptop-98", "domino-laptop-99" })
            Assert.False((await ItemAsync(id)).IsFarFromKind, id);
    }

    /// <summary>Rows of finds got other contents in 0.10 (far prices, old prices not believed), so all are written again once.</summary>
    [Fact]
    public async Task The_finds_of_0_9_are_written_again()
    {
        await ReadAsync("gorgia", ShopData.Milk("gorgia", 3));
        await using (var db = NewContext())
            await db.Settings.ExecuteUpdateAsync(s => s.SetProperty(x => x.FindsVersion, "1"));
        await using (var db = NewContext())
            Assert.True(await new ShopPriceService(db, Time).FindsAreOldAsync(default));
    }

    [Fact]
    public async Task An_old_price_more_than_5_times_this_one_is_not_shown()
    {
        await ReadAsync("gorgia", ShopData.Milk("gorgia", 179, old: 899), ShopData.Milk("gorgia", 110, old: 549, number: 2));
        var products = await ReadAsync(db => db.ShopItems.OrderBy(i => i.Id).Select(i => i.ProductId).ToListAsync());

        var unbelievable = (await ViewAsync(v => v.GetProductAsync(products[0], default)))!;
        Assert.Equal((null, true), (unbelievable.Cheapest!.ShopSaysOld, unbelievable.Cheapest.OldNotShown));
        Assert.Null(unbelievable.History.Single().Periods.Single().ShopSaysOld);
        var believed = (await ViewAsync(v => v.GetProductAsync(products[1], default)))!;
        Assert.Equal((549m, false), (believed.Cheapest!.ShopSaysOld!.Value, believed.Cheapest.OldNotShown));
        Assert.Null(await ReadAsync(db => db.Finds.Where(f => f.ProductId == products[0]).Select(f => f.OfferPct).SingleAsync()));
    }

    [Fact]
    public async Task Sold_out_since_the_first_sold_out_day_after_the_last_day_in_stock()
    {
        await ReadAsync("gorgia", ShopData.Milk("gorgia", 175));
        GoTo(Dec4.AddDays(1));
        await ReadAsync("gorgia", ShopData.Milk("gorgia", 175));
        GoTo(Dec4.AddDays(3));
        await ReadAsync("gorgia", ShopData.Milk("gorgia", 175) with { Stock = ShopStock.SoldOut });
        GoTo(Dec4.AddDays(4));
        await ReadAsync("gorgia", ShopData.Milk("gorgia", 175) with { Stock = ShopStock.SoldOut });

        var product = (await ProductAsync())!;

        Assert.Equal((Dec4.AddDays(3), false), (product.SoldOutSince!.Value, product.SoldOutWhenFirstSeen));
    }

    [Fact]
    public async Task Sold_out_when_we_first_saw_it_says_nothing_about_a_sale()
    {
        await ReadAsync("gorgia", ShopData.Milk("gorgia", 175) with { Stock = ShopStock.SoldOut });
        GoTo(Dec4.AddDays(2));
        await ReadAsync("gorgia", ShopData.Milk("gorgia", 175) with { Stock = ShopStock.SoldOut });

        var product = (await ProductAsync())!;

        Assert.Equal((Dec4, true), (product.SoldOutSince!.Value, product.SoldOutWhenFirstSeen));
        Assert.Empty(product.History);
    }

    [Fact]
    public async Task A_product_with_a_current_price_is_not_sold_out()
    {
        await ReadAsync("gorgia", ShopData.Milk("gorgia", 3) with { Stock = ShopStock.SoldOut });
        await SellAsync("2nabiji", 3.2m);

        var product = (await ProductAsync())!;

        Assert.Equal((null, false), (product.SoldOutSince, product.SoldOutWhenFirstSeen));
    }

    /// <summary>The repair of 0.10 left it out: the made-up number of ekalata.gov.ge beside the real one of the shop.</summary>
    [Fact]
    public async Task A_twin_is_no_line_of_its_own()
    {
        await ReadAsync(SourceCodes.Ekalata, ShopData.Milk("2nabiji", 2.5m) with { ExternalId = "ori nabiji|atena|rdze 1l|1|l", Barcode = null, Title = "Milk twin 1 l" });
        await ReadAsync(SourceCodes.Nabiji, ShopData.Milk("2nabiji", 2.6m) with { Barcode = null, Title = "Milk twin 1 l", KindCode = "milk" });
        var twin = await ItemAsync("ori nabiji|atena|rdze 1l|1|l");
        await using (var db = NewContext())
            await db.ShopItems.Where(i => i.Id == twin.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.LeftOut, true));
        await using (var db = NewContext())
            await new ShopPriceService(db, Time).RecalculateAsync([twin.ProductId], default);

        var view = await ViewAsync(v => v.GetProductAsync(twin.ProductId, default));
        Assert.True(view is null || view.Prices.All(p => p.ItemId != twin.Id));
        Assert.False(await ReadAsync(db => db.Finds.AnyAsync(f => f.ProductId == twin.ProductId && f.Price == 2.5m)));
    }
}
