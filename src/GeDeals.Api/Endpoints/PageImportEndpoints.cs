using System.Text.Json.Nodes;
using GeDeals.Api.Worker;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.AspNetCore.Mvc;

namespace GeDeals.Api.Endpoints;

/// <summary>
/// "Save this page" (docs/TECHNICAL.md, section 4.15). Only the extension may send here, see <see cref="LocalOnly"/>. Everything in the body is
/// hostile, because a web page decides what the extension reads. Nothing of it is logged.
/// </summary>
internal static class PageImportEndpoints
{
    public const int MaxBytes = 512 * 1024;
    private const int MaxItems = 200, MaxAmounts = 10, MaxText = 300, MaxUrl = 4000, MaxValues = 2000;
    /// <summary>The object of a listing begins at the fourth level of the body, and the body may have 16.</summary>
    private const int MaxDepth = 13;
    private const decimal MaxAmount = 1_000_000_000_000;

    public static void MapPageImports(this RouteGroupBuilder api)
    {
        api.MapPost("/page-imports", SaveAsync).WithMetadata(new RequestSizeLimitAttribute(MaxBytes));
        api.MapPost("/page-imports/shop", SaveShopPageAsync).WithMetadata(new RequestSizeLimitAttribute(MaxBytes));
        api.MapPost("/page-imports/take-back", TakeBackAsync).WithMetadata(new RequestSizeLimitAttribute(MaxBytes));
    }

    private static async Task<IResult> SaveAsync(PageImportInputDto input, IPageImportService imports, JobQueue queue, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        check.Check(input.Url.Length <= MaxUrl && imports.SourceOf(input.Url) is not null, "url", "This is not a site that can be saved from.");
        if (check.Check(input.Items.Count is > 0 and <= MaxItems, "items", $"Send 1 to {MaxItems} listings."))
            foreach (var item in input.Items)
                Check(check, item, TbilisiTime.Today(clock).Year);
        if (check.Failed)
            return check.Problem();

        var result = await imports.ImportAsync(input, ct);
        foreach (var category in result.Categories)
            queue.Add(new Job(JobKind.Recompute, Category: category));
        return result.Problem switch
        {
            null => Results.Ok(result.Page),
            PageImportProblem.NotAnswered => Validation.Refused("pricePage", "Say whether the page was sorted or filtered by price.", StatusCodes.Status400BadRequest),
            PageImportProblem.NoRate => Validation.Conflict("noRate", "There is no exchange rate yet."),
            _ => Validation.Conflict("busy", "The app is storing the same listings now. Try again."),
        };
    }

    /// <summary>One product of a shop (docs/TECHNICAL_SHOPS.md, section 11.2).</summary>
    private static async Task<IResult> SaveShopPageAsync(
        ShopPageInputDto input, IShopPageImportService imports, IShopPriceService prices, AppDbContext db, IShopTargetService targets, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        check.Check(PublicAddress.Parse(input.Url) is not null, "url", "This is not the address of a shop.");
        var values = 0;
        check.Check(input.Items.Count <= MaxItems && input.Items.All(i => i is not null && IsPlain(i, 1, ref values)), "items", "The data of the page is too long, too deep or not readable.");
        check.Check(input.Meta.Count <= MaxItems && input.Meta.All(m => IsPlain(m.Key) && m.Value is not null && IsPlain(m.Value)), "meta", "A tag of the page is too long.");
        check.Check(input.Shown.Count <= MaxItems && input.Shown.All(s => s is { Amount: >= 0 and <= MaxAmount, LetterSize: >= 0 }), "shown", "An amount is wrong.");
        check.Check(input.KindCode is null || ShopKinds.Find(input.KindCode) is not null, "kindCode", "This kind does not exist.");
        if (check.Failed)
            return check.Problem();

        var result = await imports.ImportAsync(input, ct);
        if (result.Page is null)
            return Validation.Refused(result.Problem!, ShopProblem(result.Problem!), StatusCodes.Status400BadRequest);
        if (result.ProductIds.Count > 0)
            await prices.RecalculateAsync(result.ProductIds, ct);
        if (input is { Store: true, Track: true } && result.Page.ProductId is { } id)
            await ShopEndpoints.TrackAsync(id, db, targets, clock, ct);
        return Results.Ok(result.Page);
    }

