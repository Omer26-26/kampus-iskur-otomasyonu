namespace IskurOtomasyonu.Models;

public sealed class ProgramArchiveYearPage
{
    public int SelectedYear { get; init; }
    public IReadOnlyList<int> AvailableYears { get; init; } = [];
    public IReadOnlyList<ProgramArchivePersonRow> People { get; init; } = [];
    public int TotalWorkedDays => People.Sum(person => person.WorkedDayCount);
    public int TotalLeaveDays => People.Sum(person => person.LeaveDayCount);
    public int TotalSignatureRecords => People.Sum(person => person.SignatureCount);
}

public sealed class ProgramArchivePersonRow
{
    public string StudentNo { get; init; } = "";
    public string Name { get; init; } = "";
    public string Department { get; init; } = "";
    public IReadOnlyList<ArchiveDatedRecord> WorkedDates { get; init; } = [];
    public IReadOnlyList<ArchiveDatedRecord> LeaveDates { get; init; } = [];
    public IReadOnlyList<ArchiveSignatureRecord> Signatures { get; init; } = [];
    public int WorkedDayCount => WorkedDates.Count;
    public int LeaveDayCount => LeaveDates.Count;
    public int SignatureCount => Signatures.Count;
    public int RemainingDays => 140 - WorkedDayCount;
}

public sealed record ArchiveDatedRecord(DateOnly Date, string Source, string Reference);

// These are recorded entry/exit observations, not downloadable signed sheets.
public sealed record ArchiveSignatureRecord(
    DateOnly Date, string Kind, DateTimeOffset? SignedAt, string SheetReference);
