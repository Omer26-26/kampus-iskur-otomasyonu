namespace IskurOtomasyonu.Models;

public sealed class UnitHierarchyPage
{
    public string Role { get; init; } = "";
    public bool CanProvisionAccounts { get; init; }
    public string Period { get; init; } = "";
    public DateOnly Today { get; init; }
    public Guid? FilterDepartmentId { get; init; }
    public string FilterStatus { get; init; } = "active";
    public Guid? FilterCurrentUnitId { get; init; }
    public IReadOnlyList<ProgramWorkUnit> Units { get; init; } = [];
    public IReadOnlyList<ProgramDepartment> Departments { get; init; } = [];
    public IReadOnlyList<ProgramUnitStaffAssignment> StaffAssignments { get; init; } = [];
    public IReadOnlyList<ProgramStudentUnitAssignment> StudentAssignments { get; init; } = [];
    public IReadOnlyList<ProgramStudentStaffAssignment> PersonalAssignments { get; init; } = [];
    public IReadOnlyList<Participation> Participations { get; init; } = [];
    public IReadOnlyList<UnitHierarchyStaffOption> Staff { get; init; } = [];
}

public sealed record UnitHierarchyStaffOption(Guid Id, string Name, string Role, string Username);

public sealed class UnitHierarchyBulkPreview
{
    public string Period { get; init; } = "";
    public DateOnly From { get; init; }
    public ProgramWorkUnit? TargetUnit { get; init; }
    public IReadOnlyList<Participation> Participants { get; init; } = [];
    public IReadOnlyList<string> Errors { get; init; } = [];
    public int? Capacity { get; init; }
    public int ProjectedOccupancy { get; init; }
}
