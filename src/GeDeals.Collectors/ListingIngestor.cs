using GeDeals.Core.Catalog;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Collectors;

/// <param name="Unchanged">Already known, with the same price and bump date.</param>
/// <param name="Options">What the listing teaches about the site's values, for the kind it is stored as.</param>
internal sealed record Sighting(Listing Listing, bool Promoted, bool IsNew, bool Changed, bool Unchanged, IReadOnlyList<SiteOption> Options);

/// <summary>Who looked: the app, or the user, who saved the page. UserByPrice: a page that was sorted or filtered by price.</summary>
internal enum SeenBy { App, User, UserByPrice }

/// <summary>Turns drafts into listings and snapshots. Only adds to the context; the caller saves, once per page.</summary>
internal sealed class ListingIngestor(AppDbContext db, SiteCategories categories)
{
    /// <summary>Drafts must have different external ids.</summary>
    public async Task<List<Sighting>> ApplyAsync(
        string sourceCode, IReadOnlyList<ListingDraft> drafts, RateTable rates, int heartbeatHours, DateTimeOffset now, SeenBy seenBy, CancellationToken ct)
    {
        await categories.LoadAsync(ct);
        var ids = drafts.Select(d => d.ExternalId).ToList();
        var known = await db.Listings.Where(l => l.SourceCode == sourceCode && ids.Contains(l.ExternalId))
            .ToDictionaryAsync(l => l.ExternalId, ct);
        var knownIds = known.Values.Select(l => l.Id).ToList();
        var lastSnapshots = await db.ListingSnapshots.Where(s => knownIds.Contains(s.ListingId))
            .GroupBy(s => s.ListingId).Select(g => new { g.Key, SeenAt = g.Max(s => s.SeenAt) })
            .ToDictionaryAsync(g => g.Key, g => g.SeenAt, ct);

        return drafts.Select(read =>
        {
            var listing = known.GetValueOrDefault(read.ExternalId);
            var draft = Placed(read, listing, categories.Tree);
            var isNew = listing is null;
            if (listing is null)
                db.Add(listing = new Listing
                {
                    SourceCode = sourceCode, ExternalId = draft.ExternalId, Url = draft.Url, Title = draft.Title,
                    Category = draft.Category, FirstSeen = now,
                });

            // The listing holds the state of its last snapshot, so it is enough to compare with it.
            var samePrice = !isNew && listing.Price == draft.Price && listing.Currency == draft.Currency;
            var changed = !isNew && (!samePrice || listing.Status != ListingStatus.Active || listing.Promoted != draft.Promoted);
            var unchanged = samePrice && listing.Status == ListingStatus.Active && listing.SiteOrderDate == draft.SiteOrderDate;

            var before = Version(listing, now);
            Update(listing, draft, rates, now, seenBy);
            AddVersion(listing, isNew ? null : before, now);
            SnapshotReason? reason = isNew ? SnapshotReason.First
                : changed ? SnapshotReason.Change
                : lastSnapshots.GetValueOrDefault(listing.Id) <= now.AddHours(-heartbeatHours) ? SnapshotReason.Heartbeat
                : null;
            if (reason is not null)
                AddSnapshot(listing, reason.Value, rates, now);
            return new Sighting(listing, draft.Promoted, isNew, changed, unchanged, draft.Options);
        }).ToList();
    }

    /// <summary>
    /// Decides where a listing belongs. The kind follows the place. A listing that does not name its category stays where it is,
    /// except property, whose place follows its type.
    /// </summary>
    /// <param name="known">The stored listing. Null: it is new.</param>
    public static ListingDraft Placed(ListingDraft draft, Listing? known, CategoryTree tree)
    {
        var standard = CategoryTree.DefaultCode(draft.Category, draft.Attributes);
        if (draft.Category == Categories.RealEstate)
            return draft with { CategoryCode = draft.Attributes.PropertyType is null ? draft.CategoryCode ?? standard : standard };
        var undecided = known?.CategoryCode is null || known.CategoryCode == CategoryTree.DefaultCode(known.Category, known.Attributes);
        var code = draft.CategoryCode is not null && (draft.SitePath.Count > 0 || undecided) ? draft.CategoryCode : known?.CategoryCode ?? standard;
        var kind = tree.Find(code)?.Category ?? draft.Category;
        var said = draft.Attributes;
        if (code == known?.CategoryCode)
            said = said with { Subcategory = said.Subcategory ?? known.Attributes.Subcategory };
        var attributes = kind switch
        {
            Categories.General => said with
            {
                Size = said.Size ?? TitleValues.Size(draft.Title), Quantity = TitleValues.Quantity(draft.Title), StorageGb = null,
            },
            Categories.Electronics => said with { StorageGb = said.StorageGb ?? MyMarketConnector.StorageGb(draft.Title) },
            _ => said,
        };
        return draft with
        {
            CategoryCode = code, Category = kind, Attributes = attributes,
            Options = [.. draft.Options.Select(o => o.Category == draft.Category ? o with { Category = kind } : o)],
        };
    }

