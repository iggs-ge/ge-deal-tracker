using GeDeals.Api.Worker;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.Valuation.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>New goods in shops (docs/TECHNICAL_SHOPS.md, section 14). Nothing here calls a site: the worker does.</summary>
internal static class ShopEndpoints
{
    private static readonly string[] Orders = ["best", "unit", "price", "ends", "difference", "discount"], OrderGroups = ["food", "clothes", "rest"];
    private const int MaxBlocks = 40, MaxSearchName = 100;
    private const short LookAgainDays = 7;
    private const int MaxQuestion = ShopSuggest.MaxQuestion, MaxShopName = 60, TypedDays = 60, MaxWords = 50, MaxSizes = 30, MaxSizeName = 30;

    public static void MapShops(this RouteGroupBuilder api)
    {
        var shops = api.MapGroup("/shops");
        shops.MapGet("", (IShopViewService view, JobQueue queue, CancellationToken ct) => view.GetShopsAsync(queue.ReadsSites, ct));
        shops.MapGet("/home", (IShopViewService view, JobQueue queue, CancellationToken ct) => view.GetHomeAsync(queue.ReadsSites, ct));
        shops.MapGet("/new-year", (bool? mine, IShopViewService view, CancellationToken ct) => view.GetNewYearAsync(mine ?? true, ct));
        shops.MapGet("/prices", PricesAsync);
        shops.MapGet("/products/{id:long}", async (long id, IShopViewService view, CancellationToken ct) =>
            await view.GetProductAsync(id, ct) is { } product ? Results.Ok(product) : Results.NotFound());
        // How fast it disappears (docs/PLAN_0.13.md, section 5.1).
        shops.MapGet("/products/{id:long}/gone", async (long id, AppDbContext db, IGoneService gone, CancellationToken ct) =>
            await db.ShopProducts.AnyAsync(p => p.Id == id, ct) ? Results.Ok(await gone.ProductAsync(id, ct)) : Results.NotFound());
        shops.MapGet("/search", async (string? q, IShopViewService view, CancellationToken ct) =>
        {
            var check = new Validation();
            Question(check, q);
            return check.Failed ? check.Problem() : Results.Ok(await view.SearchAsync(q ?? "", ct));
        });
        shops.MapGet("/suggest", async (string? q, string? @for, string? kind, string? whom, IShopViewService view, CancellationToken ct) =>
        {
            var check = new Validation();
            Question(check, q);
            check.Check(string.IsNullOrEmpty(kind) || ShopKinds.Find(kind) is not null, "kind", "This kind does not exist.");
            var wanted = check.Choice<ShopSuggestFor>(Text(@for), "for") ?? ShopSuggestFor.Search;
            var audience = check.Choice<ShopAudience>(Text(whom), "whom");
            return check.Failed ? check.Problem() : Results.Ok(await view.SuggestAsync(q, wanted, Text(kind), audience, ct));
        });

        shops.MapGet("/kind-of", (string? name) =>
        {
            var check = new Validation();
            check.OptionalText(name, "name", MaxQuestion);
            return check.Failed ? check.Problem() : Results.Ok(new ShopKindOfDto(ShopKinds.Of(null, null, name ?? "").Code is var code and not ShopKinds.Other ? code : null));
        });

        shops.MapPost("/typed", TypeAsync);
        shops.MapDelete("/typed/{itemId:long}", DeleteTypedAsync);

        shops.MapPost("/items/{id:long}/answer", AnswerAsync);

        shops.MapGet("/targets", async (IShopViewService view, IShopReader reader, CancellationToken ct) => await view.GetTargetsAsync(await reader.RoundsAsync(ct), ct));
        shops.MapPost("/targets/preview", async (ShopTargetInputDto input, AppDbContext db, IShopViewService view, CancellationToken ct) =>
        {
            var target = new ShopTarget();
            return await FillAsync(target, input, db, ct) ?? Results.Ok(await view.PreviewAsync(target, ct));
        });
        shops.MapPost("/targets", async (ShopTargetInputDto input, AppDbContext db, IShopTargetService targets, IShopViewService view, IShopReader reader, TimeProvider clock, CancellationToken ct) =>
        {
            // One product has one line: following it again changes nothing, and a goal goes to the line that is there.
            var (shop, size) = (Text(input.ShopCode), Text(input.SizeName));
            var known = input.ProductId is null ? null : await db.ShopTargets.OrderBy(t => t.Id).FirstOrDefaultAsync(t => t.ProductId == input.ProductId && t.ShopCode == shop && t.SizeName == size, ct);
            var now = clock.GetUtcNow();
            var target = known ?? new ShopTarget { CreatedAt = input.CreatedAt < now ? input.CreatedAt.Value.ToUniversalTime() : now };
            input = input with { LookAgainDays = input.LookAgainDays ?? known?.LookAgainDays, RemindMonth = input.RemindMonth ?? known?.RemindMonth };
            if ((known is null || !known.Active || input.GoodPrice || input.Amount is not null) && await SaveAsync(target, input, db, targets, ct) is { } problem)
                return problem;
            var dto = await TargetAsync(target.Id, view, reader, ct);
            return known is null ? Results.Created($"/api/shops/targets/{target.Id}", dto) : Results.Ok(dto);
        });
        shops.MapPost("/targets/{id:int}/look", LookAsync);
        shops.MapPut("/targets/{id:int}", async (int id, ShopTargetInputDto input, AppDbContext db, IShopTargetService targets, IShopViewService view, IShopReader reader, CancellationToken ct) =>
        {
            if (await db.ShopTargets.SingleOrDefaultAsync(t => t.Id == id, ct) is not { } target)
                return Results.NotFound();
            return await SaveAsync(target, input, db, targets, ct) ?? Results.Ok(await TargetAsync(id, view, reader, ct));
        });
        shops.MapDelete("/targets/{id:int}", async (int id, AppDbContext db, CancellationToken ct) =>
            await db.ShopTargets.Where(t => t.Id == id).ExecuteDeleteAsync(ct) > 0 ? Results.NoContent() : Results.NotFound());

        shops.MapPost("/finds/seen", async (AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            DateTimeOffset? now = clock.GetUtcNow();
            await db.Alerts.Where(a => a.Kind == AlertKind.ShopPrice && a.SeenAt == null).ExecuteUpdateAsync(s => s.SetProperty(a => a.SeenAt, now), ct);
            return Results.NoContent();
        });

        shops.MapGet("/settings", async (AppDbContext db, CancellationToken ct) => (await db.Settings.AsNoTracking().SingleAsync(ct)).Shops.WithAllBlocks());
        shops.MapPut("/settings", SaveSettingsAsync);
    }

