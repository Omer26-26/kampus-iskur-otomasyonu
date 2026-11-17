using System.Text.Json;
using IskurOtomasyonu.Models;
namespace IskurOtomasyonu.Services;
public class AttendanceService(RelationalAttendanceStore store)
{
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
    public static readonly string[] Titles = ["İş Sağlığı ve Güvenliği (İSG)", "Bağımlılıkla Mücadele", "İş Arama Becerileri & CV", "İş Ahlakı & Çalışma Motivasyonu", "Etkili İletişim Teknikleri", "Finansal Okuryazarlık", "Üniversite & Kurum Oryantasyonu"];
    public static DateOnly Monday(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
    public static bool Training(AttendanceData data, MemberViewModel member, DateOnly date) => data.Trainings.Any(t => t.Date == date && (t.Faculty == null || t.Faculty == member.Faculty));
    public static AttendanceProfile? Profile(AttendanceData data, Guid id) => data.Profiles.FirstOrDefault(p => p.MemberId == id);
    public static List<int> Days(AttendanceProfile? profile, DateOnly week) => profile == null ? new() : profile.Weeks.GetValueOrDefault(week.ToString("yyyy-MM-dd"), profile.Days);
    public static bool InProgram(AttendanceData data, MemberViewModel member, DateOnly date) {
        var p = Profile(data, member.Id);
        return (member.IsActive || p?.EndDate != null) && p?.StartDate != null && date >= p.StartDate && (p.EndDate == null || date <= p.EndDate);
    }
    public static bool Planned(AttendanceData data, MemberViewModel member, DateOnly date) => InProgram(data, member, date) && date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) &&
        (Days(Profile(data, member.Id), Monday(date)).Contains((int)date.DayOfWeek) || Training(data, member, date));
    public static int Count(AttendanceData data, MemberViewModel member, DateOnly week) => Enumerable.Range(0, 5).Count(d => Planned(data, member, week.AddDays(d)));
    public static bool Locked(AttendanceData data, string faculty, DateOnly date) => data.Months.Any(m => m.Month == date.ToString("yyyy-MM") && m.Faculty == faculty && m.Locked);
    public static bool Complete(AttendanceData data, string faculty, DateOnly date) => data.Completions.Any(c => c.Faculty == faculty && c.Date == date);
    public static string Cell(AttendanceData data, MemberViewModel member, DateOnly date)
    {
        var snapshot = data.Months.FirstOrDefault(m => m.Locked && m.Month == date.ToString("yyyy-MM") && m.Faculty == member.Faculty);
        if (snapshot != null) return snapshot.Rows.FirstOrDefault(r => r.Member.Id == member.Id)?.Cells.GetValueOrDefault(date.ToString("yyyy-MM-dd"), "") ?? "";
        var entry = data.Entries.FirstOrDefault(e => e.MemberId == member.Id && e.Date == date);
        if (entry != null) return entry.Status;
        if (!Planned(data, member, date)) return "";
        return Training(data, member, date) ? "T" : "P";
    }
    public static bool Worked(string status) => status is "1" or "E";
    public static void Audit(AttendanceData data, string by, string faculty, Guid? id, DateOnly date, string action, string before, string after, string reason = "") => data.Changes.Add(new() {
        By = by, Faculty = faculty, MemberId = id, Date = date, Action = action, Before = before, After = after, Reason = reason
    });
    public static string? Mark(AttendanceData data, MemberViewModel member, DateOnly date, string status, bool received, string by, string reason = "")
    {
        if (date == default || date > Today || date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || !new[] { "", "1", "G", "E", "İ" }.Contains(status)) return "Geçmiş veya bugüne ait geçerli bir iş günü ve yoklama durumu seçiniz.";
        if (Locked(data, member.Faculty, date)) return "Bu ay onaylanıp kilitlendi. Değişiklik için ayı gerekçeyle yeniden açınız.";
        if (!Planned(data, member, date)) return "Bu gün öğrencinin program tarihleri ve çalışma planında bulunmuyor.";
        if (Count(data, member, Monday(date)) > 3) return "Önce haftalık planı eğitim dahil üç güne indiriniz.";
        if ((status == "E" && !Training(data, member, date)) || (status == "1" && Training(data, member, date))) return "Eğitim günü için E, çalışma günü için 1 kullanınız.";
        var old = data.Entries.FirstOrDefault(e => e.MemberId == member.Id && e.Date == date);
        if (status == "İ" && !received && old?.LeaveReceivedAt == null) return "İmzalı izin dilekçesi fakülte yetkilisine teslim edilmeden izinli sayılamaz.";
        if (status == "İ" && data.Entries.Count(e => e.MemberId == member.Id && e.Status == "İ" && e.Date != date) >= ProgramLeaveRules.Entitlement(Profile(data, member.Id)?.IsReserve == true)) return "Öğrencinin izin hakkı doldu.";
        var before = Cell(data, member, date);
        data.Entries.RemoveAll(e => e.MemberId == member.Id && e.Date == date);
        if (status != "") data.Entries.Add(new() { MemberId = member.Id, Date = date, Status = status,
            LeaveReceivedAt = status == "İ" ? old?.LeaveReceivedAt ?? DateTime.UtcNow : null,
            LeaveReceivedBy = status == "İ" ? old?.LeaveReceivedBy ?? by : null });
        if (status == "") data.Completions.RemoveAll(c => c.Date == date && c.Faculty == member.Faculty);
        Audit(data, by, member.Faculty, member.Id, date, "Yoklama", before, Cell(data, member, date), reason);
        return null;
    }
    public static string? FinishDay(AttendanceData data, IReadOnlyList<MemberViewModel> members, DateOnly date, string by, bool checkedList)
    {
        if (!checkedList) return "Gelmedi ve izinli öğrencileri işaretleyip listeyi kontrol ettiğinizi onaylayınız.";
        if (date == default || date > Today || date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) return "Bugün veya geçmiş bir iş günü seçiniz.";
        var list = members.Where(m => Planned(data, m, date)).ToList();
        if (list.Count == 0) return "Bu gün için planlanmış katılımcı bulunmuyor.";
        if (list.Any(m => Locked(data, m.Faculty, date))) return "Seçilen günün ayı kilitli.";
        if (list.Any(m => Count(data, m, Monday(date)) > 3)) return "Haftalık üç gün sınırını aşan planlar düzeltilmelidir.";
        foreach (var m in list) {
            if (data.Entries.Any(e => e.MemberId == m.Id && e.Date == date)) continue;
            var error = Mark(data, m, date, Training(data, m, date) ? "E" : "1", false, by, "Günlük liste kontrol edilerek tamamlandı.");
            if (error != null) return error;
        }
        foreach (var faculty in list.Select(m => m.Faculty).Distinct()) {
            data.Completions.RemoveAll(c => c.Date == date && c.Faculty == faculty);
            data.Completions.Add(new() { Date = date, Faculty = faculty, By = by, At = DateTime.UtcNow });
            Audit(data, by, faculty, null, date, "Günlük yoklama tamamlandı", "Açık", "Tamamlandı");
        }
        return null;
    }
    public static List<string> Warnings(AttendanceData data, IReadOnlyList<MemberViewModel> members, DateOnly month)
    {
        var warnings = new List<string>();
        var dates = Enumerable.Range(0, DateTime.DaysInMonth(month.Year, month.Month)).Select(d => month.AddDays(d)).ToList();
        foreach (var m in members) {
            var p = Profile(data, m.Id); var name = m.FirstName + " " + m.LastName;
            if (p?.StartDate == null) warnings.Add(name + ": programa başlangıç tarihi belirtilmedi.");
            if (!m.IsActive && p?.EndDate == null) warnings.Add(name + ": pasif kaydın son katılım tarihi belirtilmedi.");
            if (string.IsNullOrWhiteSpace(p?.Grade)) warnings.Add(name + ": sınıf bilgisi eksik.");
            if (p?.ScheduleFile == null) warnings.Add(name + ": ders programı yüklenmedi.");
            foreach (var week in dates.Select(Monday).Distinct().Where(w => Count(data, m, w) > 3)) warnings.Add($"{name}: {week:dd.MM} haftasında eğitim dahil üç gün sınırı aşılıyor.");
            if (data.Entries.Any(e => e.MemberId == m.Id && e.Date.ToString("yyyy-MM") == month.ToString("yyyy-MM") && e.Status == "İ" && e.LeaveReceivedAt == null)) warnings.Add(name + ": izin dilekçesi teslim onayı eksik.");
        }
        foreach (var date in dates.Where(d => d <= Today)) {
            foreach (var faculty in members.Where(m => Planned(data, m, date)).Select(m => m.Faculty).Distinct())
                if (!Complete(data, faculty, date)) warnings.Add($"{date:dd.MM.yyyy} · {faculty}: günlük yoklama tamamlanmadı.");
        }
        var ids = members.Select(m => m.Id).ToHashSet();
        var pending = data.Corrections.Count(c => ids.Contains(c.MemberId) && c.State == "BEKLIYOR");
        if (pending > 0) warnings.Add($"{pending} öğrenci düzeltme talebi inceleme bekliyor.");
        foreach (var change in data.WorkdayChanges.Where(r => ids.Contains(r.MemberId) && r.State == "BEKLIYOR")) warnings.Add($"{change.Date:dd.MM.yyyy}: öğrenciden ders programına uygun gün değişikliği bekleniyor.");
        return warnings;
    }
    public static string? LockMonth(AttendanceData data, AttendancePage page, string by)
    {
        var start = new DateOnly(page.Week.Year, page.Week.Month, 1); var last = start.AddMonths(1).AddDays(-1);
        if (last >= Today) return "Ay tamamlandıktan sonra aylık puantajı onaylayabilirsiniz.";
        if (page.Members.Count == 0) return "Onaylanacak katılımcı bulunamadı.";
        var dates = Enumerable.Range(0, last.Day).Select(d => start.AddDays(d)).ToList();
        foreach (var m in page.Members) {
            if (Locked(data, m.Faculty, start)) continue;
            if (Profile(data, m.Id)?.StartDate == null) return "Önce tüm katılımcıların başlangıç tarihlerini belirleyiniz.";
            if (dates.Select(Monday).Distinct().Any(w => Count(data, m, w) > 3)) return "Üç iş günü sınırını aşan haftalar var.";
            if (dates.Any(d => Planned(data, m, d) && (!Complete(data, m.Faculty, d) || Cell(data, m, d) is "P" or "T"))) return "Bu ayın günlük yoklamalarını önce tamamlayınız.";
            if (data.WorkdayChanges.Any(r => r.MemberId == m.Id && r.State == "BEKLIYOR" && r.Date >= start && r.Date <= last)) return "Önce bu aya ait ders programı gün değişikliği taleplerini tamamlayınız.";
            if (data.Corrections.Any(c => c.MemberId == m.Id && c.State == "BEKLIYOR" && c.Date.ToString("yyyy-MM") == start.ToString("yyyy-MM"))) return "Önce bu aya ait düzeltme taleplerini sonuçlandırınız.";
            if (data.Entries.Any(e => e.MemberId == m.Id && e.Date >= start && e.Date <= last && e.Status == "İ" && e.LeaveReceivedAt == null)) return "İzin dilekçesi teslim onayı eksik.";
        }
        foreach (var group in page.Members.GroupBy(m => m.Faculty)) {
            var record = data.Months.FirstOrDefault(m => m.Month == start.ToString("yyyy-MM") && m.Faculty == group.Key);
            if (record?.Locked == true) continue;
            record ??= new() { Month = start.ToString("yyyy-MM"), Faculty = group.Key };
            record.Rows = group.Select(m => new AttendanceSnapshot { Member = m, Unit = page.Units.GetValueOrDefault(m.Id, "Atanmadı"), Cells = dates.ToDictionary(d => d.ToString("yyyy-MM-dd"), d => Cell(data, m, d)) }).ToList();
            record.Locked = true; record.ApprovedBy = by; record.ApprovedAt = DateTime.UtcNow;
            if (!data.Months.Contains(record)) data.Months.Add(record);
            Audit(data, by, group.Key, null, start, "Ay onaylandı ve kilitlendi", "Açık", "Kilitli");
        }
        return null;
    }
    public Task<AttendanceData> ReadAsync() => store.ReadAsync();
    public Task<string?> UpdateAsync(Func<AttendanceData,string?> update) => store.UpdateAsync(update);
}