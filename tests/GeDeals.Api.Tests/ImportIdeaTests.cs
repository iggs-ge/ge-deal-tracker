using System.Net;
using GeDeals.Core.Abroad;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static GeDeals.Api.Tests.AbroadSetup;

namespace GeDeals.Api.Tests;

/// <summary>
/// Buy in the USA, sell in Georgia (docs/PLAN_0.11.md, section 8.5): the tab "From the USA", "Include the USA" in Spend my budget, and that Georgian ideas
/// do not change. The US prices are made up, as in the plan; offers are stored as a reader would store them, and no request goes out.
/// </summary>
public class ImportIdeaTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private static readonly HttpMethod Post = HttpMethod.Post;
    private static readonly string LegoBarcode = ShopData.RealBarcode(19425340123);

    public async Task InitializeAsync()
    {
        await ResetAsync(factory);
        await using var db = factory.Db();
        await db.Database.ExecuteSqlRawAsync("truncate market_pairs, flips, shop_products restart identity cascade");
        await db.ExchangeRates.Where(r => r.Currency == "USD").ExecuteDeleteAsync();
        db.Add(new ExchangeRate { Currency = "USD", ValidFrom = new DateOnly(2026, 12, 1), GelPerUnit = 2.5902m });
        var settings = await db.Settings.SingleAsync();
        settings.Data = settings.Data with { Import = new ImportSettings() };
        settings.Shops = settings.Shops with { Niches = new NicheChoices() };
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private DateOnly Today => TbilisiTime.Today(factory.Clock);

    private async Task<long> ReadAsync(string shop, string id, string title, decimal price, string? barcode = null, string? brand = null, string? code = null, string? kind = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var draft = new ShopDraft(id, title, price) { ShopCode = shop, Barcode = barcode, Brand = brand, MakerCode = code, KindCode = kind, Stock = ShopStock.InStock, Url = $"https://{shop}/{id}" };
        var stored = await new ShopIngestor(db).ApplyAsync(shop, null, [draft], factory.Clock.GetUtcNow(), default);
        await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(stored.ProductIds, default);
        return await db.ShopItems.Where(i => i.ShopCode == shop && i.ExternalId == id).Select(i => i.ProductId).SingleAsync();
    }

    /// <summary>An offer as the reader keeps it, read now, with free shipping and the weight of the source.</summary>
    private async Task<AbroadOffer> OfferAsync(string source, string id, string title, decimal price, string kind, decimal kg, int? rank = null, string? gtin = null,
        string? maker = null, AbroadCondition condition = AbroadCondition.New)
    {
        var now = factory.Clock.GetUtcNow();
        var device = ShopModels.Of(kind, null, title)?.Key;
        var info = AbroadCatalog.Find(source)!;
        var offer = new AbroadOffer
        {
            SourceCode = source, ExternalId = id, Market = MarketCodes.Usa, Title = title, Condition = condition, Price = price, Currency = "USD", Shipping = 0,
            Url = $"https://example.com/{source}/{id}", KindCode = kind, DeviceKey = device, Gtin13 = gtin, MakerKey = maker,
            UsKey = gtin is not null ? "gtin:" + gtin : device is not null ? "device:" + device : $"{source}:{id}", WeightKg = kg, SourceRank = rank,
            ReadAt = now, ShowUntil = now.AddHours(info.ShownHours), DeleteAt = now.AddHours(info.KeptHours),
        };
        await factory.SaveAsync(offer);
        return offer;
    }

    private async Task SameAsync(long product, string usKey) =>
        Assert.Equal(HttpStatusCode.OK, (await factory.SendAsync(Post, "/abroad/same/join", new AbroadPairInputDto(product, usKey))).StatusCode);

    private Task<ImportIdeasDto> IdeasAsync(string risk = "normal") => factory.GetAsync<ImportIdeasDto>($"/resell/import?risk={risk}");

    /// <summary>The phone of the plan: 629 $ on eBay, 0.5 kg, a Georgian shop at 2,899 ₾, "Same" said for the whole model.</summary>
    private async Task<long> PhoneAsync()
    {
        var phone = await ReadAsync("skhivistore.ge", "15", "Apple iPhone 15 128GB Black", 2899);
        var offer = await OfferAsync(Ebay, "p1", "Apple iPhone 15 128GB Unlocked", 629, "phones", 0.5m, rank: 1);
        await SameAsync(phone, offer.UsKey);
        return phone;
    }

    // ---- 1: the cap of the cheapest Georgian shop ----

    [Fact]
    public async Task The_LEGO_of_the_plan_is_no_idea_and_its_Georgian_idea_stays()
    {
        var lego = await ReadAsync("brickline.ge", "lego-43240", "LEGO Disney Maleficent's Dragon Form 43240", 179, LegoBarcode, "LEGO", "43240");
        await ReadAsync("kubiki.ge", "lego-43240", "LEGO Disney Maleficent's Dragon Form 43240", 298.30m, LegoBarcode, "LEGO", "43240");
        var georgian = await factory.GetAsync<ResellIdeasDto>("/resell/ideas");
        await OfferAsync(Ebay, "e1", "LEGO 43240 Maleficent's Dragon Form NEW SEALED", 49.99m, "construction-sets", 1, rank: 1);
        await SameAsync(lego, "ebay-us:e1");

        var ideas = await IdeasAsync();
        Assert.Equal((true, 1, 1, 0), (ideas.MarketOn, ideas.Compared, ideas.Paired, ideas.Total));
        Assert.Equal(ImportFell.LimitBelow, Assert.Single(ideas.FellOut).Code);
        // Brickline against Kubiki stays an idea of Georgia, byte for byte.
        var after = await factory.GetAsync<ResellIdeasDto>("/resell/ideas");
        Assert.Equal(lego, Assert.Single(after.Ideas).Line.ProductId);
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(georgian), System.Text.Json.JsonSerializer.Serialize(after));
    }

    // ---- 2: the phone, Careful and Best Buy ----

    [Fact]
    public async Task The_phone_of_the_plan_is_an_idea_with_Normal_only_and_Best_Buy_is_never_one()
    {
        var phone = await PhoneAsync();

        var idea = Assert.Single((await IdeasAsync()).Ideas);
        Assert.Equal((phone, "skhivistore.ge", 2899m), (idea.Limit.ProductId, idea.Limit.Price.ShopCode, idea.Limit.Price.Price));
        Assert.Equal((2006.29m, 2899m, 892.71m, 44.50m, ImportSellFrom.Shop, PairWay.Said), (idea.Landed.TotalGel, idea.SellFor, idea.LeftOver, idea.Ratio, idea.SellFrom, idea.Way));
        Assert.Equal(LandedUse.Resell, idea.Landed.Use);
        Assert.Equal(idea.Landed.Arrives, idea.Arrives);
        Assert.Contains("No Georgian warranty", idea.Against);
        Assert.Contains(idea.Against, a => a.StartsWith("The Georgian price is of today; your parcel arrives about ", StringComparison.Ordinal));
        Assert.Contains(idea.Against, a => a.Contains("eSIM", StringComparison.Ordinal));
        Assert.Equal(Today.AddDays(14), idea.JudgeOn); // the shop's price was first seen today

        var careful = await IdeasAsync("careful");
        Assert.Equal((0, ImportFell.NotCareful), (careful.Total, Assert.Single(careful.FellOut).Code));

        // A Best Buy offer paired by its UPC that would pass is never a line: its copy is for display only.
        var tv = await ReadAsync("alta", "tv", "Samsung Crystal UHD TV 55\" UE55CU7100", 2400, ShopData.RealBarcode(88772917421), kind: "tvs");
        await OfferAsync(BestBuy, "b1", "Samsung - 55\" Class CU7100 Crystal UHD", 300, "tvs", 15, gtin: ShopData.RealBarcode(88772917421));
        Assert.Equal(PairWay.Barcode, Assert.Single((await factory.GetAsync<AbroadBlockDto>($"/abroad/products/{tv}")).Parts.SelectMany(p => p.Lines)).Way);
        foreach (var risk in new[] { "careful", "normal", "open" })
            Assert.DoesNotContain((await IdeasAsync(risk)).Ideas, i => i.Limit.ProductId == tv);
        Assert.Equal(1, (await IdeasAsync()).Paired);
    }

    [Fact]
    public async Task The_first_offer_in_eBays_order_is_the_line_never_the_cheapest()
    {
        var phone = await PhoneAsync();
        await OfferAsync(Ebay, "p2", "Apple iPhone 15 128GB Black", 610, "phones", 0.5m, rank: 2);
        var idea = Assert.Single((await IdeasAsync()).Ideas);
        Assert.Equal(("https://example.com/ebay-us/p1", 1), (idea.Offer.Url, idea.Offer.Rank));
        Assert.Equal(phone, idea.Limit.ProductId);
    }

    /// <summary>How ideas turned out (docs/PLAN_0.13.md, section 6): an idea from the USA is written down with its landed cost against the cheapest Georgian shop,
    /// only while the USA is on.</summary>
    [Fact]
    public async Task An_idea_from_the_USA_is_written_down_only_while_the_USA_is_on()
    {
        var phone = await PhoneAsync();
        async Task<List<IdeaMark>> WriteAsync()
        {
            await using var db = factory.Db();
            await db.IdeaMarks.ExecuteDeleteAsync();
            var settings = await db.Settings.SingleAsync();
            settings.Shops = settings.Shops with { Niches = new NicheChoices { Risk = NicheRisk.Normal } };
            await db.SaveChangesAsync();
            await using (var scope = factory.Services.CreateAsyncScope())
                await scope.ServiceProvider.GetRequiredService<GeDeals.Valuation.Shops.IIdeaMarkService>().WriteAsync(default);
            return await db.IdeaMarks.AsNoTracking().Where(m => m.Kind == IdeaKinds.Usa).ToListAsync();
        }

        var mark = Assert.Single(await WriteAsync());
        Assert.Equal((phone, 2006.29m, 2899m, (string?)null, Today), (mark.ProductId!.Value, mark.Price!.Value, mark.Reference!.Value, mark.SourceCode, mark.Day));
        // The compared-to price is the Georgian shop as seen then: its age is kept.
        Assert.Equal(factory.Clock.GetUtcNow(), mark.ReferenceSeenAt);

        // As chances: one product listed for weeks is written again only after 14 days, whatever the rate does to its landed cost.
        foreach (var (before, count) in new[] { (13, 1), (14, 2) })
        {
            await using var db = factory.Db();
            await db.IdeaMarks.ExecuteUpdateAsync(x => x.SetProperty(m => m.Day, Today.AddDays(-before)).SetProperty(m => m.Price, 1990m));
            await using (var scope = factory.Services.CreateAsyncScope())
                await scope.ServiceProvider.GetRequiredService<GeDeals.Valuation.Shops.IIdeaMarkService>().WriteAsync(default);
            Assert.Equal(count, await db.IdeaMarks.CountAsync(m => m.Kind == IdeaKinds.Usa));
        }

        await ResetAsync(factory, MarketCodes.Georgia);
        Assert.Empty(await WriteAsync());
    }

    [Fact]
    public async Task A_used_offer_is_never_paired_and_no_idea()
    {
        var phone = await PhoneAsync();
        await using (var db = factory.Db())
            await db.AbroadOffers.Where(o => o.ExternalId == "p1").ExecuteUpdateAsync(x => x.SetProperty(o => o.Condition, AbroadCondition.Used));
        var ideas = await IdeasAsync();
        Assert.Equal((0, 0), (ideas.Total, ideas.Paired));
        Assert.NotEqual(0, phone);
    }

    // ---- 4: the limit ----

    [Fact]
    public async Task A_Georgian_price_older_than_7_days_or_to_check_first_is_no_limit()
    {
        var phone = await PhoneAsync();
        await using (var db = factory.Db())
            await db.ShopItems.Where(i => i.ProductId == phone).ExecuteUpdateAsync(x => x.SetProperty(i => i.SeenOn, Today.AddDays(-8)));
        Assert.Equal(ImportFell.NoLimit, Assert.Single((await IdeasAsync()).FellOut).Code);

        await using (var db = factory.Db())
            await db.ShopItems.Where(i => i.ProductId == phone).ExecuteUpdateAsync(x => x.SetProperty(i => i.SeenOn, Today).SetProperty(i => i.Verdict, ShopVerdict.CheckFirst));
        Assert.Equal(ImportFell.NoLimit, Assert.Single((await IdeasAsync()).FellOut).Code);
    }

    [Fact]
    public async Task A_cheaper_Georgian_price_to_check_first_makes_it_a_question_not_an_idea()
    {
        // As in Georgian ideas: a buyer can perhaps go to the cheaper shop, so 2,899 ₾ is no selling price until 1,999 ₾ is clear.
        var barcode = ShopData.RealBarcode(486100000022);
        var phone = await ReadAsync("skhivistore.ge", "15", "Apple iPhone 15 128GB Black", 2899, barcode);
        Assert.Equal(phone, await ReadAsync("alta", "15", "Apple iPhone 15 128GB Black", 1999, barcode));
        var offer = await OfferAsync(Ebay, "p1", "Apple iPhone 15 128GB Unlocked", 629, "phones", 0.5m, rank: 1);
        await SameAsync(phone, offer.UsKey);
        await using (var db = factory.Db())
            await db.ShopItems.Where(i => i.ProductId == phone && i.ShopCode == "alta").ExecuteUpdateAsync(x => x.SetProperty(i => i.Verdict, ShopVerdict.CheckFirst));

        var ideas = await IdeasAsync("open");
        Assert.Equal((0, 1), (ideas.Total, ideas.Paired));
        Assert.Equal(ImportFell.Question, Assert.Single(ideas.FellOut).Code);
    }

    [Fact]
    public async Task With_the_USA_off_or_without_a_rate_there_is_nothing()
    {
        await PhoneAsync();
        await using (var db = factory.Db())
            await db.ExchangeRates.Where(r => r.Currency == "USD").ExecuteDeleteAsync();
        var noRate = await IdeasAsync();
        Assert.Equal((true, (DateOnly?)null, 0), (noRate.MarketOn, noRate.RateDay, noRate.Total));

        await ResetAsync(factory, MarketCodes.Georgia);
        var off = await IdeasAsync();
        Assert.Equal((false, 0, 0), (off.MarketOn, off.Total, off.Compared));
        var budget = await factory.GetAsync<BudgetDto>("/resell/budget?includeUsa=true");
        Assert.Null(budget.Usa);
    }

    [Fact]
    public async Task Wrong_input_names_its_field()
    {
        Assert.Equal(["risk"], await factory.RefusedAsync(HttpMethod.Get, "/resell/import?risk=bold", null!));
        Assert.Equal(["kind"], await factory.RefusedAsync(HttpMethod.Get, "/resell/import?kind=nothing", null!));
    }

    // ---- 5, 6: the budget ----

    [Fact]
    public async Task The_budget_places_a_US_line_only_when_it_arrives_a_week_before_the_sell_by_day()
    {
        var phone = await PhoneAsync();
        var arrives = Assert.Single((await IdeasAsync()).Ideas).Arrives.To;
        var days = arrives.DayNumber - Today.DayNumber + BudgetLimits_ArriveBefore;
        string Query(int d, bool usa = true) => $"/resell/budget?money=5000&risk=normal&kindPct=100&shopPct=100&days={d}&includeUsa={usa.ToString().ToLowerInvariant()}";

        var late = await factory.GetAsync<BudgetDto>(Query(days - 1));
        Assert.Empty(late.Usa!.Lines);
        var tooLate = Assert.Single(late.Usa.Late);
        Assert.Equal((phone, arrives), (tooLate.ProductId, tooLate.Arrives));
        Assert.Contains(late.NotPlacedWhy, w => w.Code == BudgetLimit.ArrivesLate);

        var placed = await factory.GetAsync<BudgetDto>(Query(days));
        var line = Assert.Single(placed.Usa!.Lines);
        Assert.Equal((2, 1, 1), (line.Pieces, placed.Usa.Compared, placed.Usa.Paired));
        Assert.Empty(placed.Lines); // no Georgian idea here
        // Two pieces are one parcel: one state fee and one clearance.
        Assert.Equal((1, 1), (line.Parcel.Parts.Count(p => p.Part == LandedPart.StateFee), line.Parcel.Parts.Count(p => p.Part == LandedPart.Clearance)));
        Assert.Equal((line.Parcel.TotalGel, 2899m), (line.TiedUp, line.Sell));
        Assert.Equal(placed.TiedUp, line.TiedUp);

        // Off: the answer of 0.10 for the same data.
        var off = await factory.GetAsync<BudgetDto>(Query(days, usa: false));
        Assert.Equal((false, 0), (off.Usa!.Included, off.Usa.Lines.Count));
        Assert.Equal((0m, 5000m), (off.TiedUp, off.NotPlaced));

        // Saving keeps the owner's numbers: the Georgian product, the landed parcel as the buying price; never the link.
        var saved = await factory.SendAsync<BudgetPlansDto>(Post, "/resell/budget/plans",
            new BudgetPlansInputDto(placed.Choices, [new BudgetPickDto(0, line.Pieces, line.Idea.Landed.TotalGel!.Value, line.Sell, line.Idea.Offer.Id)]), HttpStatusCode.Created);
        await using var db = factory.Db();
        var flip = await db.Flips.SingleAsync(f => f.Id == saved.FlipIds[0]);
        Assert.Equal(((long?)phone, 2, line.Parcel.TotalGel!.Value, "eBay, USA (landed in Tbilisi)", (decimal?)2899m), (flip.ShopProductId, flip.Pieces, flip.BuyPriceGel, flip.BoughtWhere, flip.HopedPriceGel));
        Assert.DoesNotContain("example.com", System.Text.Json.JsonSerializer.Serialize(flip.Evidence));
    }

    /// <summary>A US idea whose one piece costs more than the money is named with its landed cost, never left out without a word.</summary>
    [Fact]
    public async Task A_US_idea_dearer_than_the_money_is_named_with_its_landed_cost()
    {
        var phone = await PhoneAsync();
        var idea = Assert.Single((await IdeasAsync()).Ideas);
        var days = idea.Arrives.To.DayNumber - Today.DayNumber + BudgetLimits_ArriveBefore;
        var budget = await factory.GetAsync<BudgetDto>($"/resell/budget?money=1000&risk=normal&kindPct=100&shopPct=100&days={days}&includeUsa=true");
        Assert.Empty(budget.Usa!.Lines);
        var dear = Assert.Single(budget.Usa.TooDear);
        Assert.Equal((phone, idea.Landed.TotalGel!.Value, 1000m), (dear.ProductId, dear.OnePiece, dear.Money));

        var enough = await factory.GetAsync<BudgetDto>($"/resell/budget?money=5000&risk=normal&kindPct=100&shopPct=100&days={days}&includeUsa=true");
        Assert.Empty(enough.Usa!.TooDear);
    }

    [Fact]
    public async Task A_late_US_offer_leaves_the_product_to_its_Georgian_line()
    {
        // The phone in two Georgian shops: a Georgian idea (2,899 against 3,499), and a US idea that leaves more for each lari.
        var barcode = ShopData.RealBarcode(486100000015);
        ShopDraft At(string shop, decimal price) =>
            new($"15|{shop.ToLowerInvariant()}", "Apple iPhone 15 128GB Black", price) { ShopName = shop, KindCode = "phones", Place = ShopPlace.SeenOnPricechek, Barcode = barcode };
        long phone;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stored = await new ShopIngestor(db).ApplyAsync(SourceCodes.Pricechek, null, [At("Apollotest", 2899), At("Othertest", 3499)], factory.Clock.GetUtcNow(), default);
            await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(stored.ProductIds, default);
            phone = await db.ShopItems.Where(i => i.ExternalId == "15|apollotest").Select(i => i.ProductId).SingleAsync();
        }
        var offer = await OfferAsync(Ebay, "p1", "Apple iPhone 15 128GB Unlocked", 629, "phones", 0.5m, rank: 1);
        await SameAsync(phone, offer.UsKey);
        var arrives = Assert.Single((await IdeasAsync()).Ideas).Arrives.To;
        var days = arrives.DayNumber - Today.DayNumber + BudgetLimits_ArriveBefore - 1;

        var late = await factory.GetAsync<BudgetDto>($"/resell/budget?money=5000&risk=normal&kindPct=100&shopPct=100&days={days}&includeUsa=true");
        Assert.Equal(phone, Assert.Single(late.Lines).Idea.Line.ProductId);
        Assert.Empty(late.Usa!.Lines);
        Assert.Empty(late.Usa.Late); // placed as a Georgian line: no "not placed: arrives too late"
        Assert.DoesNotContain(late.NotPlacedWhy, w => w.Code == BudgetLimit.ArrivesLate);
    }

    // ---- 7, 9: sign I of the niches, from the database ----

    private async Task<NicheSign?> FromUsaAsync()
    {
        using var scope = factory.Services.CreateScope();
        var niches = scope.ServiceProvider.GetRequiredService<INicheService>();
        await niches.CalculateAsync(default);
        return (await niches.GetOneAsync("phones", default))?.Signs.SingleOrDefault(s => s.Code == NicheSignCode.FromUsa);
    }

    [Fact]
    public async Task Sign_I_counts_eBay_pairs_with_Normal_never_Best_Buy_and_nothing_while_the_USA_is_off()
    {
        // 8 phones in two shops; 4 paired with eBay offers, of which 3 are ideas from the USA and one costs more landed than the Georgian shop asks.
        string[] models = ["15 128GB", "15 256GB", "14 128GB", "14 256GB", "13 128GB", "13 256GB", "16 128GB", "16 256GB"];
        decimal[] usd = [400, 420, 380, 1500];
        var phones = new List<long>();
        for (var i = 0; i < models.Length; i++)
            phones.Add(await ReadAsync(i % 2 == 0 ? "skhivistore.ge" : "alta", $"n{i}", $"Apple iPhone {models[i]} Black", 2899, ShopData.RealBarcode(486100000100 + i), "Apple", kind: "phones"));
        for (var i = 0; i < usd.Length; i++)
            await SameAsync(phones[i], (await OfferAsync(Ebay, $"e{i}", $"Apple iPhone {models[i]} Unlocked", usd[i], "phones", 0.5m, rank: 1)).UsKey);
        Assert.Equal((3, 4), await IdeasAsync() is var ideas ? (ideas.Total, ideas.Paired) : default);

        var sign = await FromUsaAsync();
        Assert.Equal((true, false, 3, 4), (sign!.Met, sign.MetCareful, sign.Count, sign.Of));
        Assert.Equal(phones.Take(3), sign.Goods);
        Assert.NotEmpty((await factory.GetAsync<BudgetDto>("/resell/budget?money=5000&risk=normal&kindPct=100&shopPct=100&days=90&includeUsa=true")).Usa!.Lines);

        // The USA switched off: the offers and answers stay, and no sign.
        await using (var db = factory.Db())
        {
            var settings = await db.Settings.SingleAsync();
            settings.Data = settings.Data with { Markets = [MarketCodes.Georgia] };
            await db.SaveChangesAsync();
        }
        Assert.Null(await FromUsaAsync());

        // On again with Best Buy offers paired by their UPC alone: display only, so no sign and no budget line.
        await ResetAsync(factory);
        await using (var db = factory.Db())
            await db.Database.ExecuteSqlRawAsync("truncate market_pairs restart identity cascade");
        for (var i = 0; i < usd.Length; i++)
            await OfferAsync(BestBuy, $"b{i}", $"Apple - iPhone {models[i]}", usd[i], "phones", 0.5m, gtin: ShopData.RealBarcode(486100000100 + i));
        Assert.Equal(PairWay.Barcode, Assert.Single((await factory.GetAsync<AbroadBlockDto>($"/abroad/products/{phones[0]}")).Parts.SelectMany(p => p.Lines)).Way);
        Assert.Null(await FromUsaAsync());
        var budget = await factory.GetAsync<BudgetDto>("/resell/budget?money=5000&risk=normal&kindPct=100&shopPct=100&days=90&includeUsa=true");
        Assert.Equal((0, 0), (budget.Usa!.Lines.Count, budget.Usa.Late.Count));
    }

    private const int BudgetLimits_ArriveBefore = 7;
}
