using GeDeals.Core.Dtos;

namespace GeDeals.Valuation.Abroad;

/// <summary>USA vs Georgia (docs/PLAN_0.12.md, section 12), pure: the difference of a landed price against the cheapest Georgian shop, and the tiles.</summary>
public static class UsaBoard
{
    /// <summary>Landed minus Georgia, in lari and in percent of Georgia (one decimal), half away from zero. Null when either is missing.</summary>
    public static (decimal? Gel, decimal? Pct) Difference(decimal? landed, decimal? georgia)
    {
        if (landed is not { } l || georgia is not { } g || g <= 0)
            return (null, null);
        var gel = Math.Round(l - g, 2, MidpointRounding.AwayFromZero);
        return (gel, Math.Round(100 * (l - g) / g, 1, MidpointRounding.AwayFromZero));
    }

    /// <summary>Each row counts once: no landed total first, then no Georgian price, then cheaper, dearer or the same.</summary>
    public static UsaCountsDto Count(IReadOnlyCollection<(decimal? Landed, decimal? Georgia)> rows)
    {
        int cheaper = 0, dearer = 0, same = 0, noTotal = 0, noGeorgia = 0;
        foreach (var (landed, georgia) in rows)
        {
            if (landed is null)
                noTotal++;
            else if (georgia is null)
                noGeorgia++;
            else if (landed < georgia)
                cheaper++;
            else if (landed > georgia)
                dearer++;
            else
                same++;
        }
        return new(rows.Count, cheaper, dearer, same, noTotal, noGeorgia);
    }
}
