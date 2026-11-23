using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

// Every submitted or administratively changed plan keeps its former days in a snapshot.
public sealed class ProgramPlanRevision
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlanId { get; set; }
    public MonthlyPlan Plan { get; set; } = null!;
    public int Version { get; set; }
    [MaxLength(30)] public string Action { get; set; } = "Submitted";
    [MaxLength(30)] public string State { get; set; } = "Bekliyor";
    public string SnapshotJson { get; set; } = "";
    [MaxLength(2000)] public string Reason { get; set; } = "";
    public Guid ActorId { get; set; }
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
}

// Display only the decision note, never the historical plan snapshot.
public sealed record ProgramPlanReviewNote(Guid PlanId, int Version, string Reason,
    DateTimeOffset At);
