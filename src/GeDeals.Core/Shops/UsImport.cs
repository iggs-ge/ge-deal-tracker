using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Core.Shops;

/// <summary>
/// Adds the hosts of the owner's file to us_shops as candidates (docs/PLAN_0.14.md, sections 6.1 and 6.2). Only host names are kept; nothing is asked of
/// any shop here. The check step asks them later, one at a time, in the order of the file.
/// </summary>
public static class UsImport
{
    private const int Batch = 5000;

    public static async Task<UsImportResultDto> AddAsync(AppDbContext db, TextReader file, string fileName, bool shopifyOnly, DateTimeOffset now, CancellationToken ct)
    {
        var (hosts, noHost, tooMany) = UsList.Read(file);
        var known = (await db.UsShops.AsNoTracking().Select(s => s.Host).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);
        var (kept, dropped) = UsList.Filter(hosts, known);
        // The file's own name, without a folder: a path could carry the Windows user name.
        var list = Path.GetFileName(fileName.Replace('\\', '/'));
        list = list.Length is 0 ? "file" : list.Length > 100 ? list[..100] : list;
        // After every host already on the list: a second file waits behind the first.
        var after = await db.UsShops.MaxAsync(s => s.Rank, ct) ?? 0;
        for (var i = 0; i < kept.Count; i += Batch)
        {
            db.UsShops.AddRange(kept.Skip(i).Take(Batch).Select((host, j) => new UsShop
            {
                Host = host, State = UsShopState.Waiting, Rank = after + i + j + 1, FromList = list, AddedAt = now, DnsCheck = shopifyOnly,
            }));
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
        }
        return new UsImportResultDto(kept.Count, noHost, Count(UsDrop.Duplicate), Count(UsDrop.Known), Count(UsDrop.NeverRead), Count(UsDrop.NotUs), Count(UsDrop.MyShopify),
            tooMany, shopifyOnly);

        int Count(UsDrop why) => dropped.GetValueOrDefault(why);
    }
}
