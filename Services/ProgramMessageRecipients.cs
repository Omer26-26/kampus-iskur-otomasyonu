using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public static class ProgramMessageRecipients
{
    public static string Key(string role, Guid recipientId, Guid? participationId, Guid? unitId) =>
        $"{role}:{recipientId:N}:{participationId?.ToString("N") ?? "-"}:{unitId?.ToString("N") ?? "-"}";

    public static async Task<IReadOnlyList<ProgramMessageDestination>> ForActorAsync(
        ProgramDbContext db, ApplicationDbContext accounts, ProgramAccess access,
        DateOnly today, CancellationToken cancellationToken = default)
    {
        if (access.Role is not (ProgramRoles.Student or ProgramRoles.Secretary or
            ProgramRoles.UnitResponsible or ProgramRoles.ResponsibleStaff)) return [];

        var staff = await accounts.Staff.AsNoTracking()
            .Where(s => s.IsActive && s.Faculty == ProgramRoles.ProgramFaculty &&
                (s.Role == ProgramRoles.Secretary || s.Role == ProgramRoles.UnitResponsible ||
                 s.Role == ProgramRoles.ResponsibleStaff))
            .Select(s => new { s.Id, s.Role, s.FullName }).ToListAsync(cancellationToken);
        var staffById = staff.ToDictionary(s => s.Id);
        var result = new List<ProgramMessageDestination>();
        void AddStaff(Guid id, Guid? participationId = null, Guid? unitId = null,
            string? expectedRole = null)
        {
            if (id == access.ActorId || !staffById.TryGetValue(id, out var person)) return;
            if (expectedRole is not null && person.Role != expectedRole) return;
            result.Add(new ProgramMessageDestination(Key(person.Role, id, participationId, unitId),
                $"{person.FullName} · {RoleLabel(person.Role)}", id, person.Role, participationId, unitId));
        }

        if (access.Role == ProgramRoles.Student)
        {
            var own = await db.Participations.AsNoTracking().Include(p => p.Student)
                .Where(p => p.StudentId == access.ProgramStudentId && p.Student.Faculty == ProgramRoles.ProgramFaculty &&
                    p.Student.Active && p.Start <= today && (p.End == null || p.End >= today))
                .OrderByDescending(p => p.Start).FirstOrDefaultAsync(cancellationToken);
            if (own is null) return [];
            // A pilot account never offers real staff as manual message recipients.
            if (SyntheticAccountCatalog.IsSyntheticStudentNo(own.Student.StudentNo)) return [];
            foreach (var secretary in staff.Where(s => s.Role == ProgramRoles.Secretary))
                AddStaff(secretary.Id, own.Id);

            var units = await db.StudentUnitAssignments.AsNoTracking()
                .Where(a => a.ParticipationId == own.Id && a.From <= today &&
                    (a.Until == null || a.Until >= today))
                .Select(a => new { a.UnitId, a.Unit.ParentUnitId, a.Kind })
                .ToListAsync(cancellationToken);
            var actualUnits = units.Where(u => u.Kind == "Actual").ToList();
            var effectiveUnits = actualUnits.Count > 0 ? actualUnits : units.Where(u => u.Kind == "Initial").ToList();
            var unitIds = actualUnits.Select(u => u.UnitId).Distinct().ToList();
            var upperIds = effectiveUnits.SelectMany(u => u.ParentUnitId.HasValue
                    ? new[] { u.UnitId, u.ParentUnitId.Value } : new[] { u.UnitId })
                .Distinct().ToList();
            if (actualUnits.Count == 0 && own.UnitId is { } legacyUnitId)
            {
                var legacyUnit = await db.Units.AsNoTracking()
                    .Where(u => u.Id == legacyUnitId && u.Faculty == ProgramRoles.ProgramFaculty && u.Active)
                    .Select(u => new { u.Id, u.ParentUnitId }).SingleOrDefaultAsync(cancellationToken);
                if (legacyUnit is not null)
                {
                    unitIds.Add(legacyUnit.Id);
                    upperIds.Add(legacyUnit.Id);
                    if (legacyUnit.ParentUnitId is { } parentId) upperIds.Add(parentId);
                }
            }
            var responsibleUnitIds = unitIds.Distinct().ToArray();
            var unitScopeIds = upperIds.Distinct().ToArray();
            var unitStaff = await db.UnitStaffAssignments.AsNoTracking()
                .Where(a => unitScopeIds.Contains(a.UnitId) && a.From <= today &&
                    (a.Until == null || a.Until >= today))
                .Select(a => new { a.StaffId, a.Role, a.UnitId }).ToListAsync(cancellationToken);
            foreach (var assignment in unitStaff)
            {
                if (assignment.Role == ProgramRoles.UnitResponsible ||
                    assignment.Role == ProgramRoles.ResponsibleStaff && responsibleUnitIds.Contains(assignment.UnitId))
                    AddStaff(assignment.StaffId, own.Id, expectedRole: assignment.Role);
            }
            var directStaff = await db.StudentStaffAssignments.AsNoTracking()
                .Where(a => a.ParticipationId == own.Id && a.From <= today &&
                    (a.Until == null || a.Until >= today))
                .Select(a => a.StaffId).ToArrayAsync(cancellationToken);
            foreach (var id in directStaff)
                if (staffById.TryGetValue(id, out var person) && person.Role == ProgramRoles.ResponsibleStaff)
                    AddStaff(id, own.Id);
        }
        else
        {
            var periods = await access.Scope(db.Participations.AsNoTracking().Include(p => p.Student), today)
                .Where(p => p.Student.Active && p.Start <= today && (p.End == null || p.End >= today) &&
                    !SyntheticAccountCatalog.AllSyntheticStudentNumbers.Contains(p.Student.StudentNo) &&
                    !p.Student.StudentNo.StartsWith("269901"))
                .ToListAsync(cancellationToken);
            var periodIds = periods.Select(p => p.Id).ToArray();
            var studentIds = periods.Select(p => p.StudentId).Distinct().ToArray();
            var accountsByStudent = await accounts.AccountLinks.AsNoTracking()
                .Where(l => studentIds.Contains(l.ProgramStudentId))
                .Join(accounts.Students.AsNoTracking().Where(s => s.Faculty == ProgramRoles.ProgramFaculty),
                    link => link.AccountId, account => account.Id,
                    (link, account) => new { link.ProgramStudentId, link.AccountId })
                .ToDictionaryAsync(a => a.ProgramStudentId, a => a.AccountId, cancellationToken);
            var actualUnitIds = await db.StudentUnitAssignments.AsNoTracking()
                .Where(a => periodIds.Contains(a.ParticipationId) && a.Kind == "Actual" &&
                    a.From <= today && (a.Until == null || a.Until >= today))
                .Select(a => new { a.ParticipationId, a.UnitId }).ToListAsync(cancellationToken);
            var legacyUnitIds = periods.Where(p => p.UnitId is not null &&
                    !actualUnitIds.Any(a => a.ParticipationId == p.Id))
                .Select(p => p.UnitId!.Value).Distinct().ToArray();
            var validLegacyUnits = await db.Units.AsNoTracking()
                .Where(u => legacyUnitIds.Contains(u.Id) && u.Faculty == ProgramRoles.ProgramFaculty && u.Active)
                .Select(u => u.Id).ToArrayAsync(cancellationToken);
            foreach (var period in periods)
            {
                if (!accountsByStudent.TryGetValue(period.StudentId, out var accountId)) continue;
                var unitId = actualUnitIds.FirstOrDefault(a => a.ParticipationId == period.Id)?.UnitId ??
                    (period.UnitId is { } legacyId && validLegacyUnits.Contains(legacyId) ? legacyId : null);
                result.Add(new ProgramMessageDestination(Key(ProgramRoles.Student, accountId, period.Id, unitId),
                    $"{period.Student.Name} · {period.Student.StudentNo}", accountId,
                    ProgramRoles.Student, period.Id, unitId));
            }
            foreach (var secretary in staff.Where(s => s.Role == ProgramRoles.Secretary)) AddStaff(secretary.Id);

            if (access.Role == ProgramRoles.Secretary)
            {
                foreach (var person in staff.Where(s => s.Role != ProgramRoles.Secretary)) AddStaff(person.Id);
            }
            else if (access.Role == ProgramRoles.UnitResponsible)
            {
                var upperIds = await db.UnitStaffAssignments.AsNoTracking()
                    .Where(a => a.StaffId == access.ActorId && a.Role == ProgramRoles.UnitResponsible &&
                        a.From <= today && (a.Until == null || a.Until >= today))
                    .Select(a => a.UnitId).ToArrayAsync(cancellationToken);
                var managedUnits = await db.Units.AsNoTracking()
                    .Where(u => upperIds.Contains(u.Id) || u.ParentUnitId != null && upperIds.Contains(u.ParentUnitId.Value))
                    .Select(u => u.Id).ToArrayAsync(cancellationToken);
                var assignedStaff = await db.UnitStaffAssignments.AsNoTracking()
                    .Where(a => managedUnits.Contains(a.UnitId) && a.Role == ProgramRoles.ResponsibleStaff &&
                        a.From <= today && (a.Until == null || a.Until >= today))
                    .Select(a => new { a.StaffId, a.UnitId }).ToListAsync(cancellationToken);
                foreach (var person in assignedStaff)
                    AddStaff(person.StaffId, unitId: person.UnitId,
                        expectedRole: ProgramRoles.ResponsibleStaff);
            }
            else if (access.Role == ProgramRoles.ResponsibleStaff)
            {
                var ownUnitIds = await db.UnitStaffAssignments.AsNoTracking()
                    .Where(a => a.StaffId == access.ActorId && a.Role == ProgramRoles.ResponsibleStaff &&
                        a.From <= today && (a.Until == null || a.Until >= today))
                    .Select(a => a.UnitId).ToListAsync(cancellationToken);
                ownUnitIds.AddRange(actualUnitIds.Where(a => periods.Any(p => p.Id == a.ParticipationId))
                    .Select(a => a.UnitId));
                var upperIds = await db.Units.AsNoTracking().Where(u => ownUnitIds.Contains(u.Id))
                    .Select(u => new { u.Id, u.ParentUnitId }).ToListAsync(cancellationToken);
                var responsibleUnitIds = upperIds.SelectMany(u => u.ParentUnitId.HasValue
                    ? new[] { u.Id, u.ParentUnitId.Value } : new[] { u.Id }).Distinct().ToArray();
                var supervisors = await db.UnitStaffAssignments.AsNoTracking()
                    .Where(a => responsibleUnitIds.Contains(a.UnitId) && a.Role == ProgramRoles.UnitResponsible &&
                        a.From <= today && (a.Until == null || a.Until >= today))
                    .Select(a => new { a.StaffId, a.UnitId }).ToListAsync(cancellationToken);
                foreach (var person in supervisors)
                    AddStaff(person.StaffId, unitId: person.UnitId,
                        expectedRole: ProgramRoles.UnitResponsible);
            }
        }
        return result.GroupBy(d => d.Key).Select(g => g.First())
            .OrderBy(d => d.Label).ToArray();
    }

    private static string RoleLabel(string role) => role switch
    {
        ProgramRoles.Secretary => "Fakülte sekreteri",
        ProgramRoles.UnitResponsible => "Birim sorumlusu",
        ProgramRoles.ResponsibleStaff => "Sorumlu personel",
        _ => "Öğrenci"
    };
}
