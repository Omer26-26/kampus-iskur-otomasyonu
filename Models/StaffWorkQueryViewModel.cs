namespace IskurOtomasyonu.Models;

public sealed record StaffWorkShiftRow(Guid StudentId, string StudentName, string StudentNumber,
    string Department, string WorkUnit, string Advisor, TimeOnly StartTime, TimeOnly EndTime,
    string PlanStatus)
{
    public decimal Hours => (decimal)(EndTime - StartTime).TotalHours;
}

public sealed class StaffWorkQueryViewModel
{
    public DateOnly Date { get; init; }
    public Guid? DepartmentId { get; init; }
    public Guid? WorkUnitId { get; init; }
    public string? PlanStatus { get; init; }
    public string? Search { get; init; }
    public IReadOnlyList<FilterOption> Departments { get; init; } = [];
    public IReadOnlyList<FilterOption> WorkUnits { get; init; } = [];
    public IReadOnlyList<StaffWorkShiftRow> Shifts { get; init; } = [];
    public int StudentCount => Shifts.Select(x => x.StudentId).Distinct().Count();
    public decimal TotalHours => Shifts.Sum(x => x.Hours);
    public int UnitCount => Shifts.Select(x => x.WorkUnit).Distinct().Count();
}
