using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

public sealed class ProgramArchiveController(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock,
    IDataProtectionProvider protection, IWebHostEnvironment environment) : Controller
{
    private ProgramArchiveImportService Importer => new(db, environment, protection, clock);
    private bool CanViewArchive => (access.Role is ProgramRoles.Secretary or ProgramRoles.UnitResponsible)
                                   && access.Faculty == ProgramRoles.ProgramFaculty;
    private bool CanManageArchive => access.Role == ProgramRoles.Secretary
                                     && access.Faculty == ProgramRoles.ProgramFaculty;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session))
        {
            context.Result = HttpMethods.IsGet(Request.Method)
                ? RedirectToAction("Index", "Iskur", new { tab = "login", redirect = Request.Path + Request.QueryString })
                : StatusCode(401);
            return;
        }
        if (!CanViewArchive) { context.Result = StatusCode(403); return; }
        if (!ModelState.IsValid) { context.Result = BadRequest("İstek alanlarının biçimi geçersiz."); return; }
        await next();
    }

    private string DefaultPeriod()
    {
        var today = ProgramRules.Today(clock.GetUtcNow());
        var start = today.Month >= 9 ? today.Year : today.Year - 1;
        return $"{start - 1}-{start}";
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? period, string? kind, int page = 1)
    {
        if (!CanViewArchive) return StatusCode(403);
        period = string.IsNullOrWhiteSpace(period) ? DefaultPeriod() : period.Trim();
        kind = string.IsNullOrWhiteSpace(kind) ? ProgramArchiveKinds.Work : kind.Trim();
        try
        {
            var model = await Importer.ReadPeriodAsync(period, kind, access.Role, access.ActorId,
                cancellationToken: HttpContext.RequestAborted, page: page);
            db.Audits.Add(new ProgramAudit
            {
                At = clock.GetUtcNow().UtcDateTime, Actor = access.ActorId.ToString(),
                Faculty = ProgramRoles.ProgramFaculty, RequestId = HttpContext.TraceIdentifier,
                Action = "Arşiv dönem görüntüleme", Record = period, Detail = kind
            });
            await db.SaveChangesAsync();
            return View(model);
        }
        catch (InvalidDataException ex) { return BadRequest(ex.Message); }
    }

    [HttpGet]
    public IActionResult Template()
    {
        if (!CanManageArchive) return StatusCode(403);
        return File(ProgramArchiveImportService.Template(), "text/csv; charset=utf-8", "gecmis-yil-sablonu.csv");
    }

    [HttpGet]
    public IActionResult ExcelTemplate()
    {
        if (!CanManageArchive) return StatusCode(403);
        return File(ProgramArchiveImportService.ExcelTemplate(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "gecmis-yil-sablonu.xlsx");
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> Preview(string period, string kind, IFormFile? file,
        string sourceOwner, string columnMeaning, string reliabilityNote)
    {
        if (!CanManageArchive) return StatusCode(403);
        if (!ProgramArchiveImportService.ValidPastPeriod(period, ProgramRules.Today(clock.GetUtcNow()))
            || !ProgramArchiveKinds.IsSupported(kind)) return BadRequest("Geçmiş dönem veya veri türü geçersiz.");
        ArchivePreview preview;
        try
        {
            if (file is null) return BadRequest("CSV veya XLSX dosyası seçiniz.");
            preview = await Importer.StageAsync(file, period, kind, access.ActorId,
                sourceOwner, columnMeaning, reliabilityNote, HttpContext.RequestAborted);
        }
        catch (InvalidDataException ex)
        {
            preview = new ArchivePreview
            {
                AcademicPeriod = period, Kind = kind,
                SourceFileName = file?.FileName ?? "", SourceOwner = sourceOwner,
                ColumnMeaning = columnMeaning, ReliabilityNote = reliabilityNote,
                Errors = [new ArchiveRowError(0, ex.Message)]
            };
        }
        var model = await Importer.ReadPeriodAsync(period, kind, access.Role, access.ActorId,
            preview, HttpContext.RequestAborted);
        return View(nameof(Index), model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ManualPreview([FromForm] ArchiveManualEntryInput entry)
    {
        if (!CanManageArchive) return StatusCode(403);
        var period = entry.Period?.Trim() ?? "";
        var kind = entry.Kind?.Trim() ?? "";
        if (!ProgramArchiveImportService.ValidPastPeriod(period, ProgramRules.Today(clock.GetUtcNow()))
            || !ProgramArchiveKinds.IsSupported(kind)) return BadRequest("Geçmiş dönem veya veri türü geçersiz.");
        ArchivePreview preview;
        try { preview = await Importer.StageManualAsync(entry, access.ActorId, HttpContext.RequestAborted); }
        catch (InvalidDataException ex)
        {
            preview = new ArchivePreview
            {
                AcademicPeriod = period, Kind = kind, SourceFileName = "tek-kayit.csv",
                SourceOwner = entry.SourceOwner ?? "", ColumnMeaning = entry.ColumnMeaning ?? "",
                ReliabilityNote = entry.ReliabilityNote ?? "",
                Errors = [new ArchiveRowError(0, ex.Message)]
            };
        }
        var model = await Importer.ReadPeriodAsync(period, kind, access.Role, access.ActorId,
            preview, HttpContext.RequestAborted, manualEntry: entry);
        return View(nameof(Index), model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(string token, string period, string kind, bool confirmed)
    {
        if (!CanManageArchive) return StatusCode(403);
        if (!confirmed) return BadRequest("Kaynak dosya kontrolünü onaylayınız.");
        if (!ProgramArchiveImportService.ValidPastPeriod(period, ProgramRules.Today(clock.GetUtcNow()))
            || !ProgramArchiveKinds.IsSupported(kind)) return BadRequest("Geçmiş dönem veya veri türü geçersiz.");
        if (string.IsNullOrWhiteSpace(token)) return BadRequest("Önizleme anahtarı eksik.");
        try
        {
            var batch = await Importer.ConfirmAsync(token, access.ActorId, HttpContext.RequestAborted);
            TempData["ArchiveMessage"] = $"{batch.RowCount} tarihsel kayıt tek işlemde arşive alındı. Güncel çalışma ve ödeme kayıtları değişmedi.";
            return RedirectToAction(nameof(Index), new { period = batch.AcademicPeriod, kind = batch.Kind });
        }
        catch (ArchiveImportValidationException ex)
        {
            var preview = new ArchivePreview { AcademicPeriod = period, Kind = kind, Errors = ex.Errors };
            return View(nameof(Index), await Importer.ReadPeriodAsync(period, kind,
                access.Role, access.ActorId, preview, HttpContext.RequestAborted));
        }
        catch (InvalidDataException ex) { return Conflict(ex.Message); }
        catch (DbUpdateException) { return Conflict("Eşzamanlı içe aktarma çakıştı. Dönemi yenileyip dosyayı yeniden önizleyiniz."); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Revert(Guid id, string reason)
    {
        if (!CanManageArchive) return StatusCode(403);
        try
        {
            if (!await Importer.RevertAsync(id, access.ActorId, reason, HttpContext.RequestAborted))
                return Conflict("Arşiv partisi bulunamadı veya daha önce geri alındı.");
            var batch = await db.Set<ProgramArchiveBatch>().AsNoTracking().SingleAsync(b => b.Id == id);
            TempData["ArchiveMessage"] = "Arşiv partisi gerekçesiyle geri alındı; tarihsel kayıtlar denetim iziyle korundu.";
            return RedirectToAction(nameof(Index), new { period = batch.AcademicPeriod, kind = batch.Kind });
        }
        catch (InvalidDataException ex) { return BadRequest(ex.Message); }
    }
}
