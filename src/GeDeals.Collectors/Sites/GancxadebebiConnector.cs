using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using GeDeals.Core.Config;
using GeDeals.Core.Model;

namespace GeDeals.Collectors;

/// <summary>
/// gancxadebebi.ge: small classifieds site with all kinds of goods, read from its HTML (docs/research/new-sources.md).
/// Many ads have no price. The list does not say whether a thing is new or used.
/// </summary>
internal sealed partial class GancxadebebiConnector(TimeProvider clock) : ISiteConnector
{
    /// <summary>The site keeps ads for years. What somebody asked two years ago is no market price.</summary>
    private const int OldAfterDays = 180;

    private const string Site = "https://gancxadebebi.ge";

    private static readonly string[] Months =
    [
        "იანვარი", "თებერვალი", "მარტი", "აპრილი", "მაისი", "ივნისი", "ივლისი", "აგვისტო", "სექტემბერი", "ოქტომბერი", "ნოემბერი", "დეკემბერი",
    ];

    /// <summary>
    /// Everything that is for sale, from the first page of the site. Not read: property and cars (the list has no area, year or make), rentals,
    /// services, jobs, events, animals, food, body care, and "I buy".
    /// </summary>
    private static readonly (string Id, string Name, string Place, string Path)[] Sections =
    [
        ("13", "მეორადი მოტოციკლები, სკუტერები", "motorcycles", "ავტო-მოტო-2/მეორადი-მოტოციკლები-სკუტერები-13"),
        ("14", "საკოლექციო მოტოციკლები, მანქანები", "vehicles", "ავტო-მოტო-2/საკოლექციო-მოტოციკლები-მანქანები-14"),
        ("15", "დაშლილი ავტომობილები და აქსესუარები", "car-accessories", "ავტო-მოტო-2/დაშლილი-ავტომობილები-და-აქსესუარები-15"),
        ("16", "მეორადი სამოგზაურო მანქანები", "vehicles", "ავტო-მოტო-2/მეორადი-სამოგზაურო-მანქანები-16"),
        ("17", "ნაოსნობა, მეორადი გემები", "boats", "ავტო-მოტო-2/ნაოსნობა-მეორადი-გემები-17"),
        ("20", "სატვირთო ავტომანქანები", "trucks", "ავტო-მოტო-2/სატვირთო-ავტომანქანები-20"),
        ("21", "სასოფლო-სამეურნეო მანქანები", "farm-equipment", "ავტო-მოტო-2/სასოფლო-სამეურნეო-მანქანები-21"),
        ("22", "სხვა ავტომობილები", "vehicles", "ავტო-მოტო-2/სხვა-ავტომობილები-22"),
        ("23", "სხვადასხვა", "vehicles", "ავტო-მოტო-2/სხვადასხვა-23"),
        ("56", "აქსესუარები ცხოველებისათვის", "pets", "ცხოველები-4/აქსესუარები-ცხოველებისათვის-56"),
        ("94", "მაცივრები, საყინეულეები", "fridges", "საოჯახო-ტექნიკა-7/მაცივრები-საყინეულეები-94"),
        ("95", "მტვერსასრუტი, ორთქლით წმენდა", "vacuum-cleaners", "საოჯახო-ტექნიკა-7/მტვერსასრუტი-ორთქლით-წმენდა--95"),
        ("96", "სამზარეულოს ტექნიკა", "appliances", "საოჯახო-ტექნიკა-7/სამზარეულოს-ტექნიკა-96"),
        ("97", "ყავის მადუღარები, ესპრესო", "small-appliances", "საოჯახო-ტექნიკა-7/ყავის-მადუღარები-ესპრესო--97"),
        ("98", "ჭურჭლის სარეცხი მანქანა", "dishwashers", "საოჯახო-ტექნიკა-7/ჭურჭლის-სარეცხი-მანქანა-98"),
        ("99", "სარეცხის მანქანები, საშრობები", "washing-machines", "საოჯახო-ტექნიკა-7/სარეცხის-მანქანები-საშრობები--99"),
        ("100", "სამკერვალო აღჭურვილობა", "small-appliances", "საოჯახო-ტექნიკა-7/სამკერვალო-აღჭურვილობა-100"),
        ("101", "მცირე საყოფაცხოვრებო ტექნიკა", "small-appliances", "საოჯახო-ტექნიკა-7/მცირე-საყოფაცხოვრებო-ტექნიკა-101"),
        ("102", "დაუთოვება", "small-appliances", "საოჯახო-ტექნიკა-7/დაუთოვება-102"),
        ("103", "სხვა საყოფაცხოვრებო ტექნიკა", "appliances", "საოჯახო-ტექნიკა-7/სხვა-საყოფაცხოვრებო-ტექნიკა-103"),
        ("104", "ავეჯი", "furniture", "სახლი-ბაღი-8/ავეჯი-104"),
        ("105", "ჭურჭელი", "dishes", "სახლი-ბაღი-8/ჭურჭელი-105"),
        ("106", "დეკორატიული აქსესუარები", "decor", "სახლი-ბაღი-8/დეკორატიული-აქსესუარები-106"),
        ("107", "საოჯახო ნივთები", "home-garden", "სახლი-ბაღი-8/საოჯახო-ნივთები-107"),
        ("108", "საოჯახო ტექნიკა და ინსტრუმენტები", "home-garden", "სახლი-ბაღი-8/საოჯახო-ტექნიკა-და-ინსტრუმენტები-108"),
        ("109", "კონდიციონერი, გათბობის სისტემა", "appliances", "სახლი-ბაღი-8/კონდიციონერი-გათბობის-სისტემა--109"),
        ("110", "ანტიკვარიატი, კოლექციები", "collectibles", "სახლი-ბაღი-8/ანტიკვარიატი-კოლექციები-110"),
        ("111", "მცენარეები/ხეები", "plants", "სახლი-ბაღი-8/მცენარეები-ხეები-111"),
        ("113", "სარფიანი შეთავაზება", "other", "სახლი-ბაღი-8/სარფიანი-შეთავაზება-113"),
        ("114", "გაყიდვა გადასვლამდე", "other", "სახლი-ბაღი-8/გაყიდვა-გადასვლამდე-114"),
        ("115", "სხვადასხვა", "home-garden", "სახლი-ბაღი-8/სხვადასხვა-115"),
        ("116", "სასოფლო-სამეურნეო მასალები", "farm-equipment", "პროფესიონალური-აღჭურვილობა-15/სასოფლო-სამეურნეო-მასალები-116"),
        ("117", "ტრანსპორტი - დამუშავება", "business", "პროფესიონალური-აღჭურვილობა-15/ტრანსპორტი-დამუშავება-117"),
        ("118", "სამშენებლო დანადგარები", "tools-building", "პროფესიონალური-აღჭურვილობა-15/სამშენებლო-დანადგარები-118"),
        ("119", "სამშენებლო მასალები", "building-materials", "პროფესიონალური-აღჭურვილობა-15/სამშენებლო-მასალები-119"),
        ("120", "ინსტრუმენტები", "tools-building", "პროფესიონალური-აღჭურვილობა-15/ინსტრუმენტები-120"),
        ("121", "ინდუსტრიული მოწყობილობები", "business", "პროფესიონალური-აღჭურვილობა-15/ინდუსტრიული-მოწყობილობები-121"),
        ("122", "ქეითერინგი", "restaurant-equipment", "პროფესიონალური-აღჭურვილობა-15/ქეითერინგი-122"),
        ("123", "ოფისის მოწყობილობები", "business", "პროფესიონალური-აღჭურვილობა-15/ოფისის-მოწყობილობები-123"),
        ("124", "მაღაზიები და ბაზრობები", "shop-equipment", "პროფესიონალური-აღჭურვილობა-15/მაღაზიები-და-ბაზრობები-124"),
        ("125", "სამედიცინო მოწყობილობები", "medical-equipment", "პროფესიონალური-აღჭურვილობა-15/სამედიცინო-მოწყობილობები-125"),
        ("126", "კომპიუტერული ტექნიკა", "computers", "კომპიუტერები-ტელეფონები-მულტიმედია--9/კომპიუტერული-ტექნიკა-126"),
        ("127", "ტელევიზორი, ვიდეო, DVD ფლეიერი", "tvs", "კომპიუტერები-ტელეფონები-მულტიმედია--9/ტელევიზორი-ვიდეო-DVD-ფლეიერი-127"),
        ("128", "კომპიუტერული თამაშები", "video-games", "კომპიუტერები-ტელეფონები-მულტიმედია--9/კომპიუტერული-თამაშები-128"),
        ("129", "ფოტო, ვიდეო ტექნიკა", "cameras", "კომპიუტერები-ტელეფონები-მულტიმედია--9/ფოტო-ვიდეო-ტექნიკა-129"),
        ("130", "აუდიო ტექნიკა", "audio", "კომპიუტერები-ტელეფონები-მულტიმედია--9/აუდიო-ტექნიკა-130"),
        ("131", "GPS", "electronics", "კომპიუტერები-ტელეფონები-მულტიმედია--9/GPS-131"),
        ("132", "ტელეფონები", "phones", "კომპიუტერები-ტელეფონები-მულტიმედია--9/ტელეფონები-132"),
        ("133", "DVD, ფილმები", "hobby", "კომპიუტერები-ტელეფონები-მულტიმედია--9/DVD-ფილმები-133"),
        ("134", "CD, მუსიკა", "hobby", "კომპიუტერები-ტელეფონები-მულტიმედია--9/CD-მუსიკა-134"),
        ("135", "წიგნები", "books", "კომპიუტერები-ტელეფონები-მულტიმედია--9/წიგნები-135"),
        ("136", "სხვადასხვა", "electronics", "კომპიუტერები-ტელეფონები-მულტიმედია--9/სხვადასხვა-136"),
        ("137", "სპორტი", "sport", "სპორტი-ჰობი-დასვენება-10/სპორტი-137"),
        ("138", "ნადირობა, თევზაობა", "hunting-fishing", "სპორტი-ჰობი-დასვენება-10/ნადირობა-თევზაობა-138"),
        ("139", "ბანაკი", "camping", "სპორტი-ჰობი-დასვენება-10/ბანაკი-139"),
        ("140", "ველოსიპედები", "bicycles", "სპორტი-ჰობი-დასვენება-10/ველოსიპედები-140"),
        ("141", "მუსიკალური ინსტრუმენტები", "musical-instruments", "სპორტი-ჰობი-დასვენება-10/მუსიკალური-ინსტრუმენტები-141"),
        ("142", "სათამაშოები", "toys", "სპორტი-ჰობი-დასვენება-10/სათამაშოები-142"),
        ("143", "ჰობი, დასვენება", "hobby", "სპორტი-ჰობი-დასვენება-10/ჰობი-დასვენება-143"),
        ("151", "სხვადასხვა", "hobby", "სპორტი-ჰობი-დასვენება-10/სხვადასხვა-151"),
        ("152", "ტანსაცმელი", "clothes", "ტანსაცმელი-ფეხსაცმელი-ჩანთები-11/ტანსაცმელი-152"),
        ("153", "ფეხსაცმელი", "shoes", "ტანსაცმელი-ფეხსაცმელი-ჩანთები-11/ფეხსაცმელი-153"),
        ("154", "საბავშვო ტექნიკა", "kids", "ტანსაცმელი-ფეხსაცმელი-ჩანთები-11/საბავშვო-ტექნიკა-154"),
        ("155", "ჩანთები და სამოგზაურო აქსესუარები", "bags", "ტანსაცმელი-ფეხსაცმელი-ჩანთები-11/ჩანთები-და-სამოგზაურო-აქსესუარები-155"),
        ("156", "საათები, სამკაულები", "fashion", "ტანსაცმელი-ფეხსაცმელი-ჩანთები-11/საათები-სამკაულები-156"),
        ("157", "სხვადასხვა", "fashion", "ტანსაცმელი-ფეხსაცმელი-ჩანთები-11/სხვადასხვა-157"),
    ];

