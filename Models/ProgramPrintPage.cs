namespace IskurOtomasyonu.Models;

public sealed class ProgramPrintPage
{
    public required string Kind { get; init; }
    public required Participation Participation { get; init; }
    public required MonthlyPlan Plan { get; init; }
    public required string StudentName { get; init; }
    public required string Department { get; init; }
    public required string Unit { get; init; }
    public required string AdvisorName { get; init; }
    public required string ApprovedByName { get; init; }
    public required DateTimeOffset GeneratedAt { get; init; }
    public required IReadOnlyList<ProgramPrintDay> Days { get; init; }
    public bool IsTimesheet => Kind == "timesheet";
    public decimal PlannedHours => Days.Sum(day => day.PlannedHours);
    public decimal AttendedHours => Days.Sum(day => day.AttendedHours);
}

public sealed record ProgramPrintDay(
    DateOnly Date,
    TimeOnly? PlannedStart,
    TimeOnly? PlannedEnd,
    decimal PlannedHours,
    decimal AttendedHours,
    string Slot,
    bool HasClass,
    string Status,
    DateTimeOffset? EntryAt,
    DateTimeOffset? ExitAt);
