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
