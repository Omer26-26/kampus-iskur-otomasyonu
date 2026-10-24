namespace IskurOtomasyonu.Data;

public sealed class Department
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public ICollection<AppUser> Users { get; set; } = new List<AppUser>();
    public ICollection<StudentProfile> Students { get; set; } = new List<StudentProfile>();
}

public sealed class WorkUnit
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed class AppUser
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public Guid? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class StudentProfile
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public Guid DepartmentId { get; set; }
    public Department Department { get; set; } = null!;
    public string StudentNumber { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    // These columns remain empty until field encryption and data-retention rules are implemented.
    public byte[]? EncryptedNationalId { get; set; }
    public byte[]? EncryptedIban { get; set; }
    public ICollection<ProgramParticipation> Participations { get; set; } = new List<ProgramParticipation>();
}

public sealed class ProgramParticipation
{
    public Guid Id { get; set; }
    public Guid StudentProfileId { get; set; }
    public StudentProfile StudentProfile { get; set; } = null!;
    public string TermCode { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string Status { get; set; } = "Active";
    public Guid? WorkUnitId { get; set; }
    public WorkUnit? WorkUnit { get; set; }
    public ICollection<AdvisorAssignment> AdvisorAssignments { get; set; } = new List<AdvisorAssignment>();
    public ICollection<MonthlyWorkPlan> MonthlyPlans { get; set; } = new List<MonthlyWorkPlan>();
    public ICollection<LeaveRequest> LeaveRequests { get; set; } = new List<LeaveRequest>();
    public ICollection<LeaveBalanceMovement> LeaveMovements { get; set; } = new List<LeaveBalanceMovement>();
    public ICollection<StudentTask> Tasks { get; set; } = new List<StudentTask>();
}

public sealed class StudentTask
{
    public Guid Id { get; set; }
    public Guid ProgramParticipationId { get; set; }
    public ProgramParticipation ProgramParticipation { get; set; } = null!;
    public Guid AssignedByUserId { get; set; }
    public AppUser AssignedByUser { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateOnly DueDate { get; set; }
    public string Priority { get; set; } = "Normal";
    public string Status { get; set; } = "Assigned";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class AdvisorAssignment
{
    public Guid Id { get; set; }
    public Guid ProgramParticipationId { get; set; }
    public ProgramParticipation ProgramParticipation { get; set; } = null!;
    public Guid AdvisorUserId { get; set; }
    public AppUser AdvisorUser { get; set; } = null!;
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public Guid AssignedByUserId { get; set; }
    public AppUser AssignedByUser { get; set; } = null!;
}

public sealed class MonthlyWorkPlan
{
    public Guid Id { get; set; }
    public Guid ProgramParticipationId { get; set; }
    public ProgramParticipation ProgramParticipation { get; set; } = null!;
    public int Year { get; set; }
    public int Month { get; set; }
    public string Status { get; set; } = "Draft";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public AppUser? ApprovedByUser { get; set; }
    public ICollection<PlannedWorkDay> Days { get; set; } = new List<PlannedWorkDay>();
}

public sealed class PlannedWorkDay
{
    public Guid Id { get; set; }
    public Guid MonthlyWorkPlanId { get; set; }
    public MonthlyWorkPlan MonthlyWorkPlan { get; set; } = null!;
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string DayPart { get; set; } = "Full";
    public string? StudentNote { get; set; }
}

public sealed class ProgramSetting
{
    public Guid Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveUntil { get; set; }
}

public sealed class LeaveRequest
{
    public Guid Id { get; set; }
    public Guid ProgramParticipationId { get; set; }
    public ProgramParticipation ProgramParticipation { get; set; } = null!;
    public DateOnly Date { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public Guid? DecidedByUserId { get; set; }
    public AppUser? DecidedByUser { get; set; }
    public string? DecisionNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

// Pozitif açılış hakkı, negatif onaylı kullanım; bakiye bu hareketlerden türetilir.
public sealed class LeaveBalanceMovement
{
    public Guid Id { get; set; }
    public Guid ProgramParticipationId { get; set; }
    public ProgramParticipation ProgramParticipation { get; set; } = null!;
    public Guid? LeaveRequestId { get; set; }
    public LeaveRequest? LeaveRequest { get; set; }
    public int Days { get; set; }
    public string Kind { get; set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; set; }
    public Guid? ActorUserId { get; set; }
    public AppUser? ActorUser { get; set; }
}

public sealed class AuditEvent
{
    public Guid Id { get; set; }
    public Guid? ActorUserId { get; set; }
    public AppUser? ActorUser { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; set; }
    public string? Reason { get; set; }
}
