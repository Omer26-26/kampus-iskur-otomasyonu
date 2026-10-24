using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

public record ProgramCalendarEvent(DateOnly Date, string Kind, string Title, string Detail, string? StudentName = null, TimeOnly? StartTime = null, TimeOnly? EndTime = null);

public static class ProgramCalendarService
{
    public static IReadOnlyList<ProgramCalendarEvent> Events(ProgramDashboard dashboard)
    {
        var participations = dashboard.Students.ToDictionary(p => p.Id);
        var events = new List<ProgramCalendarEvent>();
        var showNames = dashboard.Role != "STUDENT";

        foreach (var holiday in dashboard.Holidays.Where(h => h.Date.Year == dashboard.Year && h.Date.Month == dashboard.Month))
            events.Add(new(holiday.Date, "holiday", holiday.Name, "Resmî tatil"));

        foreach (var plan in dashboard.Plans
            .Where(p => participations.ContainsKey(p.ParticipationId) && p.Year == dashboard.Year && p.Month == dashboard.Month)
            .GroupBy(p => p.ParticipationId)
            .Select(group => group.OrderByDescending(p => p.ChangedAt).First()))
        {
            var participation = participations[plan.ParticipationId];
            var studentName = showNames ? participation.Student.Name : null;

            // Academic dates are declarations stored with the latest plan, not verified course timetable data.
            foreach (var day in plan.Days.Where(d => d.HasClass))
                events.Add(new(day.Date, "class", "Ders beyanı", "Ders adı ve saati henüz kayıtlı değil.", studentName));
            foreach (var exam in plan.Exclusions)
                events.Add(new(exam.Date, "exam", "Sınav beyanı", exam.Reason, studentName));

            if (plan.State != "Onaylandı") continue;
            foreach (var day in plan.Days)
                events.Add(new(day.Date, "work", "İŞKUR çalışması", $"{day.Hours:0.##} ücretlendirilen saat · {participation.Unit}", studentName, day.StartTime, day.EndTime));
        }

        return events.OrderBy(e => e.Date).ThenBy(e => e.Kind switch
        {
            "holiday" => 0, "exam" => 1, "class" => 2, _ => 3
        }).ToList();
    }
}
