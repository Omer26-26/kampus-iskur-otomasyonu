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
    }
}