    private static string ShopProblem(string problem) => problem switch
    {
        "forbidden" => "The rules of this site do not allow it. You can type the price.",
        "refused" => "This site refused our program. You can type the price.",
        "secondHand" => "This is a site for second-hand things.",
        "severalProducts" => "This page has several products. Open the page of one product.",
        "noPrice" => "The page does not say a price in a form that we can read.",
        "severalPrices" => "The page says two different prices, and we cannot know which one is right.",
        "otherCurrency" => "The price is not in GEL.",
        "used" => "This looks second-hand.",
        "notVisible" => "The price in the data of the page is not the price that stands on it.",
        "notKept" => "The app does not keep prices of such goods.",
        "notAnswered" => "Choose the kind, and say what the price is for.",
        "rulesNotSeen" => "Look at the rules of this shop first.",
        _ => "We found no product with a price on this page.",
    };

    private static async Task<IResult> TakeBackAsync(PageImportTakeBackDto input, IPageImportService imports, JobQueue queue, CancellationToken ct)
    {
        var check = new Validation();
        check.Check(input.Url.Length <= MaxUrl && imports.SourceOf(input.Url) is not null, "url", "This is not a site that can be saved from.");
        check.Check(input.Items.Count is > 0 and <= MaxItems && input.Items.All(i => i is not null && IsId(i.Id)), "items", $"Send 1 to {MaxItems} listings.");
        if (check.Failed)
            return check.Problem();

        var result = await imports.TakeBackAsync(input, ct);
        foreach (var category in result.Categories)
            queue.Add(new Job(JobKind.Valuation, Category: category)); // a Recompute looks only at what was seen since
        return Results.Ok(result.Counts);
    }

    private static bool IsId(string id) => id.Length is > 0 and <= 20 && id.All(char.IsAsciiDigit);

    private static void Check(Validation check, PageImportItemDto? item, int thisYear)
    {
        const string Field = "items";
        if (!check.Check(item is not null, Field, "A listing is empty."))
            return;
        check.Check(IsId(item!.Id), Field, "An id is not a number.");
        check.Check(item.Shown.Count <= MaxAmounts && item.Shown.All(a => a is { Currency: "GEL" or "USD" or "EUR", Amount: null or (>= 0 and <= MaxAmount) }), Field, "An amount is wrong.");
        var values = 0;
        check.Check(item.Data is null || IsPlain(item.Data, 1, ref values), Field, "The data of a listing is too long, too deep or not readable.");
        if (item.Facts is not { } facts)
            return;
        check.Check(facts.Title is null || IsPlain(facts.Title), Field, "A title is wrong.");
        check.Range(facts.Year, 1950, thisYear + 1, Field);
        check.Range(facts.Mileage, 0, 2_000_000, Field);
        check.Range(facts.Engine, 0.1m, 10, Field);
        check.Check(IsOption("fuel", facts.Fuel) && IsOption("gearbox", facts.Gearbox), Field, "A fact of a car does not exist.");
    }

    private static bool IsOption(string field, string? value) =>
        value is null || CategoryCatalog.Get(Categories.Cars).Fields.Single(f => f.Key == field).Options!.Any(o => o.Value == value);

    private static bool IsPlain(string text) => text.Length <= MaxText && !text.Contains('\0');

    /// <summary>The reading of a node is put off until it is used, so a broken one is found here and not in the middle of the work.</summary>
    private static bool IsPlain(JsonNode? node, int depth, ref int values)
    {
        if (depth > MaxDepth || ++values > MaxValues)
            return false;
        try
        {
            switch (node)
            {
                case JsonObject item:
                    foreach (var (name, child) in item)
                        if (!IsPlain(name) || !IsPlain(child, depth + 1, ref values))
                            return false;
                    return true;
                case JsonArray items:
                    foreach (var child in items)
                        if (!IsPlain(child, depth + 1, ref values))
                            return false;
                    return true;
                default:
                    return node is not JsonValue value || !value.TryGetValue<string>(out var text) || IsPlain(text);
            }
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException)
        {
            return false; // half of a character, or a name twice
        }
    }
}
