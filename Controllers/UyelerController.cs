using IskurOtomasyonu.Models;
using IskurOtomasyonu.Data;
using Microsoft.EntityFrameworkCore;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace IskurOtomasyonu.Controllers;

public class UyelerController(MemberService members, RegistrationService registration, ISupabaseService storage, ProgramAccess access, ApplicationDbContext accounts) : Controller
{
    private async Task<bool> CanImportAsync() => await access.Load(HttpContext.Session)
        && (access.Role == "SUPER" || access.Role == "FACULTY" && access.Title is "Dekan" or "Fakülte sekreteri")
        && (access.Role == "SUPER" || access.Faculty == Scope && FacultyConstants.Faculties.Contains(access.Faculty));
    private string? Scope => LoginController.IsSuperAdmin(HttpContext.Session)
        ? null : LoginController.GetAdminFaculty(HttpContext.Session);
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (!LoginController.IsAdminLoggedIn(HttpContext.Session))
            context.Result = RedirectToAction("Index", "Login", new { returnUrl = "/Uyeler" });
        else if (!LoginController.IsSuperAdmin(HttpContext.Session) && !FacultyConstants.Faculties.Contains(Scope!))
            context.Result = StatusCode(StatusCodes.Status403Forbidden);
        base.OnActionExecuting(context);
    }
    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? state)
    {
        ViewBag.CanImport = await CanImportAsync();
        ViewBag.CanReviewManually = await access.Load(HttpContext.Session) && (access.Role == "SUPER" || access.Role == "FACULTY" && access.Title is "Dekan" or "Fakülte sekreteri");
        var list = (await members.GetAllAsync()).Where(m =>
            (Scope == null || m.Faculty == Scope) &&
            !SyntheticAccountCatalog.IsSyntheticStudentNo(m.StudentNo));
        if (!string.IsNullOrWhiteSpace(search))
            list = list.Where(m => $"{m.FirstName} {m.LastName} {m.StudentNo} {m.Department}".Contains(search.Trim(), StringComparison.OrdinalIgnoreCase));
        ViewBag.Search = search;
        ViewBag.Scope = Scope;
        var applications = await storage.GetAllApplicationsAsync();
        var rows = new List<RegistrationViewModel>();
        foreach (var member in list.OrderBy(m => m.LastName).ThenBy(m => m.FirstName)) rows.Add(await registration.ForMemberAsync(member, applications));
        var reviewActors = rows.Where(r => r.ManualReview != null).Select(r => r.ManualReview!.ActorId).Distinct().ToList();
        ViewBag.ManualReviewActors = await accounts.Staff.AsNoTracking().Where(s => reviewActors.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.FullName);
        ViewBag.State = state;
        ViewBag.Counts = rows.GroupBy(r => r.State).ToDictionary(g => g.Key, g => g.Count());
        if (state == "TAMAMLANMADI") rows = rows.Where(r => r.State == "BASLAMADI" || r.State == "EKSIK" || r.State == "MANUEL_BEKLIYOR").ToList();
        else if (!string.IsNullOrWhiteSpace(state)) rows = rows.Where(r => r.State == state).ToList();
        return View(rows);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(Guid id, string? reason)
    {
        var member = (await members.GetAllAsync()).FirstOrDefault(m => m.Id == id);
        if (member == null) return NotFound();
        if (PilotCohortProvisioningService.IsPilotLogin(member.StudentNo))
            return Conflict("Pilot test kaydı bu ekrandan kapatılamaz.");
        if (Scope != null && member.Faculty != Scope) return StatusCode(StatusCodes.Status403Forbidden);
        using var lease = await registration.LockAsync(member.TcNo);
        member = (await members.GetAllAsync()).First(m => m.Id == id);
        var row = await registration.ForMemberAsync(member);
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500 || (row.State != "BASLAMADI" && row.State != "EKSIK" && (row.State != "MANUEL_BEKLIYOR" || row.HasParticipation)))
        { TempData["ErrorMessage"] = "Yalnızca başlatılmamış veya eksik evraklı kayıtlar, en fazla 500 karakterlik gerekçeyle kapatılabilir."; return RedirectToAction(nameof(Index)); }
        if (await members.CloseAsync(id, Scope, reason.Trim()))
        {
            if (row.Application != null)
                await storage.UpdateApplicationStatusAsync(row.Application.Id, "REDDEDILDI", "Tamamlanmamış kayıt kapatıldı: " + reason.Trim());
            TempData["SuccessMessage"] = "Tamamlanmamış kayıt kapatıldı. Yerine öğrenci eklemek için Üye Ekle düğmesini kullanabilirsiniz.";
        }
        return RedirectToAction(nameof(Index), new { state = "KAPATILDI" });
    }
    [HttpGet]
    public async Task<IActionResult> Edit(Guid? id)
    {
        var model = id.HasValue ? (await members.GetAllAsync()).FirstOrDefault(m => m.Id == id) : new MemberViewModel { Faculty = Scope ?? "" };
        if (model == null) return NotFound();
        if (PilotCohortProvisioningService.IsPilotLogin(model.StudentNo))
            return Conflict("Pilot test kaydı yerleştirme hazırlığı ekranından yönetilir.");
        if (Scope != null && model.Faculty != Scope) return StatusCode(StatusCodes.Status403Forbidden);
        ViewBag.Scope = Scope;
        return View(model);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(MemberViewModel model)
    {
        ViewBag.Scope = Scope;
        model.StudentNo = (model.StudentNo ?? "").Trim();
        model.Email = $"{model.StudentNo}@ogr.selcuk.edu.tr";
        ModelState.Remove(nameof(model.Email));
        if (Scope != null)
        {
            model.Faculty = Scope;
            ModelState.Remove(nameof(model.Faculty));
        }
        if (!FacultyConstants.Faculties.Contains(model.Faculty)) ModelState.AddModelError(nameof(model.Faculty), "Geçerli bir fakülte seçiniz.");
        if (!ModelState.IsValid) return View(model);
        model.FirstName = model.FirstName.Trim(); model.LastName = model.LastName.Trim();
        model.TcNo = model.TcNo.Trim(); model.StudentNo = model.StudentNo.Trim();
        model.Department = model.Department.Trim(); model.Email = model.Email.Trim().ToLowerInvariant(); model.Phone = model.Phone.Trim();
        var saveError = await SaveWinnerAsync(model);
        if (saveError != null) { ModelState.AddModelError("", saveError); return View(model); }
        TempData["SuccessMessage"] = "Kazanan öğrenci kaydı kaydedildi.";
        return RedirectToAction(nameof(Index));
    }
    private async Task<string?> SaveWinnerAsync(MemberViewModel model)
    {
        using var lease = await registration.LockAsync(model.TcNo);
        var accounts = await storage.GetAllStudentsAsync();
        var account = accounts.FirstOrDefault(s => s.TcNo == model.TcNo || s.StudentNo == model.StudentNo || string.Equals(s.StudentEmail, model.Email, StringComparison.OrdinalIgnoreCase));
        if (account != null && (account.TcNo != model.TcNo || account.StudentNo != model.StudentNo))
            return "Öğrenci hesabındaki T.C. kimlik ve öğrenci numarası bu kayıtla eşleşmiyor.";
        var error = await members.SaveAsync(model, Scope);
        if (error != null) return error;
        return null;
    }
    [HttpGet]
    public async Task<IActionResult> Import()
    {
        if (!await CanImportAsync()) return StatusCode(403);
        ViewBag.Scope = Scope;
        return View(new MemberImportViewModel());
    }
    [HttpGet]
    public async Task<IActionResult> ImportTemplate(string format = "xlsx")
    {
        if (!await CanImportAsync()) return StatusCode(403);
        if (format != "csv") return File(MemberImportTemplate.Build(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "kazanan-ogrenciler-sablonu.xlsx");
        var text = string.Join(';', MemberImportReader.Headers) + "\r\n";
        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(text)).ToArray(), "text/csv; charset=utf-8", "uye-yukleme-sablonu.csv");
    }
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Import(IFormFile? file)
    {
        if (!await CanImportAsync()) return StatusCode(403);
        ViewBag.Scope = Scope;
        var result = new MemberImportViewModel();
        var extension = Path.GetExtension(file?.FileName ?? "").ToLowerInvariant();
        if (file == null || file.Length == 0 || file.Length > 5 * 1024 * 1024 || (extension != ".csv" && extension != ".xlsx"))
        { result.Error = "En fazla 5 MB boyutunda CSV veya Excel (.xlsx) dosyası seçiniz."; return View(result); }
        List<(int Row, MemberViewModel Member)> rows;
        try
        {
            using var stream = new MemoryStream();
            await file.CopyToAsync(stream);
            stream.Position = 0;
            rows = MemberImportReader.Read(stream, extension, Scope);
        }
        catch (Exception ex) when (ex is InvalidDataException or FormatException or IOException or System.Xml.XmlException or DocumentFormat.OpenXml.Packaging.OpenXmlPackageException or Microsoft.VisualBasic.FileIO.MalformedLineException or DecoderFallbackException or ArgumentException)
        { result.Error = ex is InvalidDataException ? ex.Message : "Dosya okunamadı. CSV için UTF-8 kodlamasını, Excel için .xlsx biçimini ve şablon başlıklarını kontrol ediniz."; return View(result); }
        var seenTc = new HashSet<string>();
        var seenNumber = new HashSet<string>();
        var existing = await members.GetAllAsync();
        foreach (var (row, member) in rows)
        {
            var errors = new List<ValidationResult>();
            Validator.TryValidateObject(member, new ValidationContext(member), errors, validateAllProperties: true);
            if (!FacultyConstants.Faculties.Contains(member.Faculty)) errors.Add(new("Geçerli bir fakülte giriniz."));
            if (Scope != null && member.Faculty != Scope) errors.Add(new("Yalnızca kendi fakültenizin öğrencilerini ekleyebilirsiniz."));
            if (!seenTc.Add(member.TcNo) || !seenNumber.Add(member.StudentNo)) errors.Add(new("Dosyada aynı öğrenci birden fazla kez bulunuyor."));
            if (existing.Any(m => m.TcNo == member.TcNo || m.StudentNo == member.StudentNo || string.Equals(m.Email, member.Email, StringComparison.OrdinalIgnoreCase)))
                errors.Add(new("Öğrenci zaten üye listesinde kayıtlı; düzenlemek için manuel ekranı kullanınız."));
            string? error = errors.Count > 0 ? string.Join(" ", errors.Select(e => e.ErrorMessage).Distinct()) : await SaveWinnerAsync(member);
            result.Results.Add(new(row, member.StudentNo, error == null, error ?? "Kazanan öğrenci kaydedildi."));
        }
        return View(result);
    }
}

