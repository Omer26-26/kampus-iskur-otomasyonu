namespace IskurOtomasyonu.Models;

public sealed class ProgramSignatureMonthPage
{
    public int Year { get; init; }
    public int Month { get; init; }
    public string Role { get; init; } = "";
    public IReadOnlyList<ProgramWorkUnit> Units { get; init; } = [];
    public ProgramWorkUnit? SelectedUnit { get; init; }
    public IReadOnlyList<ProgramSignatureMonthRow> Rows { get; init; } = [];
    public bool HasWholeMonthAuthority { get; init; }
    public string? ResponsibleName { get; init; }
}

public sealed record ProgramSignatureMonthRow(
    Guid ParticipationId,
    string StudentName,
    string StudentNo,
    string UnitName,
    DateOnly Date,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    decimal Hours,
    string Status);
