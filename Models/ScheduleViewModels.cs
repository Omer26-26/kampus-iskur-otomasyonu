namespace IskurOtomasyonu.Models;

public static class ProgramRules
{
    public const int MaxDaysPerWeek = 3;
    public const int MinutesPerDay = 450;
    public const int MaxMinutesPerWeek = MaxDaysPerWeek * MinutesPerDay;
}

public sealed record CourseMeeting(DayOfWeek Day, string Title, string Location, TimeOnly Start, TimeOnly End);

public sealed record WorkShift(Guid Id, DateOnly Date, TimeOnly Start, TimeOnly End, string Unit, string PlanStatus, string DayPart)
{
    public int Minutes => (int)(End.ToTimeSpan() - Start.ToTimeSpan()).TotalMinutes;
}

public sealed record ScheduleEvent(string Title, string Detail, TimeOnly Start, TimeOnly End, string Kind, Guid? ShiftId = null)
{
    public int TopPercent => Math.Clamp((int)Math.Round((Start.ToTimeSpan().TotalMinutes - 480) / 720 * 100), 0, 100);
    public int HeightPercent => Math.Clamp((int)Math.Round((End.ToTimeSpan() - Start.ToTimeSpan()).TotalMinutes / 720 * 100), 3, 100);
}

public sealed record ScheduleDay(DateOnly Date, string DayName, IReadOnlyList<ScheduleEvent> Events);

public sealed class WeeklyScheduleViewModel
{
    public required DateOnly WeekStart { get; init; }
    public DateOnly WeekEnd => WeekStart.AddDays(6);
    public required IReadOnlyList<ScheduleDay> Days { get; init; }
    public required IReadOnlyList<WorkShift> Shifts { get; init; }
    public required IskurOtomasyonu.Services.WorkPlanPolicy Policy { get; init; }
    public int WorkMinutes => Shifts.Sum(shift => shift.Minutes);
    public int WorkDayCount => Shifts.Select(shift => shift.Date).Distinct().Count();
    public decimal WorkHours => WorkMinutes / 60m;
    public int WorkProgress => (int)Math.Round(WorkMinutes * 100m / Policy.MaxMinutesPerWeek);
}

public sealed class CalendarScheduleViewModel
{
    public required DateOnly SelectedDate { get; init; }
    public required string ViewMode { get; init; }
    public required DateOnly RangeStart { get; init; }
    public required DateOnly RangeEnd { get; init; }
    public required IReadOnlyList<ScheduleDay> Days { get; init; }
    public required IReadOnlyList<WorkShift> Shifts { get; init; }
    public required IskurOtomasyonu.Services.WorkPlanPolicy Policy { get; init; }

    public DateOnly MonthStart => new(SelectedDate.Year, SelectedDate.Month, 1);
    public DateOnly WeekStart => IskurOtomasyonu.Services.DemoScheduleService.StartOfWeek(SelectedDate);
    public DateOnly WeekEnd => WeekStart.AddDays(6);
    public ScheduleDay SelectedDay => Days.Single(day => day.Date == SelectedDate);
    public IReadOnlyList<WorkShift> SelectedDayShifts => Shifts.Where(shift => shift.Date == SelectedDate).ToArray();
    public IReadOnlyList<WorkShift> SelectedWeekShifts => Shifts.Where(shift => shift.Date >= WeekStart && shift.Date <= WeekEnd).ToArray();
    public IReadOnlyList<WorkShift> MonthShifts => Shifts.Where(shift => shift.Date.Year == SelectedDate.Year && shift.Date.Month == SelectedDate.Month).ToArray();
    public int WeekMinutes => SelectedWeekShifts.Sum(shift => shift.Minutes);
    public int WeekDayCount => SelectedWeekShifts.Select(shift => shift.Date).Distinct().Count();

    public (TimeOnly Start, TimeOnly End, string DayPart)? SuggestedShift()
    {
        var earliest = Policy.StartHour * 60;
        var latest = Policy.EndHour * 60;
        var courses = SelectedDay.Events.Where(item => item.Kind == "course").ToArray();
        foreach (var (duration, dayPart) in new[] { (Policy.FullDayMinutes, "Full"), (Policy.HalfDayMinutes, "Half") })
        {
            // Ders olmayan bir günde 09.00'u tercih et; uygun değilse daha erken saatleri de dene.
            var preferred = Math.Max(earliest, 9 * 60);
            foreach (var beginning in new[] { preferred, earliest })
            {
                var finish = beginning == preferred ? latest : Math.Min(latest, preferred);
                for (var minute = beginning; minute + duration <= finish; minute += 15)
                {
                    var end = minute + duration;
                    if (courses.Any(course => minute < course.End.Hour * 60 + course.End.Minute
                        && end > course.Start.Hour * 60 + course.Start.Minute)) continue;
                    return (TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(minute)),
                        TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(end)), dayPart);
                }
            }
        }
        return null;
    }
}
