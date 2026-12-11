using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using GeDeals.Collectors.Http;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors.Tests.Shops;

/// <summary>
/// The list of US shops (docs/PLAN_0.14.md, section 6.7): the owner's file, the offline filter, the DNS check, the check step with its states, the groups and
/// their places, the share of the day, and the monthly refresh. Real services on a test database; the network and DNS are made up, nothing goes out.
/// </summary>
[Collection(UsRowsCollection.Name)]
public class UsListTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private const string Open = "User-agent: *\nAllow: /\n";

    // ---- what needs no database ----

    [Fact]
    public void A_file_gives_only_host_names_and_drops_every_other_column()
    {
        var file = "domain,email,phone\nshop-a.com,owner@shop-a.com,+1 555 0100\nhttps://www.shop-b.com/collections/all,sales@shop-b.com,555\n\n\"shop-c.com\",x@y.com,1\nnot a host,,\n";
        var (hosts, noHost, tooMany) = UsList.Read(new StringReader(file));
        Assert.Equal(["shop-a.com", "www.shop-b.com", "shop-c.com"], hosts);
        Assert.Equal((2, 0), (noHost, tooMany)); // the header and "not a host"
        Assert.DoesNotContain(hosts, h => h.Contains('@'));
    }

    [Fact]
    public void A_file_of_more_than_200000_lines_is_cut_and_says_how_many()
    {
        var file = string.Join('\n', Enumerable.Range(1, UsList.MostLines + 5).Select(i => $"shop-{i}.com"));
        var (hosts, _, tooMany) = UsList.Read(new StringReader(file));
        Assert.Equal((UsList.MostLines, 5), (hosts.Count, tooMany));
    }

    [Fact]
    public void The_offline_filter_drops_by_reason_and_keeps_the_order_of_the_file()
    {
        string[] file =
        [
            "shop.example.co.uk", "www.walmart.com", "a-shop.com", "a-shop.com", "www.a-shop.com", "fangamer.myshopify.com", "lone.myshopify.com", "maple.ca",
            "cool.co", "known.com", "www.known-two.com", "b-shop.us", "store.de", "gear.com.au",
        ];
        var (kept, dropped) = UsList.Filter(file, new HashSet<string> { "www.fangamer.com", "known.com", "known-two.com" });
        Assert.Equal(["a-shop.com", "lone.myshopify.com", "cool.co", "b-shop.us"], kept);
        Assert.Equal(4, dropped[UsDrop.NotUs]);
        Assert.Equal(1, dropped[UsDrop.NeverRead]);
        Assert.Equal(2, dropped[UsDrop.Duplicate]); // "a-shop.com" twice, and with "www."
        Assert.Equal(2, dropped[UsDrop.Known]);
        Assert.Equal(1, dropped[UsDrop.MyShopify]);
    }

    [Theory]
    [InlineData("23.227.38.32", true)]
    [InlineData("23.227.38.255", true)]
    [InlineData("2620:127:f00f::1", true)]
    [InlineData("2620:127:f00f:e::5", true)]
    [InlineData("::ffff:23.227.38.65", true)]
    [InlineData("23.227.39.1", false)]
    [InlineData("2606:4700::1", false)]
    [InlineData("2620:127:f00e::1", false)]
    public void Shopify_addresses_are_its_own_two_networks(string address, bool shopify) =>
        Assert.Equal(shopify, UsList.IsShopifyAddress(IPAddress.Parse(address)));

    [Fact]
    public void The_meta_says_name_country_currency_size_and_shipping_and_never_the_city()
    {
        var meta = UsList.Meta(SiteHarness.Fixture("us/meta.json"))!;
        Assert.Equal(("Made Up Games", "US", "USD", true, (int?)1305), (meta.Name, meta.Country, meta.Currency, meta.ShipsToUs, meta.ProductsCount));
        Assert.Null(UsList.Judge(meta));
        Assert.DoesNotContain(typeof(UsMeta).GetProperties(), p => p.Name is "City" or "Province" or "Email" or "Phone");
        Assert.Null(UsList.Meta("""{"name":"A blog","country":"US"}""")); // no Shopify fields
        Assert.Null(UsList.Meta("<html></html>"));
    }

    [Theory]
    [InlineData("CA", "CAD", "[\"CA\"]", 500, UsShopState.NotUsa)]
    [InlineData("US", "EUR", "[\"US\"]", 500, UsShopState.NotDollars)]
    [InlineData("ES", "EUR", "[\"ES\"]", 500, UsShopState.NotUsa)] // the country is judged first
    [InlineData("US", "USD", "[\"CA\"]", 500, UsShopState.NotUsa)]
    [InlineData("US", "USD", "[\"US\"]", 8, UsShopState.TooSmall)]
    [InlineData("US", "USD", "[\"*\"]", 50, null)]
    public void A_shop_is_kept_only_in_the_USA_in_dollars_shipping_in_the_USA_with_50_products(string country, string currency, string ships, int count, UsShopState? state)
    {
        var meta = UsList.Meta(MetaJson(country, currency, ships, count))!;
        Assert.Equal(state, UsList.Judge(meta)?.State);
    }

    [Fact]
    public void The_group_is_the_most_common_of_the_first_page()
    {
        var page = Enumerable.Range(1, 200).Select(i => Draft($"Canon EOS R{i % 9} Mirrorless Camera Body", "Mirrorless Cameras"))
            .Concat(Enumerable.Range(1, 50).Select(i => Draft($"Canon LP-E6NH Battery {i}", "Batteries"))).ToList();
        Assert.Equal("cameras", UsList.GroupOf(page, null)?.Code);
        Assert.Null(UsList.GroupOf([Draft("A novel of the sea", "Books"), Draft("Coffee beans 1 kg", "Coffee")], null));
    }

    [Fact]
    public void The_kind_of_a_group_counts_also_for_the_kinds_below_it()
    {
        Assert.Equal("phones", UsList.GroupOfKind("phones")?.Code);
        Assert.Equal("cameras", UsList.GroupOfKind("cameras")?.Code);
        Assert.Null(UsList.GroupOfKind("food"));
        Assert.All(UsShops.Groups.SelectMany(g => g.Kinds), k => Assert.NotNull(ShopKinds.Find(k)));
    }

    [Fact]
    public void The_days_left_are_an_estimate_at_the_share_of_a_day()
    {
        Assert.Equal(15, UsBudget.DaysLeft(20_000, 3000));
        Assert.Null(UsBudget.DaysLeft(0, 3000));
        Assert.Null(UsBudget.DaysLeft(100, 0));
    }

    // ---- with a database ----

    [Fact]
    public async Task An_import_keeps_only_host_names_and_counts_what_it_dropped()
    {
        await using var h = await HarnessAsync();
        await AddCandidateAsync(h, "known-shop.com");
        await using var db = h.Db();
        var file = "domain,email,phone\nshop-a.com,owner@shop-a.com,+1 555 0100\nshop.example.co.uk,a@b.com,1\nwww.walmart.com,,\nshop-a.com,,\nwww.known-shop.com,,\nshop-b.com,c@d.com,2\n";
        var result = await UsImport.AddAsync(db, new StringReader(file), @"C:\Users\someone\Downloads\hosts.csv", true, h.Clock.GetUtcNow(), default);
        Assert.Equal((2, 1, 1, 1, 1, 1, true), (result.Kept, result.NoHost, result.Duplicate, result.Known, result.NeverRead, result.NotUs, result.DnsCheck));
        var shops = await db.UsShops.AsNoTracking().Where(s => s.FromList == "hosts.csv" && s.Host != "known-shop.com").OrderBy(s => s.Rank).ToListAsync();
        // After the host already waiting.
        Assert.Equal([("shop-a.com", 2), ("shop-b.com", 3)], shops.Select(s => (s.Host, s.Rank!.Value)));
        Assert.All(shops, s => Assert.Equal((UsShopState.Waiting, true), (s.State, s.DnsCheck)));
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>("""select count(*)::int as "Value" from us_shops t where t::text like '%@%' or t::text like '%555%' or t::text like '%someone%'""").SingleAsync());
    }

    [Fact]
    public async Task A_candidate_that_passes_is_kept_with_a_source_of_market_US_and_never_a_shop()
    {
        await using var h = await HarnessAsync();
        await AddCandidateAsync(h, "www.made-up-games.com");
        h.Answer = Shop(meta: _ => Json(SiteHarness.Fixture("us/meta.json")), page: _ => Json(Cameras(240, grams: 300)));
        Assert.True(await StepAsync(h));

        Assert.Equal(["/robots.txt", "/meta.json", "/products.json?limit=250&page=1"], h.Sent.Select(r => new Uri(r.Url).PathAndQuery));
        await using var db = h.Db();
        var shop = await db.UsShops.AsNoTracking().SingleAsync(s => s.Host == "www.made-up-games.com");
        Assert.Equal((UsShopState.Ok, "cameras", "made-up-games.com", "Made Up Games", 1305), (shop.State, shop.GroupCode, shop.SourceCode, shop.Name, shop.ProductsCount!.Value));
        Assert.Equal((h.Clock.Today(), h.Clock.Today().AddMonths(1), 1m), (shop.CheckedOn!.Value, shop.NextCheckOn!.Value, shop.GramsShare!.Value));
        var source = await db.Sources.AsNoTracking().SingleAsync(s => s.Code == "made-up-games.com");
        Assert.Equal((MarketCodes.Usa, UsShops.Reader, true), (source.Market, source.Reader, source.Enabled));
        Assert.False(await db.Shops.AnyAsync(s => s.Code == "made-up-games.com"));
        Assert.NotNull(ShopSites.Find("made-up-games.com"));
        // City and province of /meta.json are in no table.
        foreach (var table in new[] { "us_shops", "sources", "shops", "source_usage", "collection_runs" })
            Assert.Equal(0, await db.Database.SqlQueryRaw<int>($"""select count(*)::int as "Value" from "{table}" t where t::text like '%Springfield%' or t::text like '%Oregon%'""").SingleAsync());
        // Three requests, once: nothing is asked of it again by the check.
        Assert.False(await StepAsync(h));
        Assert.Equal(3, h.Sent.Count);
        Assert.Equal(3, await db.UsHours.SumAsync(x => x.Checks));
    }

    [Theory]
    [InlineData("CA", "CAD", 500, UsShopState.NotUsa, "The shop is in CA")]
    [InlineData("US", "EUR", 500, UsShopState.NotDollars, "Prices in EUR")]
    [InlineData("US", "USD", 8, UsShopState.TooSmall, "8 products, fewer than 50")]
    public async Task A_meta_that_does_not_fit_ends_the_check_after_two_requests(string country, string currency, int count, UsShopState state, string reason)
    {
        await using var h = await HarnessAsync();
        await AddCandidateAsync(h, "shop-a.com");
        h.Answer = Shop(meta: _ => Json(MetaJson(country, currency, $"[\"{country}\"]", count)), page: _ => throw new InvalidOperationException("No page expected."));
        Assert.True(await StepAsync(h));
        Assert.Equal(2, h.Sent.Count);
        var shop = await ShopAsync(h, "shop-a.com");
        Assert.Equal((state, reason, (string?)null), (shop.State, shop.Reason, shop.SourceCode));
        // Too small is looked at again after 90 days; the others only by a new file.
        Assert.Equal(state == UsShopState.TooSmall ? h.Clock.Today().AddDays(90) : null, shop.NextCheckOn);
    }

    [Fact]
    public async Task A_host_without_a_meta_is_no_Shopify_shop()
    {
        await using var h = await HarnessAsync();
        await AddCandidateAsync(h, "shop-a.com");
        await AddCandidateAsync(h, "shop-b.com", rank: 2);
        h.Answer = r => r.Url.EndsWith("/robots.txt") ? Text(Open) : r.Url.Contains("shop-a.com") ? new(HttpStatusCode.NotFound) { Content = new StringContent("") } : Json("""{"name":"A blog"}""");
        Assert.True(await StepAsync(h));
        Assert.True(await StepAsync(h));
        Assert.Equal(UsShopState.NotShopify, (await ShopAsync(h, "shop-a.com")).State);
        Assert.Equal(UsShopState.NotShopify, (await ShopAsync(h, "shop-b.com")).State);
        Assert.Equal(4, h.Sent.Count);
    }

    [Fact]
    public async Task A_robots_txt_that_forbids_ends_the_check_before_any_other_request()
    {
        await using var h = await HarnessAsync();
        await AddCandidateAsync(h, "shop-a.com");
        h.Answer = r => r.Url.EndsWith("/robots.txt") ? Text("User-agent: GeDealTracker\nDisallow: /products.json\n\nUser-agent: *\nAllow: /") : throw new InvalidOperationException("Only robots.txt.");
        Assert.True(await StepAsync(h));
        var shop = await ShopAsync(h, "shop-a.com");
        Assert.Equal((UsShopState.RobotsForbids, "robots.txt forbids it", h.Clock.Today().AddDays(90)), (shop.State, shop.Reason, shop.NextCheckOn!.Value));
        Assert.Single(h.Sent);
        // Looked at again after 90 days, and kept then if it allows.
        h.Clock.Advance(TimeSpan.FromDays(90));
        h.Answer = Shop(meta: _ => Json(SiteHarness.Fixture("us/meta.json")), page: _ => Json(Cameras(100)));
        Assert.True(await StepAsync(h));
        Assert.Equal(UsShopState.Ok, (await ShopAsync(h, "shop-a.com")).State);
    }

    [Fact]
    public async Task A_refusal_at_the_meta_is_final_and_its_page_is_never_asked()
    {
        await using var h = await HarnessAsync();
        await AddCandidateAsync(h, "shop-a.com");
        h.Answer = Shop(meta: _ => new(HttpStatusCode.Forbidden) { Content = new StringContent("") }, page: _ => throw new InvalidOperationException("No page expected."));
        Assert.True(await StepAsync(h));
        var shop = await ShopAsync(h, "shop-a.com");
        Assert.Equal((UsShopState.Refused, "Refused: HTTP 403"), (shop.State, shop.Reason));
        Assert.Equal(2, h.Sent.Count);
        h.Clock.Advance(TimeSpan.FromDays(400));
        Assert.False(await StepAsync(h));
        Assert.Equal(2, h.Sent.Count);
    }

    [Fact]
    public async Task A_password_page_ends_the_check_for_good()
    {
        await using var h = await HarnessAsync();
        await AddCandidateAsync(h, "shop-a.com");
        h.Answer = Shop(meta: _ => Redirect("/password"), page: _ => throw new InvalidOperationException("No page expected."));
        Assert.True(await StepAsync(h));
        Assert.Equal(UsShopState.PasswordPage, (await ShopAsync(h, "shop-a.com")).State);
    }

    [Fact]
    public async Task A_host_that_sends_us_elsewhere_has_moved_and_the_new_host_waits_in_its_place()
    {
        await using var h = await HarnessAsync();
        await AddCandidateAsync(h, "shop-a.com", rank: 5);
        h.Answer = r => r.Url.EndsWith("/robots.txt") ? Text(Open) : r.Url.StartsWith("https://shop-a.com/") ? Redirect("https://www.shop-a.com/meta.json") : throw new InvalidOperationException();
        Assert.True(await StepAsync(h));
        Assert.Equal((UsShopState.Moved, "Moved to www.shop-a.com"), await ShopAsync(h, "shop-a.com") is var a ? (a.State, a.Reason) : default);
        var b = await ShopAsync(h, "www.shop-a.com");
        Assert.Equal((UsShopState.Waiting, 5), (b.State, b.Rank!.Value));
    }

    [Fact]
    public async Task A_shop_that_refused_us_is_never_kept_again_under_its_other_name()
    {
        await using var h = await HarnessAsync();
        await AddCandidateAsync(h, "www.shop-a.com");
        await using (var db = h.Db())
        {
            db.UsShops.Add(new UsShop { Host = "shop-a.com", State = UsShopState.Refused, Reason = "Refused: HTTP 403", AddedAt = h.Clock.GetUtcNow() });
            await DatabaseSeeder.SaveRowsAsync(db, [UsShops.RowOf("shop-a.com", "Shop A")], default);
            await db.SaveChangesAsync();
            await db.Sources.Where(s => s.Code == "shop-a.com").ExecuteUpdateAsync(s => s.SetProperty(x => x.Enabled, false).SetProperty(x => x.BlockedAt, h.Clock.GetUtcNow())
                .SetProperty(x => x.BlockedKind, StopKind.Refused).SetProperty(x => x.BlockedReason, "Refused: HTTP 403"));
        }
        h.Answer = Shop(meta: _ => Json(SiteHarness.Fixture("us/meta.json")), page: _ => Json(Cameras(240)));
        Assert.True(await StepAsync(h));

        var shop = await ShopAsync(h, "www.shop-a.com");
        Assert.Equal((UsShopState.Refused, "Refused: HTTP 403"), (shop.State, shop.Reason));
        await using var check = h.Db();
        var source = await check.Sources.AsNoTracking().SingleAsync(s => s.Code == "shop-a.com");
        Assert.Equal((false, StopKind.Refused), (source.Enabled, source.BlockedKind));
    }

    [Fact]
    public async Task A_move_to_the_other_name_of_a_known_shop_adds_no_candidate()
    {
        await using var h = await HarnessAsync();
        await AddCandidateAsync(h, "shop-b.com");
        await using (var db = h.Db())
        {
            db.UsShops.Add(new UsShop { Host = "shop-a.com", State = UsShopState.Refused, Reason = "Refused: HTTP 403", AddedAt = h.Clock.GetUtcNow() });
            await db.SaveChangesAsync();
        }
        h.Answer = r => r.Url.EndsWith("/robots.txt") ? Text(Open) : r.Url.StartsWith("https://shop-b.com/") ? Redirect("https://www.shop-a.com/meta.json") : throw new InvalidOperationException();
        Assert.True(await StepAsync(h));
        Assert.Equal(UsShopState.Moved, (await ShopAsync(h, "shop-b.com")).State);
        await using var check = h.Db();
        Assert.False(await check.UsShops.AnyAsync(s => s.Host == "www.shop-a.com"));
    }

    [Fact]
    public async Task The_hosts_of_a_second_file_wait_after_those_of_the_first()
    {
        await using var h = await HarnessAsync();
        await using var db = h.Db();
        await UsImport.AddAsync(db, new StringReader("shop-a.com\nshop-b.com\n"), "first.txt", false, h.Clock.GetUtcNow(), default);
        await UsImport.AddAsync(db, new StringReader("shop-c.com\n"), "second.txt", false, h.Clock.GetUtcNow(), default);
        var ranks = await db.UsShops.AsNoTracking().OrderBy(s => s.Rank).Select(s => new { s.Host, s.Rank }).ToListAsync();
        Assert.Equal([("shop-a.com", 1), ("shop-b.com", 2), ("shop-c.com", 3)], ranks.Select(r => (r.Host, r.Rank!.Value)));
    }

    [Fact]
    public async Task A_robots_txt_that_sends_us_to_another_host_has_moved_and_the_new_host_waits_in_its_place()
    {
        await using var h = await HarnessAsync();
        await AddCandidateAsync(h, "shop-a.com", rank: 5);
        h.Answer = r => r.Url == "https://shop-a.com/robots.txt" ? Redirect("https://www.shop-a.com/robots.txt", HttpStatusCode.MovedPermanently) : throw new InvalidOperationException(r.Url);
        Assert.True(await StepAsync(h));
        Assert.Single(h.Sent);
        var a = await ShopAsync(h, "shop-a.com");
        Assert.Equal((UsShopState.Moved, "Moved to www.shop-a.com", 0), (a.State, a.Reason, a.CheckTries));
        var b = await ShopAsync(h, "www.shop-a.com");
        Assert.Equal((UsShopState.Waiting, 5), (b.State, b.Rank!.Value));
    }

    [Fact]
    public async Task No_usable_answer_is_asked_again_the_next_day_and_given_up_after_three_days()
    {
        await using var h = await HarnessAsync();
        await AddCandidateAsync(h, "shop-a.com");
        h.Answer = Shop(meta: _ => new(HttpStatusCode.BadGateway) { Content = new StringContent("") }, page: _ => throw new InvalidOperationException());
        for (var day = 1; day <= 3; day++)
        {
            Assert.True(await StepAsync(h));
            Assert.False(await StepAsync(h)); // not again the same day
            h.Clock.Advance(TimeSpan.FromDays(1));
        }
        var shop = await ShopAsync(h, "shop-a.com");
        Assert.Equal((UsShopState.NotShopify, "No usable answer on 3 days"), (shop.State, shop.Reason));
        Assert.Equal(3, h.Sent.Count(r => r.Url.EndsWith("/meta.json")));
    }

    [Fact]
    public async Task The_DNS_check_asks_no_shop_that_is_not_at_a_Shopify_address()
    {
        await using var h = await HarnessAsync();
        await AddCandidateAsync(h, "elsewhere.com", rank: 1, dns: true);
        await AddCandidateAsync(h, "nowhere.com", rank: 2, dns: true);
        await AddCandidateAsync(h, "on-shopify.com", rank: 3, dns: true);
        h.Dns.Addresses["elsewhere.com"] = ["2606:4700::1"];
        h.Dns.Addresses["on-shopify.com"] = ["23.227.38.32", "2620:127:f00f::1"];
        h.Answer = Shop(meta: _ => Json(SiteHarness.Fixture("us/meta.json")), page: _ => Json(Cameras(100)));
        Assert.True(await StepAsync(h));
        Assert.Equal(["elsewhere.com", "nowhere.com", "on-shopify.com"], h.Dns.Asked);
        Assert.Equal((UsShopState.NotShopify, "Not at a Shopify address (DNS check)"), await ShopAsync(h, "elsewhere.com") is var a ? (a.State, a.Reason) : default);
        Assert.Equal((UsShopState.NotShopify, "No address (DNS check)"), await ShopAsync(h, "nowhere.com") is var b ? (b.State, b.Reason) : default);
        Assert.Equal(UsShopState.Ok, (await ShopAsync(h, "on-shopify.com")).State);
        Assert.All(h.Sent, r => Assert.StartsWith("https://on-shopify.com/", r.Url));
    }

    [Fact]
    public async Task A_DNS_error_that_is_not_no_such_name_leaves_the_host_waiting_and_ends_the_step()
    {
        await using var h = await HarnessAsync();
        await AddCandidateAsync(h, "gone.com", rank: 1, dns: true);
        await AddCandidateAsync(h, "offline.com", rank: 2, dns: true);
        await AddCandidateAsync(h, "later.com", rank: 3, dns: true);
        h.Dns.Errors["gone.com"] = System.Net.Sockets.SocketError.HostNotFound;
        h.Dns.Errors["offline.com"] = System.Net.Sockets.SocketError.TryAgain;
        Assert.False(await StepAsync(h)); // nothing was sent: the lane pauses
        Assert.Equal(["gone.com", "offline.com"], h.Dns.Asked);
        Assert.Equal((UsShopState.NotShopify, "No address (DNS check)"), await ShopAsync(h, "gone.com") is var a ? (a.State, a.Reason) : default);
        Assert.Equal((UsShopState.Waiting, true), await ShopAsync(h, "offline.com") is var b ? (b.State, b.DnsCheck) : default);
        Assert.Equal((UsShopState.Waiting, true), await ShopAsync(h, "later.com") is var c ? (c.State, c.DnsCheck) : default);
        Assert.Empty(h.Sent);
    }

    [Fact]
    public async Task A_full_group_makes_a_shop_wait_and_a_place_that_frees_takes_it()
    {
        await using var h = await HarnessAsync();
        await SettingsAsync(h, new() { ["cameras"] = new(true, 0) });
        await AddCandidateAsync(h, "shop-a.com");
        h.Answer = Shop(meta: _ => Json(SiteHarness.Fixture("us/meta.json")), page: _ => Json(Cameras(100)));
        Assert.True(await StepAsync(h));
        var waiting = await ShopAsync(h, "shop-a.com");
        Assert.Equal((UsShopState.GroupFull, "cameras", (string?)null), (waiting.State, waiting.GroupCode, waiting.SourceCode));

        await SettingsAsync(h, new() { ["cameras"] = new(true, 100) });
        var sent = h.Sent.Count;
        await StepAsync(h);
        var kept = await ShopAsync(h, "shop-a.com");
        Assert.Equal((UsShopState.Ok, "shop-a.com"), (kept.State, kept.SourceCode));
        Assert.Equal(h.Clock.Today().AddMonths(1), kept.NextCheckOn); // its monthly refresh, a month after its check
        Assert.Equal(sent, h.Sent.Count); // it was checked already
    }

    [Fact]
    public async Task A_shop_of_other_goods_is_not_kept()
    {
        await using var h = await HarnessAsync();
        await AddCandidateAsync(h, "shop-a.com");
        h.Answer = Shop(meta: _ => Json(SiteHarness.Fixture("us/meta.json")), page: _ => Json(Products(Enumerable.Range(1, 60).Select(i => Product(i, $"Ethiopian coffee beans {i} lb", "Coffee")).ToArray())));
        Assert.True(await StepAsync(h));
        Assert.Equal(UsShopState.OtherGoods, (await ShopAsync(h, "shop-a.com")).State);
    }

    [Fact]
    public async Task The_check_gets_only_the_share_that_reading_leaves_and_never_more_than_3000()
    {
        await using var h = await HarnessAsync();
        await AddCandidateAsync(h, "shop-a.com");
        h.Answer = Shop(meta: _ => Json(SiteHarness.Fixture("us/meta.json")), page: _ => Json(Cameras(100)));
        var hour = UsDoor.HourOf(h.Clock.GetUtcNow());
        await using (var db = h.Db())
        {
            // 3,000 check requests already today.
            db.UsHours.Add(new UsHour { Hour = hour.AddHours(-2), Requests = 3000, Checks = 3000 });
            await db.SaveChangesAsync();
        }
        Assert.False(await StepAsync(h));
        Assert.Empty(h.Sent);

        // Reading due today needs nearly all of the day: 290 kept shops of 5,000 products, 21 requests each.
        await using (var db = h.Db())
        {
            await db.UsHours.ExecuteDeleteAsync();
            for (var i = 1; i <= 290; i++)
            {
                var host = $"big-{i}.com";
                db.Sources.Add(new Source { Code = host, Name = host, BaseUrl = "https://" + host, ConnectorLevel = 1, Reader = UsShops.Reader, Market = MarketCodes.Usa, DailyPageLimit = 20, MinSecondsBetweenRequests = 6, Enabled = true });
                db.UsShops.Add(new UsShop { Host = host, State = UsShopState.Ok, GroupCode = "home", Currency = "USD", SourceCode = host, ProductsCount = 5000, AddedAt = h.Clock.GetUtcNow() });
            }
            await db.SaveChangesAsync();
            Assert.Equal(290 * 21, await UsBudget.ReadingDueAsync(db, h.Clock.Today(), default));
            Assert.Equal(0, (await UsBudget.TodayAsync(db, h.Clock.GetUtcNow(), default)).Share);
        }
        Assert.False(await StepAsync(h));
        Assert.Empty(h.Sent);
    }

    [Fact]
    public async Task The_check_stops_at_the_hour_limit_and_while_the_lane_waits()
    {
        await using var h = await HarnessAsync();
        await AddCandidateAsync(h, "shop-a.com");
        h.Answer = Shop(meta: _ => Json(SiteHarness.Fixture("us/meta.json")), page: _ => Json(Cameras(100)));
        await using (var db = h.Db())
        {
            db.UsHours.Add(new UsHour { Hour = UsDoor.HourOf(h.Clock.GetUtcNow()), Requests = DailyPages.UsAnHour });
            await db.SaveChangesAsync();
        }
        Assert.False(await StepAsync(h));
        await using (var db = h.Db())
        {
            await db.UsHours.ExecuteDeleteAsync();
            var row = await db.Settings.SingleAsync();
            row.UsLane = new UsLaneState { WaitUntil = h.Clock.GetUtcNow().AddMinutes(10) };
            await db.SaveChangesAsync();
        }
        Assert.False(await StepAsync(h));
        Assert.Empty(h.Sent);
        Assert.Equal(UsShopState.Waiting, (await ShopAsync(h, "shop-a.com")).State);
    }

    [Fact]
    public async Task The_refresh_drops_a_shop_that_changed_and_the_next_of_its_group_takes_the_place()
    {
        await using var h = await HarnessAsync();
        await SettingsAsync(h, new() { ["cameras"] = new(true, 100) });
        var kept = await AddKeptAsync(h, "kept-shop.com", "cameras", nextCheckOn: h.Clock.Today());
        await using (var db = h.Db())
        {
            db.UsShops.Add(new UsShop { Host = "next-shop.com", State = UsShopState.GroupFull, GroupCode = "cameras", Rank = 1, AddedAt = h.Clock.GetUtcNow() });
            db.UsShops.Add(new UsShop { Host = "refused-shop.com", State = UsShopState.Refused, GroupCode = "cameras", NextCheckOn = h.Clock.Today().AddDays(-1), AddedAt = h.Clock.GetUtcNow() });
            await db.SaveChangesAsync();
        }
        // The place is full: 100 are kept (99 made up and the one due).
        await using (var db = h.Db())
        {
            for (var i = 1; i <= 99; i++)
                db.UsShops.Add(new UsShop { Host = $"cam-{i}.com", State = UsShopState.Ok, GroupCode = "cameras", Currency = "USD", AddedAt = h.Clock.GetUtcNow() });
            await db.SaveChangesAsync();
        }
        h.Answer = r => r.Url.EndsWith("/robots.txt") ? Text(Open) : r.Url.StartsWith("https://kept-shop.com/meta.json") ? Json(MetaJson("US", "CAD", "[\"US\"]", 500)) : throw new InvalidOperationException(r.Url);
        Assert.True(await StepAsync(h));
        Assert.Equal(["https://kept-shop.com/robots.txt", "https://kept-shop.com/meta.json"], h.Sent.Select(r => r.Url));
        var dropped = await ShopAsync(h, "kept-shop.com");
        Assert.Equal((UsShopState.NotDollars, "Prices in CAD"), (dropped.State, dropped.Reason));
        await using (var db = h.Db())
        {
            Assert.False((await db.Sources.AsNoTracking().SingleAsync(s => s.Code == kept.SourceCode)).Enabled);
            Assert.Equal(0, await db.UsHours.SumAsync(x => x.Checks)); // the refresh is no check
        }
        await StepAsync(h); // the place that freed is taken
        Assert.Equal(UsShopState.Ok, (await ShopAsync(h, "next-shop.com")).State);
        Assert.Equal(UsShopState.Refused, (await ShopAsync(h, "refused-shop.com")).State);
        Assert.DoesNotContain(h.Sent, r => r.Url.Contains("refused-shop.com"));
    }

    [Fact]
    public async Task A_refresh_that_finds_nothing_new_keeps_the_shop_for_another_month()
    {
        await using var h = await HarnessAsync();
        await AddKeptAsync(h, "kept-shop.com", "cameras", nextCheckOn: h.Clock.Today());
        h.Answer = Shop(meta: _ => Json(SiteHarness.Fixture("us/meta.json")), page: _ => throw new InvalidOperationException());
        Assert.True(await StepAsync(h));
        var shop = await ShopAsync(h, "kept-shop.com");
        Assert.Equal((UsShopState.Ok, h.Clock.Today().AddMonths(1), 1305), (shop.State, shop.NextCheckOn!.Value, shop.ProductsCount!.Value));
    }

    [Fact]
    public async Task Nothing_is_checked_while_US_shops_are_off()
    {
        await using var h = await HarnessAsync(on: false);
        await AddCandidateAsync(h, "shop-a.com");
        Assert.False(await StepAsync(h));
        Assert.Empty(h.Sent);
    }

    // ---- helpers ----

    private async Task<SiteHarness> HarnessAsync(bool on = true)
    {
        await using (var db = database.NewContext())
            await db.Database.ExecuteSqlRawAsync("truncate us_shops, us_hours restart identity");
        var h = await SiteHarness.CreateAsync(database);
        await using (var db = h.Db())
        {
            await db.Database.ExecuteSqlRawAsync("delete from us_shops; delete from sources where reader = 'shopify-us'; truncate us_hours");
            var row = await db.Settings.SingleAsync();
            row.Data = row.Data with { Markets = [MarketCodes.Georgia, MarketCodes.Usa], UsShops = row.Data.UsShops with { On = on, Groups = new Dictionary<string, UsGroupSetting>() } };
            row.UsLane = new UsLaneState();
            await db.SaveChangesAsync();
        }
        return h;
    }

    private static async Task SettingsAsync(SiteHarness h, Dictionary<string, UsGroupSetting> groups)
    {
        await using var db = h.Db();
        var row = await db.Settings.SingleAsync();
        row.Data = row.Data with { UsShops = row.Data.UsShops with { Groups = groups } };
        await db.SaveChangesAsync();
    }

    private static Task<bool> StepAsync(SiteHarness h) => h.UseAsync<IUsListService, bool>(s => s.NextAsync(default));

    private static async Task AddCandidateAsync(SiteHarness h, string host, int rank = 1, bool dns = false)
    {
        await using var db = h.Db();
        db.UsShops.Add(new UsShop { Host = host, State = UsShopState.Waiting, Rank = rank, FromList = "hosts.csv", AddedAt = h.Clock.GetUtcNow(), DnsCheck = dns });
        await db.SaveChangesAsync();
    }

    private static async Task<UsShop> AddKeptAsync(SiteHarness h, string host, string group, DateOnly nextCheckOn)
    {
        await using var db = h.Db();
        var shop = new UsShop
        {
            Host = host, Name = host, State = UsShopState.Ok, GroupCode = group, Country = "US", Currency = "USD", SourceCode = UsShops.CodeOf(host), ProductsCount = 500,
            AddedAt = h.Clock.GetUtcNow(), CheckedOn = nextCheckOn.AddMonths(-1), NextCheckOn = nextCheckOn, RoundDoneOn = h.Clock.Today(), LastReadAt = h.Clock.GetUtcNow(),
        };
        db.UsShops.Add(shop);
        await DatabaseSeeder.SaveRowsAsync(db, [UsShops.RowOf(host, host)], default);
        await db.SaveChangesAsync();
        return shop;
    }

    private static async Task<UsShop> ShopAsync(SiteHarness h, string host)
    {
        await using var db = h.Db();
        return await db.UsShops.AsNoTracking().SingleAsync(s => s.Host == host);
    }

    private static Func<SentRequest, HttpResponseMessage> Shop(Func<SentRequest, HttpResponseMessage> meta, Func<SentRequest, HttpResponseMessage> page) =>
        r => r.Url.EndsWith("/robots.txt") ? Text(Open) : r.Url.EndsWith("/meta.json") ? meta(r) : r.Url.Contains("/products.json") ? page(r) : throw new InvalidOperationException(r.Url);

    private static string MetaJson(string country, string currency, string ships, int count) =>
        $$"""{"name":"A shop","city":"Springfield","province":"Oregon","country":"{{country}}","currency":"{{currency}}","myshopify_domain":"a-shop.myshopify.com","ships_to_countries":{{ships}},"published_products_count":{{count}}}""";

    private static UsDraft Draft(string title, string type) => new("1", title, "h", 10, null, false, true, null, null, "Maker", type, []);

    private static string Cameras(int count, int grams = 0) =>
        Products([.. Enumerable.Range(1, count).Select(i => Product(i, $"Canon EOS R{i % 9} Mirrorless Camera Body", "Mirrorless Cameras", grams))]);

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    private static HttpResponseMessage Text(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "text/plain") };

    private static HttpResponseMessage Redirect(string to, HttpStatusCode status = HttpStatusCode.Found)
    {
        var answer = new HttpResponseMessage(status) { Content = new StringContent("") };
        answer.Headers.Location = new Uri(to, UriKind.RelativeOrAbsolute);
        return answer;
    }

    private static string Products(params JsonObject[] products) => new JsonObject { ["products"] = new JsonArray([.. products]) }.ToJsonString();

    private static JsonObject Product(int id, string title, string type, int grams = 0) => new()
    {
        ["id"] = id, ["title"] = title, ["handle"] = $"thing-{id}", ["vendor"] = "Maker", ["product_type"] = type, ["tags"] = new JsonArray(),
        ["variants"] = new JsonArray(new JsonObject { ["id"] = id, ["sku"] = $"S-{id}", ["price"] = "499.00", ["grams"] = grams, ["available"] = true }),
    };
}
