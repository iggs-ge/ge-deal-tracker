using System.Globalization;
using System.Text.Json;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using GeDeals.Valuation.Abroad;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Valuation.Shops;

/// <summary>What the last message about a followed niche said.</summary>
/// <param name="Met">Codes of the signs that were met.</param>
/// <param name="Cheapest">The cheapest current price of its goods.</param>
internal sealed record NicheTold(DateOnly Day, NicheSignCode[] Met, decimal? Cheapest);

/// <summary>
/// Works out all niches from the table finds, kind after kind, and writes the table niches again (docs/PLAN_MARKET.md, section 8). It asks no site.
/// Only the writing at the end is one transaction, so no page waits for the calculation.
/// </summary>
internal sealed class NicheFinder(AppDbContext db, AlertDispatcher dispatcher, TimeProvider clock)
{
    private readonly DateOnly today = TbilisiTime.Today(clock);

    /// <summary>A niche needs at least so many goods and sellers.</summary>
    public const int FewestGoods = 8, FewestSellers = 2;
    private const int AtOnce = 1000, MostIdeas = 50, FewGoods = 5, MostMessages = 3;
    private const decimal SmallDifference = 30, SameWithin = 1.03m;
    private const int SameShops = 4;
    public const string Message = "niche";

    private static readonly IReadOnlyCollection<string> Food = ShopKinds.WithDescendants("food");
    private static readonly HashSet<string> Electronics = [.. ShopKinds.WithDescendants("tech"), .. ShopKinds.WithDescendants("appliances")];
    private static readonly HashSet<string> NewerComes = ["phones", "tablets", "smart-watches", "laptops", "tvs"];
    private static readonly HashSet<string> OftenCopied = ["perfume", "sneakers", "headphones", "watches", "smart-watches"];
    private static readonly HashSet<string> Permit = [.. ShopKinds.WithDescendants("wine"), .. ShopKinds.WithDescendants("spirits"), .. ShopKinds.WithDescendants("medical-devices")];

    /// <summary>One product of a kind, with all that the signs need of it.</summary>
    private sealed class Member
    {
        public required long Id { get; init; }
        public required ShopCondition Condition { get; init; }
        public string? Brand { get; init; }
        public required Dictionary<string, string> Facts { get; init; }
        /// <summary>Its row in finds, when its price counts today.</summary>
        public (string[] Shops, decimal Price, bool Doubt)? Now { get; set; }
        public NicheTwoShops? Two { get; set; }
        public NicheInShops? InShops { get; set; }
        public List<NicheCounts> Counts { get; } = [];
        public NicheIdea? Idea { get; set; }
    }

    private sealed record Group(NicheKey Key, List<Member> Members);

    private ShopSettings _settings = new();
    private Dictionary<string, CostProfile> _profiles = [];
    /// <summary>Rows of finds that are not all a reference: the shops that are. Null: its price is no reference at all.</summary>
    private Dictionary<long, string[]?> _apart = [];

    /// <returns>How many niches there are now.</returns>
    public async Task<int> CalculateAsync(CancellationToken ct)
    {
        _settings = (await db.Settings.AsNoTracking().SingleAsync(ct)).Shops;
        _profiles = await db.CostProfiles.AsNoTracking().ToDictionaryAsync(p => p.Category, ct);
        var seasons = (await ShopSeasons.LoadAsync(db, ct)).Seasons.Where(s => s.Clear).ToLookup(s => s.KindCode);
        var ideas = await IdeasAsync(ct);
        var imports = await ImportsAsync(ct);
        var sql = new FindSql();
        var current = FindSql.And([sql.Current(today), "product_id is not null"]);
        var kinds = await sql.ReadAsync(db, $"select kind_code, count(distinct id)::int, count(distinct s)::int from finds left join lateral unnest(shops) s on true where {current} group by 1",
            r => (Kind: r.GetString(0), Goods: r.GetInt32(1), Sellers: r.GetInt32(2)), ct);

        _apart = (await ApartAsync(ct)).ToDictionary(a => a.Product, a => a.Shops);
        var several = (await SeveralAsync(ct)).ToLookup(s => s.Kind, s => s.Product);
        var looks = (await LooksAsync(ct)).ToLookup(l => l.Kind);

        var found = new List<(Niche Niche, decimal? Cheapest)>();
        foreach (var (kind, goods, sellers) in kinds.Where(k => k.Goods >= FewestGoods && ShopKinds.Find(k.Kind) is { Resell: true }).OrderBy(k => k.Kind, StringComparer.Ordinal))
            found.AddRange(await KindAsync(kind, sellers, ideas, imports, seasons[kind].ToList(), several[kind], looks[kind], ct));

        var first = await db.Niches.AsNoTracking().ToDictionaryAsync(n => n.Key, n => n.FirstShownOn, ct);
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            await db.Niches.ExecuteDeleteAsync(ct);
            foreach (var (niche, _) in found)
                niche.FirstShownOn = first.GetValueOrDefault(niche.Key, today);
            db.Niches.AddRange(found.Select(f => f.Niche));
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        db.ChangeTracker.Clear();
        await TellAsync(found.ToDictionary(f => f.Niche.Key), ct);
        return found.Count;
    }

