using GeDeals.Core.Books;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Valuation.Books;

/// <summary>
/// Official limits that matter to one person selling goods in Georgia (docs/PLAN_0.13.md, section 8.3): only rules of seller-rules.json, read on matsne.gov.ge
/// with their day. A note shows from 70% of its limit and warns from 90%. It counts his sales as he typed them, never income or supplies as the law counts
/// them, and it never says what he owes. We are not tax advisers.
/// </summary>
public static class BookLimits
{
    public const decimal VatLimit = 100_000, MicroLimit = 30_000, SmallLimit = 500_000;
    private const decimal ShowFrom = 0.7m, WarnFrom = 0.9m;
    /// <summary>A rule read longer ago than this asks to be checked again.</summary>
    private const int FreshMonths = 12;

    public static LimitsDto For(IReadOnlyCollection<Flip> flips, SellerStatus status, DateOnly today, IReadOnlyList<SellerRule>? rules = null)
    {
        var sales = flips.Where(f => !f.Planned).SelectMany(FlipResults.SalesOf).Where(s => s.Day <= today).ToList();
        var from = today.AddMonths(-12).AddDays(1);
        var last12 = sales.Where(s => s.Day >= from).Sum(s => s.AmountGel);
        var thisYear = sales.Where(s => s.Day.Year == today.Year).Sum(s => s.AmountGel);

        var notes = new List<LimitNoteDto>();
        void Near(string code, decimal amount, decimal limit, params string[] ruleIds)
        {
            if (amount >= ShowFrom * limit)
                notes.Add(new LimitNoteDto(code, amount >= WarnFrom * limit, false, amount, limit, ruleIds));
        }
        if (status != SellerStatus.Vat)
            Near("vat", last12, VatLimit, "G13");
        if (status == SellerStatus.Micro)
            Near("micro", thisYear, MicroLimit, "G7");
        if (status == SellerStatus.Small)
            Near("small", thisYear, SmallLimit, "G9", "G10");
        notes.Add(new LimitNoteDto("business", false, true, null, null, ["G1", "G2", "G5"]));
        notes.Add(new LimitNoteDto("filing", false, true, null, null, ["G11", "G6"]));

        return new LimitsDto(status, today, last12, from, thisYear, notes, [.. (rules ?? SellerRules.All).Select(r => Dto(r, today))]);
    }

    public static SellerRuleDto Dto(SellerRule rule, DateOnly today) =>
        new(rule.Id, rule.Topic, rule.Rule, rule.Articles, rule.Link, rule.ReadIn, rule.Checked, rule.Checked.AddMonths(FreshMonths) < today);
}
