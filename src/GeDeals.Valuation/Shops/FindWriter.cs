using System.Text.Json;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Core.Shops;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace GeDeals.Valuation.Shops;

/// <summary>Writes the table that lists ask (docs/PLAN_MARKET.md, section 6.2). Everything in it can be made again from the other tables.</summary>
/// <param name="pieces">The middle price of one piece in each kind (<c>ShopPriceService.PiecesAsync</c>): a line far below it comes last.</param>
internal sealed class FindWriter(AppDbContext db, DateOnly today, IReadOnlyDictionary<string, KindMiddle>? pieces = null)
{
    /// <summary>With another one all rows are written again. Add one when a row gets other contents.</summary>
    public const string Version = "3";
    /// <summary>A price below a tenth of the middle of its kind is probably something for the thing, not the thing (docs/PLAN_0.10.md, section 6.2).</summary>
    public const int CheapTimes = 10;
    private const int ListingsAtOnce = 1000;
    /// <summary>What nobody saw for so long leaves the lists (docs/PLAN_MARKET.md, section 6.2). Its history and its page stay.</summary>
    public const int KeptDays = 60;
    private static readonly string[] NoHomes = [Categories.RealEstate];

    private readonly ResellIdeas _ideas = new(new(), today);

    /// <param name="productIds">All that were looked at. Those without prices have no row afterwards.</param>
    /// <param name="periods">By item.</param>
    public async Task WriteAsync(IReadOnlyCollection<long> productIds, IEnumerable<ShopRow> rows, ILookup<long, ShopPrice> periods, CancellationToken ct)
    {
        await db.Finds.Where(f => productIds.Contains(f.ProductId!.Value)).ExecuteDeleteAsync(ct);
        await CopyAsync([.. rows.Select(r => Of(r, periods)).Where(f => f.SeenOn >= Kept)], ct);
    }

    private DateOnly Kept => today.AddDays(-KeptDays);

    /// <summary>Once a day: rows that were not written again since they got so old.</summary>
    public Task ForgetOldAsync(CancellationToken ct) => db.Finds.Where(f => f.SeenOn < Kept).ExecuteDeleteAsync(ct);

    private Find Of(ShopRow row, ILookup<long, ShopPrice> periods)
    {
        var (product, best, current) = (row.Product, row.Best(_ => true)!, row.Items.FindAll(i => i.StateOf(today) == ShopState.Current));
        var shown = current.Count > 0 ? current : row.Items;
        var gap = Gap(row, periods);
        return new()
        {
            ProductId = product.Id, KindCode = row.Kind.Code, Condition = product.Condition, Brand = product.Brand, ForWhom = product.ForWhom,
            Shops = [.. shown.Select(i => i.ShopCode).Distinct()], Sizes = [.. shown.SelectMany(i => ShopSuggest.SizesOf(product, i)).Distinct()],
            SizesSure = shown.Exists(i => i.Sizes.Count > 0) && shown.TrueForAll(i => i.Sizes.TrueForAll(s => s.InStock is not null)),
            Price = best.Price, UnitPrice = best.CheckSize || best.IsFarFromKind ? null : best.UnitPrice, Unit = best.CheckSize || best.IsFarFromKind ? null : best.Unit, PriceFrom = best.PriceFrom, Asked = best.Asked, AskedIn = best.AskedIn,
            Gone = best.StateOf(today) is ShopState.SoldOut or ShopState.Gone, SeenOn = best.SeenOn, OfferUntil = best.OfferUntil,
            OfferPct = (best.ReadOn == SourceCodes.Pricechek ? best.OldPrice : ShopQueries.BelievableOld(best.Price, best.OldPrice)) is not { } old ? null : best.ReadOn == SourceCodes.Pricechek ? 0 : ShopVerdicts.Below(best.Price, old),
            Prices = (short)Math.Min(current.Count, short.MaxValue), ModelKey = row.Kind.Unit is null ? product.ModelKey : null, Rank = best.Rank, RankPct = best.RankPct, CheapForKind = IsCheapForKind(row.Kind, best),
            Facts = product.Facts, Words = Vector(FindSql.Lexemes(product.SearchText, row.Items.Where(i => i.Url is not null).Select(i => ShopSuggest.LinkKey(i.Url!)).OfType<string>())),
            GapGel = gap?.Gel, GapPct = gap?.Pct, GapReason = gap?.Reason,
        };
    }

