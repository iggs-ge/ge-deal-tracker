namespace GeDeals.Collectors.Tests.Shops;

/// <summary>
/// The US rows of <see cref="GeDeals.Core.Shops.ShopSites"/> are one static list that every seeding of a test database replaces. Tests that read it run
/// alone, after the others.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class UsRowsCollection
{
    public const string Name = "US rows";
}
