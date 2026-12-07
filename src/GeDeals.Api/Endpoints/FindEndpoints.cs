using GeDeals.Api.Worker;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using System.Globalization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>Finding any product, and correcting where goods belong (docs/PLAN_MARKET.md, section 10).</summary>
internal static class FindEndpoints
{
    private const string FactPrefix = "f.";
    private const int MaxValue = 200, MostFacts = 20, MostUnsorted = 500, TitlesShown = 5, DisagreePage = 50;
    private const string Disagree = "disagree";

    public static void MapFinds(this RouteGroupBuilder api)
    {
        api.MapGet("/finds", FindAsync);
        api.MapGet("/finds/coverage", async (string? q, string? kind, IFindService finds, IShopReader reader, CancellationToken ct) =>
        {
            var check = new Validation();
            ShopEndpoints.Question(check, q);
            Kind(check, kind, "kind");
            return check.Failed ? check.Problem() : Results.Ok(await finds.CoverageAsync(Text(q), Text(kind), await reader.RoundsAsync(ct), ct));
        });
        api.MapPost("/finds/build", (JobQueue queue) =>
        {
            queue.Add(new Job(JobKind.ShopVerdicts));
            return Results.Accepted();
        });

        api.MapGet("/shops/unsorted", UnsortedAsync);
        api.MapPut("/shops/unsorted/{source}", SortAsync);
        api.MapPut("/shops/products/{id:long}/kind", KindAsync);
        api.MapPut("/shops/products/{id:long}/same/{other:long}", SameAsync);
        api.MapGet("/shops/same", SameListAsync);
        api.MapPost("/shops/same/join", SameJoinAsync);
        api.MapPost("/shops/same/not", (SamePairInputDto input, AppDbContext db, ShopSameCache cache, TimeProvider clock, CancellationToken ct) => SameSayAsync(input, false, db, cache, clock, ct));
        api.MapPost("/shops/same/skip", (SamePairInputDto input, AppDbContext db, ShopSameCache cache, TimeProvider clock, CancellationToken ct) => SameSayAsync(input, true, db, cache, clock, ct));
    }

