namespace GeDeals.Core.Entities;

/// <summary>
/// How complete and fresh one site was on one day (docs/PLAN_0.10.md, section 8.5). Written once a day from 06:00 in Tbilisi, after the night round, for every
/// site. Counts of its current goods, unless the name says otherwise.
/// </summary>
public class SourceDay
{
    public required string SourceCode { get; set; }
    public DateOnly Day { get; set; }
    /// <summary>When the row was written.</summary>
    public DateTimeOffset At { get; set; }
    public int Goods { get; set; }
    /// <summary>All goods that were ever read there, gone ones too. New goods since the day before are the growth of this number.</summary>
    public int AllGoods { get; set; }
    /// <summary>Seen in the 2 days before <see cref="At"/>. Kept as in 0.10, so that the rows stay comparable; the share shown is <see cref="Seen7d"/>.</summary>
    public int Seen2d { get; set; }
    /// <summary>
    /// Seen in the 7 days before <see cref="At"/>: a price is current for 7 days, and every round ends within 6 (docs/research/reading-check-2026-12-08.md).
    /// Null: a row of before 0.13 that cannot be told. Abroad: the offers that may be shown, as <see cref="Seen2d"/>.
    /// </summary>
    public int? Seen7d { get; set; }
    public int UnknownStock { get; set; }
    /// <summary>Of all goods, as "not recognised" on the page Sites.</summary>
    public int NotRecognised { get; set; }
    /// <summary>Runs that failed or were refused in the 24 hours before <see cref="At"/>.</summary>
    public int FailedRuns { get; set; }
    /// <summary>Pages read on the day before.</summary>
    public int Pages { get; set; }
}

public enum BackupCheckKind { Restore, Copy }

/// <summary>A checked restore of a daily backup, or a second copy of it on another drive (docs/PLAN_0.10.md, section 8.3).</summary>
public class BackupCheck
{
    public int Id { get; set; }
    public BackupCheckKind Kind { get; set; }
    public DateTimeOffset At { get; set; }
    /// <summary>Restore: the name of the dump, without its folder. Copy: the whole path of the copy, so that the drive is known.</summary>
    public required string File { get; set; }
    public bool Ok { get; set; }
    /// <summary>Restore: the rows of each counted table in the restored copy.</summary>
    public Dictionary<string, long> Counts { get; set; } = [];
    /// <summary>What went wrong, or why it was not checked, in words for the owner.</summary>
    public string? Problem { get; set; }
}
