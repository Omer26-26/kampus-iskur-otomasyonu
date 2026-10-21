using IskurOtomasyonu.Models;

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

public sealed class DemoScheduleService(ICourseScheduleProvider courses)
{
    private readonly object _gate = new();
    private readonly Dictionary<string, List<WorkShift>> _shifts = new(StringComparer.OrdinalIgnoreCase);

    public static DateOnly StartOfWeek(DateOnly date) => date.AddDays(-((int)date.DayOfWeek + 6) % 7);

    public WeeklyScheduleViewModel GetWeek(string studentEmail, DateOnly selectedDate)
    {
        var monday = StartOfWeek(selectedDate);
        var key = Key(studentEmail, monday);
        List<WorkShift> shifts;
        lock (_gate)
        {
            shifts = GetOrSeed(key, monday).ToList();
        }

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

        return new WeeklyScheduleViewModel { WeekStart = monday, Days = days, Shifts = shifts };
    }

    public bool TryAddShift(string studentEmail, DateOnly date, TimeOnly start, TimeOnly end, out string error)
    {
        var monday = StartOfWeek(date);
        var duration = (int)(end.ToTimeSpan() - start.ToTimeSpan()).TotalMinutes;
        if (duration != ProgramRules.MinutesPerDay)
        {
            error = "Bir çalışma günü tam 7 saat 30 dakika olmalıdır.";
            return false;
        }

        if (start < new TimeOnly(8, 0) || end > new TimeOnly(20, 0))
        {
            error = "Bu prototipte vardiyalar 08.00–20.00 arasında planlanabilir.";
            return false;
        }

        if (courses.GetCourses(studentEmail, monday).Any(course =>
                course.Day == date.DayOfWeek && start < course.End && end > course.Start))
        {
            error = "Seçilen çalışma saati SÜMOB örnek ders programındaki bir dersle çakışıyor.";
            return false;
        }

        lock (_gate)
        {
            var shifts = GetOrSeed(Key(studentEmail, monday), monday);
            if (shifts.Any(shift => shift.Date == date && start < shift.End && end > shift.Start))
            {
                error = "Bu saat aralığında zaten bir çalışma planınız var.";
                return false;
            }

            if (shifts.Select(shift => shift.Date).Distinct().Count() >= ProgramRules.MaxDaysPerWeek ||
                shifts.Sum(shift => shift.Minutes) + duration > ProgramRules.MaxMinutesPerWeek)
            {
                error = "Haftada en fazla 3 gün ve toplam 22,5 saat planlanabilir.";
                return false;
            }

            shifts.Add(new WorkShift(Guid.NewGuid(), date, start, end, "Bilgi İşlem Daire Başkanlığı"));
        }

        error = string.Empty;
        return true;
    }

    public bool RemoveShift(string studentEmail, DateOnly selectedDate, Guid id)
    {
        var monday = StartOfWeek(selectedDate);
        lock (_gate)
        {
            return GetOrSeed(Key(studentEmail, monday), monday).RemoveAll(shift => shift.Id == id) > 0;
        }
    }

    public IReadOnlyList<WorkShift> GetPlannedShifts(string studentEmail, DateOnly from, DateOnly through)
    {
        var studentPrefix = $"{studentEmail.Trim().ToLowerInvariant()}|";
        lock (_gate)
        {
            return _shifts.Where(entry => entry.Key.StartsWith(studentPrefix, StringComparison.OrdinalIgnoreCase))
                .SelectMany(entry => entry.Value)
                .Where(shift => shift.Date >= from && shift.Date <= through)
                .OrderBy(shift => shift.Date).ThenBy(shift => shift.Start)
                .ToArray();
        }
    }

    private List<WorkShift> GetOrSeed(string key, DateOnly monday)
    {
        if (_shifts.TryGetValue(key, out var existing)) return existing;
        var seeded = new List<WorkShift>
        {
            new(Guid.NewGuid(), monday.AddDays(1), new(9, 0), new(16, 30), "Bilgi İşlem Daire Başkanlığı"),
            new(Guid.NewGuid(), monday.AddDays(3), new(9, 0), new(16, 30), "Bilgi İşlem Daire Başkanlığı")
        };
        _shifts[key] = seeded;
        return seeded;
    }

    private static string Key(string email, DateOnly monday) => $"{email.Trim().ToLowerInvariant()}|{monday:yyyy-MM-dd}";
}
