using GeDeals.Api.Books;
using GeDeals.Core.Books;
using GeDeals.Core.Catalog;
using GeDeals.Core.Config;
using GeDeals.Core.Data;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using GeDeals.Core.Model;
using GeDeals.Valuation.Books;
using Microsoft.EntityFrameworkCore;

namespace GeDeals.Api.Endpoints;

/// <summary>
/// The books (docs/PLAN_0.13.md, section 8): purchases, sales and other costs by month and year, receipts as files, the CSV of a year and the limits note.
/// His own numbers as he typed them; "Result", never "profit"; we are not tax advisers.
/// </summary>
internal static class BooksEndpoints
{
    private const int MaxNote = 80, FirstYear = 2000;

    public static void MapBooks(this RouteGroupBuilder api)
    {
        api.MapGet("/books", async (int? year, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var today = TbilisiTime.Today(clock);
            var chosen = year ?? today.Year;
            if (!Valid(chosen, today))
                return Results.NotFound();
            var (flips, entries) = await LoadAsync(db, ct);
            var months = BookMath.Months(flips, entries, chosen);
            var heldOn = HeldOn(chosen, today);
            var (pieces, cost) = BookMath.Held(flips, heldOn);
            var receipts = await db.Receipts.AsNoTracking().Where(r => r.EntryId != null).ToListAsync(ct);
            return Results.Ok(new BooksDto(
                chosen, BookMath.Years(flips, entries, today), !flips.Any(f => !f.Planned) && entries.Count == 0, BookMath.Total(months, flips, chosen), months, pieces, cost, heldOn,
                [.. entries.Where(e => e.Day.Year == chosen).OrderByDescending(e => e.Day).ThenByDescending(e => e.Id).Select(e => ToDto(e, receipts))],
                (await db.AppSettingsAsync(ct)).Books.Status));
        });

        api.MapGet("/books/{year:int}", async (int year, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var today = TbilisiTime.Today(clock);
            if (!Valid(year, today))
                return Results.NotFound();
            var (flips, entries) = await LoadAsync(db, ct);
            var months = BookMath.Months(flips, entries, year);
            var heldOn = HeldOn(year, today);
            var (pieces, cost) = BookMath.Held(flips, heldOn);
            var bought = flips.Where(f => !f.Planned && f.BoughtAt.Year == year).Select(f => f.Id).ToList();
            var entryIds = entries.Where(e => e.Day.Year == year).Select(e => e.Id).ToList();
            var receipts = await db.Receipts.AsNoTracking().Where(r => (r.FlipId != null && bought.Contains(r.FlipId.Value)) || (r.EntryId != null && entryIds.Contains(r.EntryId.Value)))
                .Select(r => r.FlipId).ToListAsync(ct);
            return Results.Ok(new BooksYearDto(
                year, months.Count == 0, BookMath.Total(months, flips, year), months, BookMath.ByKind(flips, year, CategoryName), BookMath.ByWhere(flips, year),
                pieces, cost, heldOn, bought.Count, bought.Count(id => !receipts.Contains(id)), receipts.Count, year + 3, BookLimits.Dto(SellerRules.Get("G15"), today)));
        });

        api.MapGet("/books/{year:int}.csv", async (int year, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            if (!Valid(year, TbilisiTime.Today(clock)))
                return Results.NotFound();
            var (flips, entries) = await LoadAsync(db, ct);
            var receipts = await db.Receipts.AsNoTracking().ToListAsync(ct);
            return Results.File(BookCsv.Write(flips, entries, receipts, year, CategoryName), "text/csv; charset=utf-8", $"books-{year}.csv");
        });

        api.MapGet("/books/limits", async (AppDbContext db, TimeProvider clock, CancellationToken ct) => await LimitsAsync(db, clock, ct));

        api.MapPut("/books/status", async (BooksStatusInputDto input, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var row = await db.Settings.SingleAsync(ct);
            row.Data = row.Data with { Books = row.Data.Books with { Status = input.Status } };
            await db.SaveChangesAsync(ct);
            return await LimitsAsync(db, clock, ct);
        });

        api.MapGet("/books/entries", async (int? year, AppDbContext db, CancellationToken ct) =>
        {
            var entries = await db.MoneyEntries.AsNoTracking().Where(e => year == null || (e.Day >= new DateOnly(year.Value, 1, 1) && e.Day <= new DateOnly(year.Value, 12, 31)))
                .OrderByDescending(e => e.Day).ThenByDescending(e => e.Id).ToListAsync(ct);
            var receipts = await db.Receipts.AsNoTracking().Where(r => r.EntryId != null).ToListAsync(ct);
            return entries.Select(e => ToDto(e, receipts)).ToList();
        });

        api.MapPost("/books/entries", async (MoneyEntryInputDto input, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var check = Check(input, TbilisiTime.Today(clock));
            if (check.Failed)
                return check.Problem();
            var entry = new MoneyEntry { Kind = "", CreatedAt = clock.GetUtcNow() };
            Apply(entry, input);
            db.MoneyEntries.Add(entry);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/books/entries/{entry.Id}", ToDto(entry, []));
        });

        api.MapPut("/books/entries/{id:int}", async (int id, MoneyEntryInputDto input, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            if (await db.MoneyEntries.SingleOrDefaultAsync(e => e.Id == id, ct) is not { } entry)
                return Results.NotFound();
            var check = Check(input, TbilisiTime.Today(clock));
            if (check.Failed)
                return check.Problem();
            Apply(entry, input);
            await db.SaveChangesAsync(ct);
            return Results.Ok(ToDto(entry, await db.Receipts.AsNoTracking().Where(r => r.EntryId == id).ToListAsync(ct)));
        });

        api.MapDelete("/books/entries/{id:int}", async (int id, bool? withReceipts, AppDbContext db, ReceiptStore store, CancellationToken ct) =>
        {
            if (!await db.MoneyEntries.AnyAsync(e => e.Id == id, ct))
                return Results.NotFound();
            return await DeleteWithReceiptsAsync(db, store, db.Receipts.Where(r => r.EntryId == id), withReceipts == true,
                () => db.MoneyEntries.Where(e => e.Id == id).ExecuteDeleteAsync(ct), ct);
        });

        api.MapGet("/receipts", async (int? flipId, int? entryId, AppDbContext db, CancellationToken ct) =>
            (await db.Receipts.AsNoTracking().Where(r => (flipId == null || r.FlipId == flipId) && (entryId == null || r.EntryId == entryId)).OrderBy(r => r.Id).ToListAsync(ct))
                .Select(ToDto).ToList());

        api.MapPost("/receipts", AddReceiptAsync);

        api.MapGet("/receipts/{id:int}", async (int id, HttpResponse response, AppDbContext db, ReceiptStore store, CancellationToken ct) =>
        {
            if (await db.Receipts.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct) is not { } receipt || !File.Exists(store.PathOf(receipt.StoredName)))
                return Results.NotFound();
            // Never inline: a file is opened by the program of the PC, not by the page.
            response.Headers.XContentTypeOptions = "nosniff";
            return Results.File(store.PathOf(receipt.StoredName), receipt.ContentType, receipt.FileName);
        });

