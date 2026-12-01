using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

// Read-only view of dated, effective ResponsibleStaff assignments. It never grants
// access from a filter value: the participation set is scoped before filtering.
public sealed class ProgramStaffMonitorController(
    ProgramDbContext db, ApplicationDbContext accounts, ProgramAccess access,
    TimeProvider clock) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? period = null, DateOnly? date = null,
        Guid? unitId = null, Guid? staffId = null, string status = "all",
        string participationStatus = "all", string? department = null)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (access.Role is not (ProgramRoles.TechnicalAdmin or ProgramRoles.Secretary or
            ProgramRoles.UnitResponsible or ProgramRoles.ResponsibleStaff or ProgramRoles.Student))
            return StatusCode(403);
        if (!ModelState.IsValid) return BadRequest("Tarih veya filtre biçimi geçersiz.");

        var today = ProgramRules.Today(clock.GetUtcNow());
        period ??= today.Month >= 9 ? $"{today.Year}-{today.Year + 1}" :
            $"{today.Year - 1}-{today.Year}";
        if (!TryPeriod(period, out var periodStart, out var periodEnd))
            return BadRequest("Dönem biçimi geçersiz.");
        var selectedDate = date ?? (today >= periodStart && today <= periodEnd ? today : periodEnd);
        if (selectedDate < periodStart || selectedDate > periodEnd)
            return BadRequest("İzleme tarihi seçilen dönemin dışında.");
        if (status is not ("all" or "assigned" or "unassigned" or "conflict" or "ending" or "inactive"))
            return BadRequest("Atama durumu geçersiz.");
        if (participationStatus is not ("all" or "active" or "inactive"))
            return BadRequest("Katılım durumu geçersiz.");
        department = string.IsNullOrWhiteSpace(department) ? null : department.Trim();
        if (department?.Length > 200) return BadRequest("Bölüm filtresi geçersiz.");
        if (access.Role == ProgramRoles.Student &&
            (unitId.HasValue || staffId.HasValue || department is not null))
            return StatusCode(403);

        var participations = await access.Scope(db.Participations.AsNoTracking()
                .Include(p => p.Student)
                .Where(p => p.Start <= periodEnd && (p.End == null || p.End >= periodStart)),
                selectedDate)
            .OrderBy(p => p.Student.Name).ToListAsync();
        var participationIds = participations.Select(p => p.Id).ToArray();
        var studentUnits = await db.StudentUnitAssignments.AsNoTracking()
            .Where(a => participationIds.Contains(a.ParticipationId) &&
                a.From <= periodEnd && (a.Until == null || a.Until >= periodStart))
            .ToListAsync();
        var personal = await db.StudentStaffAssignments.AsNoTracking()
            .Where(a => participationIds.Contains(a.ParticipationId) &&
                a.From <= periodEnd && (a.Until == null || a.Until >= periodStart))
            .ToListAsync();
        var unitIds = studentUnits.Select(a => a.UnitId)
            .Concat(participations.Where(p => p.UnitId.HasValue).Select(p => p.UnitId!.Value))
            .Distinct().ToArray();
        var units = await db.Units.AsNoTracking()
            .Where(u => unitIds.Contains(u.Id) && u.Faculty == ProgramRoles.ProgramFaculty)
            .ToDictionaryAsync(u => u.Id);
        var unitStaff = await db.UnitStaffAssignments.AsNoTracking()
            .Where(a => unitIds.Contains(a.UnitId) && a.Period == period &&
                a.Role == ProgramRoles.ResponsibleStaff &&
                a.From <= periodEnd && (a.Until == null || a.Until >= periodStart))
            .ToListAsync();
        var managerAssignments = access.Role == ProgramRoles.UnitResponsible
            ? await db.UnitStaffAssignments.AsNoTracking().Where(a =>
                a.StaffId == access.ActorId && a.Role == ProgramRoles.UnitResponsible &&
                a.Period == period && a.From <= periodEnd &&
                (a.Until == null || a.Until >= periodStart)).ToListAsync()
            : [];
        var staffIds = personal.Select(a => a.StaffId).Concat(personal.Select(a => a.AssignedBy))
            .Concat(studentUnits.Select(a => a.AssignedBy))
            .Concat(unitStaff.Select(a => a.StaffId)).Concat(unitStaff.Select(a => a.AssignedBy))
            .Distinct().ToArray();
        var staff = await accounts.Staff.AsNoTracking().Where(s => staffIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id);
        string StaffName(Guid id) => staff.TryGetValue(id, out var s) ? s.FullName : "Geçmiş personel";
        bool ActiveResponsible(Guid id) => staff.TryGetValue(id, out var s) && s.IsActive &&
            s.Role == ProgramRoles.ResponsibleStaff && s.Faculty == ProgramRoles.ProgramFaculty;
        static bool Covers(DateOnly from, DateOnly? until, DateOnly day) =>
            from <= day && (until == null || until >= day);
        static bool Overlaps(DateOnly leftFrom, DateOnly? leftUntil, DateOnly rightFrom, DateOnly? rightUntil) =>
            leftFrom <= (rightUntil ?? DateOnly.MaxValue) && rightFrom <= (leftUntil ?? DateOnly.MaxValue);
        static DateOnly Later(DateOnly left, DateOnly right) => left >= right ? left : right;
        static DateOnly? Earlier(DateOnly? left, DateOnly? right) =>
            left is null ? right : right is null ? left : left <= right ? left : right;
        var rows = new List<ProgramStaffMonitorRow>(participations.Count);
        foreach (var participation in participations)
        {
            var datedUnits = studentUnits.Where(a => a.ParticipationId == participation.Id &&
                Covers(a.From, a.Until, selectedDate)).ToArray();
            var actual = datedUnits.Where(a => a.Kind == "Actual").OrderByDescending(a => a.From).FirstOrDefault();
            var initial = datedUnits.Where(a => a.Kind == "Initial").OrderByDescending(a => a.From).FirstOrDefault();
            var effectiveUnitId = actual?.UnitId ?? initial?.UnitId ?? participation.UnitId;
            var effectiveUnitName = effectiveUnitId is Guid uid && units.TryGetValue(uid, out var unit)
                ? unit.Name : participation.Unit;
            var datedPersonal = personal.Where(a => a.ParticipationId == participation.Id &&
                Covers(a.From, a.Until, selectedDate)).OrderByDescending(a => a.From).ToArray();
            var datedUnitStaff = effectiveUnitId is Guid currentUnit
                ? unitStaff.Where(a => a.UnitId == currentUnit && Covers(a.From, a.Until, selectedDate))
                    .OrderByDescending(a => a.From).ToArray()
                : Array.Empty<ProgramUnitStaffAssignment>();
            var candidates = datedPersonal.Length > 0
                ? datedPersonal.Select(a => a.StaffId).Distinct().ToArray()
                : datedUnitStaff.Select(a => a.StaffId).Distinct().ToArray();
            var source = datedPersonal.Length > 0 ? "Bireysel atama" :
                datedUnitStaff.Length > 0 ? "Fiilî birim ataması" : "Atama yok";
            var selectedPersonal = datedPersonal.FirstOrDefault();
            var selectedUnitStaff = datedPersonal.Length == 0 ? datedUnitStaff.FirstOrDefault() : null;
            var from = selectedPersonal?.From ?? selectedUnitStaff?.From;
            var until = selectedPersonal?.Until ?? selectedUnitStaff?.Until;
            var duplicate = datedPersonal.Length > 1 ||
                datedPersonal.Length == 0 && datedUnitStaff.Length > 1;
            var state = candidates.Length switch
            {
                0 => "unassigned",
                > 1 => "conflict",
                _ when duplicate => "conflict",
                _ when !ActiveResponsible(candidates[0]) => "inactive",
                _ when until is DateOnly end && end >= selectedDate &&
                    end <= selectedDate.AddDays(14) => "ending",
                _ => "assigned"
            };
            var unitHistory = studentUnits.Where(a => a.ParticipationId == participation.Id)
                .Select(a => (a.UnitId, a.From, a.Until)).ToList();
            if (unitHistory.Count == 0 && participation.UnitId is Guid legacyUnit)
                unitHistory.Add((legacyUnit, participation.Start, participation.End));
            // A manager may view a student's history only on days when both the
            // student's effective unit and the manager's own assignment match.
            // The current scope check alone does not authorize the whole period.
            var managedUnitsByDate = new Dictionary<DateOnly, Guid>();
            if (access.Role == ProgramRoles.UnitResponsible)
            {
                for (var day = Later(periodStart, participation.Start);
                     day <= periodEnd && (participation.End is null || day <= participation.End);
                     day = day.AddDays(1))
                {
                    var unitAtDate = studentUnits.Where(a => a.ParticipationId == participation.Id &&
                            Covers(a.From, a.Until, day) && a.Kind == "Actual")
                        .OrderByDescending(a => a.From).Select(a => (Guid?)a.UnitId).FirstOrDefault()
                        ?? studentUnits.Where(a => a.ParticipationId == participation.Id &&
                                Covers(a.From, a.Until, day) && a.Kind == "Initial")
                            .OrderByDescending(a => a.From).Select(a => (Guid?)a.UnitId).FirstOrDefault()
                        ?? (day == today ? participation.UnitId : null);
                    if (unitAtDate is not Guid effectiveUnit) continue;
                    if (managerAssignments.Any(a => Covers(a.From, a.Until, day) &&
                            (a.UnitId == effectiveUnit ||
                             units.TryGetValue(effectiveUnit, out var u) && u.ParentUnitId == a.UnitId)))
                        managedUnitsByDate[day] = effectiveUnit;
                }
            }
            IEnumerable<(DateOnly From, DateOnly? Until)> VisibleRanges(
                DateOnly fromDate, DateOnly? untilDate, Guid? requiredUnit = null)
            {
                if (access.Role != ProgramRoles.UnitResponsible)
                    return [(fromDate, untilDate)];
                var start = Later(fromDate, periodStart);
                var end = Earlier(untilDate, periodEnd) ?? periodEnd;
                var result = new List<(DateOnly From, DateOnly? Until)>();
                DateOnly? rangeStart = null;
                for (var day = start; day <= end; day = day.AddDays(1))
                {
                    var visible = managedUnitsByDate.TryGetValue(day, out var effectiveUnit) &&
                        (!requiredUnit.HasValue || requiredUnit.Value == effectiveUnit);
                    if (visible && rangeStart is null) rangeStart = day;
                    if (!visible && rangeStart is DateOnly beginning)
                    {
                        result.Add((beginning, day.AddDays(-1)));
                        rangeStart = null;
                    }
                }
                if (rangeStart is DateOnly finalStart) result.Add((finalStart, end));
                return result;
            }
            var history = personal.Where(a => a.ParticipationId == participation.Id &&
                    (access.Role != ProgramRoles.ResponsibleStaff || a.StaffId == access.ActorId))
                .SelectMany(a => VisibleRanges(a.From, a.Until).Select(range =>
                    new ProgramStaffMonitorHistory("Bireysel", StaffName(a.StaffId),
                        range.From, range.Until, StaffName(a.AssignedBy), a.AssignedAt)))
                .Concat(studentUnits.Where(a => a.ParticipationId == participation.Id)
                    .SelectMany(a => VisibleRanges(a.From, a.Until, a.UnitId).Select(range =>
                        new ProgramStaffMonitorHistory(
                        a.Kind == "Actual" ? "Fiilî birim" : "İlk sorumluluk birimi",
                        units.TryGetValue(a.UnitId, out var historyUnit) ? historyUnit.Name : "Geçmiş birim",
                        range.From, range.Until, StaffName(a.AssignedBy), a.AssignedAt))))
                .Concat(unitStaff.Where(a => unitHistory.Any(u => u.UnitId == a.UnitId &&
                        Overlaps(u.From, u.Until, a.From, a.Until)) &&
                        (access.Role != ProgramRoles.ResponsibleStaff || a.StaffId == access.ActorId))
                    .SelectMany(a => VisibleRanges(a.From, a.Until, a.UnitId).Select(range =>
                        new ProgramStaffMonitorHistory(
                        units.TryGetValue(a.UnitId, out var historyUnit) ?
                            $"Birim: {historyUnit.Name}" : "Geçmiş birim",
                        StaffName(a.StaffId), range.From, range.Until,
                        StaffName(a.AssignedBy), a.AssignedAt))))
                .OrderByDescending(a => a.From).ThenByDescending(a => a.AssignedAt).ToArray();
            rows.Add(new ProgramStaffMonitorRow
            {
                ParticipationId = participation.Id, StudentName = participation.Student.Name,
                StudentNo = participation.Student.StudentNo, Department = participation.Student.Department,
                ParticipationActive = participation.Student.Active && participation.Start <= selectedDate &&
                    (participation.End == null || participation.End >= selectedDate),
                UnitId = effectiveUnitId, UnitName = effectiveUnitName,
                EffectiveStaffId = candidates.Length == 1 ? candidates[0] : null,
                EffectiveStaffName = candidates.Length == 1 ? StaffName(candidates[0]) :
                    candidates.Length > 1 ? "Birden çok Sorumlu Personel" : "Atanmamış",
                PersonalStaffName = datedPersonal.Length == 0 ? "Yok" :
                    string.Join(", ", datedPersonal.Select(a => StaffName(a.StaffId)).Distinct()),
                UnitStaffName = datedUnitStaff.Length == 0 ? "Yok" :
                    string.Join(", ", datedUnitStaff.Select(a => StaffName(a.StaffId)).Distinct()),
                Source = source, From = from, Until = until, State = state,
                CandidateStaffIds = candidates, History = history
            });
        }

        // The general scope may include other staff in a shared unit. Individual
        // assignments take precedence, so a staff member sees only effective work.
        if (access.Role == ProgramRoles.ResponsibleStaff)
            rows = rows.Where(r => r.CandidateStaffIds.Contains(access.ActorId)).ToList();
        var visibleUnits = rows.Where(r => r.UnitId.HasValue).Select(r => r.UnitId!.Value)
            .Distinct().Where(units.ContainsKey).OrderBy(id => units[id].Name)
            .Select(id => new ProgramStaffMonitorUnit(id, units[id].Name)).ToArray();
        var visibleStaffIds = rows.SelectMany(r => r.CandidateStaffIds)
            .Distinct().Where(staff.ContainsKey).ToArray();
        var visibleDepartments = rows.Select(r => r.Department)
            .Where(d => !string.IsNullOrWhiteSpace(d)).Distinct().Order().ToArray();
        if (unitId.HasValue && visibleUnits.All(u => u.Id != unitId.Value)) return StatusCode(403);
        if (staffId.HasValue && !visibleStaffIds.Contains(staffId.Value)) return StatusCode(403);
        if (department is not null && !visibleDepartments.Contains(department)) return StatusCode(403);
        var scopedRows = rows;
        if (unitId.HasValue) rows = rows.Where(r => r.UnitId == unitId).ToList();
        if (staffId.HasValue) rows = rows.Where(r => r.CandidateStaffIds.Contains(staffId.Value)).ToList();
        if (department is not null) rows = rows.Where(r => r.Department == department).ToList();
        if (status != "all") rows = rows.Where(r => r.State == status).ToList();
        if (participationStatus != "all") rows = rows.Where(r =>
            r.ParticipationActive == (participationStatus == "active")).ToList();

        var officialRows = scopedRows.Where(row =>
            !SyntheticAccountCatalog.IsSyntheticStudentNo(row.StudentNo)).ToList();
        return View(new ProgramStaffMonitorPage
        {
            Role = access.Role, Period = period, Date = selectedDate,
            PeriodEndingSoon = periodEnd >= selectedDate && periodEnd <= selectedDate.AddDays(30),
            UnitId = unitId, StaffId = staffId, Department = department, Status = status,
            ParticipationStatus = participationStatus,
            Units = visibleUnits,
            Departments = visibleDepartments,
            Staff = visibleStaffIds.OrderBy(id => staff[id].FullName)
                .Select(id => new ProgramStaffMonitorPerson(id, staff[id].FullName)).ToArray(),
            Rows = rows.OrderBy(r => r.StudentName).ThenBy(r => r.StudentNo).ToArray(),
            Total = officialRows.Count,
            PilotTests = scopedRows.Count - officialRows.Count,
            Unassigned = officialRows.Count(r => r.State == "unassigned"),
            Conflicts = officialRows.Count(r => r.State == "conflict" || r.State == "inactive"),
            EndingSoon = officialRows.Count(r => r.State == "ending")
        });
    }

    private static bool TryPeriod(string value, out DateOnly start, out DateOnly end)
    {
        start = default; end = default;
        if (value.Length != 9 || value[4] != '-' ||
            !int.TryParse(value[..4], out var year) ||
            !int.TryParse(value[5..], out var next) ||
            year is < 2000 or > 2098 || next != year + 1) return false;
        start = new DateOnly(year, 9, 1);
        end = new DateOnly(next, 8, 31);
        return true;
    }
}
