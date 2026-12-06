using System.Net;
using System.Text.Json;
using GeDeals.Core.Config;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Tests;

/// <summary>The endpoints of the niches (docs/PLAN_MARKET.md, section 10). The calculation itself is tested in GeDeals.Valuation.Tests.</summary>
public class NicheEndpointTests : IAsyncLifetime
{
    private static readonly HttpMethod Get = HttpMethod.Get, Post = HttpMethod.Post, Put = HttpMethod.Put;
    private static readonly DateOnly Today = new(2026, 12, 2);
    private const string Tvs = "tvs|brand=samsung";
    private readonly ApiFactory _app = new();

    public Task InitializeAsync() => _app.InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    /// <summary>A stored niche with a sign that "Normal" takes alone, and one thing to begin with.</summary>
    private Task NicheAsync() => _app.SaveAsync(new Niche
    {
        Key = Tvs, KindCode = "tvs", Facts = new() { ["brand"] = "Samsung" }, Goods = 9, Sellers = 2, State = NicheState.Begin, BeginGel = 1269, CalculatedOn = Today, FirstShownOn = Today,
        Signs = JsonSerializer.SerializeToElement(new[] { new NicheSign(NicheSignCode.OtherShops, true, false, 5, 9, 120, null, null, null, ["Alta"], [1]) }, JsonDefaults.Storage),
        Against = JsonSerializer.SerializeToElement(new[] { NicheDoubt.BuyerCanToo }, JsonDefaults.Storage),
        Ideas = JsonSerializer.SerializeToElement(new[] { new NicheIdea(1, "Samsung Crystal UHD 55", "Alta", 1269, 1600, ResellReason.OtherShop, "Zoommer", 228, 1327.37m) }, JsonDefaults.Storage),
    });

    [Fact]
    public async Task Choices_are_checked_and_remembered()
    {
        var none = await _app.GetAsync<NichesDto>("/resell/niches");
        Assert.Equal((0, 0, 0, (DateOnly?)null, 2000m, 60, NicheRisk.Careful), (none.Begin.Count, none.Watch.Count, none.Early.Count, none.CalculatedOn, none.Choices.Money, none.Choices.Days, none.Choices.Risk));
        foreach (var (wrong, field) in new[] { ("money=0", "money"), ("days=3", "days"), ("kinds=starships", "kinds"), ("risk=wild", "risk"), ("condition=copy", "condition") })
            Assert.Equal([field], await _app.RefusedAsync(Get, "/resell/niches?" + wrong, new { }));
        Assert.Equal(["days"], await _app.RefusedAsync(Put, "/resell/niches/choices", new NicheChoices { Days = 400 }));

        var saved = await _app.SendAsync<NicheChoices>(Put, "/resell/niches/choices", new NicheChoices { Money = 500, Kinds = ["tech", "tech"], Risk = NicheRisk.Open, Condition = ShopCondition.Used });
        Assert.Equal(["tech"], saved.Kinds);
        var asked = await _app.GetAsync<NichesDto>("/resell/niches?money=900&condition=both");
        Assert.Equal((900m, NicheRisk.Open, (ShopCondition?)null, "tech"), (asked.Choices.Money, asked.Choices.Risk, asked.Choices.Condition, asked.Choices.Kinds.Single()));
        // The settings page of the shops does not change them.
        var settings = await _app.GetAsync<ShopSettings>("/shops/settings");
        await _app.SendAsync<ShopSettings>(Put, "/shops/settings", settings with { Niches = new() });
        Assert.Equal(500, (await _app.GetAsync<NichesDto>("/resell/niches")).Choices.Money);
    }

    [Fact]
    public async Task A_niche_is_shown_followed_hidden_and_planned()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Get, "/resell/niches/" + Uri.EscapeDataString(Tvs))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Post, $"/resell/niches/{Uri.EscapeDataString(Tvs)}/follow")).StatusCode);
        await NicheAsync();

        Assert.Empty((await _app.GetAsync<NichesDto>("/resell/niches")).Begin); // "Careful" wants a second sign
        var shown = await _app.GetAsync<NichesDto>("/resell/niches?risk=normal");
        var niche = Assert.Single(shown.Begin);
        Assert.Equal(("TVs, Samsung", "Samsung", 1269m, 1, 228m, 1327.37m), (niche.Name, niche.Brand, niche.Begin, niche.BeginCount, niche.LeftOver, niche.LeavesNothing));
        Assert.Equal((0, 2000m, 1), await _app.GetAsync<NichesDto>("/resell/niches?risk=normal&money=1000") is var poor ? (poor.Begin.Count, poor.More.Money, poor.More.WithMoney) : default);
        Assert.Empty((await _app.GetAsync<NichesDto>("/resell/niches?risk=normal&kinds=food")).Begin);

        var path = "/resell/niches/" + Uri.EscapeDataString(Tvs);
        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Post, path + "/follow")).StatusCode);
        Assert.True((await _app.GetAsync<NicheDto>(path)).Followed);
        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(Post, path + "/hide")).StatusCode);
        Assert.Equal((0, 1), await _app.GetAsync<NichesDto>("/resell/niches?risk=normal") is var hidden ? (hidden.Begin.Count, hidden.Hidden) : default);
        Assert.Equal(Tvs, Assert.Single((await _app.GetAsync<NichesDto>("/resell/niches?risk=normal&hidden=true")).Begin).Key); // to bring it back
        await _app.SendAsync(Post, path + "/show");
        Assert.Single((await _app.GetAsync<NichesDto>("/resell/niches?risk=normal")).Begin);

        // A plan from a niche keeps its reason, and the ideas can be asked by niche.
        var flip = new FlipInputDto(null, "TV", Categories.Electronics, 1269, Today, "Alta", [], null, null, null, null, null, 1, Planned: true,
            Evidence: new(ResellReason.OtherShop, 1600, "Zoommer", Today, Niche: Tvs));
        Assert.Equal(Tvs, (await _app.SendAsync<FlipDto>(Post, "/flips", flip, HttpStatusCode.Created)).Evidence!.Niche);
        Assert.Equal(["evidence"], await _app.RefusedAsync(Post, "/flips", flip with { Evidence = flip.Evidence! with { Niche = "tvs|brand=lg" } }));
        Assert.Equal(0, (await _app.GetAsync<ResellIdeasDto>("/resell/ideas?niche=" + Uri.EscapeDataString(Tvs))).Total);
        Assert.Equal(["niche"], await _app.RefusedAsync(Get, "/resell/ideas?niche=tvs", new { }));
    }
}
