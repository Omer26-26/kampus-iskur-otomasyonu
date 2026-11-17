using System.Security.Cryptography;
using System.Text;
using IskurOtomasyonu.Models;
namespace IskurOtomasyonu.Services;
public static class ProgramRules
{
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
    public static string? ValidatePlan(Participation p, int year, int month, IReadOnlyList<PlanSelection> days, IEnumerable<ProgramHoliday> holidays, ProgramPolicy policy, DateTimeOffset now, bool manager, bool declaration, string? explanation,IReadOnlyCollection<DateOnly>? exams=null, IReadOnlyDictionary<int, WeeklyClassDay>? schedule=null)
    {
        if (year < 2000 || year > 2100 || month < 1 || month > 12) return "Geçersiz ay/yıl.";
        var today = Today(now);
        if(!manager && (year-today.Year)*12+month-today.Month>policy.MaxPlanningMonthsAhead)return "Bu dönem için plan oluşturma henüz açılmadı.";
        if (!manager && (today.Day < policy.EditFromDay || today.Day > policy.EditUntilDay || new DateOnly(year, month, 1) < new DateOnly(today.Year, today.Month, 1))) return "Plan düzenleme süresi kapalı.";
        if (!declaration) return "Ders ve sınav günleri beyanını onaylayınız.";
        if (days.Count == 0 || days.Select(d => d.Date).Distinct().Count() != days.Count) return "En az bir gün seçiniz; aynı gün tekrarlanamaz.";
        var blocked = holidays.Select(h => h.Date).ToHashSet();
        if(exams!=null){if(exams.Any(d=>d.Year!=year||d.Month!=month))return "Sınav günleri seçili aya ait olmalıdır.";blocked.UnionWith(exams);}
        if (days.Any(d => d.Date.Year != year || d.Date.Month != month || d.Date < p.Start || p.End != null && d.Date > p.End || d.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || blocked.Contains(d.Date))) return "Günler katılım dönemi içinde olmalı; tatil ve hafta sonu seçilemez.";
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
    public static bool WithinPlannedEntryTime(PlannedDay day, DateTimeOffset now)
    {
        var localTime = TimeOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(3)).DateTime);
        if (day.StartTime.HasValue && day.EndTime.HasValue)
            return localTime >= day.StartTime.Value && localTime < day.EndTime.Value;
        // Eski planlarda saat yoktur; yalnız kayıtlı yarım gün dilimiyle sınırla.
        return day.Slot switch
        {
            "Öğleden önce" => localTime.Hour < 12,
            "Öğleden sonra" => localTime.Hour >= 12,
            _ => true
        };
    }
    public static string Token(QrWindow window, DateTimeOffset now)
    {
        var bucket = now.ToUnixTimeSeconds() / 30;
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
