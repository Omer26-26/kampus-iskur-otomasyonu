using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IskurOtomasyonu.Controllers;

[Authorize(Roles = "Student")]
public class StudentController(DemoScheduleService scheduleService, ApplicationService applicationService,
    PaymentEstimateService paymentService, VizeStudentService students, MonthlyPlanWorkflow plans,
    LeaveService leaves, StudentTaskService tasks) : Controller
{
    public async Task<IActionResult> Dashboard()
    {
        var profile = await students.GetOwnProfileAsync(StudentEmail);
        var model = new StudentDashboardViewModel
        {
            StudentName = profile?.FullName ?? User.Identity?.Name ?? "Öğrenci",
            Schedule = await CurrentWeekAsync(),
            Payment = await paymentService.GetCurrentMonthAsync(StudentEmail, DateOnly.FromDateTime(DateTime.Today)),
            WorkUnit = profile?.WorkUnit ?? "Atanmadı"
        };

        return View(model);
    }

    public async Task<IActionResult> Attendance() => View(await CurrentWeekAsync());

    [HttpGet]
    public async Task<IActionResult> Payments() => View(await paymentService.GetCurrentMonthAsync(StudentEmail, DateOnly.FromDateTime(DateTime.Today)));

    [HttpGet]
    public async Task<IActionResult> Leaves() => View(await leaves.GetOwnAsync(StudentEmail));

    [HttpGet]
    public async Task<IActionResult> Tasks() => View(await tasks.GetOwnPageAsync(StudentEmail));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateTaskStatus(Guid id, string status)
    {
        var error = await tasks.SetOwnStatusAsync(StudentEmail, id, status);
        TempData[error is null ? "SuccessMessage" : "TaskError"] =
            error ?? (status == StudentTaskStatus.Completed ? "Görev tamamlandı." : "Göreve başlandı.");
        return RedirectToAction(nameof(Tasks));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestLeave(DateOnly date, string? reason)
    {
        var error = await leaves.RequestAsync(StudentEmail, date, reason);
        TempData[error is null ? "SuccessMessage" : "LeaveError"] = error ?? "İzin talebi karar kuyruğuna gönderildi; bakiye henüz düşmedi.";
        return RedirectToAction(nameof(Leaves));
    }

    [HttpGet]
    public async Task<IActionResult> Schedule(DateOnly? date = null, DateOnly? week = null, string? view = null)
    {
        var selected = date ?? week ?? DateOnly.FromDateTime(DateTime.Today);
        if (selected.Year is < 2000 or > 2099) return BadRequest();
        ViewData["MonthPlan"] = await plans.GetOwnMonthAsync(StudentEmail, selected.Year, selected.Month);
        return View("Calendar", await scheduleService.GetCalendarAsync(StudentEmail, selected, view));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitPlan(int year, int month, DateOnly? returnDate = null, string? calendarView = null)
    {
        if (year is < 2000 or > 2100 || month is < 1 or > 12) return BadRequest();
        var error = await plans.SubmitAsync(StudentEmail, year, month);
        TempData[error is null ? "SuccessMessage" : "ScheduleError"] = error ?? "Aylık plan incelemeye gönderildi.";
        return CalendarRedirect(returnDate ?? new DateOnly(year, month, 1), calendarView);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddShift(DateOnly date, TimeOnly start, TimeOnly end, string dayPart = "Full", string? calendarView = null)
    {
        var error = await scheduleService.TryAddShiftAsync(StudentEmail, date, start, end, dayPart);
        if (error is not null)
            TempData["ScheduleError"] = error;
        else
            TempData["SuccessMessage"] = "Çalışma günü veritabanına kaydedildi.";
        return CalendarRedirect(date, calendarView);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateShift(Guid id, TimeOnly start, TimeOnly end, string dayPart = "Full", DateOnly? returnDate = null, DateOnly? week = null, string? calendarView = null)
    {
        var error = await scheduleService.UpdateShiftAsync(StudentEmail, id, start, end, dayPart);
        TempData[error is null ? "SuccessMessage" : "ScheduleError"] = error ?? "Çalışma saatleri veritabanında güncellendi.";
        return CalendarRedirect(returnDate ?? week ?? DateOnly.FromDateTime(DateTime.Today), calendarView);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveShift(Guid id, DateOnly? returnDate = null, DateOnly? week = null, string? calendarView = null)
    {
        if (await scheduleService.RemoveShiftAsync(StudentEmail, id))
            TempData["SuccessMessage"] = "Çalışma günü veritabanından kaldırıldı.";
        else
            TempData["ScheduleError"] = "Bu planın durumu veya düzenleme aralığı değişikliğe izin vermiyor.";
        return CalendarRedirect(returnDate ?? week ?? DateOnly.FromDateTime(DateTime.Today), calendarView);
    }

    [HttpGet]
    public async Task<IActionResult> WorkLog() => View(await CurrentWeekAsync());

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

    public async Task<IActionResult> Profile()
    {
        var profile = await students.GetOwnProfileAsync(StudentEmail);
        return profile is null ? NotFound() : View(profile);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(string? phoneNumber)
    {
        if (phoneNumber?.Length > 24)
            TempData["ProfileError"] = "Telefon numarası en fazla 24 karakter olmalıdır.";
        else if (await students.UpdateOwnPhoneAsync(StudentEmail, phoneNumber))
            TempData["SuccessMessage"] = "Telefon bilgisi veritabanında güncellendi.";
        return RedirectToAction(nameof(Profile));
    }

    private string StudentEmail => User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? string.Empty;

    private IActionResult CalendarRedirect(DateOnly date, string? view) => RedirectToAction(nameof(Schedule), new
    {
        date = date.ToString("yyyy-MM-dd"), view = view == "week" ? "week" : "month"
    })!;

    private Task<WeeklyScheduleViewModel> CurrentWeekAsync() => scheduleService.GetWeekAsync(StudentEmail, DateOnly.FromDateTime(DateTime.Today));
}
