namespace IskurOtomasyonu.Models;

public sealed class AccountingMatrixPage
{
    public int Year { get; init; }
    public int Month { get; init; }
    public int DayCount => DateTime.DaysInMonth(Year, Month);
    public Guid? VersionId { get; init; }
    public string? Error { get; init; }
    public IReadOnlyList<AccountingMatrixStudentRow> Rows { get; init; } = [];
    public IReadOnlyList<AccountingIssue> Issues { get; init; } = [];
    public bool CanLock { get; init; }
}

public sealed class AccountingMatrixStudentRow
{
    public string StudentName { get; init; } = "";
    public string StudentNo { get; init; } = "";
    public string Label => string.IsNullOrWhiteSpace(StudentNo)
        ? StudentName : $"{StudentName} ({StudentNo})";
    public IReadOnlyList<AccountingMatrixCell> Cells { get; init; } = [];
}

public sealed record AccountingMatrixCell(int Day, string Code);
