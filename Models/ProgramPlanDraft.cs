using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

// An unpublished month is independent of the effective submitted plan.
public sealed class ProgramPlanDraft
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ParticipationId { get; set; }
    public Participation Participation { get; set; } = null!;
    public int Year { get; set; }
    public int Month { get; set; }
    public int Revision { get; set; } = 1;
    public int BasePlanVersion { get; set; }
    public string SnapshotJson { get; set; } = "";
    public Guid ChangedBy { get; set; }
    public DateTimeOffset ChangedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed record ProgramPlanDraftDay(DateOnly Date, string Slot,
    TimeOnly StartTime, TimeOnly EndTime);

public sealed record ProgramPlanDraftSnapshot(
    IReadOnlyList<ProgramPlanDraftDay> Days,
    IReadOnlyList<DateOnly> Exams,
    bool Declaration,
    string Explanation);
