using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

// An approved plan stays effective while its proposed replacement is reviewed.
public sealed class ProgramPlanChangeRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlanId { get; set; }
    public MonthlyPlan Plan { get; set; } = null!;
    public int BaseVersion { get; set; }
    public string SnapshotJson { get; set; } = "";
    [MaxLength(2000)] public string Reason { get; set; } = "";
    [MaxLength(20)] public string State { get; set; } = "Bekliyor";
    public Guid SubmittedBy { get; set; }
    public DateTimeOffset SubmittedAt { get; set; } = DateTimeOffset.UtcNow;
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    [MaxLength(2000)] public string ReviewNote { get; set; } = "";
}

public sealed record ProgramPlanChangeSnapshot(
    IReadOnlyList<ProgramPlanChangeDay> Days,
    IReadOnlyList<DateOnly> Exams,
    string Explanation);

public sealed record ProgramPlanChangeDay(
    DateOnly Date,
    string Slot,
    bool HasClass,
    decimal Hours,
    TimeOnly StartTime,
    TimeOnly EndTime);
