using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

public static class AccountProvisioningPolicy
{
    public static bool CanCreateStaff(string actorRole, string newRole) =>
        actorRole == ProgramRoles.TechnicalAdmin
            ? newRole is ProgramRoles.TechnicalAdmin or ProgramRoles.Secretary or ProgramRoles.AcademicStaff
            : actorRole == ProgramRoles.Secretary &&
              newRole is ProgramRoles.UnitResponsible or ProgramRoles.ResponsibleStaff or ProgramRoles.AcademicStaff;

    public static bool MatchesStudentRecord(ProgramStudent student, MemberViewModel? member) =>
        member is { IsActive: true } &&
        student.Faculty == ProgramRoles.ProgramFaculty &&
        member.Faculty == student.Faculty &&
        member.TcNo == student.TcNo &&
        member.StudentNo == student.StudentNo;
}
