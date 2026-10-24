using System.Globalization;
using IskurOtomasyonu.Data;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

// Kurum kararı alınana kadar kullanılan, sürümlü ProgramSetting kayıtlarıyla değiştirilebilir demo varsayımları.
public sealed record WorkPlanPolicy(
    int FullDayMinutes = 450, int HalfDayMinutes = 225, int MaxDaysPerWeek = 3,
    int MinMinutesPerActiveWeek = 450, int StartHour = 8, int EndHour = 20,
    int FutureMonths = 1, bool WeekendsAllowed = false, string BlockedDates = "")
{
    public int MaxMinutesPerWeek => FullDayMinutes * MaxDaysPerWeek;
    public bool IsMonthEditable(DateOnly date, DateOnly today)
    {
        var month = new DateOnly(today.Year, today.Month, 1);
        var target = new DateOnly(date.Year, date.Month, 1);
        return target >= month && target <= month.AddMonths(FutureMonths);
    }

    public string? ValidateDate(DateOnly date, DateOnly today)
    {
        if (!IsMonthEditable(date, today)) return "Yalnızca içinde bulunulan ay ve izin verilen gelecek aylar düzenlenebilir.";
        if (!WeekendsAllowed && date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            return "Demo kuralına göre hafta sonu çalışma planlanamaz.";
        if (BlockedDates.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Any(value => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var blocked) && blocked == date))
            return "Bu tarih demo ayarlarında çalışmaya kapalı.";
        return null;
    }

    public string? ValidateShift(DateOnly date, TimeOnly start, TimeOnly end, string dayPart, DateOnly today)
    {
        var dateError = ValidateDate(date, today);
        if (dateError is not null) return dateError;
        var minutes = dayPart switch { "Full" => FullDayMinutes, "Half" => HalfDayMinutes, _ => -1 };
        if (minutes < 0) return "Tam veya yarım gün seçin.";
        if ((end - start).TotalMinutes != minutes)
            return $"{(dayPart == "Full" ? "Tam" : "Yarım")} gün süresi {minutes / 60} saat {minutes % 60:00} dakika olmalıdır.";
        if (start < new TimeOnly(StartHour, 0) || end > new TimeOnly(EndHour, 0))
            return $"Vardiyalar {StartHour:00}.00–{EndHour:00}.00 arasında planlanabilir.";
        return null;
    }

    public string? ValidateWeek(IReadOnlyCollection<(DateOnly Date, int Minutes)> shifts)
    {
        if (shifts.Select(x => x.Date).Distinct().Count() > MaxDaysPerWeek)
            return $"Haftada en fazla {MaxDaysPerWeek} gün planlanabilir.";
        if (shifts.Sum(x => x.Minutes) > MaxMinutesPerWeek)
            return $"Haftalık üst sınır {MaxMinutesPerWeek / 60m:0.##} saattir.";
        return null;
    }

    public string? ValidateActiveWeeks(IEnumerable<(DateOnly Date, int Minutes)> shifts)
    {
        foreach (var week in shifts.GroupBy(x => x.Date.AddDays(-((int)x.Date.DayOfWeek + 6) % 7)))
            if (week.Sum(x => x.Minutes) < MinMinutesPerActiveWeek)
                return $"{week.Key:dd.MM.yyyy} haftasında en az {MinMinutesPerActiveWeek / 60m:0.##} saat planlayın (demo varsayımı).";
        return null;
    }
}

public sealed class WorkPlanPolicyProvider(IskurDbContext db)
{
    public async Task<WorkPlanPolicy> GetAsync(DateOnly date)
    {
        var rows = await db.ProgramSettings.AsNoTracking()
            .Where(x => x.Key.StartsWith("WorkPlan.") && x.EffectiveFrom <= date &&
                (x.EffectiveUntil == null || x.EffectiveUntil >= date))
            .OrderByDescending(x => x.EffectiveFrom).ToListAsync();
        var values = rows.GroupBy(x => x.Key).ToDictionary(x => x.Key, x => x.First().Value);
        int Number(string key, int fallback, int min, int max) => values.TryGetValue("WorkPlan." + key, out var raw)
            && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            && parsed >= min && parsed <= max ? parsed : fallback;
        var defaults = new WorkPlanPolicy();
        return new WorkPlanPolicy(
            Number("FullDayMinutes", defaults.FullDayMinutes, 1, 720),
            Number("HalfDayMinutes", defaults.HalfDayMinutes, 1, 720),
            Number("MaxDaysPerWeek", defaults.MaxDaysPerWeek, 1, 7),
            Number("MinMinutesPerActiveWeek", defaults.MinMinutesPerActiveWeek, 0, 5040),
            Number("StartHour", defaults.StartHour, 0, 23),
            Number("EndHour", defaults.EndHour, 1, 23),
            Number("FutureMonths", defaults.FutureMonths, 0, 12),
            values.TryGetValue("WorkPlan.WeekendsAllowed", out var weekends) && bool.TryParse(weekends, out var allowed) ? allowed : defaults.WeekendsAllowed,
            values.GetValueOrDefault("WorkPlan.BlockedDates", defaults.BlockedDates));
    }
}
