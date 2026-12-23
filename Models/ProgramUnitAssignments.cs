using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

public static class ProgramRoles
{
    public const string Secretary = "SECRETARY";
    public const string UnitResponsible = "UNIT_RESPONSIBLE";
    public const string ResponsibleStaff = "RESPONSIBLE_STAFF";
    public const string AcademicStaff = "ACADEMIC_STAFF";
    public const string DepartmentHead = "DEPARTMENT_HEAD";
    public const string DepartmentDeputy = "DEPARTMENT_DEPUTY";
    public const string Student = "STUDENT";
    public const string TechnicalAdmin = "SUPER";
    public const string ProgramFaculty = "Teknoloji Fakültesi";

    public static bool IsProgramStaff(string? role) => role is Secretary or UnitResponsible or ResponsibleStaff or AcademicStaff;
    public static bool IsDepartmentLeadershipRole(string? role) => role is DepartmentHead or DepartmentDeputy;
    public static bool IsAcademicRole(string? role) => role == AcademicStaff || IsDepartmentLeadershipRole(role);
}

// All assignments keep their original period and dates so prior-year reports remain reproducible.
public class ProgramUnitStaffAssignment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UnitId { get; set; }
    public ProgramWorkUnit Unit { get; set; } = null!;
    public Guid StaffId { get; set; }
    [Required, MaxLength(20)] public string Role { get; set; } = ProgramRoles.UnitResponsible;
    [Required, MaxLength(20)] public string Period { get; set; } = "";
    public DateOnly From { get; set; }
    public DateOnly? Until { get; set; }
    public Guid AssignedBy { get; set; }
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
}

public class ProgramStudentUnitAssignment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ParticipationId { get; set; }
    public Participation Participation { get; set; } = null!;
    public Guid UnitId { get; set; }
    public ProgramWorkUnit Unit { get; set; } = null!;
    [Required, MaxLength(10)] public string Kind { get; set; } = "Actual";
    public DateOnly From { get; set; }
    public DateOnly? Until { get; set; }
    public Guid AssignedBy { get; set; }
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
}

public class ProgramStudentStaffAssignment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ParticipationId { get; set; }
    public Participation Participation { get; set; } = null!;
    public Guid StaffId { get; set; }
    public DateOnly From { get; set; }
    public DateOnly? Until { get; set; }
    public Guid AssignedBy { get; set; }
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
}
