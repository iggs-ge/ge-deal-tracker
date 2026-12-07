using System.Globalization;
using System.Text.RegularExpressions;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Contracts;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Shops;

/// <summary>Any product in any condition (docs/PLAN_MARKET.md, section 6). The table finds answers, and only the goods of one page are loaded.</summary>
internal sealed partial class FindService(AppDbContext db, ShopWords words, TimeProvider clock) : IFindService
{
    public const int PageSize = 50;
    /// <summary>With more hits than this only the kinds are counted. Everything else would need more than half a second.</summary>
    internal const int MostCounted = 50_000;
    private const int MostValues = 40, MostSpare = 200;
    private static readonly ShopCondition[] Shown = [ShopCondition.New, ShopCondition.Opened, ShopCondition.Used];

    private DateOnly Today => TbilisiTime.Today(clock);

    // ---- one page of rows ----

    /// <param name="Colours">So many products of one model fit.</param>
    internal sealed record Hit(long Id, long? ProductId, long? ListingId, int Colours);

    /// <summary>In SQL, as <c>ShopViewService</c> sorts its lines.</summary>
    public static string OrderOf(string? order, string? unit = null) => (order switch
    {
        "unit" when unit is not null => $"(unit = '{unit}') desc nulls last, unit_price nulls last, price",
        "ends" => "offer_until nulls last, rank, price",
        "difference" => "gap_pct desc nulls last, price",
        "discount" => "offer_pct desc nulls last, price",
        // Far too cheap for its kind comes last: a hub for 92 ₾ is no MacBook (docs/PLAN_0.10.md, section 6.2).
        "best" => "cheap_for_kind, rank, rank_pct desc, price",
        _ => "price",
    }) + ", id";

    /// <summary>A jacket in 12 colours is one line, so more rows are asked than shown.</summary>
    public static async Task<List<Hit>> PageAsync(AppDbContext db, FindSql sql, string where, string order, int page, CancellationToken ct)
    {
        var until = page * PageSize;
        for (var most = until + MostSpare; ; most *= 4)
        {
            var rows = await sql.ReadAsync(db, $"select id, product_id, listing_id, model_key from finds where {where} order by {order} limit {most}",
                r => (Hit: new Hit(r.GetInt64(0), r.IsDBNull(1) ? null : r.GetInt64(1), r.IsDBNull(2) ? null : r.GetInt64(2), 1), Model: r.IsDBNull(3) ? null : r.GetString(3)), ct);
            var lines = rows.DistinctBy(r => r.Model ?? "#" + r.Hit.Id).Take(until).ToList();
            if (lines.Count < until && rows.Count == most)
                continue;
            lines = [.. lines.Skip(until - PageSize)];
            if (lines.Select(l => l.Model).OfType<string>().ToArray() is not { Length: > 0 } models)
                return lines.ConvertAll(l => l.Hit);
            var counts = (await sql.ReadAsync(db, $"select model_key, count(*)::int from finds where {sql.AnyOf("model_key", models)} and {where} group by 1", r => (r.GetString(0), r.GetInt32(1)), ct)).ToDictionary();
            return lines.ConvertAll(l => l.Model is null ? l.Hit : l.Hit with { Colours = counts[l.Model] });
        }
    }

    // ---- what was asked ----

    /// <summary>One way to understand a question.</summary>
    /// <param name="Kinds">"Wheels" are tyres, rims, and both together.</param>
    /// <param name="Words">What is left for the titles.</param>
    /// <param name="For">"Women", "ქალის": for whom it is.</param>
    private sealed record Meaning(IReadOnlyList<ShopKind> Kinds, string? Brand, string? Size, IReadOnlyDictionary<string, object> Facts, string[] Words, ShopAudience? For = null)
    {
        public bool IsKind => Kinds.Count > 0 && Words.Length == 0;
    }

    /// <summary>
    /// As the list under the search field: "jaket" is a jacket, and no ჟაკეტი that another spelling finds. A typing mistake finds nothing anyway. Words for
    /// whom are known here, and no title needs to have them.
    /// </summary>
    private async Task<string?> MeantAsync(string? question, CancellationToken ct) =>
        ShopText.Words(question).Length == 0 || ShopSuggest.IsLink(question!) ? question
        : ShopText.Joined(question!) is var joined && (await words.GetAsync(db, Today, ct)).Meant(joined) is { } meant && !ShopText.Words(joined).Except(ShopText.Words(meant)).Any(Whom.ContainsKey) ? meant : joined;

