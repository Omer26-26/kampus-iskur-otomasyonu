using System.Security.Cryptography;
using System.Text;
using IskurOtomasyonu.Models;
namespace IskurOtomasyonu.Services;
public static class ProgramRules
{
    public const int QrTokenLifetimeSeconds = 20;

    public readonly record struct WorkAllocation(DateOnly Date, decimal Hours);

    public static string? ValidateWeeklyCapacity(IEnumerable<WorkAllocation> plannedDays, decimal maxHours = 22.5m)
    {
        var days = plannedDays.ToList();
        if (maxHours <= 0 || days.Any(d => d.Hours <= 0)) return "Çalışma saati sınırı ve planlanan saatler pozitif olmalıdır.";
        if (days.Select(d => d.Date).Distinct().Count() != days.Count) return "Aynı tarih birden fazla çalışma günü olamaz.";
        foreach (var week in days.GroupBy(d => AttendanceService.Monday(d.Date)))
        {
            if (week.Count() > 3) return "Komşu aylar dahil haftada en fazla üç tarih seçilebilir; yarım gün bir tarih sayılır.";
            if (week.Sum(d => d.Hours) > maxHours) return $"Komşu aylar dahil haftada en fazla {maxHours:0.##} saat planlanabilir.";
        }
        return null;
    }

    public static string? ValidateProgramDateLimit(
        IEnumerable<DateOnly> selectedWorkDates,
        IEnumerable<DateOnly> verifiedTrainingDates,
        IEnumerable<DateOnly> approvedLeaveDates,
        int limit = 140)
    {
        if (limit < 1) return "Program gün sınırı pozitif olmalıdır.";
        var leaveDates = approvedLeaveDates.ToHashSet();
        var occupiedDates = selectedWorkDates.Where(date => !leaveDates.Contains(date))
            .Concat(verifiedTrainingDates).Distinct().Count();
        return occupiedDates > limit
            ? $"Program boyunca en fazla {limit} farklı çalışma veya doğrulanmış eğitim tarihi seçilebilir; yarım gün de bir tarih sayılır."
            : null;
    }

