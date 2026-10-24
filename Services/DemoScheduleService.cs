using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public interface ICourseScheduleProvider
{
    IReadOnlyList<CourseMeeting> GetCourses(string studentEmail, DateOnly weekStart);
}

// SÜMOB için yetkili API erişimi sağlanana kadar kullanılan örnek ders akışı.
public sealed class DemoSumobCourseScheduleProvider : ICourseScheduleProvider
{
    private static readonly IReadOnlyList<CourseMeeting> Courses =
    [
        new(DayOfWeek.Monday, "Veri Yapıları", "Mühendislik F. · D-204", new(9, 0), new(11, 0)),
        new(DayOfWeek.Monday, "Yazılım Mühendisliği", "Mühendislik F. · B-112", new(13, 0), new(15, 0)),
        new(DayOfWeek.Wednesday, "Veritabanı Sistemleri", "Mühendislik F. · LAB-3", new(9, 0), new(11, 0)),
        new(DayOfWeek.Wednesday, "Bilgisayar Ağları", "Mühendislik F. · D-106", new(13, 0), new(15, 0)),
        new(DayOfWeek.Friday, "Algoritma Analizi", "Mühendislik F. · D-201", new(8, 0), new(10, 0))
    ];

    public IReadOnlyList<CourseMeeting> GetCourses(string studentEmail, DateOnly weekStart) => Courses;
}

// Adı eski arayüz bağımlılıkları için korunmuştur; plan verisi artık veritabanında tutulur.
public sealed class DemoScheduleService(IskurDbContext db, ICourseScheduleProvider courses, WorkPlanPolicyProvider policies)
{
    public static DateOnly StartOfWeek(DateOnly date) => date.AddDays(-((int)date.DayOfWeek + 6) % 7);

    public async Task<WeeklyScheduleViewModel> GetWeekAsync(string studentEmail, DateOnly selectedDate)
    {
        var monday = StartOfWeek(selectedDate);
        var shifts = await GetPlannedShiftsAsync(studentEmail, monday, monday.AddDays(6));
        var policy = await policies.GetAsync(selectedDate);

        var meetings = courses.GetCourses(studentEmail, monday);
        var names = new[] { "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi", "Pazar" };
        var days = Enumerable.Range(0, 7).Select(index =>
        {
            var date = monday.AddDays(index);
            var courseEvents = meetings.Where(meeting => meeting.Day == date.DayOfWeek)
                .Select(meeting => new ScheduleEvent(meeting.Title, meeting.Location, meeting.Start, meeting.End, "course"));
            var shiftEvents = shifts.Where(shift => shift.Date == date)
                .Select(shift => new ScheduleEvent("İŞKUR çalışması", shift.Unit, shift.Start, shift.End, "work", shift.Id));
            return new ScheduleDay(date, names[index], courseEvents.Concat(shiftEvents).OrderBy(item => item.Start).ToArray());
        }).ToArray();

        return new WeeklyScheduleViewModel { WeekStart = monday, Days = days, Shifts = shifts, Policy = policy };
    }

    public async Task<CalendarScheduleViewModel> GetCalendarAsync(string studentEmail, DateOnly selectedDate, string? viewMode)
    {
        var mode = viewMode == "week" ? "week" : "month";
        var monthStart = new DateOnly(selectedDate.Year, selectedDate.Month, 1);
        var from = mode == "week" ? StartOfWeek(selectedDate) : StartOfWeek(monthStart);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var through = mode == "week" ? from.AddDays(6) : StartOfWeek(monthEnd).AddDays(6);
        // Haftalık görünümde de aylık toplamı gösterebilmek için ayın tüm vardiyalarını al.
        var shifts = await GetPlannedShiftsAsync(studentEmail,
            from < monthStart ? from : monthStart,
            through > monthEnd ? through : monthEnd);
        var policy = await policies.GetAsync(selectedDate);
        var meetingsByWeek = new Dictionary<DateOnly, IReadOnlyList<CourseMeeting>>();
        var dayNames = new[] { "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi", "Pazar" };
        var days = new List<ScheduleDay>();
        for (var date = from; date <= through; date = date.AddDays(1))
        {
            var week = StartOfWeek(date);
            if (!meetingsByWeek.TryGetValue(week, out var meetings))
                meetingsByWeek[week] = meetings = courses.GetCourses(studentEmail, week);
            var courseEvents = meetings.Where(meeting => meeting.Day == date.DayOfWeek)
                .Select(meeting => new ScheduleEvent(meeting.Title, meeting.Location, meeting.Start, meeting.End, "course"));
            var shiftEvents = shifts.Where(shift => shift.Date == date)
                .Select(shift => new ScheduleEvent("İŞKUR çalışması", shift.Unit, shift.Start, shift.End, "work", shift.Id));
            days.Add(new ScheduleDay(date, dayNames[((int)date.DayOfWeek + 6) % 7],
                courseEvents.Concat(shiftEvents).OrderBy(item => item.Start).ToArray()));
        }

        return new CalendarScheduleViewModel
        {
            SelectedDate = selectedDate, ViewMode = mode, RangeStart = from, RangeEnd = through,
            Days = days, Shifts = shifts, Policy = policy
        };
    }