    /// <summary>The one that says the most first. Whoever asks takes the first that finds something.</summary>
    private static IEnumerable<Meaning> Meanings(string question, ShopKind? asked)
    {
        var nothing = new Dictionary<string, object>();
        foreach (var text in SearchText.Spellings(question))
        {
            if (ShopSize.Parse(text) is { } amount && ShopText.Words(ShopSize.Without(text)) is { Length: > 0 } sized)
                foreach (var meaning in KindsOf(sized, asked).Where(m => m.Kinds.Any(k => k.Unit is not null)))
                    yield return meaning with { Size = ShopSize.Text(amount.Amount, amount.Unit) };
            var kind = asked ?? ShopKinds.Of(null, null, text);
            var read = ShopFacts.Read(kind.Code, WithUnits(text, kind), null, ShopBrands.Of(null, text, kind));
            var facts = read.Facts.Where(f => f.Key != ShopFacts.Model).ToDictionary();
            if (facts.Count > 0)
            {
                // "airpods" says in the ear, and it is still the name of a model.
                var named = ShopText.Words(read.Named);
                string[] rest = [.. named, .. ShopText.Words(text).Where(w => ShopBrands.IsMakeOrModel(w) && !named.Contains(w))];
                if (rest.Length == 0)
                    yield return new([], null, null, facts, rest);
                foreach (var meaning in KindsOf(rest, asked))
                    yield return meaning with { Facts = facts };
                yield return new([], null, null, facts, rest);
            }
            var said = ShopText.Words(text);
            foreach (var meaning in KindsOf(said, asked))
                yield return meaning;
            yield return new([], null, null, nothing, said);
        }
    }

    /// <summary>"iphone 256" means the memory. "iphone 16" is a model, so small numbers stay as they are, except inches: "tv 55" is a screen.</summary>
    private static string WithUnits(string text, ShopKind kind) => BareNumber().Replace(text, m =>
        decimal.Parse(m.Value, CultureInfo.InvariantCulture) is var number && (ShopFacts.Of(kind.Code)?.Facts ?? []).Select(f => ShopFacts.All[f])
            .Where(f => f is { Type: ShopFactType.Number, Unit: not null } && f.Only?.Contains(number) == true && (number >= SmallestBare || f.Unit == "inch")).ToList()
            is [var only] ? $"{m.Value} {only.Unit}" : m.Value);

    private const int SmallestBare = 64;

    [GeneratedRegex(@"(?<![\p{L}\d/.,+-])\d{2,4}(?![\p{L}\d/.,+-]|\s*(?:gb|tb|гб|тб|გბ|ტბ))", RegexOptions.IgnoreCase)]
    private static partial Regex BareNumber();

    /// <summary>Words for whom a thing is. Only clothes and shoes of some shops say it.</summary>
    private static readonly Dictionary<string, ShopAudience> Whom = new[]
    {
        ("women womens ladies woman female ქალის ქალი ქალები женский женская", ShopAudience.Women), ("men mens man male კაცის მამაკაცის მამაკაცი мужской мужская", ShopAudience.Men),
        ("children child kids kid boys girls ბავშვის საბავშვო ბავშვი детский детская", ShopAudience.Children),
    }.SelectMany(x => ShopText.Words(x.Item1).Select(w => (Word: w, Whom: x.Item2))).DistinctBy(x => x.Word).ToDictionary(x => x.Word, x => x.Whom);

    private static readonly string[] ForWhom = ["for", "для"];

    /// <summary>"M", "XXL", "42", "128": a word that can be a size. "Kids" and "for" are none.</summary>
    [GeneratedRegex(@"^(\d.*|\d?x*[sml])$")]
    private static partial Regex SizeLike();

    /// <summary>All words together are a kind, perhaps with a brand, a size and for whom: "samsung tv", "boots 42", "jacket women m".</summary>
    private static IEnumerable<Meaning> KindsOf(string[] said, ShopKind? asked)
    {
        foreach (var meaning in KindsOf(said, asked, null))
            yield return meaning;
        // "Boots for children": the "for" belongs to whom.
        if (said.Where(Whom.ContainsKey).Select(w => Whom[w]).Distinct().ToList() is [var whom] && said.Where(w => !Whom.ContainsKey(w) && !ForWhom.Contains(w)).ToArray() is { Length: > 0 } rest)
            foreach (var meaning in KindsOf(rest, asked, whom))
                yield return meaning;
    }

