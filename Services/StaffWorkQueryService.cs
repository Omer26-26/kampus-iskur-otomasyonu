using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Security;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public sealed class StaffWorkQueryService(IskurDbContext db)
{
    public async Task<StaffWorkQueryViewModel> GetAsync(string actorEmail, DateOnly date,
        Guid? departmentId = null, Guid? workUnitId = null, string? planStatus = null, string? search = null)
    {
        var actor = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Email == actorEmail && x.IsActive);
        var selectedStatus = planStatus is MonthlyPlanStatus.Draft or MonthlyPlanStatus.Submitted
            or MonthlyPlanStatus.Approved or MonthlyPlanStatus.NeedsRevision ? planStatus : null;
        var term = search?.Trim();
        if (term?.Length > 100) term = term[..100];
        if (actor is null) return new StaffWorkQueryViewModel { Date = date };

        var scope = ScopedParticipations(actor).Where(p => p.Status == "Active" &&
            p.StudentProfile.User.IsActive && p.StartDate <= date &&
            (p.EndDate == null || p.EndDate >= date));
        var departments = await scope.Select(p => new { Id = p.StudentProfile.DepartmentId,
                Name = p.StudentProfile.Department.Name })
            .Distinct().OrderBy(x => x.Name).AsNoTracking().ToListAsync();
        var units = await scope.Where(p => p.WorkUnitId != null)
            .Select(p => new { Id = p.WorkUnitId!.Value, Name = p.WorkUnit!.Name })
            .Distinct().OrderBy(x => x.Name).AsNoTracking().ToListAsync();

        if (departmentId.HasValue) scope = scope.Where(p => p.StudentProfile.DepartmentId == departmentId.Value);
        if (workUnitId.HasValue) scope = scope.Where(p => p.WorkUnitId == workUnitId.Value);
        if (!string.IsNullOrWhiteSpace(term))
            scope = scope.Where(p => p.StudentProfile.User.DisplayName.Contains(term) ||
                p.StudentProfile.StudentNumber.Contains(term));

        var shifts = db.PlannedWorkDays.AsNoTracking().Where(d => d.Date == date &&
            scope.Any(p => p.Id == d.MonthlyWorkPlan.ProgramParticipationId));
        if (selectedStatus is not null)
            shifts = shifts.Where(d => d.MonthlyWorkPlan.Status == selectedStatus);
        var rows = await shifts.OrderBy(d => d.StartTime)
            .ThenBy(d => d.MonthlyWorkPlan.ProgramParticipation.StudentProfile.User.DisplayName)
            .Select(d => new StaffWorkShiftRow(
                d.MonthlyWorkPlan.ProgramParticipation.StudentProfileId,
                d.MonthlyWorkPlan.ProgramParticipation.StudentProfile.User.DisplayName,
                d.MonthlyWorkPlan.ProgramParticipation.StudentProfile.StudentNumber,
                d.MonthlyWorkPlan.ProgramParticipation.StudentProfile.Department.Name,
                d.MonthlyWorkPlan.ProgramParticipation.WorkUnit != null
                    ? d.MonthlyWorkPlan.ProgramParticipation.WorkUnit.Name : "Atanmadı",
                d.MonthlyWorkPlan.ProgramParticipation.AdvisorAssignments
                    .Where(a => a.EndDate == null).Select(a => a.AdvisorUser.DisplayName)
                    .FirstOrDefault() ?? "Atanmadı",
                d.StartTime, d.EndTime, d.MonthlyWorkPlan.Status))
            .ToListAsync();

        return new StaffWorkQueryViewModel
        {
            Date = date, DepartmentId = departmentId, WorkUnitId = workUnitId,
            PlanStatus = selectedStatus, Search = term,
            Departments = departments.Select(x => new FilterOption(x.Id, x.Name)).ToArray(),
            WorkUnits = units.Select(x => new FilterOption(x.Id, x.Name)).ToArray(),
            Shifts = rows
        };
    }

    private IQueryable<ProgramParticipation> ScopedParticipations(AppUser actor)
    {
        var query = db.ProgramParticipations.AsQueryable();
        return actor.Role switch
        {
            RoleNames.Advisor => query.Where(p => p.AdvisorAssignments.Any(a =>
                a.AdvisorUserId == actor.Id && a.EndDate == null)),
            RoleNames.DepartmentHead when actor.DepartmentId.HasValue =>
                query.Where(p => p.StudentProfile.DepartmentId == actor.DepartmentId),
            RoleNames.Coordinator or RoleNames.FacultySecretary or RoleNames.DeanOffice or
                RoleNames.FacultyAdministration => query,
            _ => query.Where(_ => false)
        };
    }
}
