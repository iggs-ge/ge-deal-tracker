namespace GeDeals.Core.Shops;

/// <summary>
/// Where a look at a new shop is. Rules: it waits until the customer has read them, and no goods are asked before. Goods: it may ask for them.
/// Ready: the preview is there. Refused: the site did not want it, for ever. ByHand: we cannot read such a site. Failed: it can be tried again.
/// </summary>
public enum LookStep { Begun, Rules, Goods, Ready, Refused, ByHand, Failed }

/// <param name="Price">In GEL, or in <paramref name="Currency"/>. 0: none.</param>
public sealed record LookGood(string Title, decimal Price, string Currency, decimal? OldPrice, bool From, string? Code);

/// <summary>A shop that the customer looks at before the app reads it (docs/PLAN_MARKET.md, section 3.5). All that is known waits here, also over a restart.</summary>
public sealed record SiteLook
{
    /// <summary>For the whole look, with robots.txt, redirects and errors.</summary>
    public const int MostRequests = 6;
    /// <summary>A new look at the same site goes on with the same requests for so long.</summary>
    public const int Days = 30;

    public LookStep Step { get; init; }
    public int Asked { get; init; }
    public DateOnly Since { get; init; }
    /// <summary>What went wrong, for the customer.</summary>
    public string? Problem { get; init; }
    /// <summary>The one that was read. Null: no link to rules was found, or none could be read.</summary>
    public string? RulesUrl { get; init; }
    /// <summary>All links whose words speak of rules, for the customer to open.</summary>
    public string[] Links { get; init; } = [];
    /// <summary>Sentences about programs, copying or personal use.</summary>
    public string[] Sentences { get; init; } = [];
    public int Words { get; init; }
    /// <summary>A name of "systems" in shop-sites.json.</summary>
    public string? System { get; init; }
    /// <summary>The list of its goods, as in a row.</summary>
    public string? Path { get; init; }
    public int? Goods { get; init; }
    public int? Pages { get; init; }
    public LookGood[] Preview { get; init; } = [];
}
