using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;

internal static class AcademicCalendarTests
{
    public static void Run(Action<bool, string> check)
    {
        var student = new Participation { Student = new ProgramStudent { Name = "Takvim Öğrencisi" }, Start = new(2026, 10, 1) };
        var other = new Participation { Student = new ProgramStudent { Name = "Başka Öğrenci" }, Start = new(2026, 10, 1) };
        var dashboard = new ProgramDashboard
        {
            Role = "STUDENT", Year = 2026, Month = 10, Students = [student, other],
            Plans =
            [
                new MonthlyPlan { ParticipationId = student.Id, Year = 2026, Month = 10, State = "Onaylandı", Days = [new PlannedDay { Date = new(2026, 10, 5), Slot = "Tam", Hours = 7.5m, HasClass = true, StartTime = new(9, 0), EndTime = new(17, 0) }], Exclusions = [new PlanExcludedDay { Date = new(2026, 10, 14), Reason = "Sınav beyanı" }] },
                new MonthlyPlan { ParticipationId = other.Id, Year = 2026, Month = 10, State = "Bekliyor", Days = [new PlannedDay { Date = new(2026, 10, 6), Slot = "Tam", Hours = 7.5m }] }
            ],
            AcademicEvents =
            [
                new AcademicEvent { ParticipationId = student.Id, Date = new(2026, 10, 5), Kind = "Class", Title = "Veri Yapıları", StartTime = new(8, 0), EndTime = new(9, 30) },
                new AcademicEvent { ParticipationId = student.Id, Date = new(2026, 10, 14), Kind = "Exam", Title = "Algoritmalar sınavı", StartTime = new(10, 0), EndTime = new(11, 0) },
                new AcademicEvent { ParticipationId = Guid.NewGuid(), Date = new(2026, 10, 14), Kind = "Class", Title = "Kapsam dışı ders", StartTime = new(12, 0), EndTime = new(13, 0) }
            ]
        };
        var events = ProgramCalendarService.Events(dashboard);
        check(events.Any(e => e.Kind == "work" && e.Date == new DateOnly(2026, 10, 5)) && !events.Any(e => e.Kind == "work" && e.Date == new DateOnly(2026, 10, 6)), "Takvim yalnız onaylı çalışmayı gösterir");
        check(events.Any(e => e.Title == "Veri Yapıları" && e.StartTime == new TimeOnly(8, 0)) && events.Any(e => e.Title == "Algoritmalar sınavı" && e.Kind == "exam"), "Adlı ders ve sınav saatleriyle görünür");
        check(events.Count(e => e.Date == new DateOnly(2026, 10, 5) && e.Kind == "class") == 1 && events.Count(e => e.Date == new DateOnly(2026, 10, 14) && e.Kind == "exam") == 1, "Adlı kayıt eski beyanı tekrarlamaz");
        check(events.All(e => e.Title != "Kapsam dışı ders"), "Başka katılımın akademik kaydı görünmez");
        var placed = ProgramCalendarService.LayoutTimed(events.Where(e => e.Date == new DateOnly(2026, 10, 5)));
        check(placed.Count == 2 && placed.All(e => e.LaneCount == 2) && placed.Select(e => e.Lane).Distinct().Count() == 2, "Saatleri çakışan ders ve çalışma ayrı sütunlarda görünür");
    }
}
