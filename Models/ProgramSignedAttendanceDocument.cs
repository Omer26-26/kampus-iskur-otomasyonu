using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

public sealed class ProgramSignedAttendanceDocument
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string NeedsCorrection = "NeedsCorrection";

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UnitId { get; set; }
    public ProgramWorkUnit Unit { get; set; } = null!;
    public int Year { get; set; }
    public int Month { get; set; }
    public int Revision { get; set; }
    [MaxLength(20)] public string State { get; set; } = Pending;
    [MaxLength(150)] public string FileName { get; set; } = "";
    public byte[] Content { get; set; } = [];
    public Guid SubmittedBy { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    [MaxLength(1000)] public string? ReviewReason { get; set; }
}

public sealed record ProgramSignatureMonthDocumentStatus(Guid Id, string FileName, string State,
    int Revision, DateTimeOffset SubmittedAt, DateTimeOffset? ReviewedAt, string? ReviewReason,
    string? PreviousCorrectionReason)
{
    public Guid SubmittedBy { get; init; }
}

public sealed record ProgramSignatureMonthViewModel(ProgramSignatureMonthPage Sheet,
    ProgramSignatureMonthDocumentStatus? Document, bool CanGeneratePdf, bool CanUpload, bool CanReview)
{
    public bool CanDownloadDocument => Document is not null;
}
