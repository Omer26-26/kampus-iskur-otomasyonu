using IskurOtomasyonu.Models;
namespace IskurOtomasyonu.Services;

public static class QrScheduleRules
{
    public static bool Valid(TimeOnly entry, TimeOnly exit, int minutes) =>
        minutes is >= 1 and <= 120 && entry.Second==0 && exit.Second==0 &&
        entry.ToTimeSpan().TotalMinutes + minutes <= exit.ToTimeSpan().TotalMinutes &&
        exit.ToTimeSpan().TotalMinutes + minutes < 1440;

    public static QrSchedule Resolve(IEnumerable<QrSchedule> rows, string scope, DateOnly date)
    {
        var list=rows.ToList();var key=date.ToString("yyyy-MM-dd");
        return list.FirstOrDefault(r=>r.Scope==scope&&r.DayKey==key)
            ?? list.FirstOrDefault(r=>r.Scope=="ALL"&&r.DayKey==key)
            ?? list.FirstOrDefault(r=>r.Scope==scope&&r.DayKey=="default")
            ?? list.FirstOrDefault(r=>r.Scope=="ALL"&&r.DayKey=="default")
            ?? new QrSchedule{Scope=scope};
    }
}
