using GeDeals.Core.Entities;
using GeDeals.Core.Model;

namespace GeDeals.Core.Dtos;

/// <summary>What the one US lane does now (docs/PLAN_0.14.md, section 5.4.3).</summary>
/// <remarks>Off: the USA or "Read US shops" is off. Stopped: three paused days in a row switched it off.</remarks>
public enum UsLaneMode { Off, Reading, Waiting, Paused, Stopped }

/// <summary>A group of US shops with the owner's choice and how many shops it holds.</summary>
/// <param name="Kept">Shops of the group that are read (state Ok).</param>
public sealed record UsGroupDto(string Code, string Name, bool On, int Most, int DefaultMost, int Kept);

/// <summary>
/// The US shops at a glance (docs/PLAN_0.14.md, sections 7.6 and 9): the summary line, the requests of today and of this hour against their limits, the
/// bytes of the day, the state of the lane, and the round as it really is. Every number is counted, none guessed.
/// </summary>
/// <param name="MarketOn">The USA is switched on.</param>
/// <param name="On">"Read US shops" is on.</param>
/// <param name="Shops">All hosts of the list.</param>
/// <param name="Kept">State Ok: read once a round.</param>
/// <param name="ReadIn7Days">Kept shops with a page read in the last 7 days.</param>
/// <param name="Waiting">Not checked yet.</param>
/// <param name="Other">Not Shopify, not in dollars, not in the USA, too small, group full, never read, moved.</param>
/// <param name="BytesToday">Of the answers, as read (after unpacking).</param>
/// <param name="LaneUntil">Waiting or Paused: until then.</param>
/// <param name="RoundDays">Days between two readings of one shop: 7, or more when the day cannot hold all that is due.</param>
/// <param name="Items">US items kept: counted while few, then the estimate of PostgreSQL (<paramref name="ItemsAbout"/>), so no page load counts millions of rows.</param>
/// <param name="ItemShops">Shops read at least once: those items come from them.</param>
/// <param name="NewestAt">The newest page read of a kept shop: its prices were seen then.</param>
/// <param name="OldestAt">The start of the day of the oldest price still kept.</param>
/// <param name="ItemsAbout"><paramref name="Items"/> is the estimate of PostgreSQL, said "about".</param>
/// <param name="ReadNow">Shops read now: kept, not stopped, of a type switched on, read at least once.</param>
/// <param name="ReachADay">The most requests the pauses between them allow in a day (<see cref="Config.DailyPages.UsReachableADay"/>), below the limit.</param>
/// <param name="StoppedOn">Three paused days in a row switched reading off on this day.</param>
/// <param name="ListHosts">Hosts that came from the owner's files.</param>
/// <param name="Checked">Of those, the ones the check has finished with.</param>
/// <param name="ChecksToday">Requests of the check today.</param>
/// <param name="CheckShare">Requests of the day the check may have: what reading and the refresh leave (docs/PLAN_0.14.md, section 5.4.2).</param>
/// <param name="CheckDaysLeft">An estimate: the hosts waiting at about 2.2 requests each over the share of a day. Null: none waits, or the share is 0.</param>
public sealed record UsShopsSummaryDto(
    bool MarketOn, bool On, int Shops, int Kept, int ReadIn7Days, int Refused, int RobotsForbids, int PasswordPage, int Waiting, int OffByYou, int Other,
    int SentToday, int DayLimit, int SentThisHour, int HourLimit, long BytesToday, UsLaneMode Lane, DateTimeOffset? LaneUntil, string? LaneWhy,
    int RoundDays, int PagesAShop, int GapSeconds, int Items, int ItemShops, DateTimeOffset? NewestAt, DateTimeOffset? OldestAt, DateOnly? StoppedOn,
    IReadOnlyList<UsGroupDto> Groups, string NeverRead, string UserAgent, int ListHosts, int Checked, int ChecksToday, int CheckShare, int? CheckDaysLeft,
    bool ItemsAbout = false, int ReadNow = 0, int ReachADay = 0);

/// <summary>One host of the US shop list, as the paged table shows it. Nothing of a person.</summary>
/// <param name="Items">US items kept from it.</param>
/// <param name="PagesToday">Pages asked today, robots.txt not counted.</param>
/// <param name="CanReadAgain">Stopped by the owner; a refused shop is never read again.</param>
public sealed record UsShopRowDto(
    int Id, string Host, string? Name, UsShopState State, string? Reason, string? Group, string? GroupName, DateTimeOffset? LastReadAt, DateOnly? RoundDoneOn,
    int NextPage, int Items, int PagesToday, bool OffByOwner, bool CanReadAgain, bool OnlyFirstPage);

public sealed record UsShopsPageDto(IReadOnlyList<UsShopRowDto> Rows, int Total, int Page, int PageSize);

/// <summary>What the owner may change of US shops: the switch, the groups, the kinds left out.</summary>
public sealed record UsShopsInputDto(bool On, IReadOnlyDictionary<string, UsGroupSetting>? Groups, IReadOnlyList<string>? LeftOutKinds);

/// <summary>What a file of hosts gave (docs/PLAN_0.14.md, section 6.2): the hosts kept for the check, and the lines dropped by reason. No request was sent.</summary>
/// <param name="NoHost">Lines without a host name, a header among them.</param>
/// <param name="Known">Already in the list.</param>
/// <param name="NotUs">Under the domain of another country.</param>
/// <param name="MyShopify">A myshopify.com name of a shop known by its own domain.</param>
/// <param name="TooMany">Lines after the 200,000th.</param>
/// <param name="DnsCheck">The kept hosts wait for the DNS check before any request.</param>
public sealed record UsImportResultDto(int Kept, int NoHost, int Duplicate, int Known, int NeverRead, int NotUs, int MyShopify, int TooMany, bool DnsCheck);