    public string SourceCode => SourceCodes.Gancxadebebi;
    public string IdField => "id";
    public int PageSize => 30;
    public bool NeedsCategory => true;
    public IEnumerable<SiteOption> BuiltInOptions => [];
    public IEnumerable<SiteCategory> BuiltInCategories => Sections.Select(s => new SiteCategory(s.Id, s.Name, null, Place: s.Place));

    public HttpRequestMessage ListRequest(ListQuery query)
    {
        var path = Sections.Single(s => s.Id == query.SiteCategory).Path;
        return SiteValues.GetAsReader($"{Site}/ka/{Uri.EscapeDataString("განცხადებები")}/{string.Join('/', path.Split('/').Select(Uri.EscapeDataString))}"
            + (query.Page > 1 ? $"?page={query.Page}" : ""));
    }

    public SitePage ReadList(string body)
    {
        var shown = Shown().Match(body);
        var items = Ad().Matches(body).Select(ad => Read(ad.Groups["id"].Value, ad.Value)).ToList();
        if (!shown.Success && items.Count == 0)
            throw new FormatException("The page has no list.");
        if (!shown.Success)
            return new SitePage(items, null, null);
        var (first, total) = (int.Parse(shown.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(shown.Groups[2].Value, CultureInfo.InvariantCulture));
        // Newest first: after an old ad there are only older ones.
        var isLast = items.Count > 0 && IsOld(Date(items[^1]["date"].Text()));
        return new SitePage(items, isLast ? (first - 1) / PageSize + 1 : (total + PageSize - 1) / PageSize, total);
    }

    public ListingDraft? Normalize(JsonObject item, SiteCatalog catalog)
    {
        var date = Date(item["date"].Text()) ?? throw new FormatException("date is missing.");
        if (IsOld(date))
            return null;
        var amount = item["price"].Text() is { } text ? Amount().Match(text) : Match.Empty;
        var price = amount.Success
            ? SiteValues.Price(decimal.Parse(amount.Groups[1].Value.Replace(" ", "", StringComparison.Ordinal), NumberStyles.Number, CultureInfo.InvariantCulture)) : null;
        var title = SiteValues.Required(item["title"].Text(), "title");
        return new ListingDraft
        {
            ExternalId = SiteValues.Required(item["id"].Id(), "id"),
            Url = Site + SiteValues.Required(item["url"].Text(), "url"),
            Title = title,
            Category = Categories.General, // the kind follows the category it was read from
            DealType = TitleValues.DealOf(title),
            City = CityOf(item["place"].Text()),
            SiteOrderDate = date,
            Price = price,
            Currency = price is null ? null : amount.Groups[2].Value switch { "$" => "USD", "€" => "EUR", _ => "GEL" },
        };
    }

    /// <summary>The description, which often has a phone number, is never read.</summary>
    private static JsonObject Read(string id, string ad)
    {
        // The link repeats the title, so it can hold a phone number too.
        var url = WebUtility.HtmlDecode(Link().Match(ad).Groups[1].Value);
        var readable = Uri.UnescapeDataString(url);
        return Scrubber.Keep(new JsonObject
        {
            ["id"] = id,
            ["url"] = Scrubber.RedactPhones(readable) == readable ? url : Uri.EscapeDataString(Scrubber.RedactPhones(readable)).Replace("%2F", "/", StringComparison.Ordinal),
            ["title"] = Text(Title().Match(ad)), ["place"] = Text(Place().Match(ad)), ["date"] = Text(Dated().Match(ad)), ["price"] = Text(Price().Match(ad)),
        }, "id", "url", "title~", "place~", "date", "price~");
    }

    private static string? Text(Match match) =>
        match.Success ? Spaces().Replace(WebUtility.HtmlDecode(Tag().Replace(match.Groups[1].Value, "")), " ").Trim() : null;

    private bool IsOld(DateTimeOffset? date) => date < clock.GetUtcNow().AddDays(-OldAfterDays);

    /// <summary>"დეკემბერი 13, 2025"</summary>
    private static DateTimeOffset? Date(string? text) =>
        text?.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries) is [var name, var day, var year] && Array.IndexOf(Months, name) is >= 0 and var month
            && DateTime.TryParseExact($"{year}-{month + 1:00}-{day}", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local)
            ? new DateTimeOffset(local, TbilisiTime.Offset).ToUniversalTime() : null;

