using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;

namespace IskurOtomasyonu.Controllers;

// Technical administrators can retire only immutable, marker-verified hosted
// preview identities after real replacement administrators have been created.
public sealed class ProgramAccountRetirementController(
    ProgramAccess access, HostedDemoAccountRetirementService retirement,
    ILogger<ProgramAccountRetirementController> logger) : Controller
{
    private async Task<bool> Authorized()
        => await access.Load(HttpContext.Session) && access.Role == ProgramRoles.TechnicalAdmin;

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        Response.Headers.CacheControl = "no-store, private";
        if (!await Authorized()) return StatusCode(403);
        return View(await retirement.PreviewAsync(access.ActorId, HttpContext.RequestAborted));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Retire(bool confirmed, bool realLoginsConfirmed)
    {
        Response.Headers.CacheControl = "no-store, private";
        if (!await Authorized()) return StatusCode(403);
        if (!confirmed || !realLoginsConfirmed)
            return BadRequest("Test hesaplarını kaldırmadan önce gerçek yönetici ve sekreter girişlerini doğrulayın.");
        try
        {
            var changed = await retirement.RetireAsync(access.ActorId,
                HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            TempData["AccountRetirementMessage"] = changed == 0
                ? "Bilinen test giriş hesapları zaten kaldırılmış."
                : $"{changed} test giriş hesabı devreden çıkarıldı.";
            return RedirectToAction(nameof(Index));
        }
        catch (InvalidOperationException error)
        {
            TempData["AccountRetirementError"] = error.Message;
            return RedirectToAction(nameof(Index));
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogError(error, "Barındırılan test hesapları birlikte kaldırılamadı");
            TempData["AccountRetirementError"] = "Test hesapları kaldırılamadı; işlem geri alındı.";
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RetireOlderStaff(Guid staffId, bool confirmed)
    {
        Response.Headers.CacheControl = "no-store, private";
        if (!await Authorized()) return StatusCode(403);
        if (!confirmed) return BadRequest("Test personelini kaldırma onayı gerekli.");
        try
        {
            var changed = await retirement.RetireOlderTestStaffAsync(access.ActorId, staffId,
                HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            TempData["AccountRetirementMessage"] = changed
                ? "Eski test personelinin girişi kapatıldı."
                : "Bu test personelinin girişi zaten kapalı.";
        }
        catch (InvalidOperationException error)
        {
            TempData["AccountRetirementError"] = error.Message;
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogError(error, "Eski test personeli girişi kapatılamadı: {StaffId}", staffId);
            TempData["AccountRetirementError"] = "Test personeli kaldırılamadı; işlem geri alındı.";
        }
        return RedirectToAction(nameof(Index));
    }
}