    private static string? Text(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static void Kind(Validation check, string? kind, string field) => check.Check(string.IsNullOrEmpty(kind) || ShopKinds.Find(kind) is not null, field, "This kind does not exist.");

    private static async Task<IResult> FindAsync(
        HttpRequest request, IFindService finds, string? q, string? kind, string? condition, string? brand, string? shop, decimal? min, decimal? max, string? size, string? @for, string? order,
        bool? old, int page = 1, CancellationToken ct = default)
    {
        var check = new Validation();
        var query = Query(check, finds, request.Query, q, kind, condition, brand, shop, min, max, size, @for, order, old, page);
        return check.Failed ? check.Problem() : Results.Ok(await finds.GetAsync(query, ct));
    }

    /// <summary>A search as the find page has it in its address ("q=iphone&amp;kind=phones"), with the same rules as <see cref="FindAsync"/>.</summary>
    internal static FindQuery Query(Validation check, IFindService finds, string text, string field)
    {
        var query = new QueryCollection(QueryHelpers.ParseQuery(text));
        string? Get(string key) => query.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value) ? value.ToString() : null;
        bool Read(bool ok) => check.Check(ok, field, "This search cannot be read.");
        decimal? Number(string key) => Get(key) is { } value && Read(decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var number)) ? number : null;
        var page = Get("page") is { } p && Read(int.TryParse(p, CultureInfo.InvariantCulture, out var n)) ? n : 1;
        bool? old = Get("old") is { } o ? Read(bool.TryParse(o, out var b)) && b : null;
        return Query(check, finds, query, Get("q"), Get("kind"), Get("condition"), Get("brand"), Get("shop"), Number("min"), Number("max"), Get("size"), Get("for"), Get("order"), old, page);
    }

    private static FindQuery Query(
        Validation check, IFindService finds, IQueryCollection request, string? q, string? kind, string? condition, string? brand, string? shop, decimal? min, decimal? max,
        string? size, string? @for, string? order, bool? old, int page)
    {
        ShopEndpoints.Question(check, q);
        Kind(check, kind, "kind");
        foreach (var (value, field) in new[] { (brand, "brand"), (shop, "shop"), (size, "size") })
            check.OptionalText(value, field);
        check.Amount(min, "min");
        check.Amount(max, "max");
        check.Page(page, 1);
        check.Check(string.IsNullOrEmpty(order) || FindQuery.Orders.Contains(order), "order", "This order does not exist.");
        var whom = check.Choice<ShopAudience>(Text(@for), "for");
        var conditions = Text(condition)?.Split(ShopPriceQuery.Or).Select(c => check.Choice<ShopCondition>(c, "condition")).OfType<ShopCondition>().Distinct().ToList();
        var facts = request.Where(p => p.Key.StartsWith(FactPrefix, StringComparison.Ordinal) && !string.IsNullOrEmpty(p.Value)).Take(MostFacts).ToDictionary(p => p.Key[FactPrefix.Length..], p => p.Value.ToString());
        foreach (var (code, value) in facts)
            check.Check(value.Length <= MaxValue && !value.Contains('\0') && finds.IsFact(code, value), FactPrefix + code, "This cannot be asked.");
        return new(Text(q), Text(kind), conditions, Text(brand), Text(shop), min, max, Text(size), whom, Text(order), page, old ?? false, facts);
    }

    // ---- where goods belong ----

    /// <param name="tab">Empty: categories whose goods are in no kind. "disagree": goods that the title took away from the kind of their category.</param>
    private static async Task<IResult> UnsortedAsync(AppDbContext db, string? tab, int page = 1, CancellationToken ct = default)
    {
        var check = new Validation();
        check.Check(string.IsNullOrEmpty(tab) || tab == Disagree, "tab", "This tab does not exist.");
        check.Page(page, DisagreePage);
        if (check.Failed)
            return check.Problem();
        if (tab == Disagree)
            return Results.Ok(await DisagreeAsync(db, page, ct));
        var sql = new FindSql();
        var rest = sql.AnyOf("kind_code", ShopKinds.All.Where(k => ShopKinds.IsRest(k.Code)).Select(k => k.Code));
        var rows = await sql.ReadAsync(db, $"""
            select g.read_on, coalesce(s.name, g.read_on), g.site_kind, g.goods, g.kind, g.chosen, array(select distinct i.title from (
                select title from shop_items where read_on = g.read_on and site_kind = g.site_kind and gone_on is null order by id desc limit {TitlesShown}) i order by 1)
            from (select i.read_on, i.site_kind, count(*)::int goods, mode() within group (order by i.kind_code) kind, max(c.kind_code) chosen, count(*) filter (where {rest.Replace("kind_code", "i.kind_code")}) unsorted
                from shop_items i left join site_kinds c on c.source_code = i.read_on and c.site_kind = i.site_kind
                where i.site_kind is not null and i.gone_on is null group by 1, 2) g
            left join sources s on s.code = g.read_on
            where g.chosen is not null or g.unsorted * 2 > g.goods
            order by g.goods desc, g.read_on, g.site_kind limit {MostUnsorted}
            """, r => new UnsortedDto(r.GetString(0), r.GetString(1), r.GetString(2), r.GetInt32(3), r.GetFieldValue<string[]>(6), r.GetString(4), ShopKinds.Get(r.GetString(4)).Name, r.IsDBNull(5) ? null : r.GetString(5)), ct);
        return Results.Ok(rows);
    }

    /// <summary>
    /// What the rules of version 0.10 moved away from the kind of its site category (docs/PLAN_0.10.md, section 6.3), one line for each product, the site with
    /// the most of them first. What the customer chose is never here: "Right" and "The site was right" both choose a kind.
    /// </summary>
    private static async Task<UnsortedDisagreeDto> DisagreeAsync(AppDbContext db, int page, CancellationToken ct)
    {
        const string Moved = "i.overruled_kind is not null and i.site_kind is not null and i.gone_on is null and not i.left_out and not p.kind_chosen and p.kind_code = i.kind_code";
        var sql = new FindSql();
        var lines = await sql.ReadAsync(db, $"""
            with moved as (
                select distinct on (p.id) p.id, i.title, i.read_on, coalesce(s.name, i.read_on) source_name, i.site_kind, i.overruled_kind, p.kind_code, i.price
                from shop_items i join shop_products p on p.id = i.product_id left join sources s on s.code = i.read_on
                where {Moved}
                order by p.id, i.id)
            select m.*, count(*) over ()::int from moved m
            order by count(*) over (partition by m.read_on) desc, m.read_on, m.id
            limit {DisagreePage} offset {(page - 1) * DisagreePage}
            """, r => (Line: new DisagreeLineDto(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), ShopKinds.Get(r.GetString(5)).Name,
                r.GetString(6), ShopKinds.Get(r.GetString(6)).Name, r.GetDecimal(7)), Total: r.GetInt32(8)), ct);
        var total = lines.Count > 0 ? lines[0].Total
            : (await sql.ReadAsync(db, $"select count(distinct i.product_id)::int from shop_items i join shop_products p on p.id = i.product_id where {Moved}", r => r.GetInt32(0), ct))[0];
        return new([.. lines.Select(l => l.Line)], total, page, DisagreePage);
    }

    private static async Task<IResult> SortAsync(string source, SiteKindInputDto input, AppDbContext db, IShopPriceService prices, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        check.Name(input.SiteKind, "siteKind");
        Kind(check, input.Kind, "kind");
        if (check.Failed)
            return check.Problem();
        if (await db.ShopItems.Where(i => i.ReadOn == source && i.SiteKind == input.SiteKind).Select(i => i.ProductId).Distinct().ToListAsync(ct) is not { Count: > 0 } products)
            return Results.NotFound();
        var choice = await db.SiteKinds.SingleOrDefaultAsync(k => k.SourceCode == source && k.SiteKind == input.SiteKind, ct);
        if (Text(input.Kind) is not { } kind)
        {
            if (choice is not null)
                db.Remove(choice);
        }
        else if (choice is null)
            db.Add(new SiteKindChoice { SourceCode = source, SiteKind = input.SiteKind, KindCode = kind, ChosenAt = clock.GetUtcNow() });
        else
            (choice.KindCode, choice.ChosenAt) = (kind, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        await new ShopSorter(db).SortAsync(products, ct);
        await prices.RecalculateAsync(products, ct);
        return Results.NoContent();
    }

    private static async Task<IResult> KindAsync(long id, ProductKindInputDto input, AppDbContext db, IShopPriceService prices, IShopViewService view, CancellationToken ct)
    {
        var check = new Validation();
        Kind(check, input.Kind, "kind");
        if (check.Failed)
            return check.Problem();
        if (!await new ShopSorter(db).ChooseAsync(id, Text(input.Kind), ct))
            return Results.NotFound();
        await prices.RecalculateAsync([id], ct);
        return Results.Ok(await view.GetProductAsync(id, ct));
    }

    /// <summary>The answer to "Perhaps the same".</summary>
    private static async Task<IResult> SameAsync(long id, long other, SameInputDto input, AppDbContext db, ShopSameCache cache, IShopPriceService prices, IShopViewService view, CancellationToken ct)
    {
        if (await new ShopSorter(db).AnswerAsync(id, other, input.Same, ct) is not { } stays)
            return Results.NotFound();
        if (input.Same)
            cache.Clear(); // a joined product is in other pairs of "Same product?"
        await prices.RecalculateAsync([id, other], ct);
        return Results.Ok(await view.GetProductAsync(stays, ct));
    }

    // ---- the same product in several shops (docs/PLAN_0.10.md, section 9) ----

    private static async Task<IResult> SameListAsync(AppDbContext db, ShopSameCache cache, TimeProvider clock, int page = 1, CancellationToken ct = default)
    {
        var check = new Validation();
        check.Page(page, ShopSame.PageSize);
        if (check.Failed)
            return check.Problem();
        var today = TbilisiTime.Today(clock);
        var pairs = await cache.PairsAsync(today, clock.GetUtcNow(), () => new ShopSame(db).PairsAsync(today, ct));
        static SameSideDto Side(SameProduct p) =>
            new(p.Id, p.Title, p.Shop, p.Shops.Count, p.Price, p is { SizeAmount: { } amount, SizeUnit: { } unit } ? ShopSize.Text(amount, unit) : null);
        var lines = pairs.Skip((page - 1) * ShopSame.PageSize).Take(ShopSame.PageSize).Select(p => new SameCandidateDto(Side(p.A), Side(p.B), p.Reason, p.Score, p.Model,
            p.Reason == SameReason.Barcode ? SameDoubt.OtherSize : null, p.A.KindCode, ShopKinds.Get(p.A.KindCode).Name));
        return Results.Ok(new SameCandidatesDto([.. lines], pairs.Count, page, ShopSame.PageSize));
    }

    private static bool Pair(Validation check, SamePairInputDto input) =>
        check.Check(input.A > 0, "a", "Choose a product.") & check.Check(input.B > 0, "b", "Choose a product.");

    /// <summary>"Same": 409 when the pair does not pass the rules of the list now.</summary>
    private static async Task<IResult> SameJoinAsync(SamePairInputDto input, AppDbContext db, ShopSameCache cache, IShopPriceService prices, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        if (!Pair(check, input))
            return check.Problem();
        switch (await new ShopSorter(db).JoinAsync(input.A, input.B, TbilisiTime.Today(clock), ct))
        {
            case null:
                return Results.NotFound();
            case 0:
                return Validation.Conflict("notAPair", "These two are no pair of the list now: another kind, a used one, the same shop, one product already, or said not to be the same.");
            case var id:
                cache.Clear();
                await prices.RecalculateAsync([input.A, input.B], ct);
                return Results.Ok(new SameJoinedDto(id.Value));
        }
    }

    /// <param name="skip">True: ask again after 7 days. False: never again.</param>
    private static async Task<IResult> SameSayAsync(SamePairInputDto input, bool skip, AppDbContext db, ShopSameCache cache, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        if (!Pair(check, input))
            return check.Problem();
        if (input.A == input.B)
            return Validation.Conflict("notAPair", "This is one product.");
        if (!await new ShopSame(db).SayAsync(input.A, input.B, skip, clock.GetUtcNow(), ct))
            return Results.NotFound();
        cache.Drop(input.A, input.B);
        return Results.Ok();
    }
}
