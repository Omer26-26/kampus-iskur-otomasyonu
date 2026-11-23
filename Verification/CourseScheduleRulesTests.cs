using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;

internal static class CourseScheduleRulesTests
{
    public static void Run(Action<bool, string> check)
    {
        var sessions = new[]
        {
            new ProgramCourseSession { Weekday = 1, StartTime = new(18, 0), EndTime = new(20, 0) },
            new ProgramCourseSession { Weekday = 3, StartTime = new(19, 0), EndTime = new(21, 30) }
        };
        var events = CourseScheduleRules.Expand(new(2026, 11, 23), new(2026, 12, 2), sessions);
        check(events.Count == 4 && events[0].Date == new DateOnly(2026, 11, 23) &&
            events.Last().Date == new DateOnly(2026, 12, 2),
            "İkinci öğretim haftalık şube saati gerçek tarih ve saatlere açılır");
        check(events.All(e => e.StartTime >= new TimeOnly(18, 0)),
            "Akşam dersi sabah/öğleden sonra varsayımına indirgenmez");
        check(CourseScheduleRules.Overlaps(new(9, 0), new(10, 0), new(9, 30), new(11, 0)) &&
            !CourseScheduleRules.Overlaps(new(9, 0), new(10, 0), new(10, 0), new(11, 0)),
            "Ders ve çalışma aralıklarında bitiş sınırı çakışma sayılmaz");
        try
        {
            CourseScheduleRules.Expand(new(2026, 11, 23), new(2026, 11, 30),
                [new ProgramCourseSession { Weekday = 8, StartTime = new(8, 0), EndTime = new(9, 0) }]);
            check(false, "Geçersiz ders günü reddedilir");
        }
        catch (ArgumentException)
        {
            check(true, "Geçersiz ders günü reddedilir");
        }
    }
}