    private static IEnumerable<Meaning> KindsOf(string[] said, ShopKind? asked, ShopAudience? whom)
    {
        var nothing = new Dictionary<string, object>();
        foreach (var brand in new[] { ShopBrands.Find(said), null }.Distinct())
        {
            var rest = brand is null ? said : ShopBrands.Without(said, brand);
            if (asked is not null && rest.Length == 0)
                yield return new([], brand, null, nothing, [], whom);
            if (rest.Length == 0)
                continue;
            List<ShopKind> Covered(string[] w, bool marks = true) => [.. (asked is null ? ShopKinds.Search(w) : [asked]).Where(k => ShopKinds.Covers(k, w, marks))];
            // A mark is also a word of the titles: "iphone 256" is no Samsung with 256 GB, and "xbox" no other console. It never is the kind alone.
            if (Covered(rest, marks: false) is not { Count: > 0 } && Covered(rest) is { Count: > 0 } marked)
                yield return new(marked, brand, null, nothing, rest, whom);
            else if (Covered(rest) is { Count: > 0 } kinds)
                yield return new(kinds, brand, null, nothing, [], whom);
            foreach (var size in rest.Where(w => w.Length <= 5 && SizeLike().IsMatch(w) && (rest.Length > 1 || asked is not null)))
                if ((rest.Length == 1 ? [asked!] : Covered([.. rest.Where(w => w != size)])).FindAll(k => k.Sized is not null) is { Count: > 0 } worn)
                    yield return new(worn, brand, size.ToUpperInvariant(), nothing, [], whom);
        }
    }

    // ---- filters ----

    private const string Condition = "condition", Brand = "brand", Shop = "shop", Size = "size", FactPrefix = "f.";

    private async Task<Dictionary<string, string>> FiltersAsync(FindSql sql, FindQuery query, CancellationToken ct)
    {
        var filters = new Dictionary<string, string> { [Condition] = sql.AnyOf("condition", (query.Conditions ?? Shown).Select(c => c.ToString())) };
        if (query.Brand is { } brand)
            filters[Brand] = await BrandAsync(sql, brand.Split(ShopPriceQuery.Or), ct);
        if (query.Shop is { } shop)
            filters[Shop] = sql.Overlaps("shops", shop.Split(ShopPriceQuery.Or));
        if (query.Size is { } size)
            filters[Size] = size == "my" ? new ShopFilter((await db.Settings.AsNoTracking().SingleAsync(ct)).Shops).SizesSql(sql) : SizeSql(sql, size);
        if (query.Min is { } min)
            filters["min"] = $"price >= {sql.Add(min)}";
        if (query.Max is { } max)
            filters["max"] = $"price <= {sql.Add(max)}";
        if (query.For is { } whom)
            filters["for"] = ForSql(whom);
        foreach (var (code, value) in query.Facts)
            filters[FactPrefix + code] = FactSql(sql, code, value);
        return filters;
    }

    private async Task<string> BrandAsync(FindSql sql, IEnumerable<string> brands, CancellationToken ct) =>
        await words.GetAsync(db, Today, ct) is var known ? sql.AnyOf("brand", brands.SelectMany(b => known.SpellingsOf(b).Append(b))) : "";

    public static string SizeSql(FindSql sql, string size) => sql.Overlaps("sizes", size.Split(ShopPriceQuery.Or).SelectMany(ShopFilter.Spellings));

    public static string ForSql(ShopAudience whom) => whom == ShopAudience.Children ? $"for_whom = '{whom}'" : $"for_whom in ('{whom}', '{ShopAudience.Unisex}')";

