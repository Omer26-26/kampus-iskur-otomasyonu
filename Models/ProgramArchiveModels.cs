using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

public static class ProgramArchiveKinds
{
    public const string Work = "Work";
    public const string Leave = "Leave";
    public const string Training = "Training";
    public static bool IsSupported(string? value) => value is Work or Leave or Training;
    public static string Label(string value) => value switch
    {
        Work => "Çalışma", Leave => "İzin", Training => "Eğitim", _ => value
    };
}

// Tarihsel kaynaklar hiçbir zaman güncel plan, izin, QR veya ödeme kayıtlarına yazılmaz.
public sealed class ProgramArchiveBatch
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required, MaxLength(200)] public string Faculty { get; set; } = ProgramRoles.ProgramFaculty;
    [Required, MaxLength(9)] public string AcademicPeriod { get; set; } = "";
    [Required, MaxLength(20)] public string Kind { get; set; } = ProgramArchiveKinds.Work;
    [Required, MaxLength(200)] public string SourceFileName { get; set; } = "";
    [Required, MaxLength(200)] public string SourceOwner { get; set; } = "";
    [Required, MaxLength(1000)] public string ColumnMeaning { get; set; } = "";
    [Required, MaxLength(1000)] public string ReliabilityNote { get; set; } = "";
    [Required, MaxLength(64)] public string FileSha256 { get; set; } = "";
    public int RowCount { get; set; }
    public Guid ImportedBy { get; set; }
    public DateTimeOffset UploadedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ImportedAt { get; set; } = DateTimeOffset.UtcNow;
    [Required, MaxLength(20)] public string Status { get; set; } = "Imported";
    public Guid? RevertedBy { get; set; }
    public DateTimeOffset? RevertedAt { get; set; }
    [MaxLength(1000)] public string RevertReason { get; set; } = "";
}

public sealed class ProgramArchiveEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BatchId { get; set; }
    public ProgramArchiveBatch Batch { get; set; } = null!;
    [Required, MaxLength(200)] public string Faculty { get; set; } = ProgramRoles.ProgramFaculty;
    [Required, MaxLength(9)] public string AcademicPeriod { get; set; } = "";
    [Required, MaxLength(20)] public string Kind { get; set; } = ProgramArchiveKinds.Work;
    public int SourceRow { get; set; }
    public DateOnly Date { get; set; }
    [Required, MaxLength(30)] public string StudentNo { get; set; } = "";
    [Required, MaxLength(11)] public string TcNo { get; set; } = "";
    [Required, MaxLength(200)] public string StudentName { get; set; } = "";
    [Required, MaxLength(150)] public string AcademicDepartment { get; set; } = "";
    [MaxLength(200)] public string WorkUnitName { get; set; } = "";
    [MaxLength(200)] public string UnitResponsibleName { get; set; } = "";
    [MaxLength(200)] public string ResponsibleStaffName { get; set; } = "";
    public int? PlannedMinutes { get; set; }
    public int? ActualMinutes { get; set; }
    [MaxLength(200)] public string SourceReference { get; set; } = "";
    public bool Active { get; set; } = true;
}

public sealed record ArchivePreviewRow(
    int SourceRow, DateOnly Date, string StudentNo, string TcNo, string StudentName,
    string AcademicDepartment, string WorkUnitName, string UnitResponsibleName,
    string ResponsibleStaffName, int? PlannedMinutes, int? ActualMinutes, string SourceReference);

public sealed record ArchiveRowError(int SourceRow, string Message);
public sealed record ArchiveSourcePreviewRow(int SourceRow, IReadOnlyList<string> Values);

public sealed class ArchiveManualEntryInput
{
    public string? Period { get; set; }
    public string? Kind { get; set; }
    public string? Date { get; set; }
    public string? StudentNo { get; set; }
    public string? TcNo { get; set; }
    public string? StudentName { get; set; }
    public string? AcademicDepartment { get; set; }
    public string? WorkUnitName { get; set; }
    public string? UnitResponsibleName { get; set; }
    public string? ResponsibleStaffName { get; set; }
    public string? PlannedMinutes { get; set; }
    public string? ActualMinutes { get; set; }
    public string? SourceReference { get; set; }
    public string? SourceOwner { get; set; }
    public string? ColumnMeaning { get; set; }
    public string? ReliabilityNote { get; set; }
}

public sealed record ArchiveEventView(
    DateOnly Date, string StudentNo, string TcNo, string StudentName,
    string AcademicDepartment, string WorkUnitName, string UnitResponsibleName,
    string ResponsibleStaffName, int? PlannedMinutes, int? ActualMinutes,
    string SourceReference);

public sealed class ArchivePreview
{
    public string AcademicPeriod { get; init; } = "";
    public string Kind { get; init; } = "";
    public string SourceFileName { get; init; } = "";
    public string SourceOwner { get; init; } = "";
    public string ColumnMeaning { get; init; } = "";
    public string ReliabilityNote { get; init; } = "";
    public string FileSha256 { get; init; } = "";
    public IReadOnlyList<ArchivePreviewRow> Rows { get; init; } = [];
    public IReadOnlyList<string> RawHeaders { get; init; } = [];
    public IReadOnlyList<ArchiveSourcePreviewRow> RawRows { get; init; } = [];
    public IReadOnlyList<ArchiveRowError> Errors { get; init; } = [];
    public string? ConfirmationToken { get; init; }
}

public sealed class ProgramArchivePageViewModel
{
    public string AcademicPeriod { get; init; } = "";
    public string Kind { get; init; } = ProgramArchiveKinds.Work;
    public bool CanManageArchive { get; init; }
    public ArchiveManualEntryInput? ManualEntry { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 100;
    public int TotalRows { get; init; }
    public ArchivePreview? Preview { get; init; }
    public IReadOnlyList<ProgramArchiveBatch> Batches { get; init; } = [];
    public IReadOnlyList<ArchiveEventView> Events { get; init; } = [];
}