    /// <summary>Also a price whose unit the site does not say: it may be for a metre ("Brakes inner cable end cap 1,6mm" for 0.50 ₾ among bicycles).</summary>
    private bool IsCheapForKind(ShopKind kind, ShopItem best) =>
        best.PriceFor is PriceFor.Piece or PriceFor.NotSaid && pieces?.GetValueOrDefault(kind.Code) is { } middle && best.Price * CheapTimes < middle.Price;

    /// <summary>The most that one of the reasons of "Buy to resell" can give. The rules themselves are asked again when ideas are shown, so here nothing is left out that can be one.</summary>
    private (decimal Gel, decimal Pct, ResellReason Reason)? Gap(ShopRow row, ILookup<long, ShopPrice> periods)
    {
        if (row.Product.Condition != ShopCondition.New || ResellIdeas.Price(row) is not { } item)
            return null;
        var said = _ideas.Reasons(row, item, [.. periods[item.Id].OrderBy(p => p.FirstSeenAt).ThenBy(p => p.Id)]);
        var best = (said.AtOtherShop ? said.Reasons.Take(1) : said.Reasons).Select(r => (r.Code, Amount: Math.Min(r.AmountGel!.Value, said.Limit ?? decimal.MaxValue))).DefaultIfEmpty().MaxBy(r => r.Amount);
        return best.Amount > item.Price ? (best.Amount - item.Price, ShopVerdicts.Below(item.Price, best.Amount), best.Code) : null;
    }

    /// <summary>Second-hand from the boards stands in the same lists, but not flats and houses: a price for a square metre has other rules.</summary>
    /// <param name="everything">Also what did not change.</param>
    public async Task WriteListingsAsync(bool everything, CancellationToken ct)
    {
        if (everything)
            await db.Finds.Where(f => f.ListingId != null).ExecuteDeleteAsync(ct);
        else
            await db.Finds.Where(f => db.Listings.Any(l => l.Id == f.ListingId && (l.PriceGel == null || l.PriceGel <= 0))).ExecuteDeleteAsync(ct);
        var seenSince = TbilisiTime.StartOfDayUtc(Kept);
        while (true)
        {
            var ids = await db.Listings.Where(l => !NoHomes.Contains(l.Category) && l.PriceGel > 0 && l.LastSeen >= seenSince
                    && !db.Finds.Any(f => f.ListingId == l.Id && f.Price == l.PriceGel && f.Gone == (l.Status == ListingStatus.Removed) && f.SeenOn == DateOnly.FromDateTime(l.LastSeen.UtcDateTime.AddHours(TbilisiTime.Offset.Hours))))
                .OrderBy(l => l.Id).Select(l => l.Id).Take(ListingsAtOnce).ToListAsync(ct);
            if (ids.Count == 0)
                return;
            await using var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
            await db.Finds.Where(f => ids.Contains(f.ListingId!.Value)).ExecuteDeleteAsync(ct);
            await CopyAsync((await db.Listings.AsNoTracking().Where(l => ids.Contains(l.Id)).ToListAsync(ct)).ConvertAll(Of), ct);
            if (transaction is not null)
                await transaction.CommitAsync(ct);
        }
    }

    private static Find Of(Listing listing)
    {
        var kind = ShopKinds.Of(null, null, listing.Title, ShopKinds.Find(listing.CategoryCode)?.Code);
        var brand = listing.Attributes.Make ?? listing.Attributes.Brand ?? ShopBrands.Of(null, listing.Title, kind);
        return new()
        {
            ListingId = listing.Id, KindCode = kind.Code, Condition = ShopCondition.Ad, Brand = brand, Shops = [listing.SourceCode], Prices = 1, Rank = ShopVerdicts.RestRank,
            Price = listing.PriceGel!.Value, Gone = listing.Status == ListingStatus.Removed, SeenOn = TbilisiTime.DayOf(listing.LastSeen),
            Asked = listing.Currency is null or ShopMoney.Gel ? null : listing.Price, AskedIn = listing.Currency is null or ShopMoney.Gel ? null : listing.Currency,
            Facts = ShopFacts.Read(kind.Code, listing.Title, null, brand).Facts,
            Words = Vector(FindSql.Lexemes(ShopText.Join(ShopText.Words($"{listing.Title} {brand} {listing.Attributes.Model}").Concat(ShopKinds.SearchWords(kind)).Distinct()), [])),
        };
    }