    /// <summary>The rules of "Buy to resell" for every product that can be one, in blocks.</summary>
    private async Task<Dictionary<long, NicheIdea>> IdeasAsync(CancellationToken ct)
    {
        var sql = new FindSql();
        var ids = await sql.ProductsAsync(db, FindSql.And([sql.Current(today), ResellIdeas.Candidate, $"condition = '{ShopCondition.New}'"]), ResellIdeas.Order, int.MaxValue, ct);
        var ideas = new Dictionary<long, NicheIdea>();
        foreach (var block in ids.Chunk(AtOnce))
        {
            var rows = await ShopRow.LoadAsync(db, p => block.Contains(p.Id), today, ct);
            foreach (var idea in (await ResellIdeas.FindAsync(db, rows, _settings, today, ct)).Ideas)
            {
                var (costs, fee) = Costs(idea.Line.Kind, idea.Line.Price.Price);
                ideas[idea.Line.ProductId] = new(idea.Line.ProductId, idea.Line.Name, idea.Line.Price.ShopName, idea.Line.Price.Price, idea.Reference, idea.Evidence[0].Code,
                    idea.Evidence[0].Source, ResaleMath.Result(idea.Reference, 1, 1, ResaleMath.TiedUp(1, idea.Line.Price.Price, costs), fee), idea.BreakEven,
                    idea.Evidence[0].Day, idea.Evidence[0].Until);
            }
            db.ChangeTracker.Clear();
        }
        return ideas;
    }

    /// <summary>
    /// Goods with a US offer paired with them, and whether each is an idea from the USA with the risk "Normal" (docs/PLAN_0.11.md, section 8.3). Large things
    /// count: a niche says that it needs a car itself. Empty while no market abroad is on.
    /// </summary>
    private async Task<Dictionary<long, NicheImport>> ImportsAsync(CancellationToken ct)
    {
        var now = await AbroadPairing.NowAsync(db, clock, ct);
        if (now.Markets.Count == 0)
            return [];
        var found = await ImportIdeas.FindAsync(db, now, _settings, null, ct);
        db.ChangeTracker.Clear();
        return found.Products.ToDictionary(p => p.Row.Product.Id,
            p => new NicheImport(p.Row.Product.Id, ImportIdeas.Pick(p, NicheRisk.Normal, _settings.SmallestDifferenceGel, true, out _) is not null));
    }

    /// <summary>The saved costs of the customer for one piece, and the fee.</summary>
    private (decimal Costs, decimal Fee) Costs(string kind, decimal price)
    {
        var (costs, fee, _) = ResaleMath.Saved(_profiles.GetValueOrDefault(ResellIdeas.CategoryOf(kind)), 1, price);
        return (costs.Sum(c => c.AmountGel), fee);
    }

