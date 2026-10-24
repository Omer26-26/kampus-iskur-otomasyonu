using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

public sealed class TaskCreateInput
{
    [Required]
    public Guid StudentProfileId { get; set; }

    [Required, StringLength(120, MinimumLength = 5)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(1500, MinimumLength = 10)]
    public string Description { get; set; } = string.Empty;

    public DateOnly DueDate { get; set; }
    public string Priority { get; set; } = "Normal";
}

public sealed record TaskStudentOption(Guid Id, string Name, string Number, string Department, string WorkUnit);

public sealed record StudentTaskRow(Guid Id, Guid StudentProfileId, string StudentName, string StudentNumber,
    string WorkUnit, string AssignedBy, string Title, string Description, DateOnly DueDate,
    string Priority, string Status, DateTimeOffset CreatedAt, DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt);

public sealed class StaffTaskPageViewModel
{
    public TaskCreateInput NewTask { get; set; } = new();
    public IReadOnlyList<TaskStudentOption> Students { get; set; } = [];
    public IReadOnlyList<StudentTaskRow> Tasks { get; set; } = [];
}

public sealed class StudentTaskPageViewModel
{
    public IReadOnlyList<StudentTaskRow> Tasks { get; set; } = [];
}
