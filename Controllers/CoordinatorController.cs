using IskurOtomasyonu.Models;
using IskurOtomasyonu.Security;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IskurOtomasyonu.Controllers;

[Authorize(Policy = PolicyNames.FacultyManagement)]
public class CoordinatorController(ApplicationService applicationService) : Controller
{
    public async Task<IActionResult> Dashboard()
    {
        var applications = await applicationService.ListAsync();
        ViewData["PendingApplications"] = applications.Count(x => x.Status == "Pending");
        ViewData["TotalApplications"] = applications.Count;
        return View();
    }

    public IActionResult Students()
    {
        var students = new[]
        {
            new StudentListItem(202310101, "Elif Yılmaz", "Bilgisayar Mühendisliği", "Bilgi İşlem", 92, "Aktif", "success"),
            new StudentListItem(202210248, "Mehmet Kaya", "Elektrik-Elektronik Müh.", "Teknik Hizmetler", 86, "Aktif", "success"),
            new StudentListItem(202410087, "Zeynep Aydın", "Endüstri Mühendisliği", "Öğrenci İşleri", 78, "İncelenmeli", "warning"),
            new StudentListItem(202310366, "Can Demir", "Makine Mühendisliği", "Yapı İşleri", 64, "Devamsızlık riski", "danger"),
            new StudentListItem(202210419, "Sena Arslan", "Bilgisayar Mühendisliği", "Bilgi İşlem", 96, "Aktif", "success"),
            new StudentListItem(202410152, "Burak Şahin", "Mekatronik Mühendisliği", "Teknik Hizmetler", 89, "Eksik belge", "info")
        };

        return View(students);
    }

    public IActionResult StudentDetail(int id = 202310101) => View(id);

    public async Task<IActionResult> Approvals() => View((await applicationService.ListAsync()).Where(x => x.Status == "Pending").ToList());

    [HttpGet]
    public async Task<IActionResult> Applications() => View(await applicationService.ListAsync());

    [HttpGet]
    public async Task<IActionResult> ApplicationDetail(Guid id)
    {
        var app = await applicationService.FindAsync(id);
        return app is null ? NotFound() : View(app);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DecideApplication(Guid id, string decision, string? note)
    {
        var error = await applicationService.DecideAsync(id, decision, note);
        TempData[error is null ? "SuccessMessage" : "ApplicationError"] = error ?? (decision == "Approved" ? "Demo ön incelemesi onaylandı." : "Başvuru gerekçesiyle iade edildi.");
        return RedirectToAction(nameof(ApplicationDetail), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> DownloadApplicationDocument(Guid id, string kind)
    {
        var app = await applicationService.FindAsync(id);
        var document = app?.Documents.FirstOrDefault(x => x.Kind == kind);
        if (document is null) return NotFound();
        var path = applicationService.ResolveFile(document);
        if (path is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "no-store";
        return PhysicalFile(path, document.ContentType, document.OriginalName);
    }

    public IActionResult Reports() => View();
}
