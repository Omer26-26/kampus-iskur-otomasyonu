using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public sealed class ProgramSignatureMonthService(
    ProgramDbContext db, ApplicationDbContext accounts, ProgramAccess access, TimeProvider clock)
{
    public async Task<ProgramSignatureMonthPage> LoadAsync(int year, int month, Guid? unitId,
        CancellationToken cancellationToken = default)
    {
        if (access.Faculty != ProgramRoles.ProgramFaculty || access.Role is not
            (ProgramRoles.Secretary or ProgramRoles.UnitResponsible or ProgramRoles.ResponsibleStaff))
            throw new SignatureEvidenceFailure(403, "İmzalı devam föyü yetkiniz yok.");

        if (year is < 2000 or > 2100 || month is < 1 or > 12)
            throw new SignatureEvidenceFailure(400, "Geçerli bir ay ve yıl seçiniz.");

        var first = new DateOnly(year, month, 1);
        var days = Enumerable.Range(0, DateTime.DaysInMonth(year, month))
            .Select(first.AddDays).ToArray();
        var last = days[^1];
        var today = ProgramRules.Today(clock.GetUtcNow());
        var isSecretary = access.Role == ProgramRoles.Secretary;
        var isUnitResponsible = access.Role == ProgramRoles.UnitResponsible;
        var actorAssignments = isSecretary ? [] : await db.UnitStaffAssignments.AsNoTracking()
            .Where(a => a.StaffId == access.ActorId && a.Role == access.Role &&
                a.From <= last && (a.Until == null || a.Until >= first && a.Until >= a.From))
            .ToListAsync(cancellationToken);
        var ownUnits = actorAssignments.Select(a => a.UnitId).Distinct().ToArray();

        var unitQuery = db.Units.AsNoTracking().Where(u =>
            u.Faculty == ProgramRoles.ProgramFaculty && u.OutsideFaculty &&
            u.AttendanceMethod == "Signature");
        if (!isSecretary)
            unitQuery = unitQuery.Where(u => ownUnits.Contains(u.Id) || isUnitResponsible &&
                u.ParentUnitId.HasValue && ownUnits.Contains(u.ParentUnitId.Value));

        var units = await unitQuery.OrderBy(u => u.Name).ThenBy(u => u.Id)
            .ToListAsync(cancellationToken);
        var selected = unitId.HasValue ? units.FirstOrDefault(u => u.Id == unitId) : units.FirstOrDefault();
        if (selected is null)
            return new ProgramSignatureMonthPage { Year = year, Month = month, Role = access.Role, Units = units };

        var selectedId = selected.Id;
        var coverage = actorAssignments.Where(a => a.UnitId == selectedId ||
            isUnitResponsible && a.UnitId == selected.ParentUnitId).ToArray();
        var visibleDays = isSecretary ? days : days.Where(date => coverage.Any(a =>
            a.From <= date && (a.Until is null || a.Until >= date))).ToArray();

        var actualAssignments = db.StudentUnitAssignments.AsNoTracking().Where(a => a.Kind == "Actual");
        var planned = await db.Days.AsNoTracking()
            .Where(d => visibleDays.Contains(d.Date) && d.Plan.State == "Onaylandı" &&
                d.Plan.Participation.Student.Faculty == ProgramRoles.ProgramFaculty &&
                d.Plan.Participation.Start <= d.Date &&
                (d.Plan.Participation.End == null || d.Plan.Participation.End >= d.Date) &&
                !SyntheticAccountCatalog.AllSyntheticStudentNumbers.Contains(d.Plan.Participation.Student.StudentNo) &&
                !SyntheticAccountCatalog.ProgramStudentIds.Contains(d.Plan.Participation.StudentId) &&
                !SyntheticAccountCatalog.ParticipationIds.Contains(d.Plan.ParticipationId) &&
                !d.Plan.Participation.Student.StudentNo.StartsWith("269901"))
            .Where(d => (actualAssignments.Where(a => a.ParticipationId == d.Plan.ParticipationId &&
                    a.From <= d.Date && (a.Until == null || a.Until >= d.Date))
                    .OrderByDescending(a => a.From).ThenByDescending(a => a.AssignedAt).ThenBy(a => a.Id)
                    .Select(a => (Guid?)a.UnitId).FirstOrDefault() ??
                (d.Date == today ? d.Plan.Participation.UnitId : null)) == selectedId)
            .OrderBy(d => d.Date).ThenBy(d => d.Plan.Participation.Student.Name)
            .ThenBy(d => d.Plan.Participation.Student.StudentNo)
            .ThenBy(d => d.Id)
            .Select(d => new
            {
                d.Id, d.Plan.ParticipationId, d.Date, d.StartTime, d.EndTime, d.Hours,
                d.Plan.Participation.Student.Name, d.Plan.Participation.Student.StudentNo,
                OnLeave = db.Leaves.Any(l => l.ParticipationId == d.Plan.ParticipationId &&
                    l.State == "Onaylandı" && l.Start <= d.Date && l.End >= d.Date)
            }).ToListAsync(cancellationToken);

        var dayIds = planned.Select(d => d.Id).ToArray();
        var attendances = await db.Attendance.AsNoTracking()
            .Where(a => dayIds.Contains(a.PlannedDayId))
            .Select(a => new AttendanceResult(a.PlannedDayId, a.State, a.Hours))
            .ToDictionaryAsync(a => a.DayId, cancellationToken);
        var withSignature = await db.SignatureEvents.AsNoTracking()
            .Where(s => s.UnitId == selectedId && dayIds.Contains(s.PlannedDayId))
            .Select(s => s.PlannedDayId).Distinct().ToListAsync(cancellationToken);
        var signatureDays = withSignature.ToHashSet();
        var rows = planned.Select(d => new ProgramSignatureMonthRow(d.ParticipationId,
            d.Name, d.StudentNo, selected.Name, d.Date, d.StartTime, d.EndTime, d.Hours,
            Status(d.Date, today, d.OnLeave, attendances.GetValueOrDefault(d.Id), signatureDays.Contains(d.Id))))
            .ToArray();

        var responsibleNames = await ResponsibleNamesAsync(selected, visibleDays[0], visibleDays[^1],
            cancellationToken);
        return new ProgramSignatureMonthPage
        {
            Year = year, Month = month, Role = access.Role, Units = units, SelectedUnit = selected,
            Rows = rows, HasWholeMonthAuthority = (isSecretary || isUnitResponsible) && visibleDays.Length == days.Length,
            ResponsibleName = responsibleNames
        };
    }

    private async Task<string?> ResponsibleNamesAsync(ProgramWorkUnit unit, DateOnly first,
        DateOnly last, CancellationToken cancellationToken)
    {
        var ids = await db.UnitStaffAssignments.AsNoTracking()
            .Where(a => a.Role == ProgramRoles.UnitResponsible &&
                (a.UnitId == unit.Id || a.UnitId == unit.ParentUnitId) &&
                a.From <= last && (a.Until == null || a.Until >= first))
            .Select(a => a.StaffId).Distinct().ToArrayAsync(cancellationToken);
        // In a handover month, the actual signer supplies their name on the sheet.
        if (ids.Length != 1) return null;

        return await accounts.Staff.AsNoTracking().Where(s => s.Id == ids[0] &&
                s.Faculty == ProgramRoles.ProgramFaculty)
            .Select(s => s.FullName).SingleOrDefaultAsync(cancellationToken);
    }

    private static string Status(DateOnly date, DateOnly today, bool onLeave,
        AttendanceResult? attendance, bool hasSignature)
    {
        if (onLeave) return "İzinli";
        if (attendance?.State == "Corrected") return attendance.Hours > 0 ? "Geldi" : "Gelmedi";
        if (date > today) return "Planlandı";
        if (attendance is not null || hasSignature) return "Karar bekliyor";
        return "Kayıt yok";
    }

    private sealed record AttendanceResult(Guid DayId, string State, decimal Hours);
}
