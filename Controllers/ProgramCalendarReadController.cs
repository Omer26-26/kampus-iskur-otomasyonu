using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

// A month is assembled from the same dated records used by the MVC calendar.
// Staff only receive dates within their historical assignment scope.
[ApiController]
[Route("api/v1/katilimlar")]
public sealed class ProgramCalendarReadController(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock) : Controller
{
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session)) { context.Result = Unauthorized(); return; }
        if (access.Role != ProgramRoles.TechnicalAdmin &&
            access.Faculty != ProgramRoles.ProgramFaculty)
        {
            context.Result = StatusCode(StatusCodes.Status403Forbidden);
            return;
        }
        await next();
    }

    [HttpGet("{id:guid}/takvim")]
    public async Task<IActionResult> Month(Guid id, [FromQuery] int yil, [FromQuery] int ay)
    {
        if (yil is < 2000 or > 2100 || ay is < 1 or > 12)
            return BadRequest("Geçersiz ay veya yıl.");
        var participation = await db.Participations.AsNoTracking().Include(p => p.Student)
            .SingleOrDefaultAsync(p => p.Id == id &&
                p.Student.Faculty == ProgramRoles.ProgramFaculty);
        if (participation is null) return NotFound();
        if (access.Role == ProgramRoles.Student &&
            access.ProgramStudentId != participation.StudentId) return NotFound();

        var first = new DateOnly(yil, ay, 1);
        var last = first.AddMonths(1).AddDays(-1);
        var dates = Enumerable.Range(0, last.Day).Select(i => first.AddDays(i)).ToArray();
        var visible = new HashSet<DateOnly>();
        if (access.Role is ProgramRoles.Secretary or ProgramRoles.TechnicalAdmin or ProgramRoles.Student)
            visible.UnionWith(dates);
        else
            foreach (var date in dates)
                if (await access.Scope(db.Participations.AsNoTracking().Where(p => p.Id == id),
                        date).AnyAsync())
                    visible.Add(date);
        if (visible.Count == 0) return NotFound();

        var events = await db.AcademicEvents.AsNoTracking()
            .Where(e => e.ParticipationId == id && e.Date >= first && e.Date <= last &&
                (e.Kind == "Class" || e.Kind == "Exam"))
            .OrderBy(e => e.Date).ThenBy(e => e.StartTime).ToListAsync();
        var hasCourseDeclaration = await db.CourseDeclarations.AsNoTracking()
            .AnyAsync(d => d.ParticipationId == id && d.WithdrawnAt == null);
        var weekly = await db.WeeklyClasses.AsNoTracking()
            .Where(w => w.StudentId == participation.StudentId).ToDictionaryAsync(w => w.Weekday);
        var plan = await db.Plans.AsNoTracking().Include(p => p.Days)
            .Include(p => p.Exclusions)
            .SingleOrDefaultAsync(p => p.ParticipationId == id && p.Year == yil && p.Month == ay);
        var visiblePlan = plan is { State: not "Reddedildi" } ? plan : null;
        var holidays = await db.Holidays.AsNoTracking()
            .Where(h => h.Date >= first && h.Date <= last).ToDictionaryAsync(h => h.Date);
        var leaves = await db.Leaves.AsNoTracking()
            .Where(l => l.ParticipationId == id && l.State == "Onaylandı" &&
                l.Start <= last && l.End >= first).ToListAsync();
        var facultyTraining = await db.Trainings.AsNoTracking()
            .Where(t => t.Faculty == ProgramRoles.ProgramFaculty && t.Date >= first &&
                t.Date <= last).OrderBy(t => t.Date).ToListAsync();
        // Eligibility governs current participation. A former participant may still read
        // training that occurred during their participation, without gaining new actions.
        var today = ProgramRules.Today(clock.GetUtcNow());
        var training = facultyTraining.Where(t =>
            TrainingRules.IsEligible(participation, t.Date) ||
            (!participation.Student.Active && t.Date <= today &&
             participation.Start <= t.Date &&
             (participation.End is null || participation.End >= t.Date))).ToArray();
        var trainingIds = training.Select(t => t.Id).ToArray();
        var verified = await db.TrainingAttendance.AsNoTracking()
            .Where(a => a.ParticipationId == id && trainingIds.Contains(a.TrainingId))
            .Select(a => a.TrainingId).ToListAsync();
        var excuses = await db.TrainingExcuses.AsNoTracking()
            .Where(e => e.ParticipationId == id && trainingIds.Contains(e.TrainingId))
            .Select(e => e.TrainingId).ToListAsync();
        var confirmedTrainings = verified.ToHashSet();
        var submittedExcuses = excuses.ToHashSet();
        var planDayIds = visiblePlan?.Days.Select(d => d.Id).ToArray() ?? [];
        var attendedDayIds = (await db.Attendance.AsNoTracking()
            .Where(a => planDayIds.Contains(a.PlannedDayId))
            .Select(a => a.PlannedDayId).ToListAsync()).ToHashSet();

        var policy = await db.Policies.AsNoTracking().FirstOrDefaultAsync() ?? new ProgramPolicy();
        var editor = access.Role is ProgramRoles.Student or ProgramRoles.Secretary;
        var monthError = ProgramRules.ValidatePlanMonthAccess(yil, ay, policy, today,
            manager: access.Role == ProgramRoles.Secretary,
            requestedEdit: access.Role == ProgramRoles.Student && plan?.State == "Düzenleme İstendi");
        var locked = await db.MonthlyCloses.AsNoTracking().AnyAsync(c =>
            c.Faculty == ProgramRoles.ProgramFaculty && c.Year == yil && c.Month == ay &&
            c.State == "Locked");
        var allocations = await db.Days.AsNoTracking()
            .Where(d => d.Plan.ParticipationId == id && d.Plan.State != "Reddedildi")
            .Select(d => new ProgramRules.WorkAllocation(d.Date, d.Hours)).ToListAsync();
        var allLeaveRanges = await db.Leaves.AsNoTracking()
            .Where(l => l.ParticipationId == id && l.State == "Onaylandı" && l.Type == "İzin")
            .Select(l => new { l.Start, l.End }).ToListAsync();
        var allLeaveDates = allocations.Select(a => a.Date)
            .Where(date => allLeaveRanges.Any(l => l.Start <= date && l.End >= date)).ToHashSet();
        var verifiedTrainingDates = await db.TrainingAttendance.AsNoTracking()
            .Where(a => a.ParticipationId == id &&
                a.Training.Faculty == ProgramRoles.ProgramFaculty)
            .Select(a => a.Training.Date).ToListAsync();

        var result = new List<ProgramApiCalendarDay>(visible.Count);
        foreach (var date in dates.Where(visible.Contains))
        {
            var dayClasses = events.Where(e => e.Date == date && e.Kind == "Class").ToArray();
            var dayExams = events.Where(e => e.Date == date && e.Kind == "Exam")
                .Select(e => new ProgramApiCalendarEvent(e.Id, e.Title, e.StartTime,
                    e.EndTime, e.Source)).ToList();
            if (visiblePlan?.Exclusions.Any(e => e.Date == date) == true && dayExams.Count == 0)
                dayExams.Add(new ProgramApiCalendarEvent(null, "Sınav beyanı", null, null,
                    "PlanBeyani"));
            var classItems = dayClasses.Select(e => new ProgramApiCalendarEvent(e.Id,
                e.Title, e.StartTime, e.EndTime, e.Source)).ToList();
            weekly.TryGetValue((int)date.DayOfWeek, out var weeklyDay);
            if (!hasCourseDeclaration && weeklyDay is not null && dayClasses.Length == 0)
            {
                if (weeklyDay.MorningClass)
                    classItems.Add(new ProgramApiCalendarEvent(null, "Öğleden önce ders beyanı",
                        null, null, "HaftalikForm"));
                if (weeklyDay.AfternoonClass)
                    classItems.Add(new ProgramApiCalendarEvent(null, "Öğleden sonra ders beyanı",
                        null, null, "HaftalikForm"));
            }
            var work = visiblePlan?.Days.SingleOrDefault(d => d.Date == date);
            var leave = leaves.FirstOrDefault(l => l.Start <= date && l.End >= date);
            var dayTraining = training.Where(t => t.Date == date)
                .Select(t => new ProgramApiCalendarTraining(t.Id, t.Title,
                    confirmedTrainings.Contains(t.Id), submittedExcuses.Contains(t.Id))).ToArray();
            var holiday = holidays.GetValueOrDefault(date);
            var reason = "UYGUN";
            var detail = "Çalışma dilimi seçilebilir; son denetim plan kaydında yapılır.";
            var candidateSlots = new List<ProgramApiCalendarSlot>();

            if (!editor) { reason = "SALT_OKUNUR"; detail = "Bu rol çalışma planı seçimi yapamaz."; }
            else if (!participation.Student.Active) { reason = "PASIF_KATILIM"; detail = "Geçmiş kayıtlar okunabilir; pasif öğrenci plan yapamaz."; }
            else if (date < participation.Start || participation.End is DateOnly end && date > end ||
                     participation.PlannedEnd is DateOnly plannedEnd && date > plannedEnd)
            { reason = "KATILIM_DISI"; detail = "Tarih katılım aralığı dışında."; }
            else if (locked) { reason = "AY_KAPALI"; detail = "Kilitli ayın planı değiştirilemez."; }
            else if (monthError is not null) { reason = "PLAN_DONEMI_KAPALI"; detail = monthError; }
            else if (date <= today) { reason = "GECMIS_TARIH"; detail = "Geçmiş veya bugünkü gün için yeni plan seçimi kapalı."; }
            else if (holiday is not null) { reason = "RESMI_TATIL"; detail = holiday.Name; }
            else if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            { reason = "HAFTA_SONU"; detail = "Hafta sonu çalışma seçilemez."; }
            else if (dayExams.Count != 0) { reason = "SINAV"; detail = "Sınav tarihinde çalışma seçilemez."; }
            else if (leave is not null) { reason = "IZINLI"; detail = "Onaylı izin bulunan plan günü değiştirilemez."; }
            else if (work is not null && attendedDayIds.Contains(work.Id))
            { reason = "DEVAM_KAYDI_VAR"; detail = "Devam kanıtı bulunan plan günü değiştirilemez."; }
            else if (!hasCourseDeclaration && weekly.Count != 5)
            { reason = "DERS_BEYANI_EKSIK"; detail = "Önce ders/şube beyanı veya haftalık ders formu tamamlanmalıdır."; }
            else
            {
                var weeklySchedule = hasCourseDeclaration ? null : weekly;
                var hasClass = dayClasses.Length != 0 || weeklyDay is { MorningClass: true } or { AfternoonClass: true };
                var provisional = ProgramCalendarAvailability.Slots(date, policy, weeklySchedule,
                    dayClasses, hasClass);
                var weeklyBlocked = false;
                var limitBlocked = false;
                foreach (var slot in provisional)
                {
                    var proposed = allocations.Where(a => a.Date != date)
                        .Append(new ProgramRules.WorkAllocation(date,
                            ProgramRules.Hours(slot.Dilim, policy.DailyHours))).ToArray();
                    if (ProgramRules.ValidateWeeklyCapacity(proposed) is not null)
                    { weeklyBlocked = true; continue; }
                    if (ProgramRules.ValidateProgramDateLimit(proposed.Select(a => a.Date),
                            verifiedTrainingDates, allLeaveDates) is not null)
                    { limitBlocked = true; continue; }
                    candidateSlots.Add(slot);
                }
                if (candidateSlots.Count == 0)
                {
                    reason = weeklyBlocked ? "HAFTALIK_SINIR" : limitBlocked ?
                        "PROGRAM_GUN_SINIRI" : "DERS_SAATI_CAKISMASI";
                    detail = weeklyBlocked ? "Haftalık tarih veya saat sınırı dolu." :
                        limitBlocked ? "140 farklı tarih sınırı dolu." :
                        "Ders saatleriyle uyumlu çalışma dilimi yok.";
                }
                else if (hasClass)
                {
                    reason = "KISMI_CAKISMA";
                    detail = "Ders bulunan gün için açıklama gereklidir; yalnız boş saatler seçilebilir.";
                }
                else if (dayTraining.Length != 0)
                {
                    reason = "EGITIM_VAR";
                    detail = "Bu tarihte zorunlu eğitim var; çakışma yetkili tarafından değerlendirilir.";
                }
            }

            var state = holiday is not null ? "RESMI_TATIL" : leave is not null ? "IZINLI" :
                work is not null && visiblePlan?.State == "Onaylandı" ? "ONAYLI_CALISMA" :
                work is not null ? "GONDERILMIS_PLAN" : dayExams.Count != 0 ? "SINAV" :
                dayTraining.Length != 0 ? "EGITIM" : classItems.Count != 0 ? "DERS" :
                candidateSlots.Count != 0 ? "UYGUN" : "BELIRLENMEMIS";
            result.Add(new ProgramApiCalendarDay(date, state, reason, detail,
                candidateSlots.Count != 0, candidateSlots,
                work is null ? null : new ProgramApiCalendarWork(work.Id, visiblePlan!.State,
                    work.Slot, work.Hours, work.StartTime, work.EndTime),
                classItems, dayExams,
                leave is null ? null : new ProgramApiCalendarLeave(leave.Id, leave.Type),
                dayTraining, holiday?.Name));
        }
        return Ok(new ProgramApiCalendarMonth(id, yil, ay, participation.Student.Active,
            result));
    }
}

