using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;
namespace IskurOtomasyonu.Services;
public class ProgramAccess(ApplicationDbContext accounts, ProgramDbContext? programDb = null, TimeProvider? clock = null)
{
    internal const string AcademicRoleSessionKey = "AcademicRole";

    public string Role { get; private set; } = "";
    public string Title { get; private set; } = "";
    public Guid ActorId { get; private set; }
    public string Faculty { get; private set; } = "";
    public string Department { get; private set; } = "";
    public string TcNo { get; private set; } = "";
    public string StudentNo { get; private set; } = "";
    public Guid? ProgramStudentId { get; private set; }
    public Guid? AcademicDepartmentId { get; private set; }
    public IReadOnlyList<string> AvailableAcademicRoles { get; private set; } = [];
    public bool CanReviewLeave => false;
    public bool Manager => Role is ProgramRoles.TechnicalAdmin or ProgramRoles.Secretary;
    public bool CanManageUpperUnits => Role is ProgramRoles.TechnicalAdmin or ProgramRoles.Secretary;
    public bool CanManageChildUnits => Role is ProgramRoles.TechnicalAdmin or ProgramRoles.Secretary or ProgramRoles.UnitResponsible;
    public async Task<bool> Load(ISession session)
    {
        AcademicDepartmentId = null;
        AvailableAcademicRoles = [];
        if (Guid.TryParse(session.GetString("StaffId"), out var id) && LoginController.IsAdminLoggedIn(session))
        {
            var staff = await accounts.Staff.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id && s.IsActive);
            if (HostedDemoAccountCatalog.IsHostedStaff(id))
            {
                session.Clear();
                return false;
            }
            if (staff == null || (staff.Role != ProgramRoles.TechnicalAdmin && !ProgramRoles.IsProgramStaff(staff.Role)) ||
                AccountConventions.NormalizeNumberedTechnicalAdminUsername(staff.Username) != null && staff.Role != ProgramRoles.TechnicalAdmin) return false;
            if (staff.Role != ProgramRoles.TechnicalAdmin && staff.Faculty != ProgramRoles.ProgramFaculty) return false;
            Role = staff.Role; Title = staff.Title; ActorId = id; Faculty = staff.Faculty; Department = staff.Department;
            if (staff.Role == ProgramRoles.AcademicStaff)
                await ResolveAcademicRolesAsync(session);
            return true;
        }
        if (!IskurController.IsStudentLoggedIn(session) || !Guid.TryParse(session.GetString(IskurController.StudentIdKey), out id)) return false;
        if (HostedDemoAccountCatalog.IsHostedStudent(id))
        {
            session.Clear();
            return false;
        }
        var student=await accounts.Students.AsNoTracking().SingleOrDefaultAsync(s=>s.Id==id);
        if(student==null)return false;
        ProgramStudentId=await accounts.AccountLinks.Where(l=>l.AccountId==id).Select(l=>(Guid?)l.ProgramStudentId).SingleOrDefaultAsync();
        Role = "STUDENT"; ActorId = id; TcNo = student.TcNo; StudentNo = student.StudentNo; Faculty = student.Faculty; Department = student.Department;
        return ProgramStudentId!=null && Faculty==ProgramRoles.ProgramFaculty;
    }

    private async Task ResolveAcademicRolesAsync(ISession session)
    {
        var roles = new List<string> { ProgramRoles.AcademicStaff };
        if (programDb is not null && !string.IsNullOrWhiteSpace(Department))
        {
            AcademicDepartmentId = await programDb.Departments.AsNoTracking()
                .Where(d => d.Faculty == Faculty && d.Name == Department && d.Active)
                .Select(d => (Guid?)d.Id)
                .SingleOrDefaultAsync();
            if (AcademicDepartmentId is { } departmentId)
            {
                roles.AddRange(await programDb.DepartmentLeadership.AsNoTracking()
                    .Where(a => a.DepartmentId == departmentId && a.StaffId == ActorId &&
                        (a.Role == ProgramRoles.DepartmentHead || a.Role == ProgramRoles.DepartmentDeputy))
                    .Select(a => a.Role)
                    .Distinct()
                    .OrderBy(role => role)
                    .ToListAsync());
            }
        }
        AvailableAcademicRoles = roles;
        var selection = session.GetString(AcademicRoleSessionKey);
        if (selection is not null && roles.Contains(selection, StringComparer.Ordinal))
            Role = selection;
        else
            session.Remove(AcademicRoleSessionKey);
    }

    public async Task<bool> SwitchAcademicRoleAsync(ISession session, string? role)
    {
        if (role is null || !await Load(session) ||
            !AvailableAcademicRoles.Contains(role, StringComparer.Ordinal))
            return false;

        session.SetString(AcademicRoleSessionKey, role);
        session.SetString(LoginController.AdminRoleKey, role);
        Role = role;
        return true;
    }

    public IQueryable<Participation> Scope(IQueryable<Participation> query, DateOnly? atDate = null)
    {
        var today = ProgramRules.Today((clock ?? TimeProvider.System).GetUtcNow());
        var date = atDate ?? today;
        var allowCurrentLegacyUnit = date == today;
        query = query.Where(p => p.Student.Faculty == ProgramRoles.ProgramFaculty);
        if (Role is ProgramRoles.TechnicalAdmin or ProgramRoles.Secretary) return query;
        if (Role == ProgramRoles.Student) return query.Where(p => p.StudentId == ProgramStudentId);
        if (programDb == null) return query.Where(p => false);
        if (Role == ProgramRoles.UnitResponsible)
            return query.Where(p => programDb.StudentUnitAssignments.Any(studentUnit =>
                studentUnit.ParticipationId == p.Id && studentUnit.From <= date &&
                (studentUnit.Until == null || studentUnit.Until >= date) &&
                (studentUnit.Kind == "Actual" || studentUnit.Kind == "Initial" &&
                    !programDb.StudentUnitAssignments.Any(actual => actual.ParticipationId == p.Id &&
                        actual.Kind == "Actual" && actual.From <= date &&
                        (actual.Until == null || actual.Until >= date))) &&
                programDb.UnitStaffAssignments.Any(staffUnit =>
                    staffUnit.StaffId == ActorId && staffUnit.Role == ProgramRoles.UnitResponsible &&
                    staffUnit.From <= date && (staffUnit.Until == null || staffUnit.Until >= date) &&
                    (studentUnit.UnitId == staffUnit.UnitId || studentUnit.Unit.ParentUnitId == staffUnit.UnitId))) ||
                (allowCurrentLegacyUnit && p.UnitId != null &&
                 !programDb.StudentUnitAssignments.Any(actual => actual.ParticipationId == p.Id &&
                     actual.Kind == "Actual" && actual.From <= date &&
                     (actual.Until == null || actual.Until >= date)) &&
                 programDb.UnitStaffAssignments.Any(staffUnit =>
                     staffUnit.StaffId == ActorId && staffUnit.Role == ProgramRoles.UnitResponsible &&
                     staffUnit.From <= date && (staffUnit.Until == null || staffUnit.Until >= date) &&
                     programDb.Units.Any(unit => unit.Id == p.UnitId &&
                         (unit.Id == staffUnit.UnitId || unit.ParentUnitId == staffUnit.UnitId)))));
        if (Role == ProgramRoles.ResponsibleStaff)
            return query.Where(p => programDb.StudentStaffAssignments.Any(person =>
                person.ParticipationId == p.Id && person.StaffId == ActorId &&
                person.From <= date && (person.Until == null || person.Until >= date)) ||
                programDb.StudentUnitAssignments.Any(studentUnit =>
                    studentUnit.ParticipationId == p.Id && studentUnit.Kind == "Actual" &&
                    studentUnit.From <= date && (studentUnit.Until == null || studentUnit.Until >= date) &&
                    programDb.UnitStaffAssignments.Any(staffUnit =>
                        staffUnit.UnitId == studentUnit.UnitId && staffUnit.StaffId == ActorId &&
                        staffUnit.Role == ProgramRoles.ResponsibleStaff && staffUnit.From <= date &&
                        (staffUnit.Until == null || staffUnit.Until >= date))) ||
                (allowCurrentLegacyUnit && p.UnitId != null &&
                 !programDb.StudentUnitAssignments.Any(actual => actual.ParticipationId == p.Id &&
                     actual.Kind == "Actual" && actual.From <= date &&
                     (actual.Until == null || actual.Until >= date)) &&
                 programDb.UnitStaffAssignments.Any(staffUnit =>
                     staffUnit.UnitId == p.UnitId && staffUnit.StaffId == ActorId &&
                     staffUnit.Role == ProgramRoles.ResponsibleStaff && staffUnit.From <= date &&
                     (staffUnit.Until == null || staffUnit.Until >= date))));
        return query.Where(p => false);
    }
}