    private async Task<List<(Niche, decimal?)>> KindAsync(string kind, int kindSellers, Dictionary<long, NicheIdea> ideas, Dictionary<long, NicheImport> imports, List<SeasonDto> seasons,
        IEnumerable<long> several, IEnumerable<Look> looks, CancellationToken ct)
    {
        var members = await MembersAsync(kind, ideas, several, looks, ct);
        var groups = new Dictionary<string, Group>();
        foreach (var member in members.Values)
            foreach (var key in NicheKey.Of(kind, member.Condition, member.Brand, member.Facts))
                (groups.TryGetValue(key.Text, out var group) ? group : groups[key.Text] = new(key, [])).Members.Add(member);

        var season = seasons.Select(s => NicheSigns.Season(s, today)).OfType<NicheSign>().MinBy(s => s.Days);
        var found = new List<(Niche, decimal?)>();
        foreach (var group in groups.Values)
        {
            var now = group.Members.Where(m => m.Now is not null).ToList();
            var sellers = now.SelectMany(m => m.Now!.Value.Shops).Distinct().ToList();
            // A key that does not read back, for example with an empty fact or a "|" in it, would break the pages and the routes.
            if (now.Count < FewestGoods || sellers.Count < FewestSellers || NicheKey.Parse(group.Key.Text) is null)
                continue;
            var signs = new[]
            {
                NicheSigns.OtherShops([.. group.Members.Select(m => m.Two).OfType<NicheTwoShops>()]),
                NicheSigns.FewSellers(sellers, kindSellers),
                NicheSigns.SoldOut([.. group.Members.Select(m => m.InShops).OfType<NicheInShops>()], today),
                NicheSigns.StockFalls([.. group.Members.SelectMany(m => m.Counts)], today),
                group.Key.Condition == ShopCondition.Used && CanCompareUsed(group.Key) ? UsedKeeps(now, groups.GetValueOrDefault(group.Key.NewText)) : null,
                season,
                NicheSigns.FromUsa([.. group.Members.Select(m => imports.GetValueOrDefault(m.Id)).OfType<NicheImport>()]),
            }.OfType<NicheSign>().ToList();
            if (!signs.Exists(s => NicheSigns.Strong.Contains(s.Code)))
                continue;
            found.Add((Niche(group, now, sellers.Count, signs), now.Where(m => !m.Now!.Value.Doubt).Select(m => (decimal?)m.Now!.Value.Price).Min()));
        }
        return found;
    }