    private static async Task<IResult> PricesAsync(
        IShopViewService view, IShopReader reader, JobQueue queue, string? kind, string? part, string? q, string? shop, string? brand, string? size, string? @for, string? priceFor,
        decimal? min, decimal? max, bool? offers, DateOnly? validOn, bool? mine, string? model, string? order, int page = 1, CancellationToken ct = default)
    {
        var check = new Validation();
        check.Check(string.IsNullOrEmpty(kind) || ShopKinds.Find(kind) is not null, "kind", "This kind does not exist.");
        check.Check(string.IsNullOrEmpty(part) || ShopKinds.All.Any(k => k.NewYear == part), "part", "This part does not exist.");
        check.Check(string.IsNullOrEmpty(order) || Orders.Contains(order), "order", "This order does not exist.");
        Question(check, q);
        check.OptionalText(model, "model", MaxQuestion);
        check.OptionalText(brand, "brand", MaxQuestion);
        check.Amount(min, "min");
        check.Amount(max, "max");
        check.Page(page, 1);
        var whom = check.Choice<ShopAudience>(Text(@for), "for");
        var unit = check.Choice<PriceFor>(Text(priceFor), "priceFor");
        if (check.Failed)
            return check.Problem();
        var prices = await view.GetPricesAsync(new(
            Text(kind), Text(part), Text(q), Text(shop), Text(brand), Text(size), whom, unit, min, max, offers ?? false, validOn, mine, Text(model), Text(order), page), ct);
        if (prices.Kind is { } of)
            prices = prices with { Cut = await reader.CutAsync(of.Code, ct) };
        return Results.Ok(queue.ReadsSites && prices is { Kind: { } empty, Total: 0 } ? prices with { Planned = await reader.PlannedAsync(empty.Code, ct) } : prices);
    }

