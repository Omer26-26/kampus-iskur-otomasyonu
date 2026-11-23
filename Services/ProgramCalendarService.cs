using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

public record ProgramCalendarEvent(DateOnly Date, string Kind, string Title, string Detail, string? StudentName = null, TimeOnly? StartTime = null, TimeOnly? EndTime = null);
public record ProgramCalendarPlacement(ProgramCalendarEvent Event, int Lane, int LaneCount);

public static class ProgramCalendarService
{
    public static IReadOnlyList<ProgramCalendarPlacement> LayoutTimed(IEnumerable<ProgramCalendarEvent> events)
    {
        var result = new List<ProgramCalendarPlacement>();
        var group = new List<(ProgramCalendarEvent Event, int Lane)>();
        var laneEnds = new List<TimeOnly>();
        var groupEnd = TimeOnly.MinValue;
        void Flush()
        {
            foreach (var (item, lane) in group) result.Add(new(item, lane, laneEnds.Count));
            group.Clear(); laneEnds.Clear(); groupEnd = TimeOnly.MinValue;
        }
        foreach (var item in events.Where(e => e.StartTime != null && e.EndTime != null).OrderBy(e => e.StartTime).ThenBy(e => e.EndTime))
        {
            var start = item.StartTime!.Value; var end = item.EndTime!.Value;
            if (group.Count > 0 && start >= groupEnd) Flush();
            var lane = laneEnds.FindIndex(value => value <= start);
            if (lane < 0) { lane = laneEnds.Count; laneEnds.Add(end); } else laneEnds[lane] = end;
            group.Add((item, lane));
            if (end > groupEnd) groupEnd = end;
        }
        if (group.Count > 0) Flush();
        return result;
    }

    public static IReadOnlyList<ProgramCalendarEvent> Events(ProgramDashboard dashboard)
    {
        var participations = dashboard.Students.ToDictionary(p => p.Id);
        var events = new List<ProgramCalendarEvent>();
        var showNames = dashboard.Role != "STUDENT";

        foreach (var item in dashboard.AcademicEvents.Where(e => participations.ContainsKey(e.ParticipationId) && e.Date.Year == dashboard.Year && e.Date.Month == dashboard.Month))
            events.Add(new(item.Date, item.Kind == "Exam" ? "exam" : "class", item.Title,
                item.Kind == "Exam" ? "Sınav · Öğrenci beyanı" : "Ders · Öğrenci beyanı",
                showNames ? participations[item.ParticipationId].Student.Name : null, item.StartTime, item.EndTime));

        foreach (var holiday in dashboard.Holidays.Where(h => h.Date.Year == dashboard.Year && h.Date.Month == dashboard.Month))
            events.Add(new(holiday.Date, "holiday", holiday.Name, "Resmî tatil"));

        foreach (var training in dashboard.Trainings.Where(t => participations.Values.Any(p => TrainingRules.IsEligible(p, t.Date))))
            events.Add(new(training.Date, "training", training.Title, "Zorunlu ortak eğitim · katılım yetkili tarafından doğrulanır"));

        foreach (var plan in dashboard.Plans
            .Where(p => participations.ContainsKey(p.ParticipationId) && p.Year == dashboard.Year && p.Month == dashboard.Month)
            .GroupBy(p => p.ParticipationId)
            .Select(group => group.OrderByDescending(p => p.ChangedAt).First()))
        {
            var participation = participations[plan.ParticipationId];
            var studentName = showNames ? participation.Student.Name : null;

            // Academic dates are declarations stored with the latest plan, not verified course timetable data.
            foreach (var day in plan.Days.Where(d => d.HasClass && !dashboard.AcademicEvents.Any(e => e.ParticipationId == plan.ParticipationId && e.Date == d.Date && e.Kind == "Class")))
                events.Add(new(day.Date, "class", "Ders beyanı", "Ders adı ve saati henüz kayıtlı değil.", studentName));
            foreach (var exam in plan.Exclusions.Where(d => !dashboard.AcademicEvents.Any(e => e.ParticipationId == plan.ParticipationId && e.Date == d.Date && e.Kind == "Exam")))
                events.Add(new(exam.Date, "exam", "Sınav beyanı", exam.Reason, studentName));

            if (plan.State != "Onaylandı") continue;
            foreach (var day in plan.Days)
                events.Add(new(day.Date, "work", "İŞKUR çalışması", $"{day.Hours:0.##} planlanan saat · {participation.Unit}", studentName, day.StartTime, day.EndTime));
        }

        foreach (var leave in dashboard.Leaves.Where(l => participations.ContainsKey(l.ParticipationId) && l.State == "Onaylandı"))
        {
            var first = new DateOnly(dashboard.Year,dashboard.Month,1);
            var start = leave.Start > first ? leave.Start : first;
            var last = first.AddMonths(1).AddDays(-1);
            for(var date=start; date<=leave.End && date<=last; date=date.AddDays(1))
                events.Add(new(date,"leave","Onaylı izin",leave.Type,showNames?participations[leave.ParticipationId].Student.Name:null));
        }
        foreach(var task in dashboard.Tasks.Where(t=>participations.ContainsKey(t.ParticipationId) && t.Due.Year==dashboard.Year && t.Due.Month==dashboard.Month))
            events.Add(new(task.Due,"task",task.Completed?"Tamamlanan görev":"Görev son tarihi",task.Description,showNames?participations[task.ParticipationId].Student.Name:null));
        foreach(var attendance in dashboard.Attendance.Where(a=>a.PlannedDay.Date.Year==dashboard.Year && a.PlannedDay.Date.Month==dashboard.Month))
        {
            var id=attendance.PlannedDay.Plan.ParticipationId;
            if(participations.ContainsKey(id)) events.Add(new(attendance.PlannedDay.Date,"attendance","Devam kaydı",attendance.State,showNames?participations[id].Student.Name:null));
        }
        return events.OrderBy(e => e.Date).ThenBy(e => e.Kind switch
        {
            "holiday" => 0, "exam" => 1, "class" => 2, _ => 3
        }).ToList();
    }
}
