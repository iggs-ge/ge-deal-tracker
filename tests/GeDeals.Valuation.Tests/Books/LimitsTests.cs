using GeDeals.Core.Books;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Valuation.Books;

namespace GeDeals.Valuation.Tests.Books;

/// <summary>
/// The limits note of the books (docs/PLAN_0.13.md, section 8.3, LimitsTests): only rules read on matsne.gov.ge, each with its article, link and day. His sales
/// as he typed them, not income as the law counts it. The words, with "We are not tax advisers", are the web's (books.test.tsx).
/// </summary>
public class LimitsTests
{
    private static readonly DateOnly Today = new(2026, 12, 10), Read = new(2026, 12, 10);
    private const string Pdf = "https://matsne.gov.ge/ka/document/download/1043717/248/ge/pdf";

    /// <summary>One purchase sold on that day for that much.</summary>
    private static Flip Sold(decimal amount, DateOnly day) => new()
    {
        Title = "Phones", Category = "electronics", BuyPriceGel = 1, BoughtAt = day.AddDays(-1), Pieces = 1, Sales = [new FlipSale(day, 1, amount, null)],
    };

    private static LimitNoteDto? Note(LimitsDto limits, string code) => limits.Notes.SingleOrDefault(n => n.Code == code);

    [Fact]
    public void Below_70_percent_of_the_vat_limit_there_is_no_vat_note()
    {
        var limits = BookLimits.For([Sold(69_999, Today.AddDays(-30))], SellerStatus.Unknown, Today);
        Assert.Equal(69_999m, limits.SalesLast12Gel);
        Assert.Null(Note(limits, "vat"));
    }

    [Fact]
    public void From_70_percent_the_vat_note_names_article_165_read_in_the_pdf_and_warns_from_90_percent()
    {
        var limits = BookLimits.For([Sold(40_000, Today.AddMonths(-11)), Sold(30_000, Today)], SellerStatus.Unknown, Today);
        var vat = Note(limits, "vat")!;
        Assert.Equal((false, (decimal?)70_000, (decimal?)100_000), (vat.Warn, vat.SalesGel, vat.LimitGel));
        var rule = limits.Rules.Single(r => r.Id == Assert.Single(vat.Rules));
        Assert.Contains("Art. 165", rule.Articles);
        Assert.Equal((Pdf, Read, false), (rule.Link, rule.Checked, rule.Stale));

        Assert.True(Note(BookLimits.For([Sold(90_000, Today)], SellerStatus.Individual, Today), "vat")!.Warn);
    }

    [Fact]
    public void Sales_of_13_months_ago_do_not_count_toward_vat()
    {
        var limits = BookLimits.For([Sold(60_000, Today.AddMonths(-13)), Sold(20_000, Today)], SellerStatus.Unknown, Today);
        Assert.Equal((20_000m, Today.AddMonths(-12).AddDays(1)), (limits.SalesLast12Gel, limits.Last12From));
        Assert.Null(Note(limits, "vat"));
    }

    [Fact]
    public void A_vat_payer_gets_no_vat_note()
    {
        Assert.Null(Note(BookLimits.For([Sold(95_000, Today)], SellerStatus.Vat, Today), "vat"));
    }

    [Fact]
    public void Only_a_micro_business_gets_the_micro_note_from_21000_this_year()
    {
        var flips = new[] { Sold(21_000, new(2026, 3, 1)) };
        var micro = Note(BookLimits.For(flips, SellerStatus.Micro, Today), "micro")!;
        Assert.Equal(((decimal?)21_000, (decimal?)30_000, false), (micro.SalesGel, micro.LimitGel, micro.Warn));
        Assert.Equal(["G7"], micro.Rules);
        Assert.Null(Note(BookLimits.For(flips, SellerStatus.Unknown, Today), "micro"));
        Assert.Null(Note(BookLimits.For([Sold(20_999, new(2026, 3, 1))], SellerStatus.Micro, Today), "micro"));
        // Last year's sales are not this calendar year's.
        Assert.Null(Note(BookLimits.For([Sold(25_000, new(2025, 12, 31))], SellerStatus.Micro, Today), "micro"));
    }

    [Fact]
    public void Only_a_small_business_gets_the_small_note_from_350000()
    {
        var small = Note(BookLimits.For([Sold(350_000, new(2026, 6, 1))], SellerStatus.Small, Today), "small")!;
        Assert.Equal((decimal?)500_000, small.LimitGel);
        Assert.Equal(["G9", "G10"], small.Rules);
        Assert.Null(Note(BookLimits.For([Sold(350_000, new(2026, 6, 1))], SellerStatus.Micro, Today), "small"));
    }

    [Fact]
    public void Is_this_a_business_and_the_filing_days_are_always_there_folded()
    {
        var limits = BookLimits.For([], SellerStatus.Unknown, Today);
        Assert.Equal(["business", "filing"], limits.Notes.Select(n => n.Code));
        Assert.All(limits.Notes, n => Assert.True(n.Folded));
        Assert.Equal(["G1", "G2", "G5"], Note(limits, "business")!.Rules);
        var filing = Note(limits, "filing")!;
        var articles = string.Join(" ", filing.Rules.Select(id => limits.Rules.Single(r => r.Id == id).Articles));
        Assert.Contains("Art. 91", articles);
        Assert.Contains("93", articles);
        Assert.Contains("Art. 153", articles);
        Assert.All(filing.Rules, id => Assert.Equal(Read, limits.Rules.Single(r => r.Id == id).Checked));
    }

    [Fact]
    public void Every_rule_says_where_and_when_it_was_read_and_no_note_cites_g12_or_g16()
    {
        Assert.Equal(16, SellerRules.All.Count);
        Assert.All(SellerRules.All, r =>
        {
            Assert.StartsWith("https://matsne.gov.ge/", r.Link);
            Assert.False(string.IsNullOrWhiteSpace(r.ReadIn));
            Assert.Equal(Read, r.Checked);
        });
        var many = BookLimits.For([Sold(400_000, Today)], SellerStatus.Small, Today);
        var cited = many.Notes.Concat(BookLimits.For([Sold(25_000, Today)], SellerStatus.Micro, Today).Notes).SelectMany(n => n.Rules).ToHashSet();
        Assert.DoesNotContain("G12", cited);
        Assert.DoesNotContain("G16", cited);
        Assert.Equal(["business", "filing", "small", "vat"], many.Notes.Select(n => n.Code).Order());
    }

    [Fact]
    public void A_rule_read_over_a_year_ago_asks_to_be_checked_again()
    {
        Assert.All(BookLimits.For([], SellerStatus.Unknown, Today.AddMonths(12)).Rules, r => Assert.False(r.Stale));
        Assert.All(BookLimits.For([], SellerStatus.Unknown, Today.AddMonths(13)).Rules, r => Assert.True(r.Stale));
    }

    [Fact]
    public void A_planned_purchase_sells_nothing()
    {
        var plan = Sold(90_000, Today);
        plan.Planned = true;
        Assert.Equal(0m, BookLimits.For([plan], SellerStatus.Unknown, Today).SalesLast12Gel);
    }
}
