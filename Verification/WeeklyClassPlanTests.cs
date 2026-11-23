using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;

internal static class WeeklyClassPlanTests
{
    public static void Run(Action<bool, string> check)
    {
        var monday = new DateOnly(2026, 10, 19);
        var classes = new Dictionary<int, WeeklyClassDay>
        {
            [1] = new() { Weekday = 1, MorningClass = true, AfternoonClass = true },
            [2] = new() { Weekday = 2, MorningClass = true },
            [3] = new() { Weekday = 3, AfternoonClass = true },
            [4] = new() { Weekday = 4 },
            [5] = new() { Weekday = 5 }
        };
        check(ProgramRules.ValidateClassSlot(new(monday, "Tam", true), classes) != null, "İki dersli gün tümüyle kapalı");
        check(ProgramRules.ValidateClassSlot(new(monday.AddDays(1), "Öğleden önce", true), classes) != null, "Sabah dersinde sabah çalışması engellenir");
        check(ProgramRules.ValidateClassSlot(new(monday.AddDays(1), "Öğleden sonra", true), classes) == null, "Sabah dersinde öğleden sonra çalışılabilir");
        check(ProgramRules.ValidateClassSlot(new(monday.AddDays(2), "Öğleden önce", true), classes) == null, "Öğleden sonra dersinde sabah çalışılabilir");
        check(ProgramRules.ValidateClassSlot(new(monday.AddDays(2), "Tam", true), classes) != null, "Tek dersli gün tam gün seçilemez");
        check(ProgramRules.ValidateClassSlot(new(monday.AddDays(3), "Tam", false), classes) == null, "Derssiz gün tam çalışma için uygundur");
        check(ProgramRules.ValidateWorkTime(new(9, 0), new(13, 0), 3.75m, "Öğleden önce") != null, "Sabah çalışma saati öğleden sonraya taşamaz");
        check(ProgramRules.ValidateWorkTime(new(13, 0), new(16, 45), 3.75m, "Öğleden sonra") == null, "Öğleden sonra uygun saat aralığı kabul edilir");

        var crossMonthWeek = new[]
        {
            new ProgramRules.WorkAllocation(new(2026, 11, 30), 7.5m),
            new ProgramRules.WorkAllocation(new(2026, 12, 1), 7.5m),
            new ProgramRules.WorkAllocation(new(2026, 12, 2), 7.5m)
        };
        check(ProgramRules.ValidateWeeklyCapacity(crossMonthWeek) == null, "Ay sınırındaki üç tam gün 22,5 saate uyar");
        check(ProgramRules.ValidateWeeklyCapacity(crossMonthWeek.Append(new(new(2026, 12, 3), 3.75m))) != null,
            "Ay sınırında dördüncü yarım gün reddedilir");
        check(ProgramRules.ValidateWeeklyCapacity(new[]
        {
            new ProgramRules.WorkAllocation(new(2026, 11, 30), 8m),
            new ProgramRules.WorkAllocation(new(2026, 12, 1), 8m),
            new ProgramRules.WorkAllocation(new(2026, 12, 2), 8m)
        }) != null, "Üç gün de olsa 22,5 saat sınırı aşılmaz");

        var oneHundredFortyDates = Enumerable.Range(0, 140).Select(i => new DateOnly(2026, 1, 1).AddDays(i)).ToArray();
        check(ProgramRules.ValidateProgramDateLimit(oneHundredFortyDates, [], []) == null,
            "140 seçili tarihin her biri tam veya yarım günden bağımsız bir gün sayılır");
        check(ProgramRules.ValidateProgramDateLimit(oneHundredFortyDates.Append(new DateOnly(2026, 5, 21)), [], []) != null,
            "141. farklı seçili tarih reddedilir");
        check(ProgramRules.ValidateProgramDateLimit(oneHundredFortyDates, [oneHundredFortyDates[0]], []) == null,
            "Aynı tarihte çalışma ve doğrulanmış eğitim iki kez sayılmaz");
        check(ProgramRules.ValidateProgramDateLimit(oneHundredFortyDates, [new DateOnly(2026, 5, 21)], []) != null,
            "Farklı tarihte doğrulanmış eğitim 140 sınırına eklenir");
        check(ProgramRules.ValidateProgramDateLimit(oneHundredFortyDates, [new DateOnly(2026, 5, 21)], [oneHundredFortyDates[0]]) == null,
            "İzinli çalışma tarihi 140 günlük rezervasyondan çıkar");
    }
}