    private static string FactSql(FindSql sql, string code, string value)
    {
        var (name, number) = (sql.Add(code), ShopFacts.All[code].Type == ShopFactType.Number);
        var text = number ? $"(case when jsonb_typeof(facts -> {name}) = 'number' then (facts ->> {name})::numeric end)" : $"(facts ->> {name})";
        return string.Join(" or ", value.Split(ShopPriceQuery.Or).Select(v =>
            v == FindQuery.NotSaid ? $"not jsonb_exists(facts, {name})"
            : !number ? $"{text} = {sql.Add(v)}"
            : Range().Match(v) is var range && range.Groups["only"].Success ? $"{text} = {sql.Add(Number(range.Groups["only"]))}"
            : FindSql.And([$"{text} is not null", range.Groups["from"].Success ? $"{text} >= {sql.Add(Number(range.Groups["from"]))}" : null,
                range.Groups["to"].Success ? $"{text} <= {sql.Add(Number(range.Groups["to"]))}" : null])).Select(c => $"({c})"));
    }

    private static decimal Number(Group group) => decimal.Parse(group.Value, CultureInfo.InvariantCulture);

    /// <summary>"50", "50-55" or "50-". A sleeping bag for -10 degrees has a number below zero.</summary>
    [GeneratedRegex(@"^(?:(?<only>-?\d{1,7}(?:\.\d{1,3})?)|(?<from>-?\d{1,7}(?:\.\d{1,3})?)-(?<to>-?\d{1,7}(?:\.\d{1,3})?)?)$")]
    private static partial Regex Range();

    public bool IsFact(string code, string value) => ShopFacts.All.TryGetValue(code, out var fact)
        && value.Split(ShopPriceQuery.Or) is var values && Array.TrueForAll(values, v => v == FindQuery.NotSaid || (v.Length > 0 && (fact.Type != ShopFactType.Number || Range().IsMatch(v))));

    private static string KindsSql(FindSql sql, IEnumerable<ShopKind> kinds) => sql.AnyOf("kind_code", kinds.SelectMany(k => ShopKinds.WithDescendants(k.Code)).Distinct());

    // ---- the answer ----