internal static class ProgramCalendarAvailability
{
    public static IReadOnlyList<ProgramApiCalendarSlot> Slots(DateOnly date, ProgramPolicy policy,
        IReadOnlyDictionary<int, WeeklyClassDay>? weekly,
        IReadOnlyList<AcademicEvent> classes, bool hasClass)
    {
        var options = new List<ProgramApiCalendarSlot>();
        foreach (var name in new[] { "Öğleden önce", "Öğleden sonra", "Tam" })
        {
            if (weekly is not null && ProgramRules.ValidateClassSlot(
                    new PlanSelection(date, name, hasClass), weekly) is not null) continue;
            if (name == "Tam" && (options.All(s => s.Dilim != "Öğleden önce") ||
                                  options.All(s => s.Dilim != "Öğleden sonra"))) continue;
            var earliest = name == "Öğleden sonra" ? new TimeOnly(12, 0) : new TimeOnly(8, 0);
            var latest = name == "Öğleden önce" ? new TimeOnly(12, 0) : new TimeOnly(20, 0);
            var minutes = (double)(ProgramRules.Hours(name, policy.DailyHours) * 60m);
            for (var start = earliest; start < latest; start = start.AddMinutes(15))
            {
                var end = start.AddMinutes(minutes);
                if (end > latest || end <= start) break;
                if (ProgramRules.ValidateWorkTime(start, end,
                        ProgramRules.Hours(name, policy.DailyHours), name) is not null) continue;
                if (classes.Any(c => CourseScheduleRules.Overlaps(start, end,
                        c.StartTime, c.EndTime))) continue;
                options.Add(new ProgramApiCalendarSlot(name, start, end, hasClass));
                break;
            }
        }
        return options;
    }
}

