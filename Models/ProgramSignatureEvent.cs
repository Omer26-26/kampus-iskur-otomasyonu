using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

// Recorded observation of a handwritten signature on the dated paper sheet.
// It is evidence only; ProgramAttendance remains the authorized final decision.
public sealed class ProgramSignatureEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlannedDayId { get; set; }
    public PlannedDay PlannedDay { get; set; } = null!;
    public Guid UnitId { get; set; }
    public ProgramWorkUnit Unit { get; set; } = null!;
    [Required, MaxLength(10)] public string Kind { get; set; } = "Entry";
    public DateTimeOffset SignedAt { get; set; }
    public DateTimeOffset RecordedAt { get; set; } = DateTimeOffset.UtcNow;
    public Guid RecordedBy { get; set; }
    [Required, MaxLength(100)] public string SheetReference { get; set; } = "";
    [MaxLength(500)] public string Note { get; set; } = "";
}

public sealed class ProgramSignaturePage
{
    public DateOnly Date { get; init; }
    public Guid? SelectedUnitId { get; init; }
    public string Role { get; init; } = "";
    public IReadOnlyList<ProgramWorkUnit> Units { get; init; } = [];
    public IReadOnlyList<ProgramSignatureDayRow> Rows { get; init; } = [];
}

public sealed record ProgramSignatureDayRow(
    PlannedDay Day,
    Participation Participation,
    ProgramSignatureEvent? Entry,
    ProgramSignatureEvent? Exit,
    ProgramAttendance? Attendance);