    /// <summary>"თბილისი >> კრწანისი" is a district, "აჭარის ავტონომიური რესპუბლიკა >> ბათუმი" a town, and a region alone says nothing.</summary>
    private static string? CityOf(string? place) => place?.Split(">>", StringSplitOptions.TrimEntries) switch
    {
        ["თბილისი", ..] => "თბილისი",
        [_, .., var town] => town,
        _ => null,
    };

    [GeneratedRegex("""<li[^>]*id="al(?<id>\d+)".*?</li>""", RegexOptions.Singleline)]
    private static partial Regex Ad();

    /// <summary>"განცხადებები 1 - 30 სულ 673"</summary>
    [GeneratedRegex(@"განცხადებები (\d+) - \d+ სულ (\d+)")]
    private static partial Regex Shown();

    [GeneratedRegex("""<a href="([^"]*-GEO\d+)" """)]
    private static partial Regex Link();

    [GeneratedRegex("""<h2 class="at">(.*?)</h2>""", RegexOptions.Singleline)]
    private static partial Regex Title();

    [GeneratedRegex("""<div class="av">(.*?)</div>""", RegexOptions.Singleline)]
    private static partial Regex Place();

    [GeneratedRegex("""<div class="ad">(.*?)</div>""", RegexOptions.Singleline)]
    private static partial Regex Dated();

    /// <summary>What the seller typed. "apa" is the site's conversion.</summary>
    [GeneratedRegex("""<span class="apo?">(.*?)</span>""", RegexOptions.Singleline)]
    private static partial Regex Price();

    [GeneratedRegex(@"^([\d ]+(?:\.\d+)?) ?(ლ|\$|€)$")]
    private static partial Regex Amount();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
