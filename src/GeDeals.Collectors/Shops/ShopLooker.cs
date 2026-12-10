using GeDeals.Collectors.Http;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors;

/// <summary>"Add a shop" (docs/PLAN_MARKET.md, section 3.5): a few requests, and between them the customer reads the rules.</summary>
internal sealed class ShopLooker(AppDbContext db, SiteClient client, TimeProvider clock) : IShopLookService
{
    private const string Woo = "woo", CsCart = "cs-cart", Wix = "wix";
    private const int PagesADay = 40, GoodsInPreview = 10;
    private static readonly string[] WixLists = ["/category/all-products", "/shop-all", "/shop"];

    public async Task<(string? Code, LookProblem? Problem)> BeginAsync(string address, CancellationToken ct)
    {
        if (PublicAddress.Parse(address) is not { } page)
            return (null, LookProblem.Address);
        var host = page.IdnHost.ToLowerInvariant();
        var code = host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
        var today = TbilisiTime.Today(clock);
        var source = await db.Sources.SingleOrDefaultAsync(s => s.Code == code, ct);
        if (source?.Look is { } look)
        {
            // The same requests, also when it did not work the first time.
            if (look.Step is LookStep.Failed or LookStep.ByHand && source.RulesAnswer is null or RulesAnswer.Read)
                if (look.Since.AddDays(SiteLook.Days) <= today)
                    (source.Look, source.Enabled) = (look with { Step = source.RulesAnswer is null ? LookStep.Begun : LookStep.Goods, Asked = 0, Since = today, Problem = null }, true);
                else if (look is { Step: LookStep.Failed, Asked: < SiteLook.MostRequests })
                    source.Look = look with { Step = source.RulesAnswer is null ? LookStep.Begun : LookStep.Goods, Problem = null };
            await db.SaveChangesAsync(ct);
            return (code, null);
        }
        if (Known(page) is { } problem)
            return (null, problem);
        if (source is not null || (await db.Sources.AsNoTracking().ToListAsync(ct)).Exists(s => RulesPage.SameHost(new Uri(s.BaseUrl).IdnHost, host)))
            return (null, LookProblem.Known);
        db.Add(new Source
        {
            Code = code, Name = code, BaseUrl = "https://" + host, ConnectorLevel = 2, MinSecondsBetweenRequests = 5, DailyPageLimit = PagesADay, Look = new SiteLook { Since = today },
        });
        await db.SaveChangesAsync(ct);
        return (code, null);
    }

    /// <summary>What somebody found out before. Nobody asks such a site again.</summary>
    private static LookProblem? Known(Uri page) => ShopRules.Of(page) switch
    {
        ShopRule.Forbidden or ShopRule.PrivateUse => LookProblem.Forbidden,
        ShopRule.Refused => LookProblem.Refused,
        ShopRule.SecondHand => LookProblem.SecondHand,
        _ => ShopCensus.Of(page.IdnHost) switch
        {
            CensusVerdict.Forbidden => LookProblem.Forbidden,
            CensusVerdict.Refused => LookProblem.Refused,
            CensusVerdict.OnlyByHand => LookProblem.OnlyByHand,
            _ => null,
        },
    };

    /// <summary>A shop of Georgia: nothing while Georgia is switched off (docs/PLAN_0.11.md, section 4.2).</summary>
    public async Task<string?> NextAsync(CancellationToken ct) =>
        (await db.Settings.AsNoTracking().SingleOrDefaultAsync(ct))?.Data.Markets.Contains(MarketCodes.Georgia) == false ? null
        : (await db.Sources.AsNoTracking().Where(s => s.Look != null && s.Enabled && s.BlockedAt == null).OrderBy(s => s.Code).ToListAsync(ct))
            .Find(s => s.Look!.Step == LookStep.Begun || (s is { Look.Step: LookStep.Goods, RulesAnswer: RulesAnswer.Read }))?.Code;

