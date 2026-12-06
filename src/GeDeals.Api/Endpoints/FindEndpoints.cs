using GeDeals.Api.Worker;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>Finding any product, and correcting where goods belong (docs/PLAN_MARKET.md, section 10).</summary>
internal static class FindEndpoints
{
    private const string FactPrefix = "f.";
    private const int MaxValue = 200, MostFacts = 20, MostUnsorted = 500, TitlesShown = 5;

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
    }

    private static string? Text(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static void Kind(Validation check, string? kind, string field) => check.Check(string.IsNullOrEmpty(kind) || ShopKinds.Find(kind) is not null, field, "This kind does not exist.");

    private static async Task<IResult> FindAsync(
        HttpRequest request, IFindService finds, string? q, string? kind, string? condition, string? brand, string? shop, decimal? min, decimal? max, string? size, string? @for, string? order,
        bool? old, int page = 1, CancellationToken ct = default)
    {
        var check = new Validation();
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
        var facts = request.Query.Where(p => p.Key.StartsWith(FactPrefix, StringComparison.Ordinal) && !string.IsNullOrEmpty(p.Value)).Take(MostFacts).ToDictionary(p => p.Key[FactPrefix.Length..], p => p.Value.ToString());
        foreach (var (code, value) in facts)
            check.Check(value.Length <= MaxValue && !value.Contains('\0') && finds.IsFact(code, value), FactPrefix + code, "This cannot be asked.");
        return check.Failed ? check.Problem()
            : Results.Ok(await finds.GetAsync(new(Text(q), Text(kind), conditions, Text(brand), Text(shop), min, max, Text(size), whom, Text(order), page, old ?? false, facts), ct));
    }

    // ---- where goods belong ----

    private static async Task<IResult> UnsortedAsync(AppDbContext db, CancellationToken ct)
    {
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
    private static async Task<IResult> SameAsync(long id, long other, SameInputDto input, AppDbContext db, IShopPriceService prices, IShopViewService view, CancellationToken ct)
    {
        if (await new ShopSorter(db).AnswerAsync(id, other, input.Same, ct) is not { } stays)
            return Results.NotFound();
        await prices.RecalculateAsync([id, other], ct);
        return Results.Ok(await view.GetProductAsync(stays, ct));
    }
}
