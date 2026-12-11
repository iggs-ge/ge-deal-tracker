namespace GeDeals.Core.Entities;

// The books (docs/PLAN_0.13.md, section 8): costs that are not tied to a purchase, and receipts as files. Purchases and sales stay in flips.

/// <summary>The kinds of a cost that is not tied to a thing. Stored in words.</summary>
public static class MoneyKinds
{
    public const string Transport = "transport", Fees = "fees", Ads = "ads", Packaging = "packaging", Phone = "phone", Other = "other";
    public static readonly string[] All = [Transport, Fees, Ads, Packaging, Phone, Other];
}

/// <summary>A cost of the owner that is not tied to one purchase, such as an ad or a taxi to the post. His own number, as he typed it.</summary>
public class MoneyEntry
{
    public int Id { get; set; }
    public DateOnly Day { get; set; }
    /// <summary>One of <see cref="MoneyKinds"/>.</summary>
    public required string Kind { get; set; }
    /// <summary>Above 0.</summary>
    public decimal AmountGel { get; set; }
    /// <summary>At most 80 characters, without a phone number.</summary>
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// A file of the owner's own papers, kept on this PC outside OneDrive and copied into the backups. The app never reads inside it, never shows it anywhere but
/// on its own row, and never sends it. Exactly one of <see cref="FlipId"/> and <see cref="EntryId"/> is set.
/// </summary>
public class Receipt
{
    public int Id { get; set; }
    public int? FlipId { get; set; }
    public int? EntryId { get; set; }
    /// <summary>The cleaned name it had: no folder, at most 100 characters. Only a label.</summary>
    public required string FileName { get; set; }
    /// <summary>application/pdf, image/jpeg or image/png, from its first bytes.</summary>
    public required string ContentType { get; set; }
    public int SizeBytes { get; set; }
    /// <summary>Of the content, in small hex letters: the backup copy is named by it.</summary>
    public required string Sha256 { get; set; }
    /// <summary>Under the receipts folder: "2027/0f3c….pdf". Never the name he gave.</summary>
    public required string StoredName { get; set; }
    public DateTimeOffset AddedAt { get; set; }
}