    public async Task ReadAsync(string code, CancellationToken ct)
    {
        var source = await db.Sources.AsNoTracking().SingleAsync(s => s.Code == code, ct);
        Func<SiteLook, SiteLook> found;
        try
        {
            found = source.Look!.Step == LookStep.Goods ? await ReadGoodsAsync(source, ct) : await ReadSiteAsync(source, ct);
        }
        catch (SiteBlockedException e)
        {
            found = l => l with { Step = LookStep.Refused, Problem = e.Message };
        }
        catch (FormatException e)
        {
            found = l => l with { Step = LookStep.ByHand, Problem = e.Message };
        }
        catch (Exception e) when (e is SiteErrorException or DailyLimitException)
        {
            found = l => l with { Step = LookStep.Failed, Problem = e.Message };
        }
        catch (SourceOffException)
        {
            return;
        }
        db.ChangeTracker.Clear();
        var now = await db.Sources.SingleAsync(s => s.Code == code, ct); // with the requests that were counted since
        now.Look = found(now.Look!);
        now.Enabled = now.Look.Step is not (LookStep.Refused or LookStep.ByHand);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>robots.txt, the start page, the rules. Nothing with goods.</summary>
    private async Task<Func<SiteLook, SiteLook>> ReadSiteAsync(Source source, CancellationToken ct)
    {
        await client.AllowsAsync(source.Code, "/", ct); // it can send us to the name with or without "www"
        var site = await SiteAsync(source.Code, ct);
        var start = await PageAsync(source.Code, site + "/", ct);
        site = await SiteAsync(source.Code, ct);
        var (system, path) = SystemOf(start);
        if (system is null && SiteClient.IsChallenge(start))
            await client.BlockAsync(source.Code, StopKind.Refused, "Challenge page (HTTP 200).", ct);
        if (system is null)
            throw new FormatException("It has none of the shop systems that we can read without code.");
        if (!await client.AllowsAsync(source.Code, path!.Replace("{n}", "1"), ct))
            await client.BlockAsync(source.Code, StopKind.Forbidden, "robots.txt does not allow the list of its goods.", ct);

        var links = RulesPage.Links(start, new Uri(site + "/"));
        var (rules, sentences, words) = ((string?)null, Array.Empty<string>(), 0);
        foreach (var link in links.Where(l => RulesPage.SameHost(l.IdnHost, new Uri(site).IdnHost)))
            if (await client.AllowsAsync(source.Code, link.PathAndQuery, ct))
            {
                try
                {
                    (sentences, words) = RulesPage.Read(await PageAsync(source.Code, site + link.PathAndQuery, ct));
                    rules = site + link.PathAndQuery;
                }
                catch (SiteErrorException)
                {
                    // The customer opens it.
                }
                break;
            }
        return l => l with { Step = LookStep.Rules, System = system, Path = path, RulesUrl = rules, Links = [.. links.Select(u => u.AbsoluteUri)], Sentences = sentences, Words = words };
    }

    /// <summary>Only after the customer has said that the rules do not forbid it.</summary>
    private async Task<Func<SiteLook, SiteLook>> ReadGoodsAsync(Source source, CancellationToken ct)
    {
        var look = source.Look!;
        var (path, connector) = (look.Path!, Connector(source, look));
        var first = await ListAsync(source, connector, 1, ct);
        var preview = first.Drafts.Where(d => d.Price > 0).Take(GoodsInPreview)
            .Select(d => new LookGood(d.Title, d.Price, d.Currency, d.OldPrice, d.PriceFrom, d.MakerCode ?? d.Barcode)).ToArray();
        if (preview.Length == 0)
            throw new FormatException("No price can be read in its list.");
        var pages = first.TotalPages;
        if (look.System == Wix && first.Goods is { } goods && first.Cards is > 0 and var each && goods > each)
        {
            // Its pages hold all goods up to that place, so the last one is enough. A few more, because a shop grows.
            var last = (goods + each - 1) / each;
            path = path.Replace("{n}", (last + last / 4 + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
            var whole = await ListAsync(source, Connector(source, look with { Path = path }), 1, ct);
            if (whole.Cards <= each)
                throw new FormatException("Its list shows only the first goods.");
        }
        else if (look.System == Wix)
            path = path.Replace("{n}", "1");
        else if (first.HasNext)
        {
            var second = await ListAsync(source, connector, 2, ct);
            if (second.Drafts.Count > 0 && second.Drafts.All(d => first.Drafts.Any(f => f.ExternalId == d.ExternalId)))
                throw new FormatException("The second page of its list repeats the first one.");
        }
        return l => l with { Step = LookStep.Ready, Path = path, Goods = first.Goods, Pages = look.System == Wix ? 1 : pages, Preview = preview };
    }

    private static ShopSystemConnector Connector(Source source, SiteLook look) => new(ShopSites.Complete(RowOf(source, look)));

    private async Task<ShopPage> ListAsync(Source source, ShopSystemConnector connector, int page, CancellationToken ct)
    {
        var list = connector.Lists[0];
        var answer = await client.SendAsync(source.Code, RunKind.Shop, () => SiteValues.GetAsReader(source.BaseUrl + connector.PathOf(list, page)), ct);
        try
        {
            return connector.Read(list, page, answer);
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or FormatException or ArgumentException or InvalidOperationException)
        {
            if (SiteClient.IsChallenge(answer.Body))
                await client.BlockAsync(source.Code, StopKind.Refused, "Challenge page (HTTP 200).", ct);
            throw new FormatException("The list of its goods has a form that we do not know.");
        }
    }

    private async Task<string> SiteAsync(string code, CancellationToken ct) => await db.Sources.Where(s => s.Code == code).Select(s => s.BaseUrl).SingleAsync(ct);

    private async Task<string> PageAsync(string code, string url, CancellationToken ct) => (await client.SendAsync(code, RunKind.Shop, () => SiteValues.GetAsReader(url), ct)).Page;

    private static (string? System, string? Path) SystemOf(string start)
    {
        bool Has(params string[] marks) => Array.Exists(marks, m => start.Contains(m, StringComparison.OrdinalIgnoreCase));
        return Has("woocommerce") ? (Woo, "/wp-json/wc/store/v1/products?per_page=100&page={n}")
            : Has("ut2-gl", "dispatch=") ? (CsCart, "/index.php?dispatch=products.search&search_performed=Y&subcats=Y&items_per_page=96&page={n}")
            : Has("wixstores") && Array.Find(WixLists, p => Has(p + "\"")) is { } list ? (Wix, list + "?page={n}") : default;
    }

    private static ShopRow RowOf(Source source, SiteLook look) => new()
    {
        Host = new Uri(source.BaseUrl).Host, Name = source.Name, System = look.System!, Lists = [new(look.Path!)], SiteGoods = look.Goods, Pages = look.Pages, Terms = look.RulesUrl,
        Code = new(look.System == Woo ? "sku" : null, Is: ShopCodeKind.Maker), // so that the preview shows it, and the customer can say what it is
    };

    public async Task<bool> AnswerAsync(string code, RulesAnswer answer, CancellationToken ct)
    {
        if (await db.Sources.SingleOrDefaultAsync(s => s.Code == code, ct) is not { BlockedAt: null, WaitsForRules: true } source
            || source.RulesAnswer == RulesAnswer.Forbidden || source.Look is { Step: not LookStep.Rules })
            return false;
        // A source abroad stays off: its key comes after its rules, and the owner switches it on (docs/PLAN_0.11.md, section 4.1).
        (source.RulesAnswer, source.RulesAnsweredOn, source.Enabled) = (answer, TbilisiTime.Today(clock), answer == RulesAnswer.Read && Core.Abroad.AbroadCatalog.Find(code) is null);
        if (source.Look is { } look && answer == RulesAnswer.Read)
            source.Look = look with { Step = LookStep.Goods };
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> SaveAsync(string code, LookSaveDto input, CancellationToken ct)
    {
        if (await db.Sources.SingleOrDefaultAsync(s => s.Code == code, ct) is not { RulesAnswer: RulesAnswer.Read, Look: { Step: LookStep.Ready } look } source)
            return false;
        var row = RowOf(source, look) with
        {
            Sells = input.Sells.Length > 0 ? input.Sells : null, Kind = input.Sells is [var only] ? only : null, Code = new(look.System == Woo ? "sku" : null, Is: input.Codes), Condition = input.Condition,
            Looked = TbilisiTime.Today(clock),
        };
        ShopSites.Complete(row); // throws when it cannot be used
        (source.Reader, source.ReaderRow, source.TermsUrl, source.TermsWords, source.TermsReadOn, source.SiteGoods, source.Look) =
            (row.System, row, look.RulesUrl, look.RulesUrl is null ? null : look.Words, look.RulesUrl is null ? null : look.Since, look.Goods, null);
        (await ShopFinder.LoadAsync(db, ct)).OwnerOf(row);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<DeleteProblem?> DeleteAsync(string code, CancellationToken ct)
    {
        if (await db.Sources.SingleOrDefaultAsync(s => s.Code == code, ct) is not { } source)
            return DeleteProblem.NotFound;
        var today = TbilisiTime.Today(clock);
        // They are the memory of what must not be asked again, and of the requests that a look has used.
        if (source is { ReaderRow: null, Look: null } || source.BlockedAt is not null || source.RulesAnswer is RulesAnswer.Forbidden or RulesAnswer.NotSure
            || source.Look?.Step == LookStep.Refused || source.Look?.Since.AddDays(SiteLook.Days) > today)
            return DeleteProblem.Kept;
        var items = db.ShopItems.Where(i => i.ReadOn == code);
        var products = items.Select(i => i.ProductId);
        if (await db.ShopTargets.AnyAsync(t => products.Contains(t.ProductId!.Value), ct) || await db.Flips.AnyAsync(f => products.Contains(f.ShopProductId!.Value), ct)
            || await db.ShopTargets.AnyAsync(t => t.Shop!.OwnSourceCode == code, ct))
            return DeleteProblem.InUse;
        await using var transaction = await ShopIngestor.BeginAsync(db, ct);
        var empty = await products.Distinct().ToListAsync(ct);
        await db.ShopPrices.Where(p => p.Item!.ReadOn == code).ExecuteDeleteAsync(ct);
        await items.ExecuteDeleteAsync(ct);
        await db.ShopProducts.Where(p => empty.Contains(p.Id) && !p.Items.Any()).ExecuteDeleteAsync(ct);
        await db.Shops.Where(s => s.OwnSourceCode == code && !db.ShopItems.Any(i => i.ShopCode == s.Code)).ExecuteDeleteAsync(ct);
        await db.Shops.Where(s => s.OwnSourceCode == code).ExecuteUpdateAsync(s => s.SetProperty(x => x.OwnSourceCode, (string?)null), ct);
        await db.Sources.Where(s => s.Code == code).ExecuteDeleteAsync(ct);
        await transaction!.CommitAsync(ct);
        return null;
    }
}
