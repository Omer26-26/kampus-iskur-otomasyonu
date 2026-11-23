using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

public sealed record CourseOccurrence(DateOnly Date, TimeOnly StartTime, TimeOnly EndTime);

public static class CourseScheduleRules
{
    public static int Weekday(DateOnly date) => date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;

    public static bool Overlaps(TimeOnly firstStart, TimeOnly firstEnd, TimeOnly secondStart, TimeOnly secondEnd) =>
        firstStart < secondEnd && secondStart < firstEnd;

    public static IReadOnlyList<CourseOccurrence> Expand(
        DateOnly startsOn, DateOnly endsOn, IEnumerable<ProgramCourseSession> sessions)
    {
        if (endsOn < startsOn || endsOn.DayNumber - startsOn.DayNumber > 370)
            throw new ArgumentOutOfRangeException(nameof(endsOn));
        var weekly = sessions.ToArray();
        if (weekly.Any(s => s.Weekday is < 1 or > 7 || s.StartTime >= s.EndTime))
            throw new ArgumentException("Geçersiz ders günü veya saat aralığı.", nameof(sessions));
        var occurrences = new List<CourseOccurrence>();
        for (var date = startsOn; date <= endsOn; date = date.AddDays(1))
            foreach (var session in weekly.Where(s => s.Weekday == Weekday(date)))
                occurrences.Add(new CourseOccurrence(date, session.StartTime, session.EndTime));
        return occurrences;
    }
}