    public async Task<IReadOnlyList<WorkShift>> GetMonthAsync(string studentEmail, int year, int month)
    {
        if (year is < 2000 or > 2100 || month is < 1 or > 12) return [];
        var from = new DateOnly(year, month, 1);
        return await GetPlannedShiftsAsync(studentEmail, from, from.AddMonths(1).AddDays(-1));
    }

    public async Task<string?> TryAddShiftAsync(string studentEmail, DateOnly date, TimeOnly start, TimeOnly end, string dayPart)
    {
        var monday = StartOfWeek(date);
        var policy = await policies.GetAsync(date);
        var error = ValidateTime(policy, studentEmail, date, start, end, dayPart, monday);
        if (error is not null) return error;
        var participation = await db.ProgramParticipations
            .Include(x => x.StudentProfile).ThenInclude(x => x.User)
            .Where(x => x.StudentProfile.User.Email == studentEmail && x.Status == "Active")
            .OrderByDescending(x => x.StartDate).FirstOrDefaultAsync();
        if (participation is null) return "Aktif program kaydı bulunamadı.";
        if (date < participation.StartDate || (participation.EndDate.HasValue && date > participation.EndDate.Value))
            return "Tarih aktif katılım dönemi dışında.";
        var week = await GetPlannedShiftsAsync(studentEmail, monday, monday.AddDays(6));
        if (week.Any(x => x.Date == date)) return "Bu tarihte zaten bir çalışma günü var; saatlerini düzenleyebilirsiniz.";
        var weekError = policy.ValidateWeek(week.Select(x => (x.Date, x.Minutes))
            .Append((date, (int)(end - start).TotalMinutes)).ToArray());
        if (weekError is not null) return weekError;

        var plan = await db.MonthlyWorkPlans.FirstOrDefaultAsync(x =>
            x.ProgramParticipationId == participation.Id && x.Year == date.Year && x.Month == date.Month);
        if (plan is null)
        {
            plan = new MonthlyWorkPlan
            {
                Id = Guid.NewGuid(), ProgramParticipationId = participation.Id,
                Year = date.Year, Month = date.Month, Status = MonthlyPlanStatus.Draft,
                CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
            };
            db.MonthlyWorkPlans.Add(plan);
        }
        else if (!MonthlyPlanStatus.CanEdit(plan.Status)) return "İncelemedeki veya onaylanmış plan değiştirilemez.";
        plan.UpdatedAt = DateTimeOffset.UtcNow;
        var day = new PlannedWorkDay
        {
            Id = Guid.NewGuid(), MonthlyWorkPlanId = plan.Id,
            Date = date, StartTime = start, EndTime = end, DayPart = dayPart
        };
        db.PlannedWorkDays.Add(day);
        var audit = Audit(participation.StudentProfile.UserId, "PlanDayCreated", day.Id);
        audit.Reason = $"{date:yyyy-MM-dd} {dayPart} {start:HH:mm}-{end:HH:mm}";
        db.AuditEvents.Add(audit);
        await db.SaveChangesAsync();
        return null;
    }