        api.MapDelete("/receipts/{id:int}", async (int id, AppDbContext db, ReceiptStore store, CancellationToken ct) =>
        {
            if (await db.Receipts.SingleOrDefaultAsync(r => r.Id == id, ct) is not { } receipt)
                return Results.NotFound();
            db.Receipts.Remove(receipt);
            await db.SaveChangesAsync(ct);
            store.Delete(receipt);
            return Results.NoContent();
        });
    }

    /// <summary>
    /// A purchase or a cost with receipts is deleted only when the owner said yes to deleting them too (409 with their count otherwise). Rows first, in one
    /// transaction with the owner; then the files, so a file is never without its row for long.
    /// </summary>
    public static async Task<IResult> DeleteWithReceiptsAsync(AppDbContext db, ReceiptStore store, IQueryable<Receipt> receipts, bool confirmed, Func<Task<int>> deleteOwner, CancellationToken ct)
    {
        var files = await receipts.AsNoTracking().ToListAsync(ct);
        if (files.Count > 0 && !confirmed)
            return Results.Problem($"It has {files.Count} receipts. Delete them too?", statusCode: StatusCodes.Status409Conflict,
                extensions: new Dictionary<string, object?> { ["code"] = "receipts", ["receipts"] = files.Count });
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            await receipts.ExecuteDeleteAsync(ct);
            await deleteOwner();
            await transaction.CommitAsync(ct);
        }
        foreach (var file in files)
            store.Delete(file);
        return Results.NoContent();
    }

    private static async Task<IResult> AddReceiptAsync(HttpRequest request, AppDbContext db, ReceiptStore store, TimeProvider clock, CancellationToken ct)
    {
        if (!request.HasFormContentType)
            return Validation.Refused("form", "Send the file as a form.", StatusCodes.Status400BadRequest);
        var form = await request.ReadFormAsync(ct);
        var check = new Validation();
        int? flipId = int.TryParse(form["flipId"], out var f) ? f : null, entryId = int.TryParse(form["entryId"], out var e) ? e : null;
        check.Check(flipId is null != entryId is null, "owner", "A receipt belongs to one purchase or one cost.");
        var file = form.Files.GetFile("file");
        if (!check.Check(file is not null, "file", "Choose a file.") || check.Failed)
            return check.Problem();
        int? year = flipId is { } fid ? await db.Flips.Where(x => x.Id == fid).Select(x => (int?)x.BoughtAt.Year).SingleOrDefaultAsync(ct)
            : await db.MoneyEntries.Where(x => x.Id == entryId).Select(x => (int?)x.Day.Year).SingleOrDefaultAsync(ct);
        check.Check(year is not null, "owner", "This purchase or cost does not exist.");
        check.Check(file!.Length is > 0 and <= ReceiptStore.MaxBytes, "file", "Choose a file of at most 10 MB.");
        if (check.Failed)
            return check.Problem();

        var content = new byte[file.Length];
        await using (var stream = file.OpenReadStream())
            await stream.ReadExactlyAsync(content, ct);
        if (ReceiptStore.TypeOf(file.FileName, content) is not { } type)
            return Refuse("file", "Choose a PDF, JPG or PNG file.");
        var total = await db.Receipts.SumAsync(r => (long)r.SizeBytes, ct);
        if (total + content.Length > ReceiptStore.MaxTotalBytes)
            return Refuse("file", "Receipts are full: 2 GB in all. Remove some first.");

        var (stored, sha) = await store.SaveAsync(content, type.Ending, year!.Value, ct);
        var receipt = new Receipt
        {
            FlipId = flipId, EntryId = entryId, FileName = ReceiptStore.CleanName(file.FileName), ContentType = type.ContentType, SizeBytes = content.Length,
            Sha256 = sha, StoredName = stored, AddedAt = clock.GetUtcNow(),
        };
        db.Receipts.Add(receipt);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            store.Delete(receipt); // no file without its row
            throw;
        }
        return Results.Created($"/api/receipts/{receipt.Id}", ToDto(receipt));
    }

    private static IResult Refuse(string field, string message)
    {
        var check = new Validation();
        check.Check(false, field, message);
        return check.Problem();
    }

    private static async Task<LimitsDto> LimitsAsync(AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var flips = await db.Flips.AsNoTracking().Where(f => !f.Planned).ToListAsync(ct);
        return BookLimits.For(flips, (await db.AppSettingsAsync(ct)).Books.Status, TbilisiTime.Today(clock));
    }

    private static async Task<(List<Flip> Flips, List<MoneyEntry> Entries)> LoadAsync(AppDbContext db, CancellationToken ct) =>
        (await db.Flips.AsNoTracking().Where(f => !f.Planned).ToListAsync(ct), await db.MoneyEntries.AsNoTracking().ToListAsync(ct));

    private static bool Valid(int year, DateOnly today) => year >= FirstYear && year <= today.Year;

    /// <summary>Today for this year, else the last day of the year.</summary>
    private static DateOnly HeldOn(int year, DateOnly today) => year == today.Year ? today : new DateOnly(year, 12, 31);

    private static string CategoryName(string code) => CategoryCatalog.Find(code)?.Label ?? code;

    private static Validation Check(MoneyEntryInputDto input, DateOnly today)
    {
        var check = new Validation();
        check.Check(input.Day.Year >= FirstYear && input.Day <= today, "day", "Enter a day until today.");
        check.Check(MoneyKinds.All.Contains(input.Kind), "kind", "Choose a kind from the list.");
        check.Check(input.AmountGel > 0 && input.AmountGel < 10_000_000_000 && decimal.Round(input.AmountGel, 2) == input.AmountGel, "amountGel", "Enter an amount above 0, with at most 2 decimals.");
        if (check.Check(input.Note is null || input.Note.Trim().Length <= MaxNote, "note", $"Use up to {MaxNote} characters."))
            check.Check(input.Note is null || (!PhoneNumbers.IsIn(input.Note) && !input.Note.Contains('\0')), "note", "Leave out phone numbers.");
        return check;
    }

    private static void Apply(MoneyEntry entry, MoneyEntryInputDto input)
    {
        (entry.Day, entry.Kind, entry.AmountGel) = (input.Day, input.Kind, input.AmountGel);
        entry.Note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
    }

    private static MoneyEntryDto ToDto(MoneyEntry entry, IReadOnlyCollection<Receipt> receipts) =>
        new(entry.Id, entry.Day, entry.Kind, entry.AmountGel, entry.Note, [.. receipts.Where(r => r.EntryId == entry.Id).OrderBy(r => r.Id).Select(ToDto)]);

    public static ReceiptDto ToDto(Receipt receipt) => new(receipt.Id, receipt.FlipId, receipt.EntryId, receipt.FileName, receipt.ContentType, receipt.SizeBytes, receipt.AddedAt);
}
