using System.Text;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Valuation.Books;

namespace GeDeals.Valuation.Tests.Books;

/// <summary>
/// The books, the numbers alone (docs/PLAN_0.13.md, sections 8.2 and 8.6, BooksTests): purchase A on 5 Jan 2027, 2 pieces for 400 ₾, item costs 20 ₾, fee 5%;
/// one piece sold on 20 Feb for 300 ₾; another cost of 15 ₾ for transport on 3 Feb.
/// </summary>
public class BookMathTests
{
    private static readonly DateOnly Jan5 = new(2027, 1, 5), Feb3 = new(2027, 2, 3), Feb20 = new(2027, 2, 20);

    private static Flip A(Action<Flip>? change = null)
    {
        var flip = new Flip
        {
            Id = 1, Title = "Drill", Category = "general", BuyPriceGel = 400, BoughtAt = Jan5, BoughtWhere = "Gorgia", Pieces = 2, SellingFeePct = 5,
            ActualCosts = [new ActualCost { Name = "Transport", AmountGel = 20 }], Sales = [new FlipSale(Feb20, 1, 300, "mymarket.ge")],
        };
        change?.Invoke(flip);
        return flip;
    }

    private static MoneyEntry Taxi => new() { Id = 1, Day = Feb3, Kind = MoneyKinds.Transport, AmountGel = 15, Note = "Taxi to the post" };

    [Fact]
    public void January_has_the_purchase_and_no_result()
    {
        var january = BookMath.Sums([A()], [Taxi], new(2027, 1, 1), new(2027, 1, 31));
        Assert.Equal((400m, 20m, 0m, 420m, 0m, 0m, 2, 0), (january.BoughtGel, january.ItemCostsGel, january.OtherCostsGel, january.MoneyOutGel, january.SoldGel, january.ResultGel, january.PiecesBought, january.PiecesSold));
        Assert.Null(january.MedianDaysHeld);
    }

    [Fact]
    public void February_has_the_sale_its_fee_its_cost_and_the_other_cost()
    {
        var february = BookMath.Sums([A()], [Taxi], new(2027, 2, 1), new(2027, 2, 28));
        Assert.Equal((300m, 15m, 210m, 15m, 60m, 15m), (february.SoldGel, february.FeesGel, february.CostOfSoldGel, february.OtherCostsGel, february.ResultGel, february.MoneyOutGel));
        Assert.Equal((0, 1, 46m), (february.PiecesBought, february.PiecesSold, february.MedianDaysHeld));
    }

    [Fact]
    public void The_year_is_the_sum_of_its_months_and_equals_the_real_result_less_other_costs()
    {
        var flips = new[] { A() };
        var months = BookMath.Months(flips, [Taxi], 2027);
        Assert.Equal([1, 2], months.Select(m => m.Month));
        var year = BookMath.Total(months, flips, 2027);
        Assert.Equal((60m, 300m, 435m), (year.ResultGel, year.SoldGel, year.MoneyOutGel));
        var real = FlipResults.ToDto(flips, new(2027, 3, 1)).Summary.RealProfitGel;
        Assert.Equal(75m, real);
        Assert.Equal(real - 15m, year.ResultGel);
    }

    [Fact]
    public void A_month_with_nothing_is_not_listed()
    {
        Assert.DoesNotContain(BookMath.Months([A()], [Taxi], 2027), m => m.Month == 3);
        Assert.Empty(BookMath.Months([A()], [Taxi], 2026));
    }

    [Fact]
    public void A_planned_purchase_is_in_no_sum()
    {
        var plan = A(f => { f.Planned = true; f.Sales = []; });
        var year = BookMath.Sums([plan], [], new(2027, 1, 1), new(2027, 12, 31));
        Assert.Equal((0m, 0m, 0m, 0), (year.BoughtGel, year.ItemCostsGel, year.MoneyOutGel, year.PiecesBought));
        Assert.Empty(BookMath.Months([plan], [], 2027));
        Assert.Equal((0, 0m), BookMath.Held([plan], new(2027, 3, 1)));
    }

