using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

// Versioned, read-only program contract. Every student resource starts from the
// actor's participation scope and the Technology Faculty program boundary.
[ApiController]
[Route("api/v1")]
public sealed class ProgramReadApiController(ProgramDbContext db, ProgramAccess access) : Controller
{
    private const string ProgramFaculty = "Teknoloji Fakültesi";

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session))
        {
            context.Result = Unauthorized();
            return;
        }
        if (access.Role != "SUPER" && access.Faculty != ProgramFaculty)
        {
            context.Result = StatusCode(StatusCodes.Status403Forbidden);
            return;
        }
        await next();
    }

    private IQueryable<Participation> ScopedParticipations =>
        access.Scope(db.Participations.AsNoTracking()).Where(p => p.Student.Faculty == ProgramFaculty);

    // Historical resources are checked at their own date. A current assignment
    // must not reveal records from before the staff member's responsibility began.
    private bool DateScopedStaff => access.Role is ProgramRoles.UnitResponsible or ProgramRoles.ResponsibleStaff;
    private Task<Guid[]> ParticipationIds(Guid studentId) =>
        access.Role == ProgramRoles.Student && access.ProgramStudentId != studentId
            ? Task.FromResult(Array.Empty<Guid>())
            : db.Participations.AsNoTracking()
                .Where(p => p.StudentId == studentId && p.Student.Faculty == ProgramFaculty)
                .Select(p => p.Id).ToArrayAsync();

    private async Task<HashSet<(Guid ParticipationId, DateOnly Date)>> AllowedDates(
        IEnumerable<(Guid ParticipationId, DateOnly Date)> candidates)
    {
        var allowed = new HashSet<(Guid ParticipationId, DateOnly Date)>();
        foreach (var candidate in candidates.Distinct())
            if (await access.Scope(db.Participations.AsNoTracking()
                .Where(p => p.Id == candidate.ParticipationId), candidate.Date).AnyAsync())
                allowed.Add(candidate);
        return allowed;
    }

    [HttpGet("identity")]
    public IActionResult Identity() => Ok(new ProgramApiIdentity(access.ActorId, access.Role, access.ProgramStudentId, access.Faculty));

    [HttpGet("oturum/ben")]
    public async Task<IActionResult> Me()
    {
        var today = ProgramRules.Today(DateTimeOffset.UtcNow);
        Guid[] unitIds;
        bool active;
        if (access.Role == ProgramRoles.Student)
        {
            if (access.ProgramStudentId is not Guid studentId) return Unauthorized();
            var periods = await db.Participations.AsNoTracking()
                .Where(p => p.StudentId == studentId && p.Student.Faculty == ProgramFaculty &&
                    p.Start <= today && (p.End == null || p.End >= today))
                .Select(p => new { p.Id, p.UnitId, p.Student.Active }).ToListAsync();
            active = periods.Any(p => p.Active);
            var periodIds = periods.Select(p => p.Id).ToArray();
            unitIds = await db.StudentUnitAssignments.AsNoTracking()
                .Where(a => periodIds.Contains(a.ParticipationId) && a.Kind == "Actual" &&
                    a.From <= today && (a.Until == null || a.Until >= today))
                .Select(a => a.UnitId).Distinct().ToArrayAsync();
            if (unitIds.Length == 0)
                unitIds = periods.Where(p => p.UnitId.HasValue)
                    .Select(p => p.UnitId!.Value).Distinct().ToArray();
        }
        else
        {
            active = true; // ProgramAccess.Load already verified the active staff account.
            unitIds = access.Role == ProgramRoles.Secretary
                ? await db.Units.AsNoTracking().Where(u => u.Faculty == ProgramFaculty && u.Active)
                    .Select(u => u.Id).ToArrayAsync()
                : await db.UnitStaffAssignments.AsNoTracking()
                    .Where(a => a.StaffId == access.ActorId && a.Role == access.Role &&
                        a.From <= today && (a.Until == null || a.Until >= today))
                    .Select(a => a.UnitId).Distinct().ToArrayAsync();
        }
        return Ok(new ProgramApiSessionIdentity(access.ActorId, [access.Role],
            unitIds.Order().ToArray(), active));
    }

    [HttpPost("oturum/kapat"), ValidateAntiForgeryToken]
    public IActionResult CloseSession()
    {
        HttpContext.Session.Clear();
        return NoContent();
    }

    [HttpGet("students")]
    public async Task<IActionResult> Students([FromQuery] int skip = 0, [FromQuery] int take = 50,
        [FromQuery] bool testKayitlari = false)
    {
        if (skip < 0 || take is < 1 or > 100) return BadRequest("skip veya take sınırı geçersiz.");
        var scoped = ScopedParticipations;
        if (!testKayitlari && access.Role != ProgramRoles.Student)
            scoped = scoped.Where(p =>
                !SyntheticAccountCatalog.AllSyntheticStudentNumbers.Contains(p.Student.StudentNo) &&
                !p.Student.StudentNo.StartsWith("269901"));
        var rows = await scoped
            .Select(p => new { p.StudentId, p.Student.StudentNo, p.Student.Name,
                p.Student.Department, p.Student.Active })
            .Distinct().OrderBy(s => s.Name).ThenBy(s => s.StudentNo)
            .Skip(skip).Take(take).ToListAsync();
        return Ok(rows.Select(s => new ProgramApiStudent(s.StudentId, s.StudentNo,
            s.Name, s.Department, s.Active,
            SyntheticAccountCatalog.IsSyntheticStudentNo(s.StudentNo))).ToList());
    }

    [HttpGet("students/{studentId:guid}")]
    public async Task<IActionResult> Student(Guid studentId)
    {
        var row = await ScopedParticipations.Where(p => p.StudentId == studentId)
            .Select(p => new ProgramApiStudent(p.StudentId, p.Student.StudentNo, p.Student.Name,
                p.Student.Department, p.Student.Active,
                SyntheticAccountCatalog.AllSyntheticStudentNumbers.Contains(p.Student.StudentNo) ||
                p.Student.StudentNo.StartsWith("269901"))).FirstOrDefaultAsync();
        return row is null ? NotFound() : Ok(row);
    }

    [HttpGet("students/{studentId:guid}/plans/{year:int}/{month:int}")]
    public async Task<IActionResult> Plans(Guid studentId, int year, int month)
    {
        if (year is < 2000 or > 2100 || month is < 1 or > 12) return BadRequest("Geçersiz ay veya yıl.");
        var participationIds = await ParticipationIds(studentId);
        if (participationIds.Length == 0) return NotFound();
        var plans = await db.Plans.AsNoTracking()
            .Where(p => participationIds.Contains(p.ParticipationId) && p.Year == year && p.Month == month)
            .OrderBy(p => p.ChangedAt)
            .Select(p => new ProgramApiPlanHeader(p.Id, p.ParticipationId, p.State, p.ChangedAt))
            .ToListAsync();
        var planIds = plans.Select(p => p.Id).ToArray();
        var days = await db.Days.AsNoTracking().Where(d => planIds.Contains(d.PlanId))
            .OrderBy(d => d.Date)
            .Select(d => new { d.PlanId, d.Plan.ParticipationId, d.Date, d.Slot,
                d.Hours, d.StartTime, d.EndTime, d.Id })
            .ToListAsync();
        var exclusions = await db.Exclusions.AsNoTracking().Where(d => planIds.Contains(d.PlanId))
            .OrderBy(d => d.Date)
            .Select(d => new { d.PlanId, d.Plan.ParticipationId, d.Date, d.Reason })
            .ToListAsync();
        var allowed = await AllowedDates(days.Select(d => (d.ParticipationId, d.Date))
            .Concat(exclusions.Select(d => (d.ParticipationId, d.Date))));
        var visibleDays = days.Where(d => allowed.Contains((d.ParticipationId, d.Date))).ToList();
        var visibleExclusions = exclusions.Where(d => allowed.Contains((d.ParticipationId, d.Date))).ToList();
        var visiblePlans = DateScopedStaff
            ? plans.Where(p => visibleDays.Any(d => d.PlanId == p.Id) ||
                visibleExclusions.Any(e => e.PlanId == p.Id)).ToList()
            : plans;
        if (DateScopedStaff && visiblePlans.Count == 0) return NotFound();
        return Ok(new ProgramApiMonthPlans(studentId, year, month, visiblePlans.Select(p =>
            new ProgramApiPlan(p.Id, p.ParticipationId, p.State, p.ChangedAt,
                visibleDays.Where(d => d.PlanId == p.Id)
                    .Select(d => new ProgramApiPlanDay(d.PlanId, d.Date, d.Slot, d.Hours,
                        d.StartTime, d.EndTime, d.Id)).ToArray(),
                visibleExclusions.Where(d => d.PlanId == p.Id)
                    .Select(d => new ProgramApiExcludedDay(d.PlanId, d.Date, d.Reason)).ToArray())).ToArray()));
    }

    [HttpGet("students/{studentId:guid}/leaves")]
    public async Task<IActionResult> Leaves(Guid studentId, [FromQuery] int skip = 0, [FromQuery] int take = 50)
    {
        if (skip < 0 || take is < 1 or > 100) return BadRequest("skip veya take sınırı geçersiz.");
        var participationIds = await ParticipationIds(studentId);
        if (participationIds.Length == 0) return NotFound();
        var leaves = await db.Leaves.AsNoTracking().Where(l => participationIds.Contains(l.ParticipationId))
            .OrderByDescending(l => l.Start).ThenByDescending(l => l.AppliedAt)
            .ToListAsync();
        var dates = leaves.Where(l => l.End >= l.Start &&
                (!DateScopedStaff || l.End.DayNumber - l.Start.DayNumber <= 366))
            .SelectMany(l => Enumerable.Range(0,
                    DateScopedStaff ? l.End.DayNumber - l.Start.DayNumber + 1 : 1)
                .Select(offset => (l.ParticipationId, l.Start.AddDays(offset))));
        var allowed = await AllowedDates(dates);
        var eligible = leaves.Where(l => l.End >= l.Start &&
            (!DateScopedStaff || l.End.DayNumber - l.Start.DayNumber <= 366) &&
            Enumerable.Range(0, DateScopedStaff ? l.End.DayNumber - l.Start.DayNumber + 1 : 1)
                .All(offset => allowed.Contains((l.ParticipationId, l.Start.AddDays(offset)))))
            .ToList();
        if (DateScopedStaff && eligible.Count == 0) return NotFound();
        var visible = eligible
            .Skip(skip).Take(take)
            .Select(l => new ProgramApiLeave(l.Id, l.ParticipationId, l.Start, l.End,
                l.Type, l.State, l.Days,
                access.Role is ProgramRoles.Student or ProgramRoles.Secretary ? l.Reason : "",
                l.AppliedAt)).ToList();
        return Ok(visible);
    }

    [HttpGet("students/{studentId:guid}/attendance/{year:int}/{month:int}")]
    public async Task<IActionResult> Attendance(Guid studentId, int year, int month)
    {
        if (year is < 2000 or > 2100 || month is < 1 or > 12) return BadRequest("Geçersiz ay veya yıl.");
        var participationIds = await ParticipationIds(studentId);
        if (participationIds.Length == 0) return NotFound();
        var approvedPlanIds = await db.Plans.AsNoTracking()
            .Where(p => participationIds.Contains(p.ParticipationId) && p.Year == year && p.Month == month && p.State == "Onaylandı")
            .Select(p => p.Id).ToArrayAsync();
        var planned = await db.Days.AsNoTracking().Where(d => approvedPlanIds.Contains(d.PlanId))
            .OrderBy(d => d.Date)
            .Select(d => new { d.PlanId, d.Plan.ParticipationId, d.Date, d.Slot,
                d.Hours, d.StartTime, d.EndTime, d.Id })
            .ToListAsync();
        var allowed = await AllowedDates(planned.Select(d => (d.ParticipationId, d.Date)));
        var visible = planned.Where(d => allowed.Contains((d.ParticipationId, d.Date))).ToList();
        if (DateScopedStaff && visible.Count == 0) return NotFound();
        var dayIds = visible.Select(d => d.Id).ToArray();
        var evidence = await db.Attendance.AsNoTracking().Where(a => dayIds.Contains(a.PlannedDayId))
            .Select(a => new ProgramApiAttendanceEvidence(a.PlannedDayId, a.State, a.At,
                a.CheckoutAt, a.Hours, a.Reason)).ToListAsync();
        var byDay = evidence.ToDictionary(a => a.PlannedDayId);
        return Ok(new ProgramApiMonthAttendance(studentId, year, month,
            visible.Select(d => new ProgramApiAttendanceDay(d.Id, d.Date, d.Slot,
                d.Hours, d.StartTime, d.EndTime, byDay.GetValueOrDefault(d.Id))).ToArray()));
    }

    [HttpGet("students/{studentId:guid}/academic-events/{year:int}/{month:int}")]
    public async Task<IActionResult> AcademicEvents(Guid studentId, int year, int month)
    {
        if (year is < 2000 or > 2100 || month is < 1 or > 12) return BadRequest("Geçersiz ay veya yıl.");
        var participationIds = await ParticipationIds(studentId);
        if (participationIds.Length == 0) return NotFound();
        var first = new DateOnly(year, month, 1);
        var end = first.AddMonths(1);
        var events = await db.AcademicEvents.AsNoTracking()
            .Where(e => participationIds.Contains(e.ParticipationId) && e.Date >= first && e.Date < end)
            .OrderBy(e => e.Date).ThenBy(e => e.StartTime)
            .ToListAsync();
        var allowed = await AllowedDates(events.Select(e => (e.ParticipationId, e.Date)));
        var visible = events.Where(e => allowed.Contains((e.ParticipationId, e.Date)))
            .Select(e => new ProgramApiAcademicEvent(e.Id, e.Date, e.Kind, e.Title,
                e.StartTime, e.EndTime, e.Source)).ToList();
        if (DateScopedStaff && visible.Count == 0) return NotFound();
        return Ok(visible);
    }

    [HttpGet("students/{studentId:guid}/trainings/{year:int}/{month:int}")]
    public async Task<IActionResult> Trainings(Guid studentId, int year, int month)
    {
        if (year is < 2000 or > 2100 || month is < 1 or > 12) return BadRequest("Geçersiz ay veya yıl.");
        var participationIds = await ParticipationIds(studentId);
        if (participationIds.Length == 0) return NotFound();
        var first = new DateOnly(year, month, 1);
        var end = first.AddMonths(1);
        var periods = await db.Participations.AsNoTracking()
            .Where(p => participationIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Start, p.End }).ToListAsync();
        var trainings = await db.Trainings.AsNoTracking()
            .Where(t => t.Faculty == ProgramFaculty && t.Date >= first && t.Date < end)
            .OrderBy(t => t.Date)
            .Select(t => new { t.Id, t.Date, t.Title, t.Announcement }).ToListAsync();
        var candidatePairs = trainings.SelectMany(t => periods
            .Where(p => p.Start <= t.Date && (p.End == null || p.End >= t.Date))
            .Select(p => (ParticipationId: p.Id, Date: t.Date)));
        var allowed = await AllowedDates(candidatePairs);
        var eligible = trainings.Where(t => periods.Any(p =>
            allowed.Contains((p.Id, t.Date)))).ToList();
        if (DateScopedStaff && eligible.Count == 0) return NotFound();
        var trainingIds = eligible.Select(t => t.Id).ToArray();
        var confirmed = await db.TrainingAttendance.AsNoTracking()
            .Where(a => participationIds.Contains(a.ParticipationId) && trainingIds.Contains(a.TrainingId))
            .Select(a => new { a.TrainingId, a.ParticipationId, a.VerifiedAt }).ToListAsync();
        var excuses = await db.TrainingExcuses.AsNoTracking()
            .Where(e => participationIds.Contains(e.ParticipationId) && trainingIds.Contains(e.TrainingId))
            .Select(e => new { e.TrainingId, e.ParticipationId, e.SubmittedAt }).ToListAsync();
        return Ok(eligible.Select(t => new ProgramApiTraining(t.Id, t.Date, t.Title, t.Announcement,
            confirmed.Any(a => a.TrainingId == t.Id && allowed.Contains((a.ParticipationId, t.Date))),
            confirmed.FirstOrDefault(a => a.TrainingId == t.Id && allowed.Contains((a.ParticipationId, t.Date)))?.VerifiedAt,
            excuses.Any(e => e.TrainingId == t.Id && allowed.Contains((e.ParticipationId, t.Date))),
            excuses.FirstOrDefault(e => e.TrainingId == t.Id && allowed.Contains((e.ParticipationId, t.Date)))?.SubmittedAt)).ToArray());
    }
}

