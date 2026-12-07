using GeDeals.Core.Dtos;

namespace GeDeals.Core.Entities;

/// <summary>
/// "Update now" of one product, one search or one site (docs/PLAN_0.10.md, section 7). The lanes read its pages before anything else, within the pages of the day
/// and the pause of each site. It never moves the round. Kept 30 days.
/// </summary>
public class ShopUpdate
{
    public const int KeptDays = 30;

    public int Id { get; set; }
    public DateTimeOffset AskedAt { get; set; }
    public UpdateScope Scope { get; set; }
    public long? ProductId { get; set; }
    /// <summary>A search: the query of the find page.</summary>
    public UpdateFind? Find { get; set; }
    public string? SourceCode { get; set; }
    public string? KindCode { get; set; }
    /// <summary>"Do it first tomorrow": nothing is read before, and its pages are planned again then.</summary>
    public DateTimeOffset? NotBefore { get; set; }
    /// <summary>The pages of each site, what was read and the reasons.</summary>
    public UpdatePlan Plan { get; set; } = new();
    public UpdateState State { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }

    public bool IsOpen => State is UpdateState.Waiting or UpdateState.Reading;

    /// <summary>
    /// A site that was cut off while it was read: the lanes closed for the daily copy, or the app stopped. Without this it would say "Reading…" for good.
    /// Read again when it read nothing, else it keeps what it read. In a stopped update it ends.
    /// </summary>
    public void CutOff(UpdateSitePlan site)
    {
        if (site.State != UpdateState.Reading)
            return;
        if (site.Read == 0 && IsOpen)
            site.State = UpdateState.Waiting;
        else
            (site.State, site.Reason) = (site.Read == 0 ? UpdateState.Nothing : UpdateState.Partly, IsOpen ? UpdateReason.Interrupted : UpdateReason.Stopped);
    }

    /// <summary>When no site waits or is read any more: Done when every site read what it should, Partly when some pages were read, else Nothing.</summary>
    public void Settle(DateTimeOffset now)
    {
        var sites = Plan.Sites;
        if (!IsOpen)
        {
            if (State == UpdateState.Nothing && sites.Exists(s => s.Read > 0))
                State = UpdateState.Partly; // stopped while a site was read
            return;
        }
        if (sites.Exists(s => s.IsOpen))
            return;
        State = sites.Count > 0 && sites.TrueForAll(s => s.State == UpdateState.Done) ? UpdateState.Done : sites.Exists(s => s.Read > 0) ? UpdateState.Partly : UpdateState.Nothing;
        FinishedAt = now;
    }
}

/// <param name="Query">As in the address of the find page.</param>
public sealed record UpdateFind(string Query);

public sealed class UpdatePlan
{
    /// <summary>Of the answer: the product, or the products of the page of results. Planned again from these.</summary>
    public List<long> ProductIds { get; set; } = [];
    public string Name { get; set; } = "";
    public int Goods { get; set; }
    public int Seconds { get; set; }
    public List<UpdateSitePlan> Sites { get; set; } = [];
    public List<UpdateNotNow> NotNow { get; set; } = [];
}

public sealed class UpdateSitePlan
{
    public required string Source { get; set; }
    public required string Name { get; set; }
    public UpdateState State { get; set; }
    public List<UpdateStep> Steps { get; set; } = [];
    /// <summary>Pages asked so far.</summary>
    public int Read { get; set; }
    /// <summary>Items that a page had: read again. The reason is about the others.</summary>
    public List<long> Found { get; set; } = [];
    public UpdateReason? Reason { get; set; }
    public DateOnly? Day { get; set; }
    public int Free { get; set; }
    public int Reserved { get; set; }
    public int Limit { get; set; }
    public int Seconds { get; set; }

    public bool IsOpen => State is UpdateState.Waiting or UpdateState.Reading;
}

/// <summary>One page.</summary>
/// <param name="List">Its key in shop_lists, or of the page of one product.</param>
/// <param name="Items">What we look for there. Empty for a site.</param>
public sealed record UpdateStep(string List, int Page, bool Product, List<long> Items);

public sealed record UpdateNotNow(string? Source, string Name, UpdateReason Reason, DateOnly? Day, List<long> Items);
