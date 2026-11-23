using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

public sealed class ProgramTraining
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required, MaxLength(200)] public string Faculty { get; set; } = "Teknoloji Fakültesi";
    public DateOnly Date { get; set; }
    [Required, MaxLength(150)] public string Title { get; set; } = "";
    [MaxLength(2000)] public string Announcement { get; set; } = "";
    public Guid CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

// Katılım yalnız yetkilinin doğrulamasıyla gerçekleşmiş sayılır.
public sealed class TrainingAttendance
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TrainingId { get; set; }
    public ProgramTraining Training { get; set; } = null!;
    public Guid ParticipationId { get; set; }
    public Participation Participation { get; set; } = null!;
    public Guid VerifiedBy { get; set; }
    public DateTimeOffset VerifiedAt { get; set; } = DateTimeOffset.UtcNow;
    [MaxLength(500)] public string Note { get; set; } = "";
}

// Mazeret, katılım doğrulamasından ayrıdır; bu kayıt belge onayı anlamına gelmez.
public sealed class TrainingExcuse
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TrainingId { get; set; }
    public ProgramTraining Training { get; set; } = null!;
    public Guid ParticipationId { get; set; }
    public Participation Participation { get; set; } = null!;
    [Required, MaxLength(1000)] public string Explanation { get; set; } = "";
    [MaxLength(64)] public string? StoredFileName { get; set; }
    [MaxLength(200)] public string? OriginalFileName { get; set; }
    public DateTimeOffset SubmittedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class TrainingPageViewModel
{
    public int Year { get; init; }
    public int Month { get; init; }
    public DateOnly? DraftDate { get; init; }
    public bool IsSecretary { get; init; }
    public IReadOnlyList<TrainingPageItem> Items { get; init; } = [];
    public ProgramTraining? SelectedTraining { get; init; }
    public IReadOnlyList<TrainingParticipantRow> Participants { get; init; } = [];
}

public sealed record TrainingPageItem(
    ProgramTraining Training,
    Guid? ParticipationId,
    bool CanSubmitExcuse,
    TrainingAttendance? Attendance,
    TrainingExcuse? Excuse);

public sealed record TrainingParticipantRow(
    Participation Participation,
    TrainingAttendance? Attendance,
    TrainingExcuse? Excuse);

// Only the fields needed to review an announcement date are exposed here.
public sealed record TrainingPreviewStudent(
    string StudentNo, string Name, bool HasApprovedWork, bool HasApprovedLeave);

public sealed class TrainingPreviewViewModel
{
    public required DateOnly Date { get; init; }
    public required int ActiveParticipantCount { get; init; }
    public required int ApprovedWorkCount { get; init; }
    public required int ApprovedLeaveCount { get; init; }
    public required int AffectedParticipantCount { get; init; }
    public required IReadOnlyList<TrainingPreviewStudent> Students { get; init; }
    public int UnlistedCount => Math.Max(0, AffectedParticipantCount - Students.Count);
}