public sealed record ProgramApiCalendarMonth(Guid KatilimKimligi, int Yil, int Ay,
    bool OgrenciAktif, IReadOnlyList<ProgramApiCalendarDay> Gunler);
public sealed record ProgramApiCalendarDay(DateOnly Tarih, string DurumKodu,
    string NedenKodu, string Aciklama, bool Secilebilir,
    IReadOnlyList<ProgramApiCalendarSlot> SecilebilirDilimler,
    ProgramApiCalendarWork? PlanGunu, IReadOnlyList<ProgramApiCalendarEvent> Dersler,
    IReadOnlyList<ProgramApiCalendarEvent> Sinavlar, ProgramApiCalendarLeave? Izin,
    IReadOnlyList<ProgramApiCalendarTraining> Egitimler, string? ResmiTatil);
public sealed record ProgramApiCalendarSlot(string Dilim, TimeOnly Baslangic,
    TimeOnly Bitis, bool AciklamaGerekli);
public sealed record ProgramApiCalendarWork(Guid PlanGunuKimligi, string PlanDurumu,
    string Dilim, decimal PlanlananSaat, TimeOnly? Baslangic, TimeOnly? Bitis);
public sealed record ProgramApiCalendarEvent(Guid? Kimlik, string Baslik,
    TimeOnly? Baslangic, TimeOnly? Bitis, string Kaynak);
public sealed record ProgramApiCalendarLeave(Guid IzinKimligi, string Tur);
public sealed record ProgramApiCalendarTraining(Guid EgitimKimligi, string Baslik,
    bool KatilimDogrulandi, bool MazeretBildirildi);
