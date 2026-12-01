using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

// Placement source rows are retained separately from operational students.
public sealed class PlacementCohortBatch
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required, MaxLength(20)] public string Period { get; set; } = "";
    [Required, MaxLength(255)] public string SourceFileName { get; set; } = "";
    [Required, MaxLength(64)] public string FileSha256 { get; set; } = "";
    public Guid UploadedBy { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    public int RowCount { get; set; }
    public List<PlacementCohortRow> Rows { get; set; } = [];
}

public sealed class PlacementCohortRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BatchId { get; set; }
    public PlacementCohortBatch Batch { get; set; } = null!;
    public int SourceRow { get; set; }
    public int SourceNumber { get; set; }
    [Required, MaxLength(500)] public string FullName { get; set; } = "";
    [MaxLength(500)] public string Gender { get; set; } = "";
    [MaxLength(500)] public string SourcePlace { get; set; } = "";
    [MaxLength(500)] public string Department { get; set; } = "";
    [MaxLength(500)] public string ReviewNote { get; set; } = "";
    public bool Selected { get; set; }
    public DateTime? SelectedAt { get; set; }
    public Guid? SelectedBy { get; set; }
    public bool PilotFacultyConfirmed { get; set; }
    public DateTime? PilotFacultyConfirmedAt { get; set; }
    public Guid? PilotFacultyConfirmedBy { get; set; }
    [MaxLength(500)] public string PilotFacultyEvidence { get; set; } = "";
    // A manifest prepares hashed credentials on staging rows; no login account is created.
    [MaxLength(9)] public string? PilotLoginId { get; set; }
    [MaxLength(255)] public string? PilotPasswordHash { get; set; }
    public bool PilotActive { get; set; }
    public bool IsPilot { get; set; } = true;
    public DateTime? PilotActivatedAt { get; set; }
    public Guid? PilotActivatedBy { get; set; }
}
