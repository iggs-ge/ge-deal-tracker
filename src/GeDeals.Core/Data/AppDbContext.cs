using System.Text.Json;
using GeDeals.Core.Config;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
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
        model.Entity<Source>().HasKey(x => x.Code);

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
            Json(e.Property(x => x.Reasons));
        });
    }

    /// <summary>Stores a property as jsonb. Change a value by assigning a new object or by editing a list or dictionary in place.</summary>
    private static void Json<T>(PropertyBuilder<T> property) where T : class
    {
        property.HasColumnType("jsonb").HasConversion(
            value => JsonSerializer.Serialize(value, JsonDefaults.Storage),
            json => JsonSerializer.Deserialize<T>(json, JsonDefaults.Storage)!,
            new ValueComparer<T>(
                (a, b) => JsonSerializer.Serialize(a, JsonDefaults.Storage) == JsonSerializer.Serialize(b, JsonDefaults.Storage),
                value => JsonSerializer.Serialize(value, JsonDefaults.Storage).GetHashCode(),
                value => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, JsonDefaults.Storage), JsonDefaults.Storage)!));
    }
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