    /// <summary>Current goods from finds, and the products of the kind that are in several shops or have numbers of pieces.</summary>
    private async Task<Dictionary<long, Member>> MembersAsync(string kind, Dictionary<long, NicheIdea> ideas, IEnumerable<long> several, IEnumerable<Look> looks, CancellationToken ct)
    {
        var sql = new FindSql();
        var kindCode = sql.Add(kind);
        var members = (await sql.ReadAsync(db,
                $"""
                select product_id, condition, brand, facts::text, shops, price, prices, rank from finds
                where kind_code = {kindCode} and {FindSql.And([sql.Current(today), "product_id is not null", "not price_from", "asked_in is null", $"condition in ('{ShopCondition.New}', '{ShopCondition.Used}')"])}
                """,
                r => (Member: new Member
                {
                    Id = r.GetInt64(0), Condition = Enum.Parse<ShopCondition>(r.GetString(1)), Brand = r.IsDBNull(2) ? null : r.GetString(2),
                    Facts = NicheKey.FactsOf(kind, JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(r.GetString(3))!.ToDictionary(f => f.Key, f => (object)f.Value)),
                    Now = !_apart.TryGetValue(r.GetInt64(0), out var shops) ? (r.GetFieldValue<string[]>(4), r.GetDecimal(5), r.GetInt16(7) >= ShopVerdicts.QuestionRank)
                        : shops is null ? null : (shops, r.GetDecimal(5), r.GetInt16(7) >= ShopVerdicts.QuestionRank),
                }, Prices: r.GetInt16(6)), ct))
            .ToDictionary(x => x.Member.Id);

        // In several shops: what they ask, and whether it is sold out. Sold-out ones are not current, so they come from the items.
        var load = members.Values.Where(m => m.Prices >= 2).Select(m => m.Member.Id).Union(several).ToList();
        var since = today.AddDays(-NicheSigns.StockDays);
        foreach (var block in load.Chunk(AtOnce))
        {
            var rows = await ShopRow.LoadAsync(db, p => block.Contains(p.Id), today, ct);
            var items = rows.SelectMany(r => r.Items).Select(i => i.Id).ToList();
            // Went from in stock to sold out: sold out since then, and in stock at a look before.
            var turned = (await db.ShopStock.Where(s => items.Contains(s.ItemId) && s.Day >= since && s.Stock == ShopStock.SoldOut
                    && db.ShopStock.Any(x => x.ItemId == s.ItemId && x.Day < s.Day && (x.Stock == ShopStock.InStock || x.Stock == ShopStock.Low)))
                .Select(s => s.ItemId).Distinct().ToListAsync(ct)).ToHashSet();
            foreach (var row in rows)
            {
                var member = members.TryGetValue(row.Product.Id, out var known) ? known.Member : Add(members, kind, row.Product);
                if (row.Resell() is var (cheapest, next))
                {
                    var (costs, fee) = Costs(kind, cheapest.Price);
                    member.Two = new(row.Product.Id, cheapest.Price, next.Price, cheapest.Shop!.Name, ShopRow.Sure(row.Product, cheapest) && ShopRow.Sure(row.Product, next),
                        _settings.IsLarge(cheapest.Price, next.Price) && next.Price > ResaleMath.BreakEven(1, ResaleMath.TiedUp(1, cheapest.Price, costs), fee));
                }
                // Only goods with a sure key, at shops that are evidence (docs/PLAN_MARKET.md, section 8.2).
                var shops = row.Items.Where(i => i.GoneOn is null && i.ReadOn is not (ShopItem.Typed or ShopItem.Saved) && i.Shop is { Evidence: true, PrivateUse: false } && ShopRow.Sure(row.Product, i)).ToList();
                if (shops.Select(i => i.ShopCode).Distinct().Count() >= 3)
                    member.InShops = new(row.Product.Id, shops.Where(i => i.Stock == ShopStock.SoldOut || turned.Contains(i.Id)).Select(i => i.ShopCode).Distinct().Count() >= 2,
                        TbilisiTime.DayOf(shops.Min(i => i.FirstSeenAt)));
            }
            db.ChangeTracker.Clear();
        }

        // Numbers of pieces: the looks of the last two weeks and the one before them.
        foreach (var item in looks.GroupBy(l => l.Item))
        {
            var look = item.First();
            var member = members.TryGetValue(look.Product, out var known) ? known.Member
                : Add(members, kind, new ShopProduct { Id = look.Product, KindCode = kind, Condition = look.Condition, Brand = look.Brand,
                    Facts = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(look.Facts)!.ToDictionary(f => f.Key, f => (object)f.Value) });
            member.Counts.Add(new(item.Key, look.Shop, [.. item.Select(l => l.Count)], look.First));
        }

        foreach (var (member, _) in members.Values)
            member.Idea = ideas.GetValueOrDefault(member.Id);
        return members.ToDictionary(m => m.Key, m => m.Value.Member);
    }

    /// <summary>
    /// Current rows of finds, of all kinds at once, whose price or shops are not all a reference (docs/PLAN_MARKET.md, section 8.3). A reference is an item
    /// read by the app, at a shop that is evidence and allows more than private use, not typed or saved by the customer. Shops: those of the row that are
    /// one. Null: the price of the row is none, so the row counts for nothing.
    /// </summary>
    private async Task<List<(long Product, string[]? Shops)>> ApartAsync(CancellationToken ct)
    {
        var sql = new FindSql();
        return await sql.ReadAsync(db,
            $"""
            select f.product_id, case when f.price = any(r.ref_prices) and f.shops && r.ref_shops then array(select s from unnest(f.shops) s where s = any(r.ref_shops)) end
            from finds f left join (
                select i.product_id as ref_product, array_agg(distinct i.shop_code) as ref_shops, array_agg(distinct i.price) as ref_prices
                from shop_items i join shops sh on sh.code = i.shop_code
                where i.gone_on is null and i.read_on not in ('{ShopItem.Typed}', '{ShopItem.Saved}') and sh.evidence and not sh.private_use
                group by 1) r on r.ref_product = f.product_id
            where {FindSql.And([sql.Current(today), "f.product_id is not null", $"f.condition in ('{ShopCondition.New}', '{ShopCondition.Used}')"])}
              and (r.ref_prices is null or not f.price = any(r.ref_prices) or not f.shops <@ r.ref_shops)
            """, r => (r.GetInt64(0), r.IsDBNull(1) ? null : r.GetFieldValue<string[]>(1)), ct);
    }

