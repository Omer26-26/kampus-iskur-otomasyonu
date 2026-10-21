using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IskurOtomasyonu.Controllers;

[Authorize(Roles = "Student")]
public class StudentController(DemoScheduleService scheduleService, ApplicationService applicationService, PaymentEstimateService paymentService) : Controller
{
    public IActionResult Dashboard()
    {
        var model = new StudentDashboardViewModel
        {
            StudentName = User.Identity?.Name ?? "Elif Yılmaz",
            Schedule = CurrentWeek(),
            Payment = paymentService.GetCurrentMonth(StudentEmail, DateOnly.FromDateTime(DateTime.Today)),
            WorkUnit = "Bilgi İşlem Daire Başkanlığı"
        };

        return View(model);
    }

    public IActionResult Attendance() => View(CurrentWeek());

    [HttpGet]
    public IActionResult Payments() => View(paymentService.GetCurrentMonth(StudentEmail, DateOnly.FromDateTime(DateTime.Today)));

    [HttpGet]
    public IActionResult Schedule(DateOnly? week = null) => View(scheduleService.GetWeek(StudentEmail, week ?? DateOnly.FromDateTime(DateTime.Today)));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult AddShift(DateOnly date, TimeOnly start, TimeOnly end)
    {
        if (!scheduleService.TryAddShift(StudentEmail, date, start, end, out var error))
            TempData["ScheduleError"] = error;
        else
            TempData["SuccessMessage"] = "Çalışma saati haftalık plana eklendi.";
        return RedirectToAction(nameof(Schedule), new { week = DemoScheduleService.StartOfWeek(date).ToString("yyyy-MM-dd") });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult RemoveShift(DateOnly week, Guid id)
    {
        if (scheduleService.RemoveShift(StudentEmail, week, id))
            TempData["SuccessMessage"] = "Çalışma saati plandan kaldırıldı.";
        return RedirectToAction(nameof(Schedule), new { week = DemoScheduleService.StartOfWeek(week).ToString("yyyy-MM-dd") });
    }

    [HttpGet]
    public IActionResult WorkLog() => View(CurrentWeek());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult WorkLog(string? description)
    {
        TempData["SuccessMessage"] = "Prototip kaydı alındı; kalıcı kayıt için veritabanı bağlantısı gereklidir.";
        return RedirectToAction(nameof(WorkLog));
    }

    [HttpGet]
    public IActionResult Documents() => RedirectToAction(nameof(Application));

    [HttpGet]
    public async Task<IActionResult> Application() => View(await applicationService.GetOrCreateAsync(StudentEmail, User.Identity?.Name ?? "Öğrenci"));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetResidence(string residenceType)
    {
        var error = await applicationService.SetResidenceAsync(StudentEmail, residenceType);
        TempData[error is null ? "SuccessMessage" : "ApplicationError"] = error ?? "Barınma durumu kaydedildi.";
        return RedirectToAction(nameof(Application));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> UploadApplicationDocument(string kind, IFormFile? file)
    {
        var error = await applicationService.UploadAsync(StudentEmail, kind, file);
        TempData[error is null ? "SuccessMessage" : "ApplicationError"] = error ?? "Belge yüklendi.";
        return RedirectToAction(nameof(Application));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitApplication()
    {
        var error = await applicationService.SubmitAsync(StudentEmail);
        TempData[error is null ? "SuccessMessage" : "ApplicationError"] = error ?? "Demo başvurusu incelemeye gönderildi.";
        return RedirectToAction(nameof(Application));
    }

    [HttpGet]
    public async Task<IActionResult> DownloadApplicationDocument(string kind)
    {
        var app = await applicationService.GetOrCreateAsync(StudentEmail, User.Identity?.Name ?? "Öğrenci");
        var document = app.Documents.FirstOrDefault(x => x.Kind == kind);
        if (document is null) return NotFound();
        var path = applicationService.ResolveFile(document);
        if (path is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "no-store";
        return PhysicalFile(path, document.ContentType, document.OriginalName);
    }

    public IActionResult Profile() => View();

    private string StudentEmail => User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "demo@ogr.selcuk.edu.tr";

    private WeeklyScheduleViewModel CurrentWeek() => scheduleService.GetWeek(StudentEmail, DateOnly.FromDateTime(DateTime.Today));
}
