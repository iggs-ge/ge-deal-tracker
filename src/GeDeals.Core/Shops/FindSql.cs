using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using GeDeals.Core.Data;
using GeDeals.Core.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace GeDeals.Core.Shops;

/// <summary>
/// One question to the table finds (docs/PLAN_MARKET.md, section 6.2): its conditions as SQL, with everything that a person typed as a parameter.
/// </summary>
public sealed class FindSql
{
    private readonly List<NpgsqlParameter> _values = [];

    /// <summary>The name of the parameter.</summary>
    public string Add(object value)
    {
        _values.Add(new($"p{_values.Count}", value));
        return $"@p{_values.Count - 1}";
    }

    public static string And(IEnumerable<string?> conditions) => string.Join(" and ", conditions.OfType<string>().Select(c => $"({c})").DefaultIfEmpty("true"));

    public string AnyOf(string column, IEnumerable<string> values) => $"{column} = any({Add(values.ToArray())})";

    public string Overlaps(string column, IEnumerable<string> values) => $"{column} && {Add(values.ToArray())}";

    /// <summary>Its price counts today. An ad stands until its page is gone.</summary>
    public string Current(DateOnly today) =>
        $"not gone and (listing_id is not null or (seen_on >= {Add(today.AddDays(-ShopQueries.CurrentDays))} and (offer_until is null or offer_until >= {Add(today)})))";

    // ---- words ----

    /// <summary>The rule of <see cref="ShopText.Has"/>: every word, or one of its forms, begins a word. One letter alone begins too many.</summary>
    public string Words(IEnumerable<string> words) =>
        $"words @@ {Add(string.Join(" & ", words.Select(w => Quoted(ShopText.Forms(w)[^1]) + (w.Length > 1 ? ":*" : ""))))}::tsquery";

    /// <summary>One of the groups of words, each word exactly as it is.</summary>
    /// <param name="groups">Of each group one of the spellings of every word must be there.</param>
    public string Exactly(IEnumerable<IEnumerable<IEnumerable<string>>> groups) =>
        $"words @@ {Add(string.Join(" | ", groups.Select(g => "(" + string.Join(" & ", g.Select(w => "(" + string.Join(" | ", w.Select(Quoted)) + ")")) + ")")))}::tsquery";

    public string Link(string key) => $"words @@ {Add(Quoted(LinkWord(key)))}::tsquery";

    public static string Quoted(string word) => "'" + word.Replace("\\", "\\\\").Replace("'", "''") + "'";

    /// <summary>What the column words holds.</summary>
    /// <param name="searchText">Of <see cref="ShopText.Words"/>.</param>
    /// <param name="links">Keys of addresses, so that a pasted address finds its product.</param>
    public static string[] Lexemes(string searchText, IEnumerable<string> links) =>
        [.. searchText.Split(' ', StringSplitOptions.RemoveEmptyEntries).Concat(links.Select(LinkWord)).Distinct()];

    /// <summary>No word of a title begins so.</summary>
    private static string LinkWord(string key) => "#" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..20];

    // ---- asking ----

    /// <param name="sql">A text of this program with names of <see cref="Add"/>.</param>
    public async Task<List<T>> ReadAsync<T>(AppDbContext db, string sql, Func<NpgsqlDataReader, T> row, CancellationToken ct)
    {
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var command = new NpgsqlCommand(sql, (NpgsqlConnection)db.Database.GetDbConnection(), db.Database.CurrentTransaction?.GetDbTransaction() as NpgsqlTransaction);
            foreach (var value in _values.Where(v => sql.Contains("@" + v.ParameterName, StringComparison.Ordinal)))
                command.Parameters.Add(value.Clone());
            var result = new List<T>();
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                result.Add(row(reader));
            return result;
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    public async Task<long> CountAsync(AppDbContext db, string what, string where, CancellationToken ct, string with = "") =>
        (await ReadAsync(db, $"select {what} from finds{with} where {where}", r => r.IsDBNull(0) ? 0 : Convert.ToInt64(r.GetValue(0), CultureInfo.InvariantCulture), ct))[0];

    /// <summary>Shops and boards. Their lists of shops repeat, so these are counted once each.</summary>
    public async Task<int> SellersAsync(AppDbContext db, string where, CancellationToken ct) =>
        (await ReadAsync(db, $"select count(distinct s)::int from (select distinct shops from finds where {where}) x, unnest(x.shops) s", r => r.GetInt32(0), ct))[0];

    /// <summary>Up to so many: more is not counted.</summary>
    public async Task<int> CountUpToAsync(AppDbContext db, string where, int most, CancellationToken ct) =>
        (await ReadAsync(db, $"select count(*)::int from (select from finds where {where} limit {most}) x", r => r.GetInt32(0), ct))[0];

    /// <summary>Numbers of products.</summary>
    public Task<List<long>> ProductsAsync(AppDbContext db, string where, string order, int most, CancellationToken ct) =>
        ReadAsync(db, $"select product_id from finds where product_id is not null and ({where}) order by {order} limit {most}", r => r.GetInt64(0), ct);
}
