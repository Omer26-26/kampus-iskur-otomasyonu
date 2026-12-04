namespace IskurOtomasyonu.Models;

public sealed class ProgramUnitAssignmentPage
{
    public IReadOnlyList<ProgramUnitAssignmentStudent> Students { get; init; } = [];
    public IReadOnlyList<ProgramUnitAssignmentUnit> Units { get; init; } = [];
    public ProgramUnitAssignmentForm Form { get; init; } = new();
    public string? Error { get; init; }
    public string? Success { get; init; }
}

public sealed record ProgramUnitAssignmentStudent(Guid ParticipationId, string Name,
    string StudentNo, string Department, Guid? CurrentUnitId, string? CurrentUnitName);

public sealed record ProgramUnitAssignmentUnit(Guid Id, string Name, string? ResponsibleName,
    int StudentCount, int? Capacity, int? RemainingCapacity);

public sealed class ProgramUnitAssignmentForm
{
    public Guid[] SelectedIds { get; set; } = [];
    public Guid? UnitId { get; set; }
    public string? Reason { get; set; }
}
