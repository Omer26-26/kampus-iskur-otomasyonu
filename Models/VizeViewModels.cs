using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

public sealed class VizeStudentListViewModel
{
    public IReadOnlyList<VizeStudentRow> Students { get; init; } = [];
    public IReadOnlyList<FilterOption> Departments { get; init; } = [];
    public IReadOnlyList<FilterOption> Advisors { get; init; } = [];
    public IReadOnlyList<FilterOption> WorkUnits { get; init; } = [];
    public Guid? DepartmentId { get; init; }
    public Guid? AdvisorId { get; init; }
    public Guid? WorkUnitId { get; init; }
    public string? PlanStatus { get; init; }
    public int Year { get; init; }
    public int Month { get; init; }
    public string? Search { get; init; }
    public bool CanEdit { get; init; }
}

public sealed record FilterOption(Guid Id, string Name);
public sealed record VizeStudentRow(Guid Id, string Number, string Name, string Email,
    string Department, string Advisor, string WorkUnit, string Status, int PlannedDays);

public sealed class StudentRecordViewModel
{
    public Guid Id { get; set; }
    [Required(ErrorMessage = "Ad soyad zorunludur.")]
    [StringLength(160)]
    public string FullName { get; set; } = string.Empty;
    [Required(ErrorMessage = "Öğrenci numarası zorunludur.")]
    [RegularExpression("[0-9]{5,12}", ErrorMessage = "Öğrenci numarası 5–12 rakam olmalıdır.")]
    public string StudentNumber { get; set; } = string.Empty;
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = string.Empty;
    [Phone, StringLength(24)]
    public string? PhoneNumber { get; set; }
    [Required(ErrorMessage = "Bölüm seçin.")]
    public Guid DepartmentId { get; set; }
    [Required(ErrorMessage = "Çalışma birimi seçin.")]
    public Guid WorkUnitId { get; set; }
    public string Status { get; set; } = "Active";
    public string DepartmentName { get; set; } = string.Empty;
    public string WorkUnitName { get; set; } = string.Empty;
    public string AdvisorName { get; set; } = string.Empty;
    public Guid? AdvisorId { get; set; }
    public bool CanAssignAdvisor { get; set; }
    public IReadOnlyList<FilterOption> AdvisorOptions { get; set; } = [];
    public IReadOnlyList<FilterOption> Departments { get; set; } = [];
    public IReadOnlyList<FilterOption> WorkUnits { get; set; } = [];
    public bool CanEdit { get; set; }
}

public sealed class StudentProfileViewModel
{
    public string FullName { get; init; } = string.Empty;
    public string StudentNumber { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Department { get; init; } = string.Empty;
    public string WorkUnit { get; init; } = string.Empty;
    public string Advisor { get; init; } = string.Empty;
    public string Term { get; init; } = string.Empty;
    public DateOnly StartDate { get; init; }
    public string Status { get; init; } = string.Empty;
    [Phone, StringLength(24)]
    public string? PhoneNumber { get; set; }
}
