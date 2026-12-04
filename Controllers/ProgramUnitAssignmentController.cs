using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;

namespace IskurOtomasyonu.Controllers;

public sealed class ProgramUnitAssignmentController(
    ProgramDbContext db, ApplicationDbContext accounts, ProgramAccess access,
    TimeProvider clock, ILogger<ProgramUnitAssignmentController> logger) : Controller
{
    private ProgramUnitAssignmentPageService AssignmentService => new(db, accounts, access, clock);

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (await AuthorizeAsync() is { } denied) return denied;
        return View(await AssignmentService.ReadAsync(new(), null,
            TempData["UnitAssignmentSuccess"] as string, HttpContext.RequestAborted));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(ProgramUnitAssignmentForm form)
    {
        if (await AuthorizeAsync() is { } denied) return denied;
        if (!ModelState.IsValid)
            return await ErrorAsync(form, 400, "Seçilen öğrenci veya birim bilgisi geçersiz.");
        try
        {
            var (count, unitName) = await AssignmentService.AssignAsync(form,
                HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            TempData["UnitAssignmentSuccess"] = $"{count} öğrenci {unitName} birimine atandı.";
            return RedirectToAction(nameof(Index));
        }
        catch (ProgramStudentUnitAssignmentFailure failure)
        {
            return await ErrorAsync(form, failure.StatusCode, failure.Message);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogError(error, "Öğrenci birim ataması kaydedilemedi");
            return await ErrorAsync(form, 500, "Atama kaydedilemedi. Lütfen yeniden deneyiniz.");
        }
    }

    private async Task<IActionResult?> AuthorizeAsync()
    {
        Response.Headers.CacheControl = "no-store, private";
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (access.Role != ProgramRoles.Secretary || access.Faculty != ProgramRoles.ProgramFaculty)
            return StatusCode(403);
        return null;
    }

    private async Task<IActionResult> ErrorAsync(ProgramUnitAssignmentForm form, int status, string message)
    {
        Response.StatusCode = status;
        return View(nameof(Index), await AssignmentService.ReadAsync(form, message, null,
            HttpContext.RequestAborted));
    }
}