public sealed record ProgramApiIdentity(Guid ActorId, string Role, Guid? StudentId, string Faculty);
public sealed record ProgramApiSessionIdentity(Guid KullaniciKimligi,
    IReadOnlyList<string> Roller, IReadOnlyList<Guid> BirimKimlikleri, bool EtkinMi);
public sealed record ProgramApiStudent(Guid Id, string StudentNo, string Name, string Department,
    bool Active, bool TestKaydi = false);
public sealed record ProgramApiPlanHeader(Guid Id, Guid ParticipationId, string State, DateTime ChangedAt);
public sealed record ProgramApiPlanDay(Guid PlanId, DateOnly Date, string Slot, decimal Hours,
    TimeOnly? StartTime, TimeOnly? EndTime, Guid Id);
public sealed record ProgramApiExcludedDay(Guid PlanId, DateOnly Date, string Reason);
public sealed record ProgramApiPlan(Guid Id, Guid ParticipationId, string State, DateTime ChangedAt,
    IReadOnlyList<ProgramApiPlanDay> Days, IReadOnlyList<ProgramApiExcludedDay> Exclusions);
public sealed record ProgramApiMonthPlans(Guid StudentId, int Year, int Month, IReadOnlyList<ProgramApiPlan> Plans);
public sealed record ProgramApiLeave(Guid Id, Guid ParticipationId, DateOnly Start, DateOnly End,
    string Type, string State, decimal Days, string Reason, DateTime AppliedAt);
public sealed record ProgramApiAttendanceEvidence(Guid PlannedDayId, string State, DateTimeOffset EntryAt,
    DateTimeOffset? ExitAt, decimal Hours, string Reason);
public sealed record ProgramApiAttendanceDay(Guid PlannedDayId, DateOnly Date, string Slot, decimal PlannedHours,
    TimeOnly? StartTime, TimeOnly? EndTime, ProgramApiAttendanceEvidence? Evidence);
public sealed record ProgramApiMonthAttendance(Guid StudentId, int Year, int Month,
    IReadOnlyList<ProgramApiAttendanceDay> Days);
public sealed record ProgramApiAcademicEvent(Guid Id, DateOnly Date, string Kind, string Title,
    TimeOnly StartTime, TimeOnly EndTime, string Source);
public sealed record ProgramApiTraining(Guid Id, DateOnly Date, string Title, string Announcement,
    bool Verified, DateTimeOffset? VerifiedAt, bool ExcuseSubmitted, DateTimeOffset? ExcuseSubmittedAt);
