using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

// Intake rows store registration information until student identity is complete.
public sealed class StudentRegistrationBatch
{
    public const string ManualSource = "Manuel kayıt";
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required, MaxLength(200)] public string Faculty { get; set; } = "";
    [Required, MaxLength(255)] public string SourceFileName { get; set; } = "";
    [Required, MaxLength(64)] public string FileSha256 { get; set; } = "";
    public Guid UploadedBy { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    public int RowCount { get; set; }
    public List<StudentRegistrationRow> Rows { get; set; } = [];
}

public sealed class StudentRegistrationRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BatchId { get; set; }
    public StudentRegistrationBatch Batch { get; set; } = null!;
    public int SourceRow { get; set; }
    [Required, MaxLength(200)] public string FullName { get; set; } = "";
    [Required, MaxLength(11)] public string TcNo { get; set; } = "";
    [Required, MaxLength(150)] public string Department { get; set; } = "";
    [Required, MaxLength(30)] public string Phone { get; set; } = "";
    public bool IsReserve { get; set; }
    public DateOnly Start { get; set; }
    [Required, MaxLength(26)] public string Iban { get; set; } = "";
    // Pending and Inactive hold the key of a unique intake record.
    [Required, MaxLength(30)] public string State { get; set; } = "Pending";
    [MaxLength(50)] public string? ActiveKey { get; set; }
    public Guid? StudentId { get; set; }
    public ProgramStudent? Student { get; set; }
}

public sealed record StudentRegistrationRowStatus(string State, Guid? StudentId, string Message)
{
    public static string Label(string state) => state switch
    {
        "ExistingStudent" => "Sistemde mevcut",
        "AlreadyPending" => "Önceden kaydedildi",
        "Active" => "Aktif",
        "Inactive" => "Pasif",
        _ => "Kimlik tamamlanacak"
    };
}

public sealed class StudentRegistrationManualInput
{
    public static IReadOnlyList<string> Departments { get; } =
    [
        "Bilgisayar Mühendisliği",
        "Elektrik Elektronik Mühendisliği",
        "Makine Mühendisliği",
        "Mekatronik Mühendisliği",
        "Malzeme ve Metalurji Mühendisliği"
    ];

    public string? FullName { get; set; }
    public string? TcNo { get; set; }
    public string? StudentNo { get; set; }
    public string? Department { get; set; }
    public string? Participation { get; set; } = "Asil";
    public DateOnly? Start { get; set; }
}

public sealed record StudentRegistrationPreviewLine(
    IskurOtomasyonu.Services.StudentRegistrationImportRow Source,
    StudentRegistrationRowStatus Status);

public sealed record StudentRegistrationPreviewPage(
    string FileName, string FileSha256, string? PreviewToken,
    IReadOnlyList<StudentRegistrationPreviewLine> Lines, Guid? ExistingBatchId);

public sealed record StudentRegistrationIndexPage(
    IReadOnlyList<StudentRegistrationBatch> Batches,
    IReadOnlyList<StudentRegistrationRow> Rows,
    string Query, string State, int Year, int Page, int TotalRows,
    IReadOnlyDictionary<Guid, Guid> ParticipationIds);

public sealed record StudentRegistrationDetailPage(
    StudentRegistrationBatch Batch, IReadOnlyDictionary<Guid, Guid> ParticipationIds);

public sealed record StudentRegistrationRecentPage(
    IReadOnlyList<StudentRegistrationRow> Rows, IReadOnlyDictionary<Guid, Guid> ParticipationIds);
