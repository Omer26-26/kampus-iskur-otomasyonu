using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

// Bir kilitli ay asla düzenlenmez; düzeltme yeni Version ile eklenir.
public sealed class ProgramMonthlyClose
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required, MaxLength(200)] public string Faculty { get; set; } = ProgramRoles.ProgramFaculty;
    public int Year { get; set; }
    public int Month { get; set; }
    public int Version { get; set; }
    public Guid? PreviousVersionId { get; set; }
    [Required, MaxLength(64)] public string SourceSha256 { get; set; } = "";
    [Required, MaxLength(1000)] public string Reason { get; set; } = "";
    public Guid LockedBy { get; set; }
    public DateTimeOffset LockedAt { get; set; } = DateTimeOffset.UtcNow;
    [Required, MaxLength(20)] public string State { get; set; } = "Locked";
    public List<ProgramMonthlyCloseRow> Rows { get; set; } = [];
}

public sealed class ProgramMonthlyCloseRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CloseId { get; set; }
    public ProgramMonthlyClose Close { get; set; } = null!;
    public Guid ParticipationId { get; set; }
    [Required, MaxLength(30)] public string StudentNo { get; set; } = "";
    [Required, MaxLength(11)] public string TcNo { get; set; } = "";
    [Required, MaxLength(200)] public string StudentName { get; set; } = "";
    [MaxLength(150)] public string AcademicDepartment { get; set; } = "";
    [MaxLength(500)] public string ActualUnitNames { get; set; } = "";
    [MaxLength(500)] public string ResponsibleNames { get; set; } = "";
    public int VerifiedWorkDates { get; set; }
    public int VerifiedWorkMinutes { get; set; }
    public int VerifiedTrainingDates { get; set; }
    public int TrainingExcuseDates { get; set; }
    public int LeaveDates { get; set; }
    public decimal LeaveDebit { get; set; }
    public int AbsentDates { get; set; }
    [MaxLength(34)] public string Iban { get; set; } = "";
    [MaxLength(20)] public string IbanVerificationStatus { get; set; } = "Unverified";
    public decimal? Amount { get; set; }
    public bool PaymentReady { get; set; }
    [Required, MaxLength(100)] public string ControlState { get; set; } = "Tutar kararı bekliyor";
    public List<ProgramMonthlyCloseDay> Days { get; set; } = [];
}

public sealed class ProgramMonthlyCloseDay
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RowId { get; set; }
    public ProgramMonthlyCloseRow Row { get; set; } = null!;
    public DateOnly Date { get; set; }
    [MaxLength(2)] public string WorkCode { get; set; } = ""; // 1, İ, G; boşsa çalışma planı yok.
    public bool TrainingVerified { get; set; }
    public bool TrainingExcuse { get; set; }
    public int ActualMinutes { get; set; }
    [MaxLength(200)] public string ActualUnitName { get; set; } = "";
    [MaxLength(200)] public string ResponsibleName { get; set; } = "";
}

public sealed record AccountingIssue(Guid? ParticipationId, string StudentName, string Message);

public sealed class AccountingPreview
{
    public int Year { get; init; }
    public int Month { get; init; }
    public IReadOnlyList<ProgramMonthlyCloseRow> Rows { get; init; } = [];
    public IReadOnlyList<AccountingIssue> Issues { get; init; } = [];
    public IReadOnlyList<ProgramMonthlyClose> Versions { get; init; } = [];
    public ProgramMonthlyClose? SelectedLocked { get; init; }
    public bool CanLock { get; init; }
}
