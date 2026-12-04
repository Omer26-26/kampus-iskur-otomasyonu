using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;

namespace IskurOtomasyonu.Controllers;

// Faculty-external workplaces use a physical signature sheet, not a QR or location claim.
public sealed class ProgramSignatureController(
    ProgramDbContext db, ApplicationDbContext accounts, ProgramAccess access, TimeProvider clock,
    ILogger<ProgramSignatureController> logger) : Controller
{
    private DateOnly Today => ProgramRules.Today(clock.GetUtcNow());
    private ProgramSignatureEvidenceService Evidence =>
        new(db, access, clock, logger);
    private ProgramSignatureMonthService Sheets => new(db, accounts, access, clock);
    private ProgramSignedAttendanceDocumentService Documents => new(db, accounts, access, clock);

    [HttpGet]
    public async Task<IActionResult> Index(int? year = null, int? month = null, Guid? unitId = null,
        DateOnly? date = null)
    {
        if (await RequirePageSessionAsync() is { } denial) return denial;
        if (access.Role is not (ProgramRoles.UnitResponsible or ProgramRoles.Secretary))
            return StatusCode(403);
        if (ModelState.IsValid && date.HasValue && year is null && month is null &&
            access.Role == ProgramRoles.UnitResponsible)
            return RedirectToAction(nameof(Daily), new { date, unitId });

        var today = Today;
        var selectedYear = year ?? today.Year;
        var selectedMonth = month ?? today.Month;
        if (!ModelState.IsValid || !ValidMonth(selectedYear, selectedMonth))
            return BadRequest("Geçerli bir ay ve yıl seçiniz.");

        var sheet = await Sheets.LoadAsync(selectedYear, selectedMonth, unitId, HttpContext.RequestAborted);
        var document = await Documents.GetStatusAsync(sheet, HttpContext.RequestAborted);
        var canGeneratePdf = sheet.HasWholeMonthAuthority && sheet.SelectedUnit is not null && sheet.Rows.Count > 0;
        var canUpload = access.Role == ProgramRoles.UnitResponsible && canGeneratePdf &&
            new DateOnly(selectedYear, selectedMonth, 1) <= today &&
            (document is null || document.State == ProgramSignedAttendanceDocument.NeedsCorrection);
        var canReview = access.Role == ProgramRoles.Secretary &&
            document is { State: ProgramSignedAttendanceDocument.Pending } && document.SubmittedBy != access.ActorId;
        return View(new ProgramSignatureMonthViewModel(sheet, document, canGeneratePdf, canUpload, canReview));
    }

    [HttpGet]
    public async Task<IActionResult> Daily(DateOnly? date = null, Guid? unitId = null)
    {
        if (await RequirePageSessionAsync() is { } denial) return denial;
        if (access.Role != ProgramRoles.UnitResponsible)
            return StatusCode(403);
        var selectedDate = date ?? Today;
        if (!ModelState.IsValid || selectedDate.Year is < 2000 or > 2100)
            return BadRequest("Geçersiz tarih.");
        return View(await Evidence.LoadPageAsync(selectedDate, unitId, HttpContext.RequestAborted));
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<IActionResult> Pdf(int year, int month, Guid unitId) =>
        ExportMonthAsync(year, month, unitId, MonthlySignatureSheetPdf.Build, "application/pdf", "pdf");

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<IActionResult> Word(int year, int month, Guid unitId) =>
        ExportMonthAsync(year, month, unitId, MonthlySignatureSheetDocx.Create, SignatureSheetDocument.ContentType, "docx");

    private async Task<IActionResult> ExportMonthAsync(int year, int month, Guid unitId,
        Func<ProgramSignatureMonthPage, byte[]> export, string contentType, string extension)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (access.Role is not (ProgramRoles.UnitResponsible or ProgramRoles.Secretary)) return StatusCode(403);
        if (!ModelState.IsValid || !ValidMonth(year, month) || unitId == Guid.Empty)
            return BadRequest("Geçerli bir ay, yıl ve birim seçiniz.");
        var sheet = await Sheets.LoadAsync(year, month, unitId, HttpContext.RequestAborted);
        if (!sheet.HasWholeMonthAuthority || sheet.SelectedUnit?.Id != unitId) return StatusCode(403);
        if (sheet.Rows.Count == 0) return NotFound("Bu ay için föye alınacak onaylı çalışma günü bulunmuyor.");
        return File(export(sheet), contentType, $"devam-foyu-{unitId:N}-{year:D4}-{month:D2}.{extension}");
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(11 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 11 * 1024 * 1024)]
    public async Task<IActionResult> Upload(int year, int month, Guid unitId, IFormFile? file)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (access.Role != ProgramRoles.UnitResponsible) return StatusCode(403);
        if (!ModelState.IsValid || !ValidMonth(year, month) || unitId == Guid.Empty)
            return BadRequest("Geçerli bir ay, yıl ve birim seçiniz.");
        try
        {
            await Documents.UploadAsync(unitId, year, month, file, HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            TempData["SignatureMessage"] = "İmzalı belge yüklendi. Kontrol bekliyor.";
            return RedirectToAction(nameof(Index), new { year, month, unitId });
        }
        catch (SignatureEvidenceFailure error) { return DocumentFailure(error); }
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Download(Guid documentId)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        try
        {
            var document = await Documents.DownloadAsync(documentId, HttpContext.RequestAborted);
            return File(document.Bytes, "application/pdf", document.FileName);
        }
        catch (SignatureEvidenceFailure error) { return DocumentFailure(error); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(Guid documentId, string? decision, string? reason)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        try
        {
            var period = await Documents.ReviewAsync(documentId, decision, reason, HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            TempData["SignatureMessage"] = decision == "approve" ? "İmzalı belge onaylandı." : "Belge için düzeltme istendi.";
            return RedirectToAction(nameof(Index), new { year = period.Year, month = period.Month, unitId = period.UnitId });
        }
        catch (SignatureEvidenceFailure error) { return DocumentFailure(error); }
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
        if (access.Role != ProgramRoles.UnitResponsible) return StatusCode(403);
        try
        {
            var recorded = await Evidence.RecordAsync(dayId, unitId, kind, signedTime,
                note, HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            TempData["SignatureMessage"] = kind == "Entry"
                ? "Giriş imzası kanıtı kaydedildi. Çıkış imzasını da doğrulayın."
                : "İki imza kanıtı kaydedildi. Nihai günlük devam kararı ayrıca girilecek.";
            return RedirectToAction(nameof(Daily),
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

    private async Task<IActionResult?> RequirePageSessionAsync()
    {
        var session = HttpContext.Session;
        if (await access.Load(session)) return null;
        if (LoginController.IsAdminLoggedIn(session) || IskurController.IsStudentLoggedIn(session))
            return Unauthorized();
        return RedirectToAction(nameof(HomeController.Index), "Home", new
        {
            login = "staff",
            staffReturnUrl = $"{Request.PathBase}{Request.Path}{Request.QueryString}"
        });
    }

    private static bool ValidMonth(int year, int month) => year is >= 2000 and <= 2100 && month is >= 1 and <= 12;

    private IActionResult DocumentFailure(SignatureEvidenceFailure error) => error.StatusCode switch
    {
        403 => StatusCode(403),
        404 => NotFound(error.Message),
        409 => Conflict(error.Message),
        _ => BadRequest(error.Message)
    };
}
