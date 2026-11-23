using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

public sealed class ProgramCourse
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required, MaxLength(200)] public string Faculty { get; set; } = ProgramRoles.ProgramFaculty;
    public Guid? DepartmentId { get; set; }
    public ProgramDepartment? Department { get; set; }
    [Required, MaxLength(30)] public string Term { get; set; } = "";
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }
    [Required, MaxLength(30)] public string Code { get; set; } = "";
    [Required, MaxLength(150)] public string Name { get; set; } = "";
    public bool Active { get; set; } = true;
}

public sealed class ProgramCourseSection
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CourseId { get; set; }
    public ProgramCourse Course { get; set; } = null!;
    [Required, MaxLength(20)] public string Code { get; set; } = "";
    [Required, MaxLength(2)] public string EducationCode { get; set; } = "01";
    public bool Active { get; set; } = true;
}

public sealed class ProgramCourseSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SectionId { get; set; }
    public ProgramCourseSection Section { get; set; } = null!;
    public int Weekday { get; set; } // 1 Pazartesi ... 7 Pazar
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    [MaxLength(100)] public string Place { get; set; } = "";
}

public sealed class ProgramCourseDeclaration
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ParticipationId { get; set; }
    public Participation Participation { get; set; } = null!;
    public Guid CourseId { get; set; }
    public ProgramCourse Course { get; set; } = null!;
    public Guid SectionId { get; set; }
    public ProgramCourseSection Section { get; set; } = null!;
    public DateTimeOffset DeclaredAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? WithdrawnAt { get; set; }
}

// Only class events created from an explicit section declaration are linked.
// Legacy morning/afternoon checkboxes have no link and never receive inferred hours.
public sealed class ProgramCourseEventLink
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeclarationId { get; set; }
    public ProgramCourseDeclaration Declaration { get; set; } = null!;
    public Guid AcademicEventId { get; set; }
    public AcademicEvent AcademicEvent { get; set; } = null!;
}

public sealed class ProgramCoursesPage
{
    public bool IsSecretary { get; init; }
    public DateOnly Today { get; init; }
    public IReadOnlyList<ProgramDepartment> Departments { get; init; } = [];
    public IReadOnlyList<ProgramCourse> Courses { get; init; } = [];
    public IReadOnlyList<ProgramCourseSection> Sections { get; init; } = [];
    public IReadOnlyList<ProgramCourseSession> Sessions { get; init; } = [];
    public IReadOnlyList<ProgramCourseDeclaration> Declarations { get; init; } = [];
    public Participation? OwnParticipation { get; init; }
}