    public async Task<FindsDto> GetAsync(FindQuery query, CancellationToken ct)
    {
        var sql = new FindSql();
        var filters = await FiltersAsync(sql, query, ct);
        var asked = ShopKinds.Find(query.Kind);
        var kinds = asked is null ? [] : new List<ShopKind> { asked };
        var current = sql.Current(Today);
        var (found, texts) = (new List<string?>(), new List<string?>());
        var understood = new List<FindUnderstoodDto>();
        string[] left = [];
        query = query with { Q = await MeantAsync(query.Q, ct) };
        if (ShopSuggest.IsLink(query.Q ?? ""))
            texts.Add(ShopSuggest.LinkKey(query.Q!) is { } key ? sql.Link(key) : "false");
        else if (ShopText.Words(query.Q).Length > 0)
        {
            if (await MeaningAsync(sql, query, asked, ct) is var (meaning, own))
            {
                left = meaning.Words;
                if (asked is null)
                    kinds = [.. meaning.Kinds];
                foreach (var kind in asked is null ? meaning.Kinds : [])
                    understood.Add(new("kind", kind.Code, kind.Name));
                foreach (var (code, name, condition) in own)
                {
                    filters[code] = condition;
                    understood.Add(new(code, name.Value, name.Text));
                }
            }
            else
                left = ShopText.Words(query.Q);
            if (left.Length > 0)
                texts.Add(sql.Words(left));
        }
        if (kinds.Count > 0)
            texts.Add(KindsSql(sql, kinds));
        var things = FindSql.And(texts);
        var where = FindSql.And([things, query.Old ? $"not ({current})" : current]);
        var all = FindSql.And(filters.Values.Prepend(where));

        var few = await sql.CountUpToAsync(db, where, MostCounted + 1, ct) <= MostCounted;
        var ofKind = kinds is [var one] ? one : null;
        var counts = few ? await CountAsync(sql, where, filters, ofKind, ct) : await CountKindsAsync(sql, where, filters, ct);
        // "macbook" is understood as laptops, and the hubs and drives with that word stay one click away in the kinds.
        if (asked is null && kinds.Count > 0 && left.Length > 0)
            counts = [.. counts.Where(c => c.Of != "kind"), .. await sql.ReadAsync(db,
                $"select kind_code, count(*)::int from finds where {FindSql.And(filters.Values.Prepend(FindSql.And([sql.Words(left), query.Old ? $"not ({current})" : current])))} group by 1",
                r => new Counted("kind", r.GetString(0), r.GetInt32(1)), ct)];
        var order = OrderOf(query.Order ?? (ofKind?.Unit is null ? "best" : "unit"), ofKind?.Unit);
        // Without a kind, the one that the words name comes first: "iphone 15" is a phone before a case for it. Parts come after the other kinds then.
        if (kinds.Count == 0 && left.Length > 0 && ShopKinds.Search(left) is [var named, ..])
            order = named.Device && ShopKinds.All.Where(k => k.Part).ToList() is var parts
                ? $"({KindsSql(sql, [named])}) desc, ({KindsSql(sql, parts)}), {order}" : $"({KindsSql(sql, [named])}) desc, {order}";
        var lines = await LinesAsync(await PageAsync(db, sql, all, order, query.Page, ct), query.Shop, filters.ContainsKey(Size) ? understood.Find(u => u.Filter == Size)?.Value ?? query.Size : null, ct);
        var old = query.Old || !few ? 0 : await sql.CountAsync(db, "count(*)", FindSql.And(filters.Values.Prepend($"not ({current})").Prepend(things)), ct);

        IReadOnlyList<ShopOptionDto> Options(string of, Func<string, string> name) =>
            [.. counts.Where(c => c.Of == of && c.Value is not null).Select(c => new ShopOptionDto(c.Value!, name(c.Value!), c.Count)).OrderByDescending(o => o.Count).ThenBy(o => o.Name, StringComparer.Ordinal)];
        int Count(string of) => counts.Where(c => c.Of == of).Sum(c => c.Count);
        var shopNames = await NamesAsync(ct);
        var (facts, notSaid) = Facts(counts, ofKind, filters);
        return new(ofKind is null ? null : new(ofKind.Code, ofKind.Name, ofKind.Parent, ofKind.Unit, ofKind.Sized, ofKind.NewYear, ofKind.NoReader, Count("total")),
            understood, ShopText.Join(left), lines, Count("lines"), query.Page, PageSize, Count("sellers"), (int)old, notSaid, facts,
            counts.Where(c => c.Of == Condition).ToDictionary(c => Enum.Parse<ShopCondition>(c.Value!), c => c.Count),
            Options("kind", k => ShopKinds.Get(k).Name), ShopBrands.Counted(counts.Where(c => c.Of == Brand).Select(c => (c.Value, c.Count))).Take(MostValues).ToList(),
            Options(Shop, s => shopNames.GetValueOrDefault(s, s)), [.. Options(Size, s => s).Take(MostValues)], !few);
    }

    /// <summary>
    /// The first meaning with a hit, and its own filters. When everything that was typed is a kind that is not here yet, that is the answer: "samsung tv" is no
    /// phone case with "TVC" in its name. Without any hit it is the first kind, so that its filters can be taken away again.
    /// </summary>
    private async Task<(Meaning, List<(string Filter, (string Value, string Text) Name, string Condition)>)?> MeaningAsync(FindSql sql, FindQuery query, ShopKind? asked, CancellationToken ct)
    {
        (Meaning, List<(string, (string, string), string)>)? kindOnly = null;
        async Task<bool> IsHereAsync(string where) => (await sql.ReadAsync(db, $"select exists (select from finds where {where})", r => r.GetBoolean(0), ct))[0];
        foreach (var meaning in Meanings(query.Q!, asked))
        {
            var own = new List<(string, (string, string), string)>();
            if (meaning.Brand is { } brand && query.Brand is null)
                own.Add((Brand, (brand, brand), await BrandAsync(sql, [brand], ct)));
            if (meaning.Size is { } size && query.Size is null)
                own.Add((Size, (size, size), SizeSql(sql, size)));
            if (meaning.For is { } whom && query.For is null)
                own.Add(("for", (whom.ToString().ToLowerInvariant(), whom.ToString()), ForSql(whom)));
            foreach (var (code, value) in meaning.Facts.Where(f => !query.Facts.ContainsKey(f.Key)))
                own.Add((FactPrefix + code, (ShopFacts.Plain(value), $"{ShopFacts.All[code].En}: {ShopFacts.Text(code, value)}"), FactSql(sql, code, ShopFacts.Plain(value))));
            var where = FindSql.And(own.Select(o => (string?)o.Item3).Append(meaning.Words.Length == 0 ? null : sql.Words(meaning.Words))
                .Append(asked is not null ? KindsSql(sql, [asked]) : meaning.Kinds.Count > 0 ? KindsSql(sql, meaning.Kinds) : null));
            if (await IsHereAsync(where))
                return (meaning, own);
            if (kindOnly is not null || !meaning.IsKind)
                continue;
            kindOnly = (meaning, own);
            if (asked is null && !await IsHereAsync(KindsSql(sql, meaning.Kinds)))
                break;
        }
        return kindOnly;
    }