    public async Task<string?> UpdateShiftAsync(string studentEmail, Guid id, TimeOnly start, TimeOnly end, string dayPart)
    {
        var day = await OwnedDay(studentEmail).FirstOrDefaultAsync(x => x.Id == id);
        if (day is null) return "Çalışma günü bulunamadı.";
        if (!MonthlyPlanStatus.CanEdit(day.MonthlyWorkPlan.Status)) return "İncelemedeki veya onaylanmış plan değiştirilemez.";
        var policy = await policies.GetAsync(day.Date);
        var error = ValidateTime(policy, studentEmail, day.Date, start, end, dayPart, StartOfWeek(day.Date));
        if (error is not null) return error;
        var week = await GetPlannedShiftsAsync(studentEmail, StartOfWeek(day.Date), StartOfWeek(day.Date).AddDays(6));
        var weekError = policy.ValidateWeek(week.Where(x => x.Id != id).Select(x => (x.Date, x.Minutes))
            .Append((day.Date, (int)(end - start).TotalMinutes)).ToArray());
        if (weekError is not null) return weekError;
        var oldStart = day.StartTime;
        var oldEnd = day.EndTime;
        var oldPart = day.DayPart;
        day.StartTime = start;
        day.EndTime = end;
        day.DayPart = dayPart;
        day.MonthlyWorkPlan.UpdatedAt = DateTimeOffset.UtcNow;
        var audit = Audit(day.MonthlyWorkPlan.ProgramParticipation.StudentProfile.UserId, "PlanDayUpdated", day.Id);
        audit.Reason = $"{day.Date:yyyy-MM-dd} {oldPart} {oldStart:HH:mm}-{oldEnd:HH:mm} -> {dayPart} {start:HH:mm}-{end:HH:mm}";
        db.AuditEvents.Add(audit);
        await db.SaveChangesAsync();
        return null;
    }

    public async Task<bool> RemoveShiftAsync(string studentEmail, Guid id)
    {
        var day = await OwnedDay(studentEmail).FirstOrDefaultAsync(x => x.Id == id);
        if (day is null || !MonthlyPlanStatus.CanEdit(day.MonthlyWorkPlan.Status)) return false;
        if (!(await policies.GetAsync(day.Date)).IsMonthEditable(day.Date, DateOnly.FromDateTime(DateTime.Today))) return false;
        var actorId = day.MonthlyWorkPlan.ProgramParticipation.StudentProfile.UserId;
        day.MonthlyWorkPlan.UpdatedAt = DateTimeOffset.UtcNow;
        db.PlannedWorkDays.Remove(day);
        var audit = Audit(actorId, "PlanDayRemoved", id);
        audit.Reason = $"{day.Date:yyyy-MM-dd} {day.StartTime:HH:mm}-{day.EndTime:HH:mm}";
        db.AuditEvents.Add(audit);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<IReadOnlyList<WorkShift>> GetPlannedShiftsAsync(string studentEmail, DateOnly from, DateOnly through)
    {
        var days = await db.PlannedWorkDays.AsNoTracking()
            .Include(x => x.MonthlyWorkPlan).ThenInclude(x => x.ProgramParticipation).ThenInclude(x => x.WorkUnit)
            .Where(x => x.MonthlyWorkPlan.ProgramParticipation.StudentProfile.User.Email == studentEmail &&
                        x.Date >= from && x.Date <= through)
            .OrderBy(x => x.Date).ThenBy(x => x.StartTime).ToListAsync();
        return days.Select(x => new WorkShift(x.Id, x.Date, x.StartTime, x.EndTime,
            x.MonthlyWorkPlan.ProgramParticipation.WorkUnit?.Name ?? "Atanmadı", x.MonthlyWorkPlan.Status, x.DayPart)).ToArray();
    }

    private IQueryable<PlannedWorkDay> OwnedDay(string email) => db.PlannedWorkDays
        .Include(x => x.MonthlyWorkPlan).ThenInclude(x => x.ProgramParticipation).ThenInclude(x => x.StudentProfile)
        .Where(x => x.MonthlyWorkPlan.ProgramParticipation.StudentProfile.User.Email == email);

    private string? ValidateTime(WorkPlanPolicy policy, string email, DateOnly date, TimeOnly start, TimeOnly end, string dayPart, DateOnly monday)
    {
        var error = policy.ValidateShift(date, start, end, dayPart, DateOnly.FromDateTime(DateTime.Today));
        if (error is not null) return error;
        if (courses.GetCourses(email, monday).Any(x => x.Day == date.DayOfWeek && start < x.End && end > x.Start))
            return "Seçilen saat örnek ders programındaki bir dersle çakışıyor.";
        return null;
    }

    private static AuditEvent Audit(Guid actorId, string action, Guid id) => new()
    {
        Id = Guid.NewGuid(), ActorUserId = actorId, Action = action,
        EntityType = "PlannedWorkDay", EntityId = id.ToString(), OccurredAt = DateTimeOffset.UtcNow
    };
}
