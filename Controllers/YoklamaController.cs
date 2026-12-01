using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;
namespace IskurOtomasyonu.Controllers;
public class YoklamaController(MemberService members, AttendanceService attendance, ISupabaseService applications) : Controller
{
    public override void OnActionExecuting(Microsoft.AspNetCore.Mvc.Filters.ActionExecutingContext context)
    {
        if(HttpMethods.IsPost(Request.Method)){
            TempData["ProgramMessage"]="Geçmiş puantaj arşivi salt okunurdur. Yeni plan ve devam işlemlerini çalışma alanından yapınız.";
            context.Result=RedirectToAction("Index","Program");
        }
        base.OnActionExecuting(context);
    }
    private bool Admin => LoginController.IsAdminLoggedIn(HttpContext.Session);
    private string? Scope => LoginController.GetAdminRole(HttpContext.Session) == "FACULTY" ? LoginController.GetAdminFaculty(HttpContext.Session) : null;
    private string Actor => Admin ? HttpContext.Session.GetString("StaffFullName") ?? "Yönetici" : HttpContext.Session.GetString(IskurController.StudentFullNameKey) ?? "Öğrenci";
    private bool LoggedIn => Admin || IskurController.IsStudentLoggedIn(HttpContext.Session);
    private static DateOnly Month(DateOnly date) => new(date.Year, date.Month, 1);
    private static bool ParseMonth(string? month, out DateOnly date) => DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    private async Task<List<MemberViewModel>> Participants()
    {
        var approved = (await applications.GetAllApplicationsAsync()).Where(a => a.Status == "ONAYLANDI").Select(a => a.TcNo).ToHashSet();
        var data = await attendance.ReadAsync(); var historyIds = data.Entries.Select(e => e.MemberId).Concat(data.Months.SelectMany(m => m.Rows.Select(r => r.Member.Id))).ToHashSet();
        return (await members.GetAllAsync()).Where(m => !SyntheticAccountCatalog.IsSyntheticStudentNo(m.StudentNo) &&
            (approved.Contains(m.TcNo) || historyIds.Contains(m.Id)) && (Admin ? Scope == null || m.Faculty == Scope :
            m.StudentNo == HttpContext.Session.GetString(IskurController.StudentNoKey) && m.TcNo == HttpContext.Session.GetString(IskurController.StudentTcNoKey))).OrderBy(m => m.FirstName).ThenBy(m => m.LastName).ToList();
    }
    private async Task<AttendancePage> Page(DateOnly date)
    {
        var data = await attendance.ReadAsync(); var list = await Participants(); var apps = await applications.GetAllApplicationsAsync();
        var month = Month(date); var last = month.AddMonths(1).AddDays(-1);
        list = list.Where(m => m.IsActive || data.Entries.Any(e => e.MemberId == m.Id && e.Date >= month && e.Date <= last) ||
            (AttendanceService.Profile(data, m.Id) is { StartDate: not null, EndDate: not null } p && p.StartDate <= last && p.EndDate >= month)).ToList();
        var units = list.ToDictionary(m => m.Id, m => apps.FirstOrDefault(a => a.TcNo == m.TcNo && a.Status == "ONAYLANDI")?.AssignedUnitName ?? "Atanmadı");
        foreach (var record in data.Months.Where(r => r.Locked && r.Month == month.ToString("yyyy-MM") && (Admin ? Scope == null || r.Faculty == Scope : true))) {
            foreach (var row in record.Rows.Where(r => !SyntheticAccountCatalog.IsSyntheticStudentNo(r.Member.StudentNo) &&
                (Admin || r.Member.StudentNo == HttpContext.Session.GetString(IskurController.StudentNoKey) && r.Member.TcNo == HttpContext.Session.GetString(IskurController.StudentTcNoKey)))) {
                list.RemoveAll(m => m.Id == row.Member.Id); list.Add(row.Member); units[row.Member.Id] = row.Unit;
            }
        }
        return new() { Week = date, IsAdmin = Admin, Members = list.OrderBy(m => m.FirstName).ThenBy(m => m.LastName).ToList(), Data = data, Units = units, Warnings = AttendanceService.Warnings(data, list, month) };
    }
    private IActionResult Result(string? error, string success, DateOnly date, bool plan = false)
    {
        TempData[error == null ? "SuccessMessage" : "ErrorMessage"] = error ?? success;
        return RedirectToAction("Index", new { month = date.ToString("yyyy-MM"), week = date.ToString("yyyy-MM-dd"), plan });
    }
    public async Task<IActionResult> Index(DateOnly? week, string? month, bool plan = false)
    {
        if (!LoggedIn) return RedirectToAction("Index", "Iskur", new { tab = "login", redirect = "/Yoklama" });
        var date = week ?? AttendanceService.Today; if (!plan && ParseMonth(month, out var parsed)) date = parsed;
        if (plan) return View("Weekly", await Page(AttendanceService.Monday(date)));
        return View(await Page(Month(date)));
    }
    [HttpGet]
    public async Task<IActionResult> Export(string? month)
    {
        if (!LoggedIn) return Unauthorized(); if (!ParseMonth(month, out var date)) return BadRequest();
        return File(AttendanceExcel.Build(await Page(date)), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Puantaj_{date:yyyy_MM}.xlsx");
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Training(DateOnly date, string title, DateOnly week)
    {
        if (!Admin) return Unauthorized();
        var all = await members.GetAllAsync();
        var error = await attendance.UpdateAsync(data => {
            if (!AttendanceService.Titles.Contains(title) || date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || date == default || date < AttendanceService.Today) return "Geçerli bir eğitim ve bugün veya gelecekteki bir iş günü seçiniz.";
            if (data.Months.Any(m => m.Locked && m.Month == date.ToString("yyyy-MM") && (Scope == null || m.Faculty == Scope))) return "Kilitli aya eğitim eklenemez.";
            if (data.Trainings.Any(t => t.Date == date && t.Title == title && t.Faculty == Scope)) return "Bu eğitim zaten planlandı.";
            var ids = all.Where(m => Scope == null || m.Faculty == Scope).Select(m => m.Id).ToHashSet();
            if (data.Entries.Any(e => ids.Contains(e.MemberId) && e.Date == date && e.Status == "1")) return "Bu tarihte çalışma yoklaması kaydedilmiş. Önce kaydı düzeltiniz.";
            data.Trainings.Add(new() { Date = date, Title = title, Faculty = Scope });
            data.Completions.RemoveAll(c => c.Date == date && (Scope == null || c.Faculty == Scope));
            AuditTraining(data, all, date, title); return null;
        });
        return Result(error, "Zorunlu eğitim eklendi. Üç günü aşan öğrenciler planlarını düzeltmelidir.", week);
    }
    private void AuditTraining(AttendanceData data, List<MemberViewModel> all, DateOnly date, string title) {
        foreach (var faculty in all.Where(m => Scope == null || m.Faculty == Scope).Select(m => m.Faculty).Distinct())
            AttendanceService.Audit(data, Actor, faculty, null, date, "Eğitim eklendi", "", title);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Plan(Guid memberId, DateOnly week, int[] days, bool recurring = false, bool isReserve = false)
    {
        if (!LoggedIn) return Unauthorized(); var member = (await Participants()).FirstOrDefault(m => m.Id == memberId && m.IsActive); if (member == null) return Forbid();
        week = AttendanceService.Monday(week);
        var error = await attendance.UpdateAsync(data => {
            if (days.Length == 0 || days.Any(d => d < 1 || d > 5) || days.Distinct().Count() > 3) return "Haftada en az bir, en fazla üç farklı iş günü seçmelisiniz.";
            if (Enumerable.Range(0,5).Any(d => AttendanceService.Locked(data, member.Faculty, week.AddDays(d)))) return "Kilitli haftanın planı değiştirilemez.";
            var profile = AttendanceService.Profile(data, memberId);
            if (profile == null) { profile = new() { MemberId = memberId }; data.Profiles.Add(profile); }
            var selected = days.Distinct().ToList(); var before = string.Join(",", AttendanceService.Days(profile, week));
            var pendingChanges = data.WorkdayChanges.Where(r => r.MemberId == memberId && r.State == "BEKLIYOR" && AttendanceService.Monday(r.Date) == week).ToList();
            if (pendingChanges.Any(r => selected.Contains((int)r.Date.DayOfWeek))) return "Ders programı nedeniyle düzeltme istenen günü kaldırıp uygun başka bir gün seçiniz.";
            if (Admin && data.Entries.Count(e => e.MemberId == memberId && e.Status == "İ") > (isReserve ? 7 : 10)) return "Kullanılan izin yeni izin hakkını aşıyor.";
            if (Enumerable.Range(1,5).Count(d => (profile.StartDate == null || AttendanceService.InProgram(data, member, week.AddDays(d-1))) && (selected.Contains(d) || AttendanceService.Training(data, member, week.AddDays(d-1)))) > 3) return "Zorunlu eğitim dahil haftada en fazla üç iş günü olabilir.";
            if (data.Entries.Any(e => e.MemberId == memberId && (recurring || AttendanceService.Monday(e.Date) == week) && !profile.Weeks.ContainsKey(AttendanceService.Monday(e.Date).ToString("yyyy-MM-dd")) && !selected.Contains((int)e.Date.DayOfWeek) && !AttendanceService.Training(data, member, e.Date))) return "Yoklaması kaydedilmiş günleri kaldıramazsınız.";
            if (!recurring && data.Entries.Any(e => e.MemberId == memberId && AttendanceService.Monday(e.Date) == week && !selected.Contains((int)e.Date.DayOfWeek) && !AttendanceService.Training(data, member, e.Date))) return "Yoklaması kaydedilmiş günleri kaldıramazsınız.";
            if (Admin) profile.IsReserve = isReserve;
            if (recurring) profile.Days = selected; else profile.Weeks[week.ToString("yyyy-MM-dd")] = selected;
            data.Completions.RemoveAll(c => c.Faculty == member.Faculty && !AttendanceService.Locked(data, c.Faculty, c.Date) && (recurring || AttendanceService.Monday(c.Date) == week) && AttendanceService.Planned(data, member, c.Date) && !data.Entries.Any(e => e.MemberId == memberId && e.Date == c.Date));
            foreach (var change in pendingChanges) {
                if (AttendanceService.Days(profile, week).Contains((int)change.Date.DayOfWeek)) return "Bu haftaya özel gün seçimi düzeltme istenen günü içeriyor. Bu haftanın seçimini düzenleyiniz.";
                change.State = "DUZELTILDI"; change.ResolvedAt = DateTime.UtcNow; change.NewDays = string.Join(",",AttendanceService.Days(profile,week));
                AttendanceService.Audit(data,Actor,member.Faculty,memberId,change.Date,"Ders programı planı düzeltildi",before,change.NewDays,change.Reason);
            }
            AttendanceService.Audit(data, Actor, member.Faculty, memberId, week, recurring ? "Düzenli gün planı" : "Haftalık gün planı", before, string.Join(",",selected)); return null;
        });
        return Result(error, "Gün planı kaydedildi.", week, true);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestWorkdayChange(Guid memberId, DateOnly date, bool morningClass, bool afternoonClass, string reason)
    {
        if (!Admin) return Unauthorized();
        var member = (await Participants()).FirstOrDefault(m => m.Id == memberId && m.IsActive); if (member == null) return Forbid();
        var error = await attendance.UpdateAsync(data => {
            var profile = AttendanceService.Profile(data, memberId);
            if (profile?.ScheduleFile == null) return "Önce öğrencinin yüklediği ders programını kontrol ediniz.";
            if (!morningClass || !afternoonClass) return "Talep için seçilen günün hem öğleden önce hem öğleden sonra ders içerdiğini doğrulayınız.";
            if (date == default || date < AttendanceService.Today || date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || !AttendanceService.Planned(data,member,date) || !AttendanceService.Days(profile,AttendanceService.Monday(date)).Contains((int)date.DayOfWeek)) return "Bugün veya gelecekte öğrencinin seçtiği bir çalışma gününü belirtiniz.";
            if (AttendanceService.Locked(data,member.Faculty,date)) return "Kilitli gün için plan değişikliği talep edilemez.";
            if (data.Entries.Any(e => e.MemberId == memberId && e.Date == date)) return "Bu günün yoklaması kaydedilmiş. Önce yoklama kaydını kontrol ediniz.";
            if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5 || reason.Length > 1000) return "Düzeltme gerekçesini 5–1000 karakter olarak yazınız.";
            if (data.WorkdayChanges.Any(r => r.MemberId == memberId && r.Date == date && r.State == "BEKLIYOR")) return "Bu gün için zaten bekleyen gün değişikliği talebi var.";
            data.WorkdayChanges.Add(new() { MemberId = memberId, Date = date, MorningClass = true, AfternoonClass = true, Reason = reason.Trim(), CreatedBy = Actor });
            AttendanceService.Audit(data,Actor,member.Faculty,memberId,date,"Ders programı düzeltme talebi",string.Join(",",AttendanceService.Days(profile,AttendanceService.Monday(date))),"Öğrenci gün değişikliği bekleniyor",reason.Trim());
            return null;
        });
        return Result(error,"Gün değişikliği talebi öğrenciye iletildi. Öğrenci ekranındaki bildirimden planını düzeltebilir.",date == default ? AttendanceService.Today : date);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Mark(Guid memberId, DateOnly date, string status, DateOnly week, bool leaveReceived = false)
    {
        if (!Admin) return Unauthorized(); var member = (await Participants()).FirstOrDefault(m => m.Id == memberId); if (member == null) return Forbid();
        var error = await attendance.UpdateAsync(data => AttendanceService.Mark(data, member, date, status, leaveReceived, Actor));
        if (Request.Headers.Accept.ToString().Contains("application/json")) {
            if (error != null) return BadRequest(new { error }); var saved = await attendance.ReadAsync();
            return Json(new { status = AttendanceService.Cell(saved, member, date), remaining = (AttendanceService.Profile(saved, memberId)?.IsReserve == true ? 7 : 10) - saved.Entries.Count(e => e.MemberId == memberId && e.Status == "İ") });
        }
        return Result(error, "Yoklama kaydedildi.", week);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Finish(DateOnly date, bool checkedList)
    {
        if (!Admin) return Unauthorized(); var list = await Participants();
        var error = await attendance.UpdateAsync(data => AttendanceService.FinishDay(data, list, date, Actor, checkedList));
        return Result(error, "Günlük yoklama tamamlandı. Kontrol edilen katılımlar 1/E olarak kaydedildi.", date);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Lock(string month)
    {
        if (!Admin) return Unauthorized(); if (!ParseMonth(month,out var date)) return BadRequest(); var page = await Page(date);
        var error = await attendance.UpdateAsync(data => AttendanceService.LockMonth(data, page, Actor));
        return Result(error, "Aylık puantaj onaylandı ve kilitlendi.", date);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reopen(string month, string reason)
    {
        if (!Admin) return Unauthorized(); if (!ParseMonth(month,out var date)) return BadRequest();
        var error = await attendance.UpdateAsync(data => {
            if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5 || reason.Length > 1000) return "Yeniden açma gerekçesini 5–1000 karakter olarak yazınız.";
            var records = data.Months.Where(m => m.Month == month && m.Locked && (Scope == null || m.Faculty == Scope)).ToList();
            if (records.Count == 0) return "Kilitli ay bulunamadı.";
            foreach (var record in records) { record.Locked = false; AttendanceService.Audit(data, Actor, record.Faculty, null, date, "Ay yeniden açıldı", "Kilitli", "Açık", reason.Trim()); }
            return null;
        }); return Result(error,"Ay gerekçeyle yeniden açıldı.",date);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Dates(Guid memberId, DateOnly? startDate, DateOnly? endDate, string reason, bool isReserve = false)
    {
        if (!Admin) return Unauthorized(); var member = (await Participants()).FirstOrDefault(m => m.Id == memberId); if (member == null) return Forbid();
        var error = await attendance.UpdateAsync(data => {
            if (startDate == null || endDate < startDate) return "Geçerli bir başlangıç ve başlangıçtan önce olmayan son katılım tarihi giriniz.";
            if (string.IsNullOrWhiteSpace(reason) || reason.Length > 1000) return "Tarih değişikliği gerekçesini yazınız.";
            var p = AttendanceService.Profile(data, memberId);
            if (p == null) { p = new() { MemberId = memberId }; data.Profiles.Add(p); }
            if ((p.StartDate != startDate || p.EndDate != endDate) && data.Months.Any(m => m.Locked && m.Rows.Any(r => r.Member.Id == memberId))) return "Öğrencinin kilitli aylarını önce gerekçeyle yeniden açınız.";
            if (data.Entries.Any(e => e.MemberId == memberId && (e.Date < startDate || endDate != null && e.Date > endDate))) return "Bu tarihlerin dışında kaydedilmiş yoklama var. Önce ilgili kayıtları düzeltiniz.";
            if (data.Entries.Count(e => e.MemberId == memberId && e.Status == "İ") > (isReserve ? 7 : 10)) return "Kullanılan izin yeni izin hakkını aşıyor.";
            var before = $"{p.StartDate:dd.MM.yyyy} – {p.EndDate:dd.MM.yyyy} · {(p.IsReserve ? "Yedek" : "Asil")}"; p.StartDate = startDate; p.EndDate = endDate; p.IsReserve = isReserve;
            AttendanceService.Audit(data, Actor, member.Faculty, memberId, startDate.Value, "Program tarihleri", before, $"{startDate:dd.MM.yyyy} – {endDate:dd.MM.yyyy} · {(isReserve ? "Yedek" : "Asil")}", reason); return null;
        }); return Result(error,"Program tarihleri kaydedildi.", startDate ?? AttendanceService.Today);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestCorrection(Guid memberId, DateOnly date, string status, string reason)
    {
        if (Admin || !LoggedIn) return Unauthorized(); var member = (await Participants()).FirstOrDefault(m => m.Id == memberId); if (member == null) return Forbid();
        var error = await attendance.UpdateAsync(data => {
            if (AttendanceService.Cell(data,member,date) == "" || date > AttendanceService.Today || !new[]{"1","G","E","İ"}.Contains(status)) return "Geçmiş veya bugüne ait planlanmış bir gün ve geçerli durum seçiniz.";
            if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5 || reason.Length > 1000) return "Talep gerekçesini 5–1000 karakter olarak yazınız.";
            if (data.Corrections.Any(c => c.MemberId == memberId && c.Date == date && c.State == "BEKLIYOR")) return "Bu gün için zaten bekleyen talebiniz var.";
            data.Corrections.Add(new() { MemberId = memberId, Date = date, RequestedStatus = status, Reason = reason.Trim() });
            AttendanceService.Audit(data, Actor, member.Faculty, memberId, date, "Düzeltme talebi", AttendanceService.Cell(data,member,date), status, reason.Trim()); return null;
        }); return Result(error,"Düzeltme talebiniz yetkiliye iletildi.",date);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(Guid id, bool approve, bool leaveReceived, string note)
    {
        if (!Admin) return Unauthorized(); var list = await Participants(); var date = AttendanceService.Today;
        var error = await attendance.UpdateAsync(data => {
            var request = data.Corrections.FirstOrDefault(c => c.Id == id); if (request == null) return "Talep bulunamadı.";
            var member = list.FirstOrDefault(m => m.Id == request.MemberId); if(member == null) return "Talebi inceleme yetkiniz yok.";
            date=request.Date;
            if (request.State != "BEKLIYOR") return "Bu talep zaten sonuçlandırıldı.";
            if (string.IsNullOrWhiteSpace(note) || note.Length > 1000) return "Karar açıklamasını yazınız.";
            if (approve) { var markError = AttendanceService.Mark(data,member,request.Date,request.RequestedStatus,leaveReceived,Actor,"Düzeltme talebi: " + note); if (markError != null) return markError; }
            request.State=approve ? "ONAYLANDI" : "REDDEDILDI"; request.ReviewNote=note.Trim(); request.ReviewedBy=Actor; request.ReviewedAt=DateTime.UtcNow;
            AttendanceService.Audit(data,Actor,member.Faculty,member.Id,date,"Düzeltme kararı","BEKLIYOR",request.State,note.Trim()); return null;
        }); return Result(error,"Düzeltme talebi sonuçlandırıldı.",date);
    }
    [HttpGet]
    public async Task<IActionResult> TrainingPrint(Guid id)
    {
        if(!Admin) return Unauthorized(); var data=await attendance.ReadAsync(); var training=data.Trainings.FirstOrDefault(t=>t.Id==id);
        if(training==null) return NotFound(); if(Scope!=null && training.Faculty!=null && training.Faculty!=Scope) return Forbid();
        var page=await Page(training.Date); var list=page.Members.Where(m=>(training.Faculty==null || training.Faculty==m.Faculty) && AttendanceService.InProgram(data,m,training.Date)).ToList();
        return View(new TrainingPrintPage { Training=training,Members=list,Units=page.Units });
    }
}