    /// <summary>Of the kind, else of those that the words mean, else of the two that have the most hits.</summary>
    public async Task<FindCoverageDto> CoverageAsync(string? question, string? kind, IReadOnlyDictionary<string, ShopRound> rounds, CancellationToken ct)
    {
        var sql = new FindSql();
        question = await MeantAsync(question, ct);
        var asked = ShopKinds.Find(kind);
        var hits = new List<string?> { sql.Current(Today) };
        IReadOnlyList<ShopKind> kinds = asked is null ? [] : [asked];
        if (asked is null && ShopText.Words(question).Length > 0 && !ShopSuggest.IsLink(question!))
        {
            var found = await MeaningAsync(sql, new(question, null, null, null, null, null, null, null, null, null, 1, false, new Dictionary<string, string>()), null, ct);
            kinds = found?.Item1.Kinds ?? [];
            if (kinds.Count == 0 && ShopKinds.Of(null, null, question!) is { Code: not ShopKinds.Other } named)
                kinds = [named];
            if (kinds.Count == 0 && found is var (meaning, own))
            {
                var where = FindSql.And(own.Select(o => (string?)o.Condition).Append(sql.Words(meaning.Words)));
                kinds = [.. (await sql.ReadAsync(db, $"select kind_code from finds where {where} group by 1 order by count(*) desc limit 2", r => r.GetString(0), ct)).Where(k => k != ShopKinds.Other).Select(ShopKinds.Get)];
                if (kinds.Count == 0)
                    hits.Add(where);
            }
        }
        if (kinds.Count > 0)
            hits.Add(KindsSql(sql, kinds));
        // Without a kind and without a hit: nobody here.
        var shops = kinds.Count == 0 && hits.Count == 1 ? [] : (await sql.ReadAsync(db, $"select s, count(*)::int, max(seen_on) from finds, unnest(shops) s where {FindSql.And(hits)} group by 1",
            r => (Shop: r.GetString(0), Goods: r.GetInt32(1), SeenOn: r.GetFieldValue<DateOnly>(2)), ct)).ToDictionary(s => s.Shop, s => (s.Goods, s.SeenOn));
        return await new FindCoverage(db).GetAsync(question, kinds, shops, rounds, ct);
    }

    private sealed record Counted(string Of, string? Value, int Count);

    /// <summary>All numbers of one answer, from one look at the rows. Each filter is counted without itself, so that another value can be chosen.</summary>
    private async Task<List<Counted>> CountAsync(FindSql sql, string where, Dictionary<string, string> filters, ShopKind? kind, CancellationToken ct)
    {
        var names = filters.Keys.Select((code, i) => (code, Name: $"ok{i}")).ToDictionary(x => x.code, x => x.Name);
        string But(string? code) => FindSql.And(names.Where(n => n.Key != code).Select(n => n.Value));
        var facts = ShopFacts.Of(kind?.Code)?.Facts ?? [];
        var asked = filters.Keys.Where(f => f.StartsWith(FactPrefix, StringComparison.Ordinal)).Select(f => f[FactPrefix.Length..]).ToList();
        string Of(string of, string value, string? from, string? but) => $"select '{of}', {value}, count(*)::int from hits{(from is null ? "" : $", {from}")} where {But(but)} group by 2";
        var parts = new List<string>
        {
            $"select 'total', null, count(*)::int from hits where {But(null)}",
            $"select 'lines', null, count(distinct coalesce(model_key, id::text))::int from hits where {But(null)}",
            $"select 'sellers', null, count(distinct s)::int from hits, unnest(shops) s where {But(null)}",
            Of("kind", "kind_code", null, null), Of(Condition, "condition", null, Condition), Of(Brand, "brand", null, Brand), Of(Shop, "s", "unnest(shops) s", Shop), Of(Size, "s", "unnest(sizes) s", Size),
        };
        if (facts.Except(asked).ToArray() is { Length: > 0 } others)
            parts.Add($"select '{FactPrefix}' || f.key, f.value, count(*)::int from hits, jsonb_each_text(facts) f where {But(null)} and f.key = any({sql.Add(others)}) group by 1, 2");
        foreach (var code in asked)
        {
            parts.Add(Of(FactPrefix + code, $"facts ->> {sql.Add(code)}", null, FactPrefix + code));
            parts.Add($"select 'all.{code}', null, count(*)::int from hits where {But(FactPrefix + code)}");
        }
        return await sql.ReadAsync(db, $"""
            with hits as materialized (select id, kind_code, condition, brand, shops, sizes, model_key, facts{string.Concat(filters.Select(f => $", coalesce({f.Value}, false) as {names[f.Key]}"))} from finds where {where})
            {string.Join(" union all ", parts)}
            """, r => new Counted(r.GetString(0), r.IsDBNull(1) ? null : r.GetString(1), r.GetInt32(2)), ct);
    }