    private static string? Text(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    internal static void Question(Validation check, string? q) =>
        check.OptionalText(q, "q", ShopSuggest.IsLink(q?.Trim() ?? "") ? ShopSuggest.MaxLink : MaxQuestion);

    /// <summary>"Check it first": the customer has looked. The answer is about this price, wherever it was read.</summary>
    private static async Task<IResult> AnswerAsync(long id, ShopAnswerInputDto input, AppDbContext db, IShopPriceService prices, IShopTargetService targets, IShopViewService view, CancellationToken ct)
    {
        if (await db.ShopItems.SingleOrDefaultAsync(i => i.Id == id, ct) is not { } item)
            return Results.NotFound();
        // A twin that the repair of 0.10 left out stays out: its state shares the columns of the answer.
        foreach (var same in await db.ShopItems.Where(ShopQueries.NoTwin)
                     .Where(i => i.ProductId == item.ProductId && i.ShopCode == item.ShopCode && i.Price == item.Price && i.PriceFor == item.PriceFor).ToListAsync(ct))
            (same.CheckedPrice, same.LeftOut) = (input.Answer == ShopAnswer.Undo ? null : item.Price, input.Answer == ShopAnswer.Other);
        await db.SaveChangesAsync(ct);
        await prices.RecalculateAsync([item.ProductId], ct);
        await targets.EvaluateAsync(ct);
        return Results.Ok(await view.GetProductAsync(item.ProductId, ct));
    }

    // ---- a price that the customer saw ----

    private static async Task<IResult> TypeAsync(
        ShopTypedInputDto input, AppDbContext db, IShopPriceService prices, IShopViewService view, TimeProvider clock, CancellationToken ct)
    {
        var (now, today) = (clock.GetUtcNow(), TbilisiTime.Today(clock));
        var check = new Validation();
        var shopName = Text(input.ShopName);
        check.Range(input.Price, ShopIngestor.LowestPrice, ShopIngestor.HighestPrice, "price");
        check.Check(input.PriceFor != PriceFor.NotSaid, "priceFor", "Say what the price is for.");
        check.Check(input.Day <= today && input.Day >= today.AddDays(-TypedDays), "day", $"Enter a day of the last {TypedDays} days.");
        check.Check(input.OfferUntil is null || input.OfferUntil >= input.Day, "offerUntil", "The offer ends before you saw it.");
        check.Check(Text(input.Url) is null || PublicAddress.Parse(input.Url) is not null, "url", "Enter the address of a page that begins with https://.");
        check.Check(input.ShopCode is not null ? await db.Shops.AnyAsync(s => s.Code == input.ShopCode, ct)
            : shopName is { Length: <= MaxShopName } && ShopText.Words(shopName).Length > 0 && !PhoneNumbers.IsIn(shopName), "shopCode", $"Enter the shop, with up to {MaxShopName} characters.");

        ShopDraft draft;
        if (input.ProductId is { } id)
        {
            // Its first title with the facts of the product: what it is, is known.
            var known = await db.ShopProducts.AsNoTracking().Where(p => p.Id == id)
                .Select(p => new { p.KindCode, p.Brand, p.SizeAmount, p.SizeUnit, Title = p.Items.OrderBy(i => i.Id).Select(i => i.Title).FirstOrDefault() }).SingleOrDefaultAsync(ct);
            if (known?.Title is null)
                return Results.NotFound();
            draft = new("", known.Title, input.Price, input.PriceFor) { KindCode = known.KindCode, Brand = known.Brand, SizeAmount = known.SizeAmount, SizeUnit = known.SizeUnit };
        }
        else
        {
            var name = Text(input.Name);
            check.Check(name is { Length: >= 2 and <= 200 } && !name.Contains('\0') && ShopText.Words(name).Length > 0, "name", "Enter a text of 2 to 200 characters.");
            check.Check(name is null || !ShopKinds.IsTobacco(name), "name", "The app keeps no prices of tobacco.");
            check.Check(ShopKinds.Find(input.KindCode) is not null, "kindCode", "Choose a kind.");
            check.OptionalText(input.Brand, "brand", MaxShopName);
            check.Check(Text(input.Barcode) is null || Barcode.Parse(input.Barcode) is not null, "barcode", "This is no barcode that all shops use. Leave it empty.");
            CheckSize(check, input.SizeAmount, input.SizeUnit);
            draft = new("", name ?? "", input.Price, input.PriceFor)
            {
                KindCode = input.KindCode, Brand = Text(input.Brand), Barcode = Text(input.Barcode), SizeAmount = input.SizeAmount, SizeUnit = input.SizeUnit,
            };
        }
        if (check.Failed)
            return check.Problem();

        var seenAt = input.Day == today ? now : TbilisiTime.StartOfDayUtc(input.Day).AddHours(12);
        draft = draft with { ShopCode = input.ShopCode, ShopName = shopName, OfferUntil = input.OfferUntil, Url = PublicAddress.Clean(input.Url), Place = ShopPlace.Typed };
        if (await new ShopIngestor(db).TypeAsync(draft, input.ProductId, seenAt, ct) is not var (item, stored))
            return Validation.Conflict("olderPrice", "There is a newer price of this already.");
        await prices.RecalculateAsync(stored.ProductIds, ct);
        var product = (await view.GetProductAsync(item.ProductId, ct))!;
        return Results.Ok(new ShopTypedDto(product, item.Id, input.ProductId is null ? await view.PerhapsSameAsync(draft.Title, product, ct) : []));
    }

    private static void CheckSize(Validation check, decimal? amount, string? unit)
    {
        check.Check((amount is null) == (unit is null), "sizeAmount", "Enter the size and its unit.");
        check.Check(unit is null or ShopSize.Litre or ShopSize.Kilo or ShopSize.Piece, "sizeUnit", "Choose l, kg or piece.");
        check.Range(amount, 0.0001m, 10_000, "sizeAmount");
    }

    private static async Task<IResult> DeleteTypedAsync(long itemId, AppDbContext db, IShopPriceService prices, TimeProvider clock, CancellationToken ct)
    {
        if (await new ShopIngestor(db).DeleteAsync(itemId, clock.GetUtcNow(), ct) is not { } productId)
            return Results.NotFound();
        await prices.RecalculateAsync([productId], ct);
        return Results.NoContent();
    }

    // ---- my list ----

    private static async Task<ShopTargetDto> TargetAsync(int id, IShopViewService view, IShopReader reader, CancellationToken ct) =>
        (await view.GetTargetsAsync(await reader.RoundsAsync(ct), ct)).Single(t => t.Id == id);

    /// <summary>One click: follow it, and tell me at any fall.</summary>
    internal static async Task TrackAsync(long productId, AppDbContext db, IShopTargetService targets, TimeProvider clock, CancellationToken ct)
    {
        var target = await db.ShopTargets.OrderBy(t => t.Id).FirstOrDefaultAsync(t => t.ProductId == productId && t.ShopCode == null && t.SizeName == null, ct);
        if (target is { Active: true })
            return;
        if (target is null)
            db.Add(target = new() { ProductId = productId, AnyFall = true, CreatedAt = clock.GetUtcNow() });
        await AskToLookAsync(target, db, ct);
        target.Active = true;
        await targets.StartAsync(target, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>What only the customer sees has no history without them.</summary>
    private static async Task AskToLookAsync(ShopTarget target, AppDbContext db, CancellationToken ct)
    {
        if (target.Id == 0 && target.LookAgainDays is null && target.ProductId is { } id && !await db.ShopItems.AnyAsync(i => i.ProductId == id && i.ReadOn != ShopItem.Typed && i.ReadOn != ShopItem.Saved, ct))
            target.LookAgainDays = LookAgainDays;
    }

    /// <summary>"Look again": the price that the customer sees now at the same shop.</summary>
    private static async Task<IResult> LookAsync(
        int id, ShopLookInputDto input, AppDbContext db, IShopPriceService prices, IShopTargetService targets, IShopViewService view, IShopReader reader, TimeProvider clock, CancellationToken ct)
    {
        if (await db.ShopTargets.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id, ct) is not { } target)
            return Results.NotFound();
        var check = new Validation();
        check.Check(input.Same != input.Price is not null, "price", "Enter the price, or say that it is the same.");
        check.Range(input.Price, ShopIngestor.LowestPrice, ShopIngestor.HighestPrice, "price");
        var item = target.ProductId is null ? null : await db.ShopItems.AsNoTracking()
            .Where(i => i.ProductId == target.ProductId && (target.ShopCode == null || i.ShopCode == target.ShopCode) && (i.ReadOn == ShopItem.Typed || i.ReadOn == ShopItem.Saved))
            .OrderByDescending(i => i.SeenAt).FirstOrDefaultAsync(ct);
        check.Check(item is not null, "price", "There is no price here that you typed or saved.");
        if (check.Failed)
            return check.Problem();
        if (await new ShopIngestor(db).LookAsync(item!.Id, input.Price, ShopStock.Unknown, clock.GetUtcNow(), ct) is not { } stored)
            return Validation.Conflict("olderPrice", "There is a newer price of this already.");
        await prices.RecalculateAsync(stored.ProductIds, ct);
        await targets.EvaluateAsync(ct);
        return Results.Ok(await TargetAsync(id, view, reader, ct));
    }

    private static async Task<IResult?> SaveAsync(ShopTarget target, ShopTargetInputDto input, AppDbContext db, IShopTargetService targets, CancellationToken ct)
    {
        if (await FillAsync(target, input, db, ct) is { } problem)
            return problem;
        await AskToLookAsync(target, db, ct);
        if (target.Active)
            await targets.StartAsync(target, ct);
        if (target.Id == 0)
            db.Add(target);
        await db.SaveChangesAsync(ct);
        return null;
    }

    private static async Task<IResult?> FillAsync(ShopTarget target, ShopTargetInputDto input, AppDbContext db, CancellationToken ct)
    {
        var check = new Validation();
        check.Check((input.ProductId is null) != (input.KindCode is null), "kindCode", "Choose a product or a kind.");
        var kindCode = input.ProductId is { } id ? await db.ShopProducts.Where(p => p.Id == id).Select(p => p.KindCode).SingleOrDefaultAsync(ct) : input.KindCode;
        var kind = ShopKinds.Find(kindCode);
        check.Check(kindCode is null || kind is not null, "kindCode", "This kind does not exist.");
        check.Check(input.ProductId is null || kindCode is not null, "productId", "This product does not exist.");
        check.OptionalText(input.Brand, "brand", MaxShopName);
        CheckSize(check, input.SizeAmount, input.SizeUnit);
        check.OptionalText(input.SizeName, "sizeName", MaxSizeName);
        check.Check(input.ForWhom != ShopAudience.Unisex, "forWhom", "Choose women, men or children.");
        check.Check(Text(input.ShopCode) is not { } shop || await db.Shops.AnyAsync(s => s.Code == shop, ct), "shopCode", "This shop does not exist.");
        check.Check((input.GoodPrice ? 1 : 0) + (input.Amount is null ? 0 : 1) + (input.AnyFall ? 1 : 0) <= 1, "amount", "Choose one: an amount, a good price, or any fall.");
        check.Check(input.LookAgainDays is null or 3 or 7 or 14, "lookAgainDays", "Choose 3, 7 or 14 days.");
        check.Range(input.RemindMonth, 1, 12, "remindMonth");
        check.Range(input.Amount, ShopIngestor.LowestPrice, ShopIngestor.HighestPrice, "amount");
        check.Amount(input.StartPrice, "startPrice");
        check.Check(!input.PerUnit || (!input.GoodPrice && kind?.Unit is not null), "perUnit", "This kind has no price per unit.");
        if (check.Failed)
            return check.Problem();

        object Choice() => (target.ProductId, target.KindCode, target.ShopCode, target.SizeName, target.Brand, (target.SizeAmount, target.SizeUnit), target.ForWhom, target.PerUnit);
        var before = Choice();
        var ofKind = input.ProductId is null; // a product has one brand and one size
        (target.ProductId, target.KindCode, target.ShopCode, target.SizeName) = (input.ProductId, input.KindCode, Text(input.ShopCode), Text(input.SizeName));
        (target.Brand, target.SizeAmount, target.SizeUnit) = ofKind ? (ShopBrands.Name(input.Brand), input.SizeAmount, input.SizeUnit) : (null, null, null);
        target.ForWhom = ofKind && kind?.Sized is not null ? input.ForWhom : null;
        (target.GoodPrice, target.Amount, target.PerUnit, target.Active) = (input.GoodPrice, input.Amount, input.PerUnit, input.Active);
        (target.AnyFall, target.LookAgainDays, target.RemindMonth) = (input.AnyFall, (short?)input.LookAgainDays, (short?)input.RemindMonth);
        if (target.Id == 0)
            target.StartPrice = input.StartPrice;
        else if (!before.Equals(Choice()))
            target.StartPrice = null; // it was the price of something else
        return null;
    }

    // ---- what I want to see ----

    private static async Task<IResult> SaveSettingsAsync(ShopSettings input, AppDbContext db, JobQueue queue, TimeProvider clock, CancellationToken ct)
    {
        var check = new Validation();
        // The reader of JSON refuses no null inside a list.
        check.Check(!input.HiddenWords.Contains(null!), "hiddenWords", "A word is missing.");
        check.Check(input.Sizes.All(s => s is not null && !s.Names.Contains(null!)), "sizes", "A size is missing.");
        check.Check(!input.Blocks.Contains(null!), "blocks", "A part is missing.");
        check.Check(!input.SavedSearches.Contains(null!) && !input.Orders.Contains(null!), "savedSearches", "A search or an order is missing.");
        check.Check(input.Chances is not null, "chances", "The choices of new chances are missing.");
        if (check.Failed)
            return check.Problem();
        var words = input.HiddenWords.Select(w => w.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        check.Check(input.Kinds.All(k => ShopKinds.Find(k) is not null), "kinds", "A kind does not exist.");
        var shops = await db.Shops.Select(s => s.Code).ToListAsync(ct);
        check.Check(input.Shops.All(shops.Contains), "shops", "A shop does not exist.");
        check.Check(words.Length <= MaxWords && words.All(w => w.Length is >= 2 and <= 40 && ShopText.Words(w).Length > 0), "hiddenWords", $"Use up to {MaxWords} words of 2 to 40 characters.");
        check.Check(input.Audiences.Length > 0 && !input.Audiences.Contains(ShopAudience.Unisex), "audiences", "Choose at least one: women, men or children.");
        check.Check(input.Sizes.All(s => s.Audience != ShopAudience.Unisex && s.Names.Length <= MaxSizes && s.Names.All(n => n.Trim().Length is > 0 and <= MaxSizeName)), "sizes",
            $"Use up to {MaxSizes} sizes of up to {MaxSizeName} characters.");
        check.Range(input.GoodPricePct, 5, 40, "goodPricePct");
        check.Range(input.SmallestDifferenceGel, 0, 10_000, "smallestDifferenceGel");
        check.Check(input.Lanes is 1 or 2 or 4 or 8, "lanes", "Choose 1, 2, 4 or 8.");
        check.Check(input.FirstGroups.All(g => ShopSites.Groups.Any(x => x.Code == g)), "firstGroups", "A group does not exist.");
        check.Check(input.Blocks.Length <= MaxBlocks && input.Blocks.All(b => b.Rows is 3 or 5 or 10 && b.Value?.Length is null or <= MaxSearchName && (b.Code != "kind" || ShopKinds.Find(b.Value) is not null)), "blocks",
            $"Use up to {MaxBlocks} parts with 3, 5 or 10 rows.");
        check.Check(input.SavedSearches.Length <= ShopSettings.MostSearches && input.SavedSearches.DistinctBy(s => s.Name).Count() == input.SavedSearches.Length
            && input.SavedSearches.All(s => s.Name?.Trim().Length is > 0 and <= MaxSearchName && s.Path is { Length: <= ShopSuggest.MaxLink } path && path.StartsWith('/') && !path.StartsWith("//", StringComparison.Ordinal)
                && !path.Contains('\\')), "savedSearches", $"Use up to {ShopSettings.MostSearches} searches, each with its own name of up to {MaxSearchName} characters.");
        check.Check(input.Orders.All(o => OrderGroups.Contains(o.Group) && (o.Order is null || Orders.Contains(o.Order))) && input.Orders.DistinctBy(o => o.Group).Count() == input.Orders.Length, "orders", "An order does not exist.");
        check.Check(ShopChances.MostADayChoices.Contains(input.Chances!.MostADay) && ShopChances.SmallestLeftChoices.Contains(input.Chances.SmallestLeftGel), "chances", "Choose 1, 3 or 5 a day, and 10, 30, 50 or 100 GEL left over.");
        if (check.Failed)
            return check.Problem();

        var row = await db.Settings.SingleAsync(ct);
        var judgeAgain = row.Shops.GoodPricePct != input.GoodPricePct;
        row.Shops = (input with
        {
            Niches = row.Shops.Niches, Chances = Chances(input.Chances, row.Shops.Chances, clock), Kinds = [.. input.Kinds.Distinct()], Shops = [.. input.Shops.Distinct()], FirstGroups = [.. input.FirstGroups.Distinct()], HiddenWords = words, Audiences = [.. input.Audiences.Distinct()],
            Sizes = [.. input.Sizes.GroupBy(s => (s.Audience, s.Type))
                .Select(g => new ShopOwnSizes(g.Key.Audience, g.Key.Type, [.. g.SelectMany(s => s.Names).Select(n => n.Trim()).Distinct(StringComparer.OrdinalIgnoreCase)]))],
        }).WithAllBlocks();
        await db.SaveChangesAsync(ct);
        if (judgeAgain)
            queue.Add(new Job(JobKind.ShopVerdicts));
        queue.Wake(); // how many shops are read side by side, and which first
        return Results.Ok(row.Shops);
    }

    /// <summary>The time of the last check and of switching on are the server's. Switching on starts from now, so the ideas of before are never told (docs/PLAN_0.9.md, section 7.2).</summary>
    private static ShopChances Chances(ShopChances input, ShopChances saved, TimeProvider clock) =>
        input.On && !saved.On && clock.GetUtcNow() is var now ? input with { CheckedAt = now, OnSince = now } : input with { CheckedAt = saved.CheckedAt, OnSince = saved.OnSince };
}