    /// <summary>Products in at least 3 shops, of all kinds at once.</summary>
    private async Task<List<(string Kind, long Product)>> SeveralAsync(CancellationToken ct) => await new FindSql().ReadAsync(db,
        $"""
        select p.kind_code, i.product_id from shop_items i join shop_products p on p.id = i.product_id
        where i.gone_on is null and i.read_on not in ('{ShopItem.Typed}', '{ShopItem.Saved}') and p.condition in ('{ShopCondition.New}', '{ShopCondition.Used}')
        group by 1, 2 having count(distinct i.shop_code) >= 3
        """, r => (r.GetString(0), r.GetInt64(1)), ct);

    private sealed record Look(string Kind, long Product, long Item, int? Count, DateOnly First, ShopCondition Condition, string? Brand, string Facts, string Shop);

    /// <summary>Numbers of pieces of all kinds: the looks of the last two weeks and the one before them, in the order of the days.</summary>
    private async Task<List<Look>> LooksAsync(CancellationToken ct)
    {
        var sql = new FindSql();
        var from = sql.Add(today.AddDays(-NicheSigns.StockDays));
        return await sql.ReadAsync(db,
            $"""
            select p.kind_code, i.product_id, i.id, s.stock_count, (select min(x.day) from shop_stock x where x.item_id = s.item_id), p.condition, p.brand, p.facts::text, sh.name
            from shop_stock s join shop_items i on i.id = s.item_id join shop_products p on p.id = i.product_id join shops sh on sh.code = i.shop_code
            where i.gone_on is null and p.condition in ('{ShopCondition.New}', '{ShopCondition.Used}')
              and exists (select from shop_stock c where c.item_id = s.item_id and c.stock_count is not null and c.day >= {from})
              and (s.day >= {from} or s.day = (select max(x.day) from shop_stock x where x.item_id = s.item_id and x.day < {from}))
            order by i.id, s.day
            """,
            r => new Look(r.GetString(0), r.GetInt64(1), r.GetInt64(2), r.IsDBNull(3) ? null : r.GetInt32(3), r.GetFieldValue<DateOnly>(4),
                Enum.Parse<ShopCondition>(r.GetString(5)), r.IsDBNull(6) ? null : r.GetString(6), r.GetString(7), r.GetString(8)), ct);
    }

    private static Member Add(Dictionary<long, (Member Member, short Prices)> members, string kind, ShopProduct product)
    {
        var member = new Member { Id = product.Id, Condition = product.Condition, Brand = product.Brand, Facts = NicheKey.FactsOf(kind, product.Facts) };
        members[product.Id] = (member, (short)0);
        return member;
    }

    /// <summary>Used ones are compared with new ones only when the key names everything that makes the same thing: phones by model and memory.</summary>
    private static bool CanCompareUsed(NicheKey key) =>
        key.Brand is { } brand && ShopFacts.Of(key.Kind)?.Same is { Length: > 0 } same && !same.Any(s => s is ShopFacts.Number or ShopFacts.Part)
        && same.All(s => key.Facts.ContainsKey(s) || ShopFacts.Of(key.Kind)!.NotNeeded?.GetValueOrDefault(s)?.Contains(brand) == true);

    private static NicheSign? UsedKeeps(List<Member> used, Group? news) =>
        NicheSigns.UsedKeeps([.. used.Where(m => !m.Now!.Value.Doubt).Select(m => (m.Id, m.Now!.Value.Price, m.Now.Value.Shops[0]))],
            news?.Members.Where(m => m.Now is { Doubt: false }).Select(m => (decimal?)m.Now!.Value.Price).Min());

