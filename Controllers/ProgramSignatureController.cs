using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;

namespace IskurOtomasyonu.Controllers;

// Faculty-external workplaces use a physical signature sheet, not a QR or location claim.
public sealed class ProgramSignatureController(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock,
    ILogger<ProgramSignatureController> logger) : Controller
{
    private DateOnly Today => ProgramRules.Today(clock.GetUtcNow());
    private ProgramSignatureEvidenceService Evidence =>
        new(db, access, clock, logger);

    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? date = null, Guid? unitId = null)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (access.Role is not (ProgramRoles.UnitResponsible or ProgramRoles.ResponsibleStaff))
            return StatusCode(403);
        var selectedDate = date ?? Today;
        if (selectedDate.Year is < 2000 or > 2100) return BadRequest("Geçersiz tarih.");
        return View(await Evidence.LoadPageAsync(selectedDate, unitId));
    }

    [HttpGet]
    public async Task<IActionResult> Print(Guid unitId, DateOnly date)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        try
        {
            var document = await Evidence.PrintAsync(unitId, date, HttpContext.RequestAborted);
            return File(document.Bytes, SignatureSheetDocument.ContentType, document.FileName);
        }
        catch (SignatureEvidenceFailure error)
        {
            return error.StatusCode switch
            {
                403 => StatusCode(403),
                404 => NotFound(error.Message),
                _ => BadRequest(error.Message)
            };
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Record(Guid dayId, Guid unitId, string kind,
        TimeOnly signedTime, string? note = null)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        try
        {
            var recorded = await Evidence.RecordAsync(dayId, unitId, kind, signedTime,
                note, HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            TempData["SignatureMessage"] = kind == "Entry"
                ? "Giriş imzası kanıtı kaydedildi. Çıkış imzasını da doğrulayın."
                : "İki imza kanıtı kaydedildi. Nihai günlük devam kararı ayrıca girilecek.";
            return RedirectToAction(nameof(Index),
                new { date = recorded.Date, unitId = recorded.UnitId });
        }
        catch (SignatureEvidenceFailure error)
        {
            return error.StatusCode switch
            {
                403 => StatusCode(403),
                404 => NotFound(),
                409 => Conflict(error.Message),
                _ => BadRequest(error.Message)
            };
        }
    }
}
