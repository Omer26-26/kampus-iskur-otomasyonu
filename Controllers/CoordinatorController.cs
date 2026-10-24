using IskurOtomasyonu.Models;
using IskurOtomasyonu.Security;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace IskurOtomasyonu.Controllers;

[Authorize(Roles = "Advisor,DepartmentHead,FacultySecretary,DeanOffice,FacultyAdministration,Coordinator")]
public class CoordinatorController(ApplicationService applicationService, VizeStudentService students,
    MonthlyPlanWorkflow plans, LeaveService leaves, StaffWorkQueryService workQuery) : Controller
{
    [Authorize(Policy = PolicyNames.FacultyManagement)]
    public async Task<IActionResult> Dashboard()
    {
        var applications = await applicationService.ListAsync();
        ViewData["PendingApplications"] = applications.Count(x => x.Status == "Pending");
        ViewData["TotalApplications"] = applications.Count;
        return View();
    }

    [HttpGet]
    [Authorize(Policy = PolicyNames.FacultyManagement)]
    public async Task<IActionResult> Leaves() => View(await leaves.GetReviewAsync());

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = PolicyNames.FacultyManagement)]
    public async Task<IActionResult> DecideLeave(Guid id, string decision, string? note)
    {
        var error = await leaves.DecideAsync(id, Email, decision, note);
        TempData[error is null ? "SuccessMessage" : "LeaveError"] = error ??
            (decision == LeaveStatus.Approved ? "İzin onaylandı; dönem bakiyesi bir gün azaltıldı." : "İzin talebi gerekçeyle reddedildi.");
        return RedirectToAction(nameof(Leaves));
    }

    public async Task<IActionResult> Students(Guid? departmentId, Guid? advisorId, int? year, int? month,
        string? search, Guid? workUnitId, string? planStatus)
    {
        return View(await students.ListAsync(Email, Role, departmentId, advisorId, year, month,
            search, workUnitId, planStatus));
    }

    [HttpGet]
    public async Task<IActionResult> WorkQuery(DateOnly? date, Guid? departmentId, Guid? workUnitId,
        string? planStatus, string? search)
    {
        var selectedDate = date is { Year: >= 2000 and <= 2100 } value
            ? value : DateOnly.FromDateTime(DateTime.Today);
        return View(await workQuery.GetAsync(Email, selectedDate, departmentId, workUnitId, planStatus, search));
    }

    public async Task<IActionResult> StudentDetail(Guid id)
    {
        var model = await students.FindAsync(id, Email, Role);
        if (model is not null)
        {
            ViewData["MonthlyPlans"] = await plans.GetStudentPlansAsync(id);
            ViewData["CanReviewPlans"] = MonthlyPlanStatus.IsReviewer(Role);
        }
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = PolicyNames.FacultyManagement)]
    public async Task<IActionResult> ReviewPlan(Guid studentId, Guid planId, string decision, string? note)
    {
        // Check the plan belongs to the student in the URL before applying any decision.
        var student = await students.FindAsync(studentId, Email, Role);
        var studentPlans = student is null ? [] : await plans.GetStudentPlansAsync(studentId);
        if (student is null || !studentPlans.Any(x => x.Id == planId)) return NotFound();
        var error = await plans.ReviewAsync(planId, Email, decision, note);
        TempData[error is null ? "SuccessMessage" : "StudentError"] = error ??
            (decision == MonthlyPlanStatus.Approved ? "Aylık plan onaylandı." : "Plan gerekçeyle düzeltmeye iade edildi.");
        return RedirectToAction(nameof(StudentDetail), new { id = studentId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = PolicyNames.DepartmentManagement)]
    public async Task<IActionResult> AssignAdvisor(Guid studentId, Guid advisorUserId)
    {
        var error = await students.AssignAdvisorAsync(studentId, advisorUserId, Email);
        TempData[error is null ? "SuccessMessage" : "StudentError"] =
            error ?? "Danışman ataması kaydedildi; önceki atama geçmişte korundu.";
        return RedirectToAction(nameof(StudentDetail), new { id = studentId });
    }

    [HttpGet]
    public async Task<IActionResult> CreateStudent()
    {
        if (!VizeStudentService.CanManage(Role)) return Forbid();
        var model = new StudentRecordViewModel { CanEdit = true };
        await students.FillOptionsAsync(model);
        return View("StudentForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateStudent(StudentRecordViewModel model)
    {
        if (!VizeStudentService.CanManage(Role)) return Forbid();
        if (ModelState.IsValid)
        {
            var (id, error) = await students.SaveAsync(model, Email, Role);
            if (error is null)
            {
                TempData["SuccessMessage"] = "Öğrenci veritabanına eklendi.";
                return RedirectToAction(nameof(StudentDetail), new { id });
            }
            ModelState.AddModelError(string.Empty, error);
        }
        await students.FillOptionsAsync(model);
        return View("StudentForm", model);
    }

    [HttpGet]
    public async Task<IActionResult> EditStudent(Guid id)
    {
        if (!VizeStudentService.CanManage(Role)) return Forbid();
        var model = await students.FindAsync(id, Email, Role);
        return model is null ? NotFound() : View("StudentForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditStudent(StudentRecordViewModel model)
    {
        if (!VizeStudentService.CanManage(Role)) return Forbid();
        if (ModelState.IsValid)
        {
            var (id, error) = await students.SaveAsync(model, Email, Role);
            if (error is null)
            {
                TempData["SuccessMessage"] = "Öğrenci kaydı veritabanında güncellendi.";
                return RedirectToAction(nameof(StudentDetail), new { id });
            }
            ModelState.AddModelError(string.Empty, error);
        }
        await students.FillOptionsAsync(model);
        return View("StudentForm", model);
    }

    [Authorize(Policy = PolicyNames.FacultyManagement)]
    public async Task<IActionResult> Approvals() => View((await applicationService.ListAsync()).Where(x => x.Status == "Pending").ToList());

    [HttpGet]
    [Authorize(Policy = PolicyNames.FacultyManagement)]
    public async Task<IActionResult> Applications() => View(await applicationService.ListAsync());

    [HttpGet]
    [Authorize(Policy = PolicyNames.FacultyManagement)]
    public async Task<IActionResult> ApplicationDetail(Guid id)
    {
        var app = await applicationService.FindAsync(id);
        return app is null ? NotFound() : View(app);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = PolicyNames.FacultyManagement)]
    public async Task<IActionResult> DecideApplication(Guid id, string decision, string? note)
    {
        var error = await applicationService.DecideAsync(id, decision, note, Email);
        TempData[error is null ? "SuccessMessage" : "ApplicationError"] = error ?? (decision == "Approved" ? "Demo ön incelemesi onaylandı." : "Başvuru gerekçesiyle iade edildi.");
        return RedirectToAction(nameof(ApplicationDetail), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = PolicyNames.FacultyManagement)]
    public async Task<IActionResult> ReviewApplicationDocument(Guid id, string kind, string decision, string? note)
    {
        var error = await applicationService.ReviewDocumentAsync(id, kind, decision, note, Email);
        TempData[error is null ? "SuccessMessage" : "ApplicationError"] = error ?? (decision == "Accepted" ? "Belge uygun olarak işaretlendi." : "Belge gerekçesiyle düzeltmeye gönderildi.");
        return RedirectToAction(nameof(ApplicationDetail), new { id });
    }

    [HttpGet]
    [Authorize(Policy = PolicyNames.FacultyManagement)]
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

    [HttpGet]
    [Authorize(Policy = PolicyNames.FacultyManagement)]
    public async Task<IActionResult> DownloadApplicationDocumentVersion(Guid id, string storedName)
    {
        var app = await applicationService.FindAsync(id);
        var document = app?.DocumentHistory.FirstOrDefault(x => x.StoredName == storedName);
        if (document is null) return NotFound();
        var path = applicationService.ResolveFile(document);
        if (path is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "no-store";
        return PhysicalFile(path, document.ContentType, document.OriginalName);
    }

    [Authorize(Policy = PolicyNames.FacultyManagement)]
    public IActionResult Reports() => View();

    private string Email => User.FindFirstValue(ClaimTypes.Email) ?? string.Empty;
    private string Role => User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
}
