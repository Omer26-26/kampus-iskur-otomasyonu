using IskurOtomasyonu.Services;

namespace IskurOtomasyonu.Models;

public sealed class ProgramBulkLeaveForm
{
    public string Period { get; set; } = "";
    public string? Department { get; set; }
    public Guid? UnitId { get; set; }
    public string Status { get; set; } = "active";
    public string? Search { get; set; }
    public List<Guid> SelectedIds { get; set; } = [];
    public string Operation { get; set; } = "increase";
    public decimal? Amount { get; set; }
    public string Reason { get; set; } = "";
    public List<ProgramBulkLeaveExpected> Expected { get; set; } = [];
}

public sealed class ProgramBulkLeaveExpected
{
    public Guid ParticipationId { get; set; }
    public decimal TotalDays { get; set; }
}

public sealed class ProgramBulkLeavePage
{
    public ProgramBulkLeaveForm Form { get; init; } = new();
    public IReadOnlyList<string> Departments { get; init; } = [];
    public IReadOnlyList<ProgramBulkLeaveUnit> Units { get; init; } = [];
    public IReadOnlyList<ProgramBulkLeaveCandidate> Rows { get; init; } = [];
    public LeaveEntitlementBulkPreview? Preview { get; init; }
    public string? Error { get; init; }
    public string? Success { get; init; }
}

public sealed record ProgramBulkLeaveUnit(Guid Id, string Name);

public sealed record ProgramBulkLeaveCandidate(Guid ParticipationId, string StudentName,
    string StudentNo, string Department, string UnitName, Guid? UnitId,
    bool Active, decimal TotalDays, decimal AllocatedDays);