    /// <summary>A listing of a live check that is not stored.</summary>
    public static TemporaryListing Temporary(ListingDraft draft, RateTable rates)
    {
        var (gel, usd) = InGelAndUsd(draft.Price, draft.Currency, rates);
        return new TemporaryListing
        {
            Url = draft.Url, Title = draft.Title, Category = draft.Category, CategoryCode = draft.CategoryCode, DealType = draft.DealType,
            SellerType = draft.SellerType, City = draft.City, AreaM2 = draft.AreaM2 is { } area ? Math.Round(area, 2) : null, Vin = draft.Vin,
            Attributes = draft.Attributes, SiteOrderDate = draft.SiteOrderDate, SitePostedDate = draft.SitePostedDate,
            Price = draft.Price, Currency = draft.Currency, PriceGel = gel, PriceUsd = usd, RateDay = draft.Price is null ? null : rates.Day,
            Views = draft.Views, Promoted = draft.Promoted,
            SiteEstimateGel = draft.EstimateGel, SiteEstimateMinGel = draft.EstimateMinGel, SiteEstimateMaxGel = draft.EstimateMaxGel,
        };
    }

    /// <summary>A listing of a live check that the customer keeps: its history begins when it was seen.</summary>
    public void AddSeen(Listing listing, DateOnly? rateDay)
    {
        db.Add(listing);
        db.Add(Version(listing, listing.FirstSeen));
        db.Add(new ListingSnapshot
        {
            Listing = listing, SeenAt = listing.FirstSeen, Reason = SnapshotReason.First, Status = listing.Status, Price = listing.Price,
            Currency = listing.Currency, PriceGel = listing.PriceGel, PriceUsd = listing.PriceUsd, RateDay = rateDay, Views = listing.Views,
            Promoted = listing.Promoted, SiteOrderDate = listing.SiteOrderDate,
        });
    }

    public void MarkRemoved(Listing listing, RateTable rates, DateTimeOffset now)
    {
        listing.Status = ListingStatus.Removed;
        listing.RemovedAt = now;
        AddSnapshot(listing, SnapshotReason.Change, rates, now);
    }

    public static void MarkSeen(Listing listing, DateTimeOffset now, SeenBy seenBy = SeenBy.App)
    {
        (listing.LastSeen, listing.MissedSweeps, listing.LastMissedOn) = (now, 0, null);
        if (seenBy != SeenBy.App)
            listing.SavedAt = now;
        if (seenBy == SeenBy.UserByPrice)
            return;
        listing.MarketSeenBefore = seenBy == SeenBy.User ? [.. listing.MarketSeenBefore, listing.MarketSeenAt] : [];
        listing.MarketSeenAt = now;
    }

    /// <summary>Nothing a listing said is lost: each change of its title, place or attributes is one more row.</summary>
    private void AddVersion(Listing listing, ListingVersion? before, DateTimeOffset now)
    {
        var after = Version(listing, now);
        if (before is null || Values(before) != Values(after))
            db.Add(after);

        static (string, string, string?, DealType, SellerType, string?, decimal?, ListingAttributes) Values(ListingVersion v) =>
            (v.Title, v.Category, v.CategoryCode, v.DealType, v.SellerType, v.City, v.AreaM2, v.Attributes);
    }

    private static ListingVersion Version(Listing x, DateTimeOffset now) => new()
    {
        Listing = x, SeenAt = now, Title = x.Title, Category = x.Category, CategoryCode = x.CategoryCode, DealType = x.DealType,
        SellerType = x.SellerType, City = x.City, AreaM2 = x.AreaM2, Attributes = x.Attributes,
    };

    private static void Update(Listing listing, ListingDraft draft, RateTable rates, DateTimeOffset now, SeenBy seenBy)
    {
        listing.CategoryCode = draft.CategoryCode;
        listing.Url = draft.Url;
        listing.Title = draft.Title;
        listing.Category = draft.Category;
        listing.DealType = draft.DealType;
        listing.SellerType = draft.SellerType;
        listing.City = draft.City;
        listing.AreaM2 = draft.AreaM2 is { } area ? Math.Round(area, 2) : null; // as the column, so that it compares equal
        listing.Vin = draft.Vin;
        listing.Attributes = draft.Attributes;
        listing.SearchText = SearchText.Of(listing);
        listing.SiteOrderDate = draft.SiteOrderDate;
        listing.SitePostedDate = draft.SitePostedDate;
        MarkSeen(listing, now, seenBy);
        listing.Status = ListingStatus.Active;
        listing.RemovedAt = null;
        listing.Price = draft.Price;
        listing.Currency = draft.Currency;
        (listing.PriceGel, listing.PriceUsd) = InGelAndUsd(draft.Price, draft.Currency, rates);
        listing.Views = draft.Views;
        listing.Promoted = draft.Promoted;
        listing.SiteEstimateGel = draft.EstimateGel;
        listing.SiteEstimateMinGel = draft.EstimateMinGel;
        listing.SiteEstimateMaxGel = draft.EstimateMaxGel;
    }

    private void AddSnapshot(Listing listing, SnapshotReason reason, RateTable rates, DateTimeOffset now)
    {
        var (gel, usd) = InGelAndUsd(listing.Price, listing.Currency, rates);
        db.Add(new ListingSnapshot
        {
            Listing = listing, SeenAt = now, Reason = reason, Status = listing.Status, Price = listing.Price, Currency = listing.Currency,
            PriceGel = gel, PriceUsd = usd, RateDay = listing.Price is null ? null : rates.Day, Views = listing.Views, Promoted = listing.Promoted,
            SiteOrderDate = listing.SiteOrderDate,
        });
    }

    private static (decimal? Gel, decimal? Usd) InGelAndUsd(decimal? price, string? currency, RateTable rates) =>
        price is { } amount && currency is not null ? rates.Convert(amount, currency) : (null, null);
}
