namespace GeDeals.Core.Dtos;

// "Update now" for one product, one search or one site (docs/PLAN_0.10.md, section 7). Every answer still comes from the database, with its age.

public enum UpdateScope { Product, Search, Site }

/// <summary>Partly: some pages were read, not all. Nothing: no page was read.</summary>
public enum UpdateState { Waiting, Reading, Done, Partly, Nothing }

/// <summary>
/// Why a site is not read now, or why a page did not bring the goods. Off: switched off. Rules: its rules wait for you. Robots: its robots.txt is a page of the shop
/// and waits for your answer. Refused: it refused us or limited us. Forbidden: its rules or robots.txt forbid it. PageChanged: its pages changed. NoPages: its
/// pages of today are used. NotAllowed: robots.txt does not allow this page. NotRead: a typed or saved price. NotLearned: the page of the item is learned at the next
/// round. Broken: its reader does not work with this version. Closed: its list is not read any more. NotThere: not on its page any more. Failed: the page could not
/// be read. Stopped: you stopped the update. Limit: a search updates at most 10 sites. Interrupted: cut off while it was read, when the app stopped or made its
/// daily copy.
/// </summary>
public enum UpdateReason { Off, Rules, Robots, Refused, Forbidden, PageChanged, NoPages, NotAllowed, NotRead, NotLearned, Broken, Closed, NotThere, Failed, Stopped, Limit, Interrupted }

/// <param name="ProductId">Scope product.</param>
/// <param name="Find">Scope search: the query of the find page, as in its address ("q=iphone 15&amp;kind=phones").</param>
/// <param name="Source">Scope site.</param>
/// <param name="Kind">Scope site: only the lists of this kind.</param>
/// <param name="Tomorrow">Nothing can be read now: keep it waiting and read it first at 00:00.</param>
public sealed record UpdateInputDto(UpdateScope Scope, long? ProductId, string? Find, string? Source, string? Kind, bool Tomorrow);

/// <param name="Pages">So many pages are read now.</param>
/// <param name="Free">Pages of today that an update may use.</param>
/// <param name="Reserved">Of <paramref name="Free"/>, kept for updates: the round leaves them until 20:00.</param>
/// <param name="Limit">Pages of a whole day.</param>
/// <param name="Seconds">About so long, with the pause of the site.</param>
/// <param name="Items">The items of the answer that these pages read, so that a screen can show each shop.</param>
public sealed record UpdateSiteDto(string Source, string Name, int Pages, int Free, int Reserved, int Limit, int Seconds, IReadOnlyList<long> Items);

/// <param name="Source">Null: a typed or saved price.</param>
/// <param name="Day">The day of the reason: when it stopped, when its pages come again, when its list is read again.</param>
public sealed record UpdateNotNowDto(string? Source, string Name, UpdateReason Reason, DateOnly? Day, IReadOnlyList<long> Items);

/// <summary>What an update would read now. Asks no site.</summary>
/// <param name="Goods">Products whose prices it reads.</param>
/// <param name="Seconds">About so long: the longest site, the lanes, and the wait for a free lane.</param>
/// <param name="Kinds">Scope site: the kinds of its lists, to choose from.</param>
public sealed record UpdatePlanDto(IReadOnlyList<UpdateSiteDto> Sites, IReadOnlyList<UpdateNotNowDto> NotNow, int Pages, int Seconds, int Goods, IReadOnlyList<ShopOptionDto> Kinds);

/// <param name="Read">Pages read so far.</param>
/// <param name="Reason">Why not all pages, or not all goods, were read.</param>
/// <param name="Found">Of the items, those that a page had: read again. The reason is about the others.</param>
public sealed record UpdateSiteStateDto(string Source, string Name, UpdateState State, int Pages, int Read, UpdateReason? Reason, DateOnly? Day, IReadOnlyList<long> Items, IReadOnlyList<long> Found);

/// <param name="NotBefore">Waits until then: "Do it first tomorrow".</param>
public sealed record UpdateDto(
    int Id, UpdateScope Scope, UpdateState State, IReadOnlyList<UpdateSiteStateDto> Sites, IReadOnlyList<UpdateNotNowDto> NotNow, DateTimeOffset AskedAt, DateTimeOffset? FinishedAt,
    DateTimeOffset? NotBefore, long? ProductId, string? Find, string? Source, string? Kind, string Name, int Goods, int Seconds);

/// <summary>Why an update was not asked. Same: the same was asked in the last 10 minutes. Full: 5 updates wait. Nothing: nothing can be read now. Off: the app reads no site. GeorgiaOff: Georgia is switched off, and every shop is Georgian.</summary>
public enum UpdateRefusal { Same, Full, Nothing, Off, GeorgiaOff }

/// <param name="Id">Of the earlier update, with <see cref="UpdateRefusal.Same"/>.</param>
public sealed record UpdateRefusedDto(UpdateRefusal Problem, int? Id, DateTimeOffset? AskedAt);