    public static string? ValidateClassSlot(PlanSelection day, IReadOnlyDictionary<int, WeeklyClassDay> schedule)
    {
        var weekday = (int)day.Date.DayOfWeek;
        if (!schedule.TryGetValue(weekday, out var classes)) return "Haftalık ders formu tamamlanmadan çalışma planı oluşturulamaz.";
        if (classes.MorningClass && classes.AfternoonClass) return $"{day.Date:dd.MM.yyyy} tam gün dersle dolu; çalışma seçilemez.";
        if (day.Slot == "Tam" && (classes.MorningClass || classes.AfternoonClass)) return $"{day.Date:dd.MM.yyyy} için yalnız ders olmayan yarım gün seçilebilir.";
        if (day.Slot == "Öğleden önce" && classes.MorningClass || day.Slot == "Öğleden sonra" && classes.AfternoonClass)
            return $"{day.Date:dd.MM.yyyy} seçilen dilimde ders var.";
        return null;
    }
    public static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(3)).DateTime);

    public static bool PlanMonthHasStarted(int year, int month, DateOnly today) =>
        year < today.Year || (year == today.Year && month <= today.Month);

    public static string? ValidatePlanMonthAccess(int year, int month, ProgramPolicy policy,
        DateTimeOffset now, bool manager, bool requestedEdit = false) =>
        ValidatePlanMonthAccess(year, month, policy, Today(now), manager, requestedEdit);

    public static string? ValidatePlanMonthAccess(int year, int month, ProgramPolicy policy,
        DateOnly today, bool manager, bool requestedEdit = false)
    {
        if (year < 2000 || year > 2100 || month < 1 || month > 12) return "Geçersiz ay/yıl.";
        if (manager) return null;
        if (PlanMonthHasStarted(year, month, today))
            return "Çalışma planı, seçilen ay başlamadan önce gönderilmelidir.";
        if (requestedEdit) return null;
        if ((year - today.Year) * 12 + month - today.Month > policy.MaxPlanningMonthsAhead)
            return "Bu dönem için plan oluşturma henüz açılmadı.";
        if (today.Day < policy.EditFromDay || today.Day > policy.EditUntilDay)
            return "Plan düzenleme süresi kapalı.";
        return null;
    }
    public static string? ValidatePlan(Participation p, int year, int month,
        IReadOnlyList<PlanSelection> days, IEnumerable<ProgramHoliday> holidays, ProgramPolicy policy,
        DateTimeOffset now, bool manager, bool declaration, string? explanation,
        IReadOnlyCollection<DateOnly>? exams = null, IReadOnlyDictionary<int, WeeklyClassDay>? schedule = null,
        IReadOnlyCollection<DateOnly>? fullyOccupiedClassDates = null, bool requestedEdit = false)
    {
        if (ValidatePlanMonthAccess(year, month, policy, now, manager, requestedEdit) is string monthError)
            return monthError;
        if (!declaration) return "Ders ve sınav günleri beyanını onaylayınız.";
        if (days.Count == 0 || days.Select(d => d.Date).Distinct().Count() != days.Count) return "En az bir gün seçiniz; aynı gün tekrarlanamaz.";
        var blocked = holidays.Select(h => h.Date).ToHashSet();
        if(exams!=null){if(exams.Any(d=>d.Year!=year||d.Month!=month))return "Sınav günleri seçili aya ait olmalıdır.";blocked.UnionWith(exams);}
        if(fullyOccupiedClassDates!=null)blocked.UnionWith(fullyOccupiedClassDates);
        if (days.Any(d => d.Date.Year != year || d.Date.Month != month || d.Date < p.Start || p.End != null && d.Date > p.End || p.PlannedEnd != null && d.Date > p.PlannedEnd || d.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || blocked.Contains(d.Date))) return "Günler katılım dönemi içinde olmalı; tatil ve hafta sonu seçilemez.";
        if (days.Any(d => d.Slot is not ("Tam" or "Öğleden önce" or "Öğleden sonra"))) return "Geçersiz çalışma dilimi.";
        if (schedule != null)
        {
            foreach (var day in days)
            {
                var classError = ValidateClassSlot(day, schedule);
                if (classError != null) return classError;
            }
        }
        if (days.Any(d => d.HasClass) && string.IsNullOrWhiteSpace(explanation)) return "Ders bulunan gün için gerekçe ve yetkili değerlendirmesi gerekir.";
        if (days.GroupBy(d => AttendanceService.Monday(d.Date)).Any(g => g.Count() > 3)) return "Haftada en fazla üç tarih seçilebilir; yarım gün bir tarih sayılır.";
        // Sınır haftaları komşu ayla birlikte servis katmanında kontrol edilir.
        var first = new DateOnly(year, month, 1); var last = first.AddMonths(1).AddDays(-1);
        foreach (var week in Enumerable.Range(0, last.Day).Select(n => AttendanceService.Monday(first.AddDays(n))).Distinct())
        {
            var eligible = Enumerable.Range(0, 5).Select(n => week.AddDays(n)).Where(d => d >= first && d <= last && d >= p.Start && (p.End == null || d <= p.End) && !blocked.Contains(d)
                && (schedule == null || schedule.TryGetValue((int)d.DayOfWeek, out var c) && !(c.MorningClass && c.AfternoonClass)));
            if (eligible.Any() && !days.Any(d => AttendanceService.Monday(d.Date) == week)) return "Uygun gün bulunan her hafta en az bir çalışma günü seçiniz.";
            if(schedule!=null && days.Any(d=>AttendanceService.Monday(d.Date)==week && d.HasClass))
            {
                var emptyDates=eligible.Where(d=>schedule.TryGetValue((int)d.DayOfWeek,out var c)&&!c.MorningClass&&!c.AfternoonClass).ToHashSet();
                if(emptyDates.Count>0&&!days.Any(d=>emptyDates.Contains(d.Date)))
                    return "Bu haftada derssiz gün varken önce en az bir derssiz çalışma tarihi seçiniz.";
            }
        }
        return null;
    }
    public static decimal Hours(string slot, decimal fullDay) => slot == "Tam" ? fullDay : fullDay / 2;
    public static string? ValidateWorkTime(TimeOnly start, TimeOnly end, decimal creditedHours, string? slot = null)
    {
        if (start < new TimeOnly(8, 0) || end > new TimeOnly(20, 0) || end <= start)
            return "Çalışma saati 08.00–20.00 arasında olmalı; bitiş başlangıçtan sonra gelmelidir.";
        if (slot == "Öğleden önce" && end > new TimeOnly(12, 0) || slot == "Öğleden sonra" && start < new TimeOnly(12, 0))
            return "Seçilen yarım gün dilimiyle başlangıç saati uyuşmuyor.";
        var elapsedHours = (decimal)(end - start).TotalHours;
        if (elapsedHours < creditedHours || elapsedHours > 12)
            return $"Saat aralığı {creditedHours:0.##} saatlik planı karşılamalı ve 12 saati aşmamalıdır.";
        return null;
    }
    public static string Token(QrWindow window, DateTimeOffset now)
    {
        var bucket = now.ToUnixTimeSeconds() / QrTokenLifetimeSeconds;
        var data = $"{window.Id:N}.{bucket}";
        return data + "." + Convert.ToHexString(HMACSHA256.HashData(Convert.FromHexString(window.Secret), Encoding.UTF8.GetBytes(data + "." + window.Operation)));
    }
    public static bool ValidToken(QrWindow window, string token, DateTimeOffset now)
    {
        if (now < window.Start || now >= window.End) return false;
        var expected = Encoding.UTF8.GetBytes(Token(window, now));
        return CryptographicOperations.FixedTimeEquals(expected, Encoding.UTF8.GetBytes(token));
    }
    public static decimal Used(IEnumerable<ProgramLeave> leaves) => leaves.Where(l => l.State == "Onaylandı" && l.Type == "İzin").Sum(l => l.Days);
    public static string Warning(decimal used, decimal pending, ProgramPolicy p, int absent, decimal? entitlement = null) => used > (entitlement ?? p.LeaveDays) || used + pending > (entitlement ?? p.LeaveDays) ? "İzin sınırı aşımı veya aşım riski — yetkili incelemesi" : absent >= p.AbsenceLimit ? "Devamsızlık incelemesi gerekli" : (entitlement ?? p.LeaveDays) - used <= p.WarningDays ? "İzin sınırına yaklaşıyor" : "";
    public static string Csv(string? value)
    {
        var text=value??"";var start=text.TrimStart(' ','\t','\r','\n');
        return "\""+(start.Length>0&&"=+-@".Contains(start[0])?"'":"")+text.Replace("\"","\"\"")+"\"";
    }
}