    [Fact]
    public void Single_sales_decide_when_a_sale_price_is_set_too()
    {
        var both = A(f => { f.SellPriceGel = 999; f.SoldAt = new(2027, 3, 1); });
        var year = BookMath.Sums([both], [], new(2027, 1, 1), new(2027, 12, 31));
        Assert.Equal((300m, 1), (year.SoldGel, year.PiecesSold));
    }

    [Fact]
    public void A_purchase_sold_at_once_before_single_sales_counts_its_sale_price()
    {
        var old = A(f => { f.Sales = []; f.SellPriceGel = 900; f.SoldAt = new(2027, 3, 1); });
        var march = BookMath.Sums([old], [], new(2027, 3, 1), new(2027, 3, 31));
        Assert.Equal((900m, 2, 420m, 45m), (march.SoldGel, march.PiecesSold, march.CostOfSoldGel, march.FeesGel));
    }

    [Fact]
    public void Pieces_held_are_counted_at_a_day_with_their_part_of_the_cost()
    {
        Assert.Equal((2, 420m), BookMath.Held([A()], new(2027, 2, 19)));
        Assert.Equal((1, 210m), BookMath.Held([A()], new(2027, 2, 20)));
        Assert.Equal((0, 0m), BookMath.Held([A()], new(2027, 1, 4)));
    }

    [Fact]
    public void Years_are_those_with_something_and_this_year_newest_first()
    {
        Assert.Equal([2028, 2027], BookMath.Years([A()], [Taxi], new(2028, 1, 10)));
        Assert.Equal([2026], BookMath.Years([], [], new(2026, 12, 10)));
    }

    [Fact]
    public void Sales_by_kind_and_by_place_carry_their_result_before_other_costs()
    {
        var byKind = BookMath.ByKind([A()], 2027, code => code == "general" ? "Other" : code);
        Assert.Equal([("Other", 300m, 75m, 1)], byKind.Select(g => (g.Name, g.SoldGel, g.ResultGel, g.PiecesSold)));
        var byWhere = BookMath.ByWhere([A(), A(f => { f.Id = 2; f.Sales = [new FlipSale(Feb20, 2, 500, null)]; })], 2027);
        Assert.Equal([("mymarket.ge", 300m), (BookMath.NotSaid, 500m)], byWhere.Select(g => (g.Name, g.SoldGel)).OrderBy(g => g.SoldGel));
    }

    [Fact]
    public void The_csv_of_the_year_has_one_row_per_line_in_utf8_with_a_bom()
    {
        var receipt = new Receipt { Id = 1, FlipId = 1, FileName = "a.pdf", ContentType = "application/pdf", Sha256 = new string('0', 64), StoredName = "2027/x.pdf" };
        var bytes = BookCsv.Write([A()], [Taxi], [receipt], 2027, code => "Other");
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
        var lines = Encoding.UTF8.GetString(bytes[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("date,type,thing,kind,pieces,amount_gel,where,receipts", lines[0]);
        Assert.Equal(
            [
                "2027-01-05,purchase,Drill,Other,2,400.00,Gorgia,1",
                "2027-01-05,item cost,Drill: Transport,Other,,20.00,,",
                "2027-02-03,other cost,Taxi to the post,Transport,,15.00,,0",
                "2027-02-20,sale,Drill,Other,1,300.00,mymarket.ge,",
                "2027-02-20,fee,Drill,Other,,15.00,mymarket.ge,",
            ],
            lines[1..]);
        Assert.Single(Encoding.UTF8.GetString(BookCsv.Write([A()], [Taxi], [], 2026, _ => "")).Split("\r\n", StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public void A_csv_cell_never_starts_a_formula_and_quotes_commas()
    {
        var flip = A(f => { f.Title = "=HYPERLINK(\"x\"), 2"; f.Sales = []; f.ActualCosts = []; });
        var text = Encoding.UTF8.GetString(BookCsv.Write([flip], [], [], 2027, _ => "Other")[3..]);
        Assert.Contains("purchase,\"'=HYPERLINK(\"\"x\"\"), 2\",Other", text);
    }
}
