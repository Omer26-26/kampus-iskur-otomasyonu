namespace IskurOtomasyonu.Models;

public sealed class AcademicRolePage
{
    public string Role { get; init; } = ProgramRoles.AcademicStaff;
    public string FullName { get; init; } = "";
    public string Department { get; init; } = "";
    public Guid? DepartmentId { get; init; }
    public IReadOnlyList<string> AvailableRoles { get; init; } = [];
    public IReadOnlyList<AcademicPerson> Leadership { get; init; } = [];
    public IReadOnlyList<AcademicPerson> FacultyStaff { get; init; } = [];
    public int CourseCount { get; init; }
    public int ActiveParticipantCount { get; init; }

    public static string RoleTitle(string? role) => role switch
    {
        ProgramRoles.AcademicStaff => "Öğretim elemanı",
        ProgramRoles.DepartmentHead => "Bölüm başkanı",
        ProgramRoles.DepartmentDeputy => "Bölüm başkan yardımcısı",
        _ => "Personel"
    };
}

public sealed record AcademicPerson(Guid Id, string Name, string Role);

public sealed class AcademicManagementPage
{
    public IReadOnlyList<ProgramDepartment> Departments { get; init; } = [];
    public ProgramDepartment? SelectedDepartment { get; init; }
    public IReadOnlyList<AcademicPerson> Lecturers { get; init; } = [];
    public Guid? HeadId { get; init; }
    public IReadOnlyList<Guid> DeputyIds { get; init; } = [];
    public string Revision { get; init; } = "";
}