    /// <summary>For very many hits: one look at each row and no more. A model in several colours counts for each of them.</summary>
    private async Task<List<Counted>> CountKindsAsync(FindSql sql, string where, Dictionary<string, string> filters, CancellationToken ct)
    {
        var rows = await sql.ReadAsync(db, $"select kind_code, condition, count(*)::int, coalesce({filters[Condition]}, false) from finds where {FindSql.And(filters.Where(f => f.Key != Condition).Select(f => f.Value).Prepend(where))} group by 1, 2",
            r => (Kind: r.GetString(0), Condition: r.GetString(1), Count: r.GetInt32(2), Shown: r.GetBoolean(3)), ct);
        var total = rows.Where(r => r.Shown).Sum(r => r.Count);
        return [.. rows.Where(r => r.Shown).GroupBy(r => r.Kind).Select(g => new Counted("kind", g.Key, g.Sum(r => r.Count))), .. rows.GroupBy(r => r.Condition).Select(g => new Counted(Condition, g.Key, g.Sum(r => r.Count))),
            new("total", null, total), new("lines", null, total),
            new("sellers", null, await sql.SellersAsync(db, FindSql.And(filters.Values.Prepend(where)), ct))];
    }

    private static (List<FindFilterDto> Filters, Dictionary<string, int> NotSaid) Facts(List<Counted> counts, ShopKind? kind, Dictionary<string, string> filters)
    {
        var (result, notSaid) = (new List<FindFilterDto>(), new Dictionary<string, int>());
        var total = counts.Where(c => c.Of == "total").Sum(c => c.Count);
        // Also a fact that was asked for when no kind is known.
        foreach (var code in (ShopFacts.Of(kind?.Code)?.Facts ?? []).Union(filters.Keys.Where(f => f.StartsWith(FactPrefix, StringComparison.Ordinal)).Select(f => f[FactPrefix.Length..])))
        {
            var fact = ShopFacts.All[code];
            var said = counts.FindAll(c => c.Of == FactPrefix + code && c.Value is not null);
            notSaid[code] = (counts.Find(c => c.Of == "all." + code)?.Count ?? total) - said.Sum(c => c.Count);
            if (said.Count == 0 && !filters.ContainsKey(FactPrefix + code))
                continue;
            var number = fact.Type == ShopFactType.Number;
            var values = said.GroupBy(c => number && decimal.TryParse(c.Value, CultureInfo.InvariantCulture, out var n) ? ShopFacts.Plain(n) : c.Value!)
                .Select(g => new ShopOptionDto(g.Key, number && decimal.TryParse(g.Key, CultureInfo.InvariantCulture, out var n) ? ShopFacts.Text(code, n) : g.Key, g.Sum(c => c.Count)))
                .OrderByDescending(o => o.Count).ThenBy(o => o.Name, StringComparer.Ordinal).Take(MostValues);
            result.Add(new(code, fact.En, number, [.. number ? values.OrderBy(o => decimal.TryParse(o.Value, CultureInfo.InvariantCulture, out var n) ? n : 0) : values]));
        }
        return (result, notSaid);
    }

