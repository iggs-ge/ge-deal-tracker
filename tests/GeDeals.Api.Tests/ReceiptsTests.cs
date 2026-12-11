using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using GeDeals.Api.Books;
using GeDeals.Api.Worker;
using GeDeals.Core.Config;
using GeDeals.Core.Dtos;
using GeDeals.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeDeals.Api.Tests;

/// <summary>
/// Receipts as files (docs/PLAN_0.13.md, sections 8.2 and 8.6, ReceiptsTests): only PDF, JPEG and PNG whose first bytes say so, at most 10 MB; stored under a
/// new name in a folder of the test, never the real one; opened only as an attachment; never deleted without a yes; copied into the backups by SHA-256.
/// </summary>
public class ReceiptsTests : IAsyncLifetime
{
    private static readonly byte[] Pdf = [.. "%PDF-1.7\n"u8, .. new byte[100]], Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3], Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 9, 9];
    private readonly ApiFactory _app = new();

    public Task InitializeAsync() => ((IAsyncLifetime)_app).InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)_app).DisposeAsync();

    private ReceiptStore Store => _app.Services.GetRequiredService<ReceiptStore>();

    private async Task<int> FlipAsync()
    {
        var flip = new Flip { Title = "Drill", Category = "general", BuyPriceGel = 400, BoughtAt = new(2026, 12, 1), CreatedAt = DateTimeOffset.UtcNow };
        await _app.SaveAsync(flip);
        return flip.Id;
    }

    private Task<HttpResponseMessage> UploadAsync(string owner, int id, string name, byte[] bytes)
    {
        var form = new MultipartFormDataContent { { new StringContent(id.ToString(System.Globalization.CultureInfo.InvariantCulture)), owner } };
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", name);
        return _app.CreateClient().PostAsync("/api/receipts", form);
    }

    private static async Task<ReceiptDto> ReadAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"{(int)response.StatusCode} {text}");
        return JsonSerializer.Deserialize<ReceiptDto>(text, JsonDefaults.Api)!;
    }

    [Fact]
    public void The_folders_of_the_tests_are_never_the_real_ones()
    {
        Assert.DoesNotContain(Path.Combine(ProjectPaths.Tools, "receipts"), Store.Folder, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(ProjectPaths.Tools, Store.Mirror, StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith(Path.GetTempPath(), Store.Folder, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("x.pdf", "png")] // a PNG renamed .pdf
    [InlineData("x.png", "pdf")]
    [InlineData("x.jpg", "png")]
    [InlineData("x.html", "pdf")]
    [InlineData("x", "pdf")]
    public async Task A_file_whose_first_bytes_do_not_match_its_type_is_refused(string name, string content)
    {
        var id = await FlipAsync();
        var response = await UploadAsync("flipId", id, name, content == "png" ? Png : Pdf);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var db = _app.Db();
        Assert.False(await db.Receipts.AnyAsync());
        Assert.False(Directory.Exists(Store.Folder) && Directory.EnumerateFiles(Store.Folder, "*", SearchOption.AllDirectories).Any());
    }

    [Fact]
    public async Task A_file_over_10_mb_is_refused_and_one_of_10_mb_is_kept()
    {
        var id = await FlipAsync();
        var big = new byte[ReceiptStore.MaxBytes + 1];
        Pdf.CopyTo(big, 0);
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync("flipId", id, "big.pdf", big)).StatusCode);
        Assert.Equal(ReceiptStore.MaxBytes, (await ReadAsync(await UploadAsync("flipId", id, "big.pdf", big[..ReceiptStore.MaxBytes]))).SizeBytes);
    }

    [Fact]
    public async Task A_name_with_a_path_is_stored_under_a_new_name_and_listed_by_its_last_part()
    {
        var id = await FlipAsync();
        var receipt = await ReadAsync(await UploadAsync("flipId", id, @"..\..\x.pdf", Pdf));
        Assert.Equal(("x.pdf", "application/pdf", id, (int?)null), (receipt.FileName, receipt.ContentType, receipt.FlipId, receipt.EntryId));
        await using var db = _app.Db();
        var row = await db.Receipts.SingleAsync();
        Assert.Matches(@"^2026/[0-9a-f]{32}\.pdf$", row.StoredName);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Pdf)), row.Sha256);
        var file = Path.Combine(Store.Folder, "2026", Path.GetFileName(row.StoredName));
        Assert.Equal(Pdf, await File.ReadAllBytesAsync(file));
        Assert.Single(Directory.EnumerateFiles(Store.Folder, "*", SearchOption.AllDirectories));
        Assert.Equal([receipt.Id], (await _app.GetAsync<List<ReceiptDto>>($"/receipts?flipId={id}")).Select(r => r.Id));
    }

    [Fact]
    public async Task A_receipt_opens_only_as_an_attachment_of_its_stored_type()
    {
        var id = await FlipAsync();
        var receipt = await ReadAsync(await UploadAsync("flipId", id, "photo.JPEG", Jpeg));
        Assert.Equal("image/jpeg", receipt.ContentType);
        var response = await _app.CreateClient().GetAsync($"/api/receipts/{receipt.Id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/jpeg", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal("nosniff", string.Join("", response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal(Jpeg, await response.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await _app.CreateClient().GetAsync("/api/receipts/999")).StatusCode);
    }

    [Fact]
    public async Task A_receipt_belongs_to_a_purchase_or_a_cost_that_exists()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync("flipId", 999, "x.pdf", Pdf)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync("entryId", 999, "x.pdf", Pdf)).StatusCode);
        var form = new MultipartFormDataContent { { new ByteArrayContent(Pdf), "file", "x.pdf" } };
        Assert.Equal(HttpStatusCode.BadRequest, (await _app.CreateClient().PostAsync("/api/receipts", form)).StatusCode);
    }

    [Fact]
    public async Task A_purchase_with_receipts_is_deleted_only_with_a_yes_and_then_its_files_go_too()
    {
        var id = await FlipAsync();
        await ReadAsync(await UploadAsync("flipId", id, "a.pdf", Pdf));
        await ReadAsync(await UploadAsync("flipId", id, "b.png", Png));

        var refused = await _app.SendAsync(HttpMethod.Delete, $"/flips/{id}");
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("\"receipts\":2", (await refused.Content.ReadAsStringAsync()).Replace(" ", ""));
        await using (var db = _app.Db())
            Assert.Equal(2, await db.Receipts.CountAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(HttpMethod.Delete, $"/flips/{id}?withReceipts=true")).StatusCode);
        await using (var db = _app.Db())
        {
            Assert.False(await db.Flips.AnyAsync());
            Assert.False(await db.Receipts.AnyAsync());
        }
        Assert.Empty(Directory.EnumerateFiles(Store.Folder, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task A_cost_with_a_receipt_is_deleted_only_with_a_yes_and_one_receipt_can_go_alone()
    {
        var entry = await _app.SendAsync<MoneyEntryDto>(HttpMethod.Post, "/books/entries", new MoneyEntryInputDto(new(2026, 12, 1), MoneyKinds.Ads, 20, null), HttpStatusCode.Created);
        var receipt = await ReadAsync(await UploadAsync("entryId", entry.Id, "ad.png", Png));
        Assert.Equal(receipt.Id, Assert.Single((await _app.GetAsync<BooksDto>("/books?year=2026")).Entries.Single().Receipts).Id);
        Assert.Equal(HttpStatusCode.Conflict, (await _app.SendAsync(HttpMethod.Delete, $"/books/entries/{entry.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(HttpMethod.Delete, $"/receipts/{receipt.Id}")).StatusCode);
        Assert.Empty(Directory.EnumerateFiles(Store.Folder, "*", SearchOption.AllDirectories));
        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(HttpMethod.Delete, $"/books/entries/{entry.Id}")).StatusCode);
    }

    [Fact]
    public async Task The_daily_backup_copies_each_receipt_by_its_sha256_and_the_restore_check_counts_a_missing_one()
    {
        var id = await FlipAsync();
        var receipt = await ReadAsync(await UploadAsync("flipId", id, "a.pdf", Pdf));
        await ReadAsync(await UploadAsync("flipId", id, "c.jpg", Jpeg));
        // The daily backup runs first thing each day: the receipts of the day before go into it.
        _app.Clock.Advance(TimeSpan.FromDays(1));
        while (await _app.Runner.RunNextAsync(default)) { }
        var copy = Path.Combine(Store.Mirror, Convert.ToHexStringLower(SHA256.HashData(Pdf)) + ".pdf");
        Assert.Equal(Pdf, await File.ReadAllBytesAsync(copy));

        // Deleting a receipt never deletes its copy in the backups.
        Assert.Equal(HttpStatusCode.NoContent, (await _app.SendAsync(HttpMethod.Delete, $"/receipts/{receipt.Id}")).StatusCode);
        Assert.True(File.Exists(copy));

        File.Delete(Path.Combine(Store.Mirror, Convert.ToHexStringLower(SHA256.HashData(Jpeg)) + ".jpg"));
        // Added after the daily backup: the next one copies it, so it is not missing yet.
        await ReadAsync(await UploadAsync("flipId", id, "b.png", Png));
        var check = await _app.Services.GetRequiredService<BackupChecker>().CheckAsync(default);
        Assert.False(check.Ok);
        Assert.Equal("1 receipt file missing.", check.Problem);
    }

    [Fact]
    public async Task A_receipt_added_after_the_daily_backup_does_not_fail_the_restore_check()
    {
        while (await _app.Runner.RunNextAsync(default)) { }
        await ReadAsync(await UploadAsync("flipId", await FlipAsync(), "a.pdf", Pdf));
        var check = await _app.Services.GetRequiredService<BackupChecker>().CheckAsync(default);
        Assert.True(check.Ok, check.Problem);
    }

    [Fact]
    public async Task The_second_copy_drive_gets_the_receipts_too()
    {
        var drive = Path.Combine(Path.GetTempPath(), "ge-deals-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(drive);
        try
        {
            _app.Disks.List.Add(new DriveDto(drive, "USB", 1L << 40, true));
            var settings = await _app.GetAsync<GeDeals.Core.Model.AppSettings>("/settings");
            await _app.SendAsync<GeDeals.Core.Model.AppSettings>(HttpMethod.Put, "/settings", settings with { BackupCopyFolder = drive });
            await ReadAsync(await UploadAsync("flipId", await FlipAsync(), "a.pdf", Pdf));
            while (await _app.Runner.RunNextAsync(default)) { }
            var backup = _app.Services.GetRequiredService<Backup>();
            Assert.True(File.Exists(Path.Combine(backup.CopyFolder(drive), "receipts", Convert.ToHexStringLower(SHA256.HashData(Pdf)) + ".pdf")));
        }
        finally
        {
            Directory.Delete(drive, true);
        }
    }
}
