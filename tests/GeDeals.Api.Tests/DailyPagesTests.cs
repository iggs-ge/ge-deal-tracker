using GeDeals.Core.Config;
using GeDeals.Core.Model;

namespace GeDeals.Api.Tests;

/// <summary>The pages of one day are divided so that no way of reading takes them all (docs/TECHNICAL.md, section 4.1).</summary>
public class DailyPagesTests
{
    private static readonly DateTimeOffset Midnight = new(2026, 12, 4, 0, 0, 0, TbilisiTime.Offset);

    [Theory]
    [InlineData(SourceCodes.SsGe, 10, 4, 3, 1, 0, 2)]
    [InlineData(SourceCodes.MyMarket, 30, 12, 9, 3, 0, 6)]
    [InlineData(SourceCodes.MyAuto, 30, 9, 9, 3, 3, 6)]
    [InlineData(SourceCodes.SsGe, 1, 1, 0, 0, 0, 0)]
    [InlineData(SourceCodes.SsGe, 0, 0, 0, 0, 0, 0)]
    public void Every_way_of_reading_has_its_own_part(string source, int limit, int live, int focus, int sweep, int check, int rotation)
    {
        int Quota(RunKind kind) => DailyPages.Quota(source, limit, kind);
        Assert.Equal((live, focus, sweep, check, rotation),
            (Quota(RunKind.LiveCheck), Quota(RunKind.Focus), Quota(RunKind.Sweep), Quota(RunKind.Check), Quota(RunKind.Rotation)));
        Assert.Equal(limit, live + focus + sweep + check + rotation);
    }

    /// <summary>The customer sets the pages of a shop. robots.txt is looked at also when they are used up, and takes none of them.</summary>
    [Fact]
    public void The_rules_of_a_shop_have_their_own_requests()
    {
        int Free(RunKind kind, int limit, int shop, int robots) =>
            DailyPages.Free(SourceCodes.Nabiji, limit, new Dictionary<RunKind, int> { [RunKind.Shop] = shop, [RunKind.Robots] = robots }, kind, Midnight);
        Assert.Equal((10, 4), (Free(RunKind.Shop, 10, 0, 4), Free(RunKind.Robots, 10, 10, 0)));
        Assert.Equal((0, 0), (Free(RunKind.Shop, 10, 10, 0), Free(RunKind.Robots, 10, 0, 4)));
    }

    /// <summary>A whole day of the worker on ss.ge with one watched product, looking every 5 minutes in the order of section 5.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void One_day_leaves_pages_for_everything(bool withLiveCheck)
    {
        const int limit = 10;
        var used = new Dictionary<RunKind, int>();
        var read = new List<(RunKind Kind, double Hour, int Pages)>();
        void Read(RunKind kind, DateTimeOffset now, int wanted)
        {
            var pages = Math.Min(wanted, DailyPages.Free(SourceCodes.SsGe, limit, used, kind, now));
            if (pages == 0)
                return;
            used[kind] = used.GetValueOrDefault(kind) + pages;
            read.Add((kind, (now - Midnight).TotalHours, pages));
        }
        for (var now = Midnight; now < Midnight.AddDays(1); now = now.AddMinutes(5))
        {
            if (withLiveCheck && now == Midnight.AddHours(19))
                Read(RunKind.LiveCheck, now, 10);
            if (now.Minute == 0)
                Read(RunKind.Focus, now, 5);
            Read(RunKind.Sweep, now, 20);
            if (now.Minute % 15 == 0)
                Read(RunKind.Rotation, now, DailyPages.RotationSlice);
        }

        Assert.Equal([0, 8, 16], read.Where(r => r.Kind == RunKind.Focus).Select(r => r.Hour)); // spread over the day
        Assert.Equal(2, read.Where(r => r.Kind == RunKind.Rotation && r.Hour < 23).Sum(r => r.Pages)); // the whole market advances every day
        Assert.Equal(1, used[RunKind.Sweep]);
        Assert.Equal(withLiveCheck ? 4 : 0, used.GetValueOrDefault(RunKind.LiveCheck)); // still there in the evening
        Assert.Equal(limit, used.Values.Sum()); // what nobody needed goes to the whole market, and never more than the limit
    }

    [Fact]
    public void Nothing_is_free_when_the_day_is_used_up_or_the_limit_was_lowered()
    {
        var used = new Dictionary<RunKind, int> { [RunKind.Rotation] = 1, [RunKind.Catalog] = 1, [RunKind.LiveCheck] = 3 };
        Assert.Equal(0, DailyPages.Free(SourceCodes.SsGe, 10, used, RunKind.Rotation, Midnight)); // the list of categories counts too
        Assert.Equal(1, DailyPages.Free(SourceCodes.SsGe, 10, used, RunKind.LiveCheck, Midnight));
        Assert.All(Enum.GetValues<RunKind>().Where(k => k is not (RunKind.Robots or RunKind.ApiToken)), kind => Assert.Equal(0, DailyPages.Free(SourceCodes.SsGe, 4, used, kind, Midnight.AddHours(23))));
    }

    [Fact]
    public void Next_look_at_watched_products()
    {
        DateTimeOffset? Next(int sent, double hour, int limit = 10) =>
            DailyPages.NextFocusPage(SourceCodes.SsGe, limit, new Dictionary<RunKind, int> { [RunKind.Focus] = sent }, Midnight.AddHours(hour));
        Assert.Equal(Midnight.AddHours(2), Next(0, 2));
        Assert.Equal(Midnight.AddHours(8), Next(1, 2));
        Assert.Equal(Midnight.AddHours(24), Next(3, 17));
        Assert.Null(Next(0, 2, limit: 1));
        Assert.Equal(3, DailyPages.Free(SourceCodes.SsGe, 10, new Dictionary<RunKind, int>(), RunKind.Focus, Midnight, atOnce: true));
    }

    [Fact]
    public void Coverage_counts_with_the_pages_the_rotation_really_has()
    {
        Assert.Equal(2406, DailyPages.DaysForFullPass(SourceCodes.SsGe, 10, 401, 6)); // 2 pages a day, one of them is the newest again
        Assert.Equal(75, DailyPages.DaysForFullPass(SourceCodes.MyMarket, 30, 100, 3)); // 6 pages in 2 slices
        Assert.Null(DailyPages.DaysForFullPass(SourceCodes.SsGe, 4, 100, 1));
    }
}