    private async Task<Dictionary<string, string>> NamesAsync(CancellationToken ct) =>
        (await db.Shops.Select(s => new { s.Code, s.Name }).ToListAsync(ct)).Concat(await db.Sources.Select(s => new { s.Code, s.Name }).ToListAsync(ct)).DistinctBy(s => s.Code).ToDictionary(s => s.Code, s => s.Name);

    // ---- lines ----

    /// <param name="shop">The cheapest price at one of these shops, which can be dearer than the cheapest of all.</param>
    private async Task<IReadOnlyList<ShopLineDto>> LinesAsync(List<Hit> hits, string? shop, string? size, CancellationToken ct)
    {
        var (products, listings) = (hits.Select(h => h.ProductId).OfType<long>().ToList(), hits.Select(h => h.ListingId).OfType<long>().ToList());
        var rows = (await ShopRow.LoadAsync(db, p => products.Contains(p.Id), Today, ct)).ToDictionary(r => r.Product.Id);
        var ads = await db.Listings.AsNoTracking().Where(l => listings.Contains(l.Id)).ToDictionaryAsync(l => l.Id, ct);
        var boards = ads.Count == 0 ? [] : await db.Sources.ToDictionaryAsync(s => s.Code, s => s.Name, ct);
        var ofShops = shop?.Split(ShopPriceQuery.Or);
        var sizes = size is null or "my" ? [] : size.Split(ShopPriceQuery.Or).SelectMany(ShopFilter.Spellings).ToArray();
        bool HasSize(ShopRow row, ShopItem item) => sizes.Length == 0 || ShopSuggest.SizesOf(row.Product, item).Any(s => sizes.Contains(s, StringComparer.OrdinalIgnoreCase));
        return
        [
            .. hits.Select(hit =>
            {
                if (hit.ListingId is { } listing)
                    return ads.TryGetValue(listing, out var ad) ? ToLine(ad, boards.GetValueOrDefault(ad.SourceCode, ad.SourceCode)) : null;
                if (!rows.TryGetValue(hit.ProductId!.Value, out var row))
                    return null; // it was joined with another one a moment ago
                var item = row.Best(i => ofShops?.Contains(i.ShopCode) != false && HasSize(row, i)) ?? row.Best(_ => true)!;
                var line = ShopViewService.ToLine(row, item, item.StateOf(Today) switch { ShopState.Current => ShopSection.Current, ShopState.SoldOut => ShopSection.SoldOut, _ => ShopSection.Old }, hit.Colours);
                return sizes.Length == 0 || row.Kind.Sized is null ? line
                    : line with { SizeSure = item.Sizes.Exists(s => s.InStock == true && sizes.Contains(s.Name, StringComparer.OrdinalIgnoreCase)) };
            }).OfType<ShopLineDto>(),
        ];
    }

    private ShopLineDto ToLine(Listing ad, string board)
    {
        var kind = ShopKinds.Of(null, null, ad.Title, ShopKinds.Find(ad.CategoryCode)?.Code);
        var brand = ad.Attributes.Make ?? ad.Attributes.Brand;
        var seen = TbilisiTime.DayOf(ad.LastSeen);
        var other = ad.Currency is not (null or ShopMoney.Gel);
        var price = new ShopPriceDto(0, ad.SourceCode, board, false, ad.PriceGel ?? 0, PriceFor.Piece, null, null, false, null, null, null, null, seen, null, ad.Status == ListingStatus.Active,
            ad.Status == ListingStatus.Active ? ShopState.Current : ShopState.Gone, ShopPlace.Online, ShopStock.Unknown, [], null, [], ad.Url, ShopLinkTo.Shop, ad.RemovedAt is { } gone ? TbilisiTime.DayOf(gone) : null, null, [],
            Asked: other ? ad.Price : null, AskedIn: other ? ad.Currency : null, Condition: ShopCondition.Ad, SeenAt: ad.LastSeen);
        return new(0, ad.Title, ad.Title, false, kind.Code, kind.Name, brand, null, null, null, null, 1, ad.Status == ListingStatus.Active ? ShopSection.Current : ShopSection.Old, price, 1, null,
            ShopCondition.Ad, ShopViewService.FactsOf(kind, ShopFacts.Read(kind.Code, ad.Title, null, brand).Facts), false, other ? ad.Price : null, other ? ad.Currency : null, null, ad.Id);
    }
}