    /// <summary>
    /// Npgsql 10 has no public way to make a tsvector of lexemes, only this parser. Each word is quoted (<see cref="FindSql.Quoted"/>), so the text has
    /// no syntax that could be read in another way.
    /// </summary>
#pragma warning disable CS0618
    private static NpgsqlTsVector Vector(string[] words) => NpgsqlTsVector.Parse(string.Join(' ', words.Select(FindSql.Quoted)));
#pragma warning restore CS0618

    /// <summary>Thousands of rows in one answer, and not one by one.</summary>
    private async Task CopyAsync(List<Find> rows, CancellationToken ct)
    {
        if (rows.Count == 0)
            return;
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var copy = await ((NpgsqlConnection)db.Database.GetDbConnection()).BeginBinaryImportAsync(
                "copy finds (product_id, listing_id, kind_code, condition, brand, shops, sizes, sizes_sure, for_whom, price, unit_price, unit, price_from, asked, asked_in, gone, offer_pct, prices, model_key, rank, rank_pct, cheap_for_kind, "
                + "seen_on, offer_until, facts, words, gap_gel, gap_pct, gap_reason) from stdin (format binary)", ct);
            async Task WriteAsync<T>(T? value, NpgsqlDbType type)
            {
                if (value is null)
                    await copy.WriteNullAsync(ct);
                else
                    await copy.WriteAsync(value, type, ct);
            }
            foreach (var row in rows)
            {
                await copy.StartRowAsync(ct);
                await WriteAsync(row.ProductId, NpgsqlDbType.Bigint);
                await WriteAsync(row.ListingId, NpgsqlDbType.Bigint);
                await WriteAsync(row.KindCode, NpgsqlDbType.Text);
                await WriteAsync(row.Condition.ToString(), NpgsqlDbType.Text);
                await WriteAsync(row.Brand, NpgsqlDbType.Text);
                await WriteAsync(row.Shops, NpgsqlDbType.Array | NpgsqlDbType.Text);
                await WriteAsync(row.Sizes, NpgsqlDbType.Array | NpgsqlDbType.Text);
                await WriteAsync(row.SizesSure, NpgsqlDbType.Boolean);
                await WriteAsync(row.ForWhom?.ToString(), NpgsqlDbType.Text);
                await WriteAsync(row.Price, NpgsqlDbType.Numeric);
                await WriteAsync(row.UnitPrice, NpgsqlDbType.Numeric);
                await WriteAsync(row.Unit, NpgsqlDbType.Text);
                await WriteAsync(row.PriceFrom, NpgsqlDbType.Boolean);
                await WriteAsync(row.Asked, NpgsqlDbType.Numeric);
                await WriteAsync(row.AskedIn, NpgsqlDbType.Text);
                await WriteAsync(row.Gone, NpgsqlDbType.Boolean);
                await WriteAsync(row.OfferPct, NpgsqlDbType.Numeric);
                await WriteAsync(row.Prices, NpgsqlDbType.Smallint);
                await WriteAsync(row.ModelKey, NpgsqlDbType.Text);
                await WriteAsync(row.Rank, NpgsqlDbType.Smallint);
                await WriteAsync(row.RankPct, NpgsqlDbType.Numeric);
                await WriteAsync(row.CheapForKind, NpgsqlDbType.Boolean);
                await WriteAsync(row.SeenOn, NpgsqlDbType.Date);
                await WriteAsync(row.OfferUntil, NpgsqlDbType.Date);
                await WriteAsync(JsonSerializer.Serialize(row.Facts, JsonDefaults.Storage), NpgsqlDbType.Jsonb);
                await WriteAsync(row.Words, NpgsqlDbType.TsVector);
                await WriteAsync(row.GapGel, NpgsqlDbType.Numeric);
                await WriteAsync(row.GapPct, NpgsqlDbType.Numeric);
                await WriteAsync(row.GapReason?.ToString(), NpgsqlDbType.Text);
            }
            await copy.CompleteAsync(ct);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
