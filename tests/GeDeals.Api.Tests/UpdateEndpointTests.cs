using System.Net;
using GeDeals.Core.Contracts;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Api.Tests;

/// <summary>The addresses below /api/shops/updates (docs/PLAN_0.10.md, section 7.4). The rules of the reading are in ShopUpdateTests.</summary>
public class UpdateEndpointTests : IAsyncLifetime
{
    private static readonly HttpMethod Get = HttpMethod.Get, Post = HttpMethod.Post;
    private readonly ApiFactory _app = new();

    public Task InitializeAsync() => _app.InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private async Task ReadMilkAsync()
    {
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await new ShopIngestor(db).ApplyAsync("2nabiji", null, [ShopData.Milk("2nabiji", 4), ShopData.Milk("2nabiji", 5, number: 2)], _app.Clock.GetUtcNow(), default);
        await scope.ServiceProvider.GetRequiredService<IShopPriceService>().RecalculateAsync(stored.ProductIds, default);
    }

    private static UpdateInputDto Product(long id, bool tomorrow = false) => new(UpdateScope.Product, id, null, null, null, tomorrow);

    [Fact]
    public async Task What_cannot_be_read_is_refused_with_its_field()
    {
        foreach (var (input, field) in new (UpdateInputDto, string)[]
                 {
                     (new(UpdateScope.Product, null, null, null, null, false), "productId"),
                     (Product(999), "productId"),
                     (new(UpdateScope.Search, null, null, null, null, false), "find"),
                     (new(UpdateScope.Search, null, "q=milk&min=much", null, null, false), "find"),
                     (new(UpdateScope.Search, null, "kind=starships", null, null, false), "kind"),
                     (new(UpdateScope.Site, null, null, null, null, false), "source"),
                     (new(UpdateScope.Site, null, null, "nowhere", null, false), "source"),
                     (new(UpdateScope.Site, null, null, SourceCodes.MyAuto, null, false), "source"), // no shop
                     (new(UpdateScope.Site, null, null, SourceCodes.Nabiji, "starships", false), "kind"),
                 })
        {
            Assert.Equal([field], await _app.RefusedAsync(Post, "/shops/updates/estimate", input));
            Assert.Equal([field], await _app.RefusedAsync(Post, "/shops/updates", input));
        }
    }

    [Fact]
    public async Task An_app_that_reads_no_site_takes_no_update()
    {
        await ReadMilkAsync();
        _app.Queue.ReadsSites = false;
        var refused = await _app.SendAsync<UpdateRefusedDto>(Post, "/shops/updates", Product(1), HttpStatusCode.Conflict);
        Assert.Equal(UpdateRefusal.Off, refused.Problem);
    }

    /// <summary>Every shop is Georgian: with Georgia off no update would ever start (docs/PLAN_0.11.md, section 4.2).</summary>
    [Fact]
    public async Task With_Georgia_off_no_update_is_taken()
    {
        await ReadMilkAsync();
        _app.Queue.ReadsSites = true;
        await using (var db = _app.Db())
        {
            var settings = await db.Settings.SingleAsync();
            settings.Data = settings.Data with { Markets = [MarketCodes.Usa] };
            await db.SaveChangesAsync();
        }
        var refused = await _app.SendAsync<UpdateRefusedDto>(Post, "/shops/updates", Product(1, tomorrow: true), HttpStatusCode.Conflict);
        Assert.Equal(UpdateRefusal.GeorgiaOff, refused.Problem);
        Assert.Empty(await _app.GetAsync<UpdateDto[]>("/shops/updates"));
    }

    [Fact]
    public async Task An_update_is_asked_once_seen_and_stopped()
    {
        await ReadMilkAsync();
        _app.Queue.ReadsSites = true;

        // The tests have no shop reader: the site is "not now", and nothing is read today.
        var plan = await _app.SendAsync<UpdatePlanDto>(Post, "/shops/updates/estimate", Product(1), HttpStatusCode.OK);
        Assert.Empty(plan.Sites);
        Assert.Equal(("2nabiji", UpdateReason.Broken), Assert.Single(plan.NotNow) is var n ? (n.Source, n.Reason) : default);
        Assert.Equal(UpdateRefusal.Nothing, (await _app.SendAsync<UpdateRefusedDto>(Post, "/shops/updates", Product(1), HttpStatusCode.Conflict)).Problem);

        var update = await _app.SendAsync<UpdateDto>(Post, "/shops/updates", Product(1, tomorrow: true), HttpStatusCode.Accepted);
        Assert.Equal((UpdateState.Waiting, "Milk, Atena, 1.2%, 1 l", 1L), (update.State, update.Name, update.ProductId!.Value));
        Assert.Equal(TbilisiTime.StartOfDayUtc(TbilisiTime.Today(_app.Clock).AddDays(1)), update.NotBefore);
        var same = await _app.SendAsync<UpdateRefusedDto>(Post, "/shops/updates", Product(1, tomorrow: true), HttpStatusCode.Conflict);
        Assert.Equal((UpdateRefusal.Same, update.Id), (same.Problem, same.Id!.Value));

        Assert.Equal([update.Id], (await _app.GetAsync<UpdateDto[]>("/shops/updates")).Select(u => u.Id));
        Assert.Equal(update.Name, (await _app.GetAsync<UpdateDto>($"/shops/updates/{update.Id}")).Name);
        var stopped = await _app.SendAsync<UpdateDto>(Post, $"/shops/updates/{update.Id}/stop", new { });
        Assert.Equal(UpdateState.Nothing, stopped.State);
        Assert.NotNull(stopped.FinishedAt);
        Assert.Empty(await _app.GetAsync<UpdateDto[]>("/shops/updates"));
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Get, "/shops/updates/999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.SendAsync(Post, "/shops/updates/999/stop")).StatusCode);
    }

    [Fact]
    public async Task A_search_updates_the_goods_of_its_page()
    {
        await ReadMilkAsync();
        var plan = await _app.SendAsync<UpdatePlanDto>(Post, "/shops/updates/estimate", new UpdateInputDto(UpdateScope.Search, null, "?kind=milk&order=price", null, null, false));
        Assert.Equal([1L, 2L], Assert.Single(plan.NotNow).Items.Order());
        // A typed search is data.
        Assert.Equal(HttpStatusCode.OK, (await _app.SendAsync(Post, "/shops/updates/estimate", new UpdateInputDto(UpdateScope.Search, null, "q=" + Uri.EscapeDataString("'; drop table x; --"), null, null, false))).StatusCode);
    }
}