    private Niche Niche(Group group, List<Member> now, int sellers, List<NicheSign> signs)
    {
        var key = group.Key;
        var ideas = group.Members.Select(m => m.Idea).OfType<NicheIdea>().OrderBy(i => i.Price).ThenBy(i => i.ProductId).Take(MostIdeas).ToList();
        var (lowest, product) = Lowest(group, now);
        decimal? mostToPay = null;
        if (lowest is { } price)
        {
            var (costs, fee) = Costs(key.Kind, price);
            mostToPay = Math.Floor(100 * (price * (1 - fee / 100) - costs)) / 100 is > 0 and var most ? most : null;
        }
        var pending = signs.Where(s => s.From is not null).Select(s => s.From).Min();
        // As most of its goods write them, for the filters of /finds and for the name.
        var facts = key.Facts.ToDictionary(f => f.Key, f => (object)now.Select(m => m.Facts.GetValueOrDefault(f.Key)).OfType<string>().Where(v => v.Equals(f.Value, StringComparison.OrdinalIgnoreCase))
            .GroupBy(v => v).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).First().Key);
        if (key.Brand is not null)
            facts[NicheView.Brand] = now.Select(m => m.Brand).OfType<string>().Where(b => ShopIdentity.Plain(b) == key.Brand).GroupBy(b => b).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).First().Key;
        return new()
        {
            Key = key.Text, KindCode = key.Kind, Facts = facts, Goods = now.Count, Sellers = sellers,
            Signs = JsonSerializer.SerializeToElement(signs, JsonDefaults.Storage), Against = JsonSerializer.SerializeToElement(Against(group, now, signs, ideas), JsonDefaults.Storage),
            Ideas = JsonSerializer.SerializeToElement(ideas, JsonDefaults.Storage), BeginGel = ideas.FirstOrDefault()?.Price, LeftOverGel = ideas.FirstOrDefault()?.LeftOver,
            LowestGel = lowest, LowestProductId = product, MostToPayGel = mostToPay, State = ideas.Count > 0 ? NicheState.Begin : NicheState.Watch, EarlyUntil = pending, CalculatedOn = today,
        };
    }

    /// <summary>
    /// The cheapest current price of one thing at another seller: for used ones of the same model the cheapest of at least 3, else the thing that most shops
    /// sell. Never a "from" price or a converted one: finds has none of them here.
    /// </summary>
    private static (decimal?, long?) Lowest(Group group, List<Member> now)
    {
        if (group.Key.Condition == ShopCondition.Used)
            return CanCompareUsed(group.Key) && now.Where(m => !m.Now!.Value.Doubt).OrderBy(m => m.Now!.Value.Price).ThenBy(m => m.Id).ToList() is { Count: >= 3 } used
                ? (used[0].Now!.Value.Price, used[0].Id) : (null, null);
        return group.Members.Where(m => m.Two is not null && m.Now is not null).OrderByDescending(m => m.Now!.Value.Shops.Length).ThenBy(m => m.Two!.Cheapest).ThenBy(m => m.Id).FirstOrDefault() is { } most
            ? (most.Two!.Cheapest, most.Id) : (null, null);
    }

    /// <summary>At most four, the heaviest first (docs/PLAN_MARKET.md, section 8.2).</summary>
    private static List<NicheDoubt> Against(Group group, List<Member> now, List<NicheSign> signs, List<NicheIdea> ideas)
    {
        var (kind, others) = (ShopKinds.Get(group.Key.Kind), signs.Find(s => s.Code == NicheSignCode.OtherShops));
        var two = group.Members.Select(m => m.Two).OfType<NicheTwoShops>().ToList();
        var doubts = new List<NicheDoubt>();
        if (others is not null || ideas.FirstOrDefault()?.Reason == ResellReason.OtherShop)
            doubts.Add(NicheDoubt.BuyerCanToo);
        if (now.Count(m => m.Two is { } t && m.Now!.Value.Shops.Length >= SameShops && t.Next <= SameWithin * t.Cheapest) * 2 > now.Count)
            doubts.Add(NicheDoubt.SameEverywhere);
        if (two.Where(t => t.Passes).Select(t => t.Next - t.Cheapest).Concat(ideas.Select(i => i.Reference - i.Price)).DefaultIfEmpty().Max() is > 0 and < SmallDifference)
            doubts.Add(NicheDoubt.SmallDifference);
        if (Food.Contains(kind.Code))
            doubts.Add(NicheDoubt.BestBefore);
        if (kind.Large == true)
            doubts.Add(NicheDoubt.Large);
        if (NewerComes.Contains(kind.Code))
            doubts.Add(NicheDoubt.NewerComes);
        if (OftenCopied.Contains(kind.Code) && group.Key.Brand is not null)
            doubts.Add(NicheDoubt.OftenCopied);
        if (Electronics.Contains(kind.Code))
            doubts.Add(NicheDoubt.Warranty);
        if (Permit.Contains(kind.Code))
            doubts.Add(NicheDoubt.Permit);
        if (signs.Where(s => s.Met && s.Count > 0).Select(s => s.Count).DefaultIfEmpty().Max() < FewGoods)
            doubts.Add(NicheDoubt.FewGoods);
        if (two.Where(t => t.Passes).Select(t => t.Shop).Concat(ideas.Select(i => i.Shop)).Distinct().Count() == 1)
            doubts.Add(NicheDoubt.OneSeller);
        return [.. doubts.Take(4)];
    }

    /// <summary>
    /// Followed niches: a message when a sign is met or lost, or when a thing in it costs less than all did. At most one a day for a niche, and three a
    /// day for all together.
    /// </summary>
    private async Task TellAsync(Dictionary<string, (Niche Niche, decimal? Cheapest)> found, CancellationToken ct)
    {
        var marks = await db.NicheMarks.Where(m => m.Followed && !m.Hidden).OrderBy(m => m.Key).ToListAsync(ct);
        if (marks.Count == 0)
            return;
        var start = TbilisiTime.StartOfDayUtc(today);
        var left = MostMessages - await db.Alerts.CountAsync(a => a.Code == Message && a.CreatedAt >= start, ct);
        var alerts = new List<Alert>();
        // A key of a kind or fact that a newer data file no longer has names nothing.
        foreach (var mark in marks.Where(m => NicheKey.Parse(m.Key) is not null))
        {
            var niche = found.GetValueOrDefault(mark.Key);
            var met = niche.Niche is null ? [] : NicheView.Met(NicheView.Signs(niche.Niche), _settings.Niches).ToArray();
            if (Told(mark) is not { } told)
                mark.Told = JsonSerializer.SerializeToElement(new NicheTold(today, met, niche.Cheapest), JsonDefaults.Storage);
            else if (NicheView.Change(told, met, niche.Cheapest) is { } news && told.Day != today && alerts.Count < left)
            {
                mark.Told = JsonSerializer.SerializeToElement(new NicheTold(today, met, new[] { told.Cheapest, niche.Cheapest }.Min()), JsonDefaults.Storage);
                alerts.Add(new()
                {
                    Kind = AlertKind.ShopPrice, Code = Message, CreatedAt = clock.GetUtcNow(),
                    Text = $"{NicheView.Name(NicheKey.Parse(mark.Key)!, niche.Niche?.Facts)}\n{news}\n{NicheView.NoSales}",
                    PhoneText = $"{NicheView.Name(NicheKey.Parse(mark.Key)!, niche.Niche?.Facts)}\n{NicheView.Change(told, met, niche.Cheapest, phone: true)}\n{NicheView.NoSales}",
                });
            }
        }
        await db.SaveChangesAsync(ct);
        if (alerts.Count > 0)
        {
            var limit = (await db.Settings.AsNoTracking().SingleAsync(ct)).Data.TelegramMaxPerRun;
            await dispatcher.SaveAndSendAsync(alerts, limit, ct);
        }
    }

    internal static NicheTold? Told(NicheMark mark) =>
        mark.Told.ValueKind == JsonValueKind.Object ? mark.Told.Deserialize<NicheTold>(JsonDefaults.Storage) : null;
}
