using System.Text.Json;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Shops;

/// <summary>"Help me sell" (docs/PLAN_0.13.md, section 9) from data that exists: shop prices, the second-hand price of My purchases, ads we saw.</summary>
internal sealed class SellService(AppDbContext db, TimeProvider clock) : ISellService
{
    /// <summary>The Georgian second-hand sites. Shops and official sources are none.</summary>
    private static readonly HashSet<string> SecondHandSites = [.. CategoryCatalog.All.SelectMany(c => c.SourceCodes)];

    public async Task<SellDto> AnswerAsync(Flip flip, CancellationToken ct)
    {
        var today = TbilisiTime.Today(clock);
        var facts = Read(flip.SellFacts, flip.Category);
        var (name, kind, shop) = (flip.Title, (string?)null, (SellShopDto?)null);
        (SecondHandDto Price, DateOnly? From, DateOnly? To)? used = null;
        if (flip.ShopProductId is { } id && (await ShopRow.LoadAsync(db, p => p.Id == id, today, ct)).FirstOrDefault() is { } row)
        {
            kind = row.Product.KindCode;
            shop = ShopOf(row, clock.GetUtcNow());
            used = await new ResellService(db, clock).SecondHandWithDaysAsync(id, ct);
            var title = row.Items.OrderBy(i => i.ReadOn == ShopItem.Typed).ThenBy(i => i.StateOf(today) != ShopState.Current).ThenBy(i => i.Price).ThenBy(i => i.Id).First().Title;
            name = ShopNames.Display(row.Product, title);
        }
        var firstOffer = (await db.Settings.AsNoTracking().SingleAsync(ct)).Data.FirstOfferPct;
        var price = SellHelper.Price(facts.Condition, flip.BuyPriceGel, flip.ActualCosts.Sum(c => c.AmountGel), flip.Pieces, flip.SellingFeePct, flip.HopedPriceGel, shop,
            used?.Price, used?.From, used?.To, firstOffer);
        var (place, sites) = await SitesAsync(flip, kind, ct);
        var boxed = SellHelper.Boxed(flip.Category);
        return new(flip.Id, flip.Title, name, place, FlipResults.PiecesLeft(flip), facts, SellHelper.IncludedFor(kind, flip.Category), boxed, price,
            SellHelper.Text(facts, name, kind, price.Start ?? flip.HopedPriceGel, boxed, FlipResults.PiecesLeft(flip)), sites);
    }

    public async Task<SellDto> SaveAsync(Flip flip, SellFactsDto facts, CancellationToken ct)
    {
        var note = SellHelper.CleanNote(facts.Note, out var removed);
        facts = facts with { Note = note, WarrantyUntil = facts.Warranty == SellWarranty.None ? null : facts.WarrantyUntil, Included = [.. facts.Included.Distinct()] };
        flip.SellFacts = JsonSerializer.Serialize(facts, JsonDefaults.Storage);
        await db.SaveChangesAsync(ct);
        var answer = await AnswerAsync(flip, ct);
        return answer with { Text = answer.Text with { RemovedPhone = removed } };
    }

    /// <summary>The choices saved on the purchase; the first ones when none were saved or they cannot be read.</summary>
    internal static SellFactsDto Read(string? json, string category)
    {
        var start = SellHelper.StartFor(category);
        if (json is null)
            return start;
        try
        {
            var facts = JsonSerializer.Deserialize<SellFactsDto>(json, JsonDefaults.Storage);
            return facts is null ? start : facts with { Included = facts.Included ?? [] };
        }
        catch (JsonException)
        {
            return start;
        }
    }

    /// <summary>
    /// The cheapest current like-for-like new price at a shop whose prices count: the shop of "Shops now" in My purchases. Without one, the newest older
    /// price of such a shop, which is shown with its age and used for nothing.
    /// </summary>
    private static SellShopDto? ShopOf(ShopRow row, DateTimeOffset now)
    {
        static bool Counts(ShopItem i) => i.Verdict != ShopVerdict.CheckFirst && i.Shop is { Evidence: true, PrivateUse: false };
        if (row.Main.Find(Counts) is { } current)
            return new(current.Price, current.Shop!.Name, current.SeenAt, current.SeenAt >= now.AddDays(-SellHelper.ShopDays));
        return row.Items.Where(i => Counts(i) && i.ReadOn != ShopItem.Typed && i.Compares).OrderByDescending(i => i.SeenAt).ThenBy(i => i.Price).FirstOrDefault() is { } old
            ? new(old.Price, old.Shop!.Name, old.SeenAt, false)
            : null;
    }

    /// <summary>
    /// The second-hand sites of the branch of the category tree that the kind is in, or of the category of the purchase: those that the tree names for it
    /// and those where we saw ads of it, with how many and when.
    /// </summary>
    private async Task<(string Place, List<SellSiteDto> Sites)> SitesAsync(Flip flip, string? kind, CancellationToken ct)
    {
        IQueryable<Listing> ads;
        IEnumerable<string> named;
        string place;
        if (SellHelper.PlaceOf(kind) is { } branch)
        {
            var tree = await CategoryTree.LoadAsync(db, ct);
            var nodes = tree.Find(branch.Code) is null ? [branch.Code] : tree.WithDescendants(branch.Code);
            ads = db.Listings.Where(l => l.CategoryCode != null && nodes.Contains(l.CategoryCode));
            named = tree.Find(branch.Code) is null ? [] : tree.SourceCodes(branch.Code);
            place = branch.En;
        }
        else
        {
            var category = CategoryCatalog.Find(flip.Category);
            ads = db.Listings.Where(l => l.Category == flip.Category);
            named = category?.SourceCodes ?? [];
            place = category?.Label ?? flip.Category;
        }
        var counts = (await ads.GroupBy(l => l.SourceCode).Select(g => new { Code = g.Key, Count = g.Count(), Last = g.Max(l => l.LastSeen) }).ToListAsync(ct))
            .ToDictionary(c => c.Code);
        var codes = named.Concat(counts.Keys).Where(SecondHandSites.Contains).Distinct().ToList();
        var sources = await db.Sources.AsNoTracking().Where(s => codes.Contains(s.Code)).ToListAsync(ct);
        return (place, SellHelper.Order(sources.Select(s => counts.GetValueOrDefault(s.Code) is { } c
            ? new SellSiteDto(s.Code, s.Name, s.BaseUrl, c.Count, c.Last, CanRead(s))
            : new SellSiteDto(s.Code, s.Name, s.BaseUrl, 0, null, CanRead(s)))));
    }

    private static bool CanRead(Source source) => source.Enabled && source.BlockedAt is null;
}
