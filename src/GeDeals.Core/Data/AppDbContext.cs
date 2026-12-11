using System.Text.Json;
using GeDeals.Core.Config;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GeDeals.Core.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Source> Sources => Set<Source>();
    public DbSet<FocusTarget> FocusTargets => Set<FocusTarget>();
    public DbSet<SweepState> SweepStates => Set<SweepState>();
    public DbSet<CollectionRun> CollectionRuns => Set<CollectionRun>();
    public DbSet<CatalogOption> CatalogOptions => Set<CatalogOption>();
    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();
    public DbSet<SettingsRow> Settings => Set<SettingsRow>();
    public DbSet<Listing> Listings => Set<Listing>();
    public DbSet<ListingSnapshot> ListingSnapshots => Set<ListingSnapshot>();
    public DbSet<ProductGroup> ProductGroups => Set<ProductGroup>();
    public DbSet<MarketPrice> MarketPrices => Set<MarketPrice>();
    public DbSet<ListingValuation> ListingValuations => Set<ListingValuation>();
    public DbSet<CostProfile> CostProfiles => Set<CostProfile>();
    public DbSet<Flip> Flips => Set<Flip>();
    public DbSet<Rule> Rules => Set<Rule>();
    public DbSet<FocusMatch> FocusMatches => Set<FocusMatch>();
    public DbSet<Deal> Deals => Set<Deal>();
    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<CategoryNode> CategoryNodes => Set<CategoryNode>();
    public DbSet<SourceCategory> SourceCategories => Set<SourceCategory>();
    public DbSet<SourceUsage> SourceUsage => Set<SourceUsage>();
    public DbSet<ListingVersion> ListingVersions => Set<ListingVersion>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<AdviceHistory> AdviceHistory => Set<AdviceHistory>();
    public DbSet<LiveCheck> LiveChecks => Set<LiveCheck>();
    public DbSet<LiveCheckListing> LiveCheckListings => Set<LiveCheckListing>();
    public DbSet<OwnPrice> OwnPrices => Set<OwnPrice>();
    public DbSet<DealCheck> DealChecks => Set<DealCheck>();
    public DbSet<ChecklistTick> ChecklistTicks => Set<ChecklistTick>();
    public DbSet<ExternalFact> ExternalFacts => Set<ExternalFact>();
    public DbSet<Shop> Shops => Set<Shop>();
    public DbSet<ShopProduct> ShopProducts => Set<ShopProduct>();
    public DbSet<ShopItem> ShopItems => Set<ShopItem>();
    public DbSet<ShopPrice> ShopPrices => Set<ShopPrice>();
    public DbSet<ShopListState> ShopLists => Set<ShopListState>();
    public DbSet<ShopTarget> ShopTargets => Set<ShopTarget>();
    public DbSet<ShopStockDay> ShopStock => Set<ShopStockDay>();
    public DbSet<SiteKindChoice> SiteKinds => Set<SiteKindChoice>();
    public DbSet<Find> Finds => Set<Find>();
    public DbSet<Niche> Niches => Set<Niche>();
    public DbSet<NicheMark> NicheMarks => Set<NicheMark>();
    public DbSet<Brief> Briefs => Set<Brief>();
    public DbSet<ShopUpdate> ShopUpdates => Set<ShopUpdate>();
    public DbSet<SourceDay> SourceDays => Set<SourceDay>();
    public DbSet<BackupCheck> BackupChecks => Set<BackupCheck>();
    public DbSet<ShopNotSame> ShopNotSame => Set<ShopNotSame>();
    public DbSet<AbroadSearch> AbroadSearches => Set<AbroadSearch>();
    public DbSet<AbroadOffer> AbroadOffers => Set<AbroadOffer>();
    public DbSet<MarketPair> MarketPairs => Set<MarketPair>();
    public DbSet<PriceChange> PriceChanges => Set<PriceChange>();
    public DbSet<KindIndexWeek> KindIndexWeeks => Set<KindIndexWeek>();
    public DbSet<ItemDisappearance> ItemDisappearances => Set<ItemDisappearance>();
    public DbSet<ListRound> ListRounds => Set<ListRound>();
    public DbSet<IdeaMark> IdeaMarks => Set<IdeaMark>();
    public DbSet<IdeaOutcome> IdeaOutcomes => Set<IdeaOutcome>();
    public DbSet<MoneyEntry> MoneyEntries => Set<MoneyEntry>();
    public DbSet<Receipt> Receipts => Set<Receipt>();
    public DbSet<UsShop> UsShops => Set<UsShop>();
    public DbSet<UsItem> UsItems => Set<UsItem>();
    public DbSet<UsPrice> UsPrices => Set<UsPrice>();
    public DbSet<UsHour> UsHours => Set<UsHour>();

    public static void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention()
            // Deals and matches of a target or rule that the user deleted are hidden together with it. That is what we want.
            .ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning));

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        builder.Properties<Enum>().HaveConversion<string>();
        builder.Properties<decimal>().HavePrecision(14, 2);
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Source>(e =>
        {
            e.HasKey(x => x.Code);
            e.Property(x => x.ReadEveryDays).HasDefaultValue(1);
            e.Property(x => x.Market).HasDefaultValue(MarketCodes.Georgia);
            Json(e.Property(x => x.ReaderRow));
            Json(e.Property(x => x.Look));
        });

        model.Entity<SourceUsage>().HasKey(x => new { x.SourceCode, x.Day, x.Kind });

        model.Entity<CategoryNode>(e =>
        {
            e.HasKey(x => x.Code);
            e.HasOne(x => x.Parent).WithMany().HasForeignKey(x => x.ParentCode).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<SourceCategory>(e =>
        {
            e.ToTable("source_categories");
            e.HasKey(x => new { x.SourceCode, x.ExternalId });
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryCode).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<FocusTarget>(e =>
        {
            e.HasQueryFilter(x => x.DeletedAt == null);
            e.HasOne(x => x.CategoryNode).WithMany().HasForeignKey(x => x.CategoryCode).OnDelete(DeleteBehavior.Restrict);
            Json(e.Property(x => x.Filters));
            e.HasMany(x => x.Rules).WithMany(x => x.FocusTargets).UsingEntity("focus_target_rules");
        });

        model.Entity<SweepState>(e =>
        {
            e.HasKey(x => new { x.FocusTargetId, x.SourceCode });
            e.HasOne(x => x.FocusTarget).WithMany().OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<CollectionRun>(e =>
        {
            e.HasIndex(x => new { x.SourceCode, x.StartedAt });
            e.HasOne(x => x.FocusTarget).WithMany().OnDelete(DeleteBehavior.SetNull);
            e.HasOne<ShopUpdate>().WithMany().HasForeignKey(x => x.UpdateId).OnDelete(DeleteBehavior.SetNull);
        });

        model.Entity<CatalogOption>()
            .HasIndex(x => new { x.SourceCode, x.Category, x.Field, x.ParentValue, x.Value }).IsUnique();

        model.Entity<ExchangeRate>(e =>
        {
            e.HasKey(x => new { x.Currency, x.ValidFrom });
            e.Property(x => x.GelPerUnit).HasPrecision(14, 6);
        });

        model.Entity<SettingsRow>(e =>
        {
            e.ToTable("settings");
            e.Property(x => x.Id).ValueGeneratedNever();
            Json(e.Property(x => x.Data));
            Json(e.Property(x => x.Shops)).HasDefaultValueSql("'{}'");
            Json(e.Property(x => x.UsLane)).HasDefaultValueSql("'{}'");
            e.Property(x => x.Repaired010).HasColumnName("repaired_010");
        });

        model.Entity<Listing>(e =>
        {
            e.HasIndex(x => new { x.SourceCode, x.ExternalId }).IsUnique();
            e.HasIndex(x => new { x.Category, x.Status });
            e.HasIndex(x => x.LastSeen);
            e.HasIndex(x => x.DuplicateKey);
            e.HasIndex(x => new { x.CategoryCode, x.Status, x.LastSeen });
            e.HasOne(x => x.CategoryNode).WithMany().HasForeignKey(x => x.CategoryCode).OnDelete(DeleteBehavior.Restrict);
            Json(e.Property(x => x.Attributes));
            e.HasOne(x => x.Group).WithMany().OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Valuation).WithOne().HasForeignKey<ListingValuation>(x => x.ListingId);
        });

        // Collected history must never go away by accident: a listing with history cannot be deleted.
        model.Entity<ListingSnapshot>(e =>
        {
            e.HasIndex(x => new { x.ListingId, x.SeenAt });
            e.HasIndex(x => x.SeenAt).HasMethod("brin"); // rows arrive in time order, so this stays tiny
            e.HasOne(x => x.Listing).WithMany(x => x.Snapshots).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<ListingVersion>(e =>
        {
            e.HasIndex(x => new { x.ListingId, x.SeenAt });
            e.HasOne(x => x.Listing).WithMany(x => x.Versions).OnDelete(DeleteBehavior.Restrict);
            Json(e.Property(x => x.Attributes));
        });

        model.Entity<AdviceHistory>(e =>
        {
            e.HasIndex(x => new { x.ListingId, x.At });
            e.HasOne(x => x.Listing).WithMany().OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<Product>(e =>
        {
            e.HasIndex(x => new { x.Category, x.Key }).IsUnique();
            e.HasOne(x => x.CategoryNode).WithMany().HasForeignKey(x => x.CategoryCode).OnDelete(DeleteBehavior.Restrict);
            Json(e.Property(x => x.Filters));
        });

        model.Entity<ProductGroup>(e =>
        {
            e.HasIndex(x => new { x.Category, x.Key }).IsUnique();
            e.HasIndex(x => new { x.Category, x.FamilyKey });
            e.HasOne(x => x.Product).WithMany().OnDelete(DeleteBehavior.SetNull);
            Json(e.Property(x => x.KeyAttributes));
        });

        model.Entity<MarketPrice>().HasKey(x => new { x.GroupId, x.Day });

        model.Entity<ListingValuation>(e =>
        {
            e.HasKey(x => x.ListingId);
            e.Property(x => x.ListingId).ValueGeneratedNever();
            e.HasIndex(x => new { x.Verdict, x.Score });
            Json(e.Property(x => x.Warnings));
            foreach (var name in new[] { nameof(ListingValuation.RoiFactor), nameof(ListingValuation.SpeedFactor), nameof(ListingValuation.ConfidenceFactor) })
                e.Property(name).HasPrecision(6, 4);
        });

        model.Entity<CostProfile>(e =>
        {
            e.HasKey(x => x.Category);
            Json(e.Property(x => x.Costs));
        });

        model.Entity<Flip>(e =>
        {
            Json(e.Property(x => x.ActualCosts));
            e.HasOne(x => x.Listing).WithMany().OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.ShopProduct).WithMany().OnDelete(DeleteBehavior.SetNull);
            e.Property(x => x.Pieces).HasDefaultValue(1);
            e.Property(x => x.HopedPriceGel).HasPrecision(12, 2);
            e.Property(x => x.SellingFeePct).HasPrecision(5, 2);
            Json(e.Property(x => x.Sales)).HasDefaultValueSql("'[]'");
            Json(e.Property(x => x.Evidence));
            e.Property(x => x.SellFacts).HasColumnType("jsonb");
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_flips_pieces", "pieces >= 1");
                t.HasCheckConstraint("ck_flips_selling_fee_pct", "selling_fee_pct between 0 and 50");
            });
        });

        model.Entity<Rule>(e =>
        {
            e.HasQueryFilter(x => x.DeletedAt == null);
            Json(e.Property(x => x.Conditions));
        });

        model.Entity<LiveCheck>(e =>
        {
            Json(e.Property(x => x.Filters));
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryCode).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.FocusTarget).WithMany().OnDelete(DeleteBehavior.SetNull);
        });

        model.Entity<LiveCheckListing>(e =>
        {
            e.HasKey(x => new { x.LiveCheckId, x.SourceCode, x.ExternalId });
            e.HasOne(x => x.Listing).WithMany().OnDelete(DeleteBehavior.Restrict);
            Json(e.Property(x => x.Data!));
        });

        model.Entity<OwnPrice>(e =>
        {
            e.HasOne(x => x.CategoryNode).WithMany().HasForeignKey(x => x.CategoryCode).OnDelete(DeleteBehavior.Restrict);
            Json(e.Property(x => x.Attributes));
        });

        model.Entity<DealCheck>(e =>
        {
            e.HasOne(x => x.CategoryNode).WithMany().HasForeignKey(x => x.CategoryCode).OnDelete(DeleteBehavior.Restrict);
            Json(e.Property(x => x.Input));
        });

        model.Entity<ChecklistTick>(e =>
        {
            e.HasIndex(x => new { x.ListingId, x.Code }).IsUnique();
            e.HasIndex(x => new { x.DealCheckId, x.Code }).IsUnique();
            e.HasOne(x => x.Listing).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.DealCheck).WithMany().OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t => t.HasCheckConstraint("ck_checklist_ticks_owner", "(listing_id is null) <> (deal_check_id is null)"));
        });

        model.Entity<ExternalFact>(e =>
        {
            e.HasIndex(x => new { x.SourceCode, x.Key, x.FetchedAt });
            Json(e.Property(x => x.Values));
        });

        model.Entity<FocusMatch>().HasKey(x => new { x.FocusTargetId, x.ListingId });

        model.Entity<Deal>(e =>
        {
            e.HasIndex(x => x.FiredAt);
            e.HasIndex(x => new { x.ListingId, x.FocusTargetId, x.RuleId });
            // Deleting a target or rule in the app only hides it, so its deals stay.
            e.HasOne(x => x.FocusTarget).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Rule).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Listing).WithMany().OnDelete(DeleteBehavior.Restrict);
            Json(e.Property(x => x.Reasons));
        });

        model.Entity<Alert>(e =>
        {
            e.HasIndex(x => x.CreatedAt);
            e.HasOne(x => x.Listing).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ShopTarget).WithMany().OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.ShopItem).WithMany().OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Flip).WithMany().OnDelete(DeleteBehavior.SetNull);
            Json(e.Property(x => x.Reasons));
        });

        model.Entity<Shop>(e =>
        {
            e.HasKey(x => x.Code);
            e.Property(x => x.Evidence).HasDefaultValue(true);
            e.HasOne<Source>().WithMany().HasForeignKey(x => x.OwnSourceCode).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<ShopProduct>(e =>
        {
            e.HasIndex(x => x.Barcode).IsUnique();
            e.HasIndex(x => x.CodeKey).IsUnique();
            e.HasIndex(x => x.NameKey);
            e.HasIndex(x => x.ModelKey);
            e.HasIndex(x => x.KindCode);
            e.HasIndex(x => x.FactKey);
            e.HasIndex(x => x.DeviceKey);
            e.Property(x => x.Apart).HasDefaultValueSql("'{}'");
            e.Property(x => x.SizeAmount).HasPrecision(12, 4);
            e.Property(x => x.Condition).HasDefaultValue(ShopCondition.New);
            Json(e.Property(x => x.Facts)).HasDefaultValueSql("'{}'");
        });

        model.Entity<ShopItem>(e =>
        {
            e.HasIndex(x => new { x.ReadOn, x.ExternalId }).IsUnique();
            e.HasIndex(x => x.SeenOn);
            e.HasIndex(x => x.FirstSeenAt);
            e.HasOne(x => x.Product).WithMany(x => x.Items).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Shop).WithMany().HasForeignKey(x => x.ShopCode).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.SizeAmount).HasPrecision(12, 4);
            e.Property(x => x.UnitPrice).HasPrecision(14, 4);
            e.Property(x => x.RankPct).HasPrecision(6, 2);
            e.Property(x => x.CheckedPrice).HasPrecision(12, 2);
            e.HasIndex(x => x.ShopRef);
            // "Title and site disagree" reads only these.
            e.HasIndex(x => x.OverruledKind).HasFilter("overruled_kind is not null");
            // "Same in the USA?" looks items up by the barcodes of US offers (AbroadPairEndpoints.PairsAsync); most items have none.
            e.HasIndex(x => x.Barcode).HasFilter("barcode is not null");
            e.Property(x => x.Condition).HasDefaultValue(ShopCondition.New);
            Json(e.Property(x => x.Attributes)).HasDefaultValueSql("'{}'");
            Json(e.Property(x => x.Sizes));
            Json(e.Property(x => x.Facts));
        });

        model.Entity<ShopPrice>(e =>
        {
            e.HasIndex(x => new { x.ItemId, x.FirstSeenAt });
            e.HasOne(x => x.Item).WithMany(x => x.Prices).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Currency).HasDefaultValue(ShopMoney.Gel);
            e.Property(x => x.Condition).HasDefaultValue(ShopCondition.New);
        });

        // Derived from shop_prices and rebuilt at will (docs/PLAN_0.12.md, section 13): deleting a site or a typed price deletes its changes too.
        model.Entity<PriceChange>(e =>
        {
            e.HasIndex(x => x.NewPriceId).IsUnique();
            e.HasIndex(x => x.NewFirstDay);
            e.HasIndex(x => x.ChangePct);
            e.HasOne(x => x.Item).WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<ShopPrice>().WithMany().HasForeignKey(x => x.OldPriceId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<ShopPrice>().WithMany().HasForeignKey(x => x.NewPriceId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.ChangePct).HasPrecision(10, 2);
        });

        model.Entity<KindIndexWeek>(e =>
        {
            e.HasKey(x => new { x.KindCode, x.Week });
            e.Property(x => x.Link).HasPrecision(12, 6);
            e.Property(x => x.IndexValue).HasPrecision(12, 4);
            e.Property(x => x.MedianChangePct).HasPrecision(10, 2);
        });

        model.Entity<ShopStockDay>(e =>
        {
            e.ToTable("shop_stock");
            e.HasKey(x => new { x.ItemId, x.Day });
            e.HasOne<ShopItem>().WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<SiteKindChoice>(e =>
        {
            e.ToTable("site_kinds");
            e.HasKey(x => new { x.SourceCode, x.SiteKind });
        });

        model.Entity<Find>(e =>
        {
            e.HasIndex(x => x.ProductId).IsUnique();
            e.HasIndex(x => x.ListingId).IsUnique();
            e.HasIndex(x => x.Words).HasMethod("gin");
            e.HasIndex(x => x.Shops).HasMethod("gin");
            e.HasIndex(x => x.ModelKey);
            e.HasIndex(x => new { x.KindCode, x.Price });
            e.HasIndex(x => new { x.KindCode, x.Rank, x.RankPct });
            e.HasIndex(x => new { x.Rank, x.RankPct, x.Price, x.Id }).IsDescending(false, true, false, false);
            // "Best first" since version 0.10: what is far too cheap for its kind comes last.
            e.HasIndex(x => new { x.CheapForKind, x.Rank, x.RankPct, x.Price, x.Id }).IsDescending(false, false, true, false, false);
            // Ideas, "the biggest difference" and "ends soon" read the first rows of these.
            e.HasIndex(x => new { x.GapGel, x.Id }).IsDescending(true, false).HasFilter("gap_gel > 0");
            e.HasIndex(x => x.OfferUntil).HasFilter("offer_pct is not null");
            e.HasOne<ShopProduct>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Listing>().WithMany().HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.UnitPrice).HasPrecision(14, 4);
            e.Property(x => x.RankPct).HasPrecision(6, 2);
            e.Property(x => x.GapPct).HasPrecision(6, 2);
            e.Property(x => x.OfferPct).HasPrecision(6, 2);
            Json(e.Property(x => x.Facts)).HasDefaultValueSql("'{}'");
            e.ToTable(t => t.HasCheckConstraint("ck_finds_what", "(product_id is null) <> (listing_id is null)"));
        });

        model.Entity<Niche>(e =>
        {
            e.HasKey(x => x.Key);
            Json(e.Property(x => x.Facts)).HasDefaultValueSql("'{}'");
        });

        model.Entity<NicheMark>().HasKey(x => x.Key);

        model.Entity<Brief>().HasKey(x => new { x.Day, x.Period });

        model.Entity<ShopUpdate>(e =>
        {
            e.HasIndex(x => x.AskedAt);
            Json(e.Property(x => x.Find));
            Json(e.Property(x => x.Plan));
        });

        // Goods that disappear (docs/PLAN_0.13.md, section 5.5): derived from shop_items, so deleting a site deletes its rows too.
        model.Entity<ItemDisappearance>(e =>
        {
            e.HasIndex(x => new { x.KindCode, x.GoneOn });
            e.HasIndex(x => x.ProductId);
            e.HasIndex(x => x.ItemId).HasFilter("back_on is null");
            e.HasOne(x => x.Item).WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.RoundShare).HasPrecision(6, 4);
        });

        model.Entity<ListRound>(e =>
        {
            e.HasKey(x => new { x.SourceCode, x.ListKey, x.RoundDoneOn });
            e.HasOne<Source>().WithMany().HasForeignKey(x => x.SourceCode).OnDelete(DeleteBehavior.Cascade);
        });

        // How ideas turned out (docs/PLAN_0.13.md, section 6.5): a deleted site or purchase leaves the mark, judged unknown. Once a day for each kind and
        // thing is kept by IdeaMarkService.AddAsync, not by a unique index: a delete sets the keys of several marks of one day to null alike.
        model.Entity<IdeaMark>(e =>
        {
            e.HasIndex(x => x.Day);
            e.HasOne<ShopItem>().WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<ShopProduct>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<Flip>().WithMany().HasForeignKey(x => x.FlipId).OnDelete(DeleteBehavior.SetNull);
        });

        model.Entity<IdeaOutcome>(e =>
        {
            e.HasKey(x => new { x.MarkId, x.AfterDays });
            e.HasOne(x => x.Mark).WithMany().HasForeignKey(x => x.MarkId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.ChangePct).HasPrecision(8, 2);
        });

        // The books (docs/PLAN_0.13.md, section 8.5): a purchase or cost with receipts cannot be deleted before them, so no file is left without its row.
        model.Entity<MoneyEntry>(e =>
        {
            e.HasIndex(x => x.Day);
            e.Property(x => x.AmountGel).HasPrecision(12, 2);
            e.ToTable(t => t.HasCheckConstraint("ck_money_entries_amount_gel", "amount_gel > 0"));
        });

        model.Entity<Receipt>(e =>
        {
            e.HasIndex(x => x.StoredName).IsUnique();
            e.HasIndex(x => x.FlipId);
            e.HasIndex(x => x.EntryId);
            e.Property(x => x.Sha256).HasColumnType("char(64)");
            e.HasOne<Flip>().WithMany().HasForeignKey(x => x.FlipId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<MoneyEntry>().WithMany().HasForeignKey(x => x.EntryId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("ck_receipts_one_owner", "(flip_id is null) <> (entry_id is null)"));
        });

        model.Entity<SourceDay>(e =>
        {
            e.HasKey(x => new { x.SourceCode, x.Day });
            e.HasIndex(x => x.Day);
            e.Property(x => x.Seen2d).HasColumnName("seen_2d");
            e.Property(x => x.Seen7d).HasColumnName("seen_7d");
            e.HasOne<Source>().WithMany().HasForeignKey(x => x.SourceCode).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<ShopNotSame>(e =>
        {
            e.ToTable("shop_not_same");
            e.HasKey(x => new { x.ProductA, x.ProductB });
            e.HasIndex(x => x.ProductB);
            // A product that was joined into another one is gone, and so are its answers.
            e.HasOne<ShopProduct>().WithMany().HasForeignKey(x => x.ProductA).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<ShopProduct>().WithMany().HasForeignKey(x => x.ProductB).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<BackupCheck>(e =>
        {
            e.HasIndex(x => new { x.Kind, x.At });
            Json(e.Property(x => x.Counts)).HasDefaultValueSql("'{}'");
        });

        model.Entity<ShopListState>(e =>
        {
            e.HasKey(x => new { x.SourceCode, x.Key });
            e.HasOne<Source>().WithMany().HasForeignKey(x => x.SourceCode).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<ShopTarget>(e =>
        {
            e.HasOne(x => x.Product).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Shop).WithMany().HasForeignKey(x => x.ShopCode).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.SizeAmount).HasPrecision(12, 4);
            Json(e.Property(x => x.Told)).HasDefaultValueSql("'[]'");
            e.Property(x => x.StartPrice).HasPrecision(12, 2);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_shop_targets_what", "(product_id is null) <> (kind_code is null)");
                t.HasCheckConstraint("ck_shop_targets_look_again_days", "look_again_days in (3, 7, 14)");
                t.HasCheckConstraint("ck_shop_targets_remind_month", "remind_month between 1 and 12");
            });
        });

        // Version 0.11: what to look for abroad (docs/PLAN_0.11.md, section 10).
        model.Entity<AbroadSearch>(e =>
        {
            e.HasIndex(x => x.ProductId);
            e.HasOne<Source>().WithMany().HasForeignKey(x => x.SourceCode).OnDelete(DeleteBehavior.Cascade);
            // A product that is gone takes its searches along. A join moves them first (ShopRepair.JoinAsync).
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.WeightKg).HasPrecision(6, 2);
            Json(e.Property(x => x.ReadAt)).HasDefaultValueSql("'{}'");
        });

        // Short copies of offers abroad, deleted by their licence (docs/PLAN_0.11.md, sections 6.3 and 10). No seller column.
        model.Entity<AbroadOffer>(e =>
        {
            e.HasIndex(x => new { x.SourceCode, x.ExternalId, x.SearchId }).IsUnique(); // a copy per line: two lines can find the same item
            e.HasIndex(x => x.Gtin13);
            e.HasIndex(x => x.MakerKey);
            e.HasIndex(x => x.DeviceKey);
            e.HasIndex(x => x.DeleteAt);
            e.HasIndex(x => x.SearchId);
            e.HasOne<Source>().WithMany().HasForeignKey(x => x.SourceCode).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<AbroadSearch>().WithMany().HasForeignKey(x => x.SearchId).OnDelete(DeleteBehavior.SetNull);
            e.Property(x => x.Price).HasPrecision(14, 2);
            e.Property(x => x.Shipping).HasPrecision(14, 2);
            e.Property(x => x.WeightKg).HasPrecision(6, 2);
        });

        // The owner's answers of "Same in the USA?" (docs/PLAN_0.11.md, section 7.2). A join copies them to the product that stays (ShopRepair.JoinAsync).
        model.Entity<MarketPair>(e =>
        {
            e.ToTable("market_pairs");
            e.HasKey(x => new { x.ProductId, x.UsKey });
            e.HasIndex(x => x.UsKey);
            e.HasOne<ShopProduct>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        });
        // Version 0.14: US Shopify shops, kept apart from every Georgian table (docs/PLAN_0.14.md, section 8). trigram search of US titles.
        model.HasPostgresExtension("pg_trgm");
        model.Entity<UsShop>(e =>
        {
            e.ToTable("us_shops");
            e.HasIndex(x => x.Host).IsUnique();
            e.HasIndex(x => new { x.State, x.GroupCode });
            e.HasIndex(x => x.NextCheckOn);
            e.HasIndex(x => x.SourceCode);
            // The check takes candidates in the order of the owner's file (docs/PLAN_0.14.md, section 6.3).
            e.HasIndex(x => new { x.State, x.Rank });
            e.Property(x => x.NextPage).HasDefaultValue(1);
            e.Property(x => x.GramsShare).HasPrecision(4, 3);
        });
        model.Entity<UsItem>(e =>
        {
            e.ToTable("us_items");
            e.HasIndex(x => new { x.SourceCode, x.ExternalId }).IsUnique();
            e.HasIndex(x => x.DeviceKey);
            e.HasIndex(x => x.MakerKey);
            e.HasIndex(x => x.LegoSet);
            e.HasIndex(x => new { x.KindCode, x.PriceUsd });
            e.HasIndex(x => x.SeenOn);
            e.HasIndex(x => x.Title).HasMethod("gin").HasOperators("gin_trgm_ops");
            e.HasOne<Source>().WithMany().HasForeignKey(x => x.SourceCode).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<UsPrice>(e =>
        {
            e.ToTable("us_prices");
            e.HasIndex(x => new { x.UsItemId, x.FirstDay });
            e.HasOne<UsItem>().WithMany().HasForeignKey(x => x.UsItemId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<UsHour>(e =>
        {
            e.ToTable("us_hours");
            e.HasKey(x => x.Hour);
        });
    }

    /// <summary>Stores a property as jsonb. Change a value by assigning a new object or by editing a list or dictionary in place.</summary>
    private static PropertyBuilder<T> Json<T>(PropertyBuilder<T> property) where T : class? =>
        property.HasColumnType("jsonb").HasConversion(
            value => JsonSerializer.Serialize(value, JsonDefaults.Storage),
            json => JsonSerializer.Deserialize<T>(json, JsonDefaults.Storage)!,
            new ValueComparer<T>(
                (a, b) => JsonSerializer.Serialize(a, JsonDefaults.Storage) == JsonSerializer.Serialize(b, JsonDefaults.Storage),
                value => JsonSerializer.Serialize(value, JsonDefaults.Storage).GetHashCode(),
                value => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, JsonDefaults.Storage), JsonDefaults.Storage)!));
}

/// <summary>Used by the dotnet-ef tool only.</summary>
public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>();
        AppDbContext.Configure(options, ProjectPaths.ConnectionString());
        return new AppDbContext(options.Options);
    }
}
