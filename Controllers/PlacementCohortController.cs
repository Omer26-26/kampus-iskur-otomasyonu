using System.Data;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

public sealed class PlacementCohortController(
    ProgramDbContext db, ApplicationDbContext accounts, ProgramAccess access,
    TimeProvider clock, IConfiguration configuration,
    PilotCohortProvisioningService provisioning) : Controller
{
    private bool CanManage => access.Role == ProgramRoles.TechnicalAdmin ||
        access.Role == ProgramRoles.Secretary && access.Faculty == ProgramRoles.ProgramFaculty;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context,
        ActionExecutionDelegate next)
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
        if (!CanManage) { context.Result = StatusCode(403); return; }
        if (!PilotEnvironmentGuard.IsAllowed(configuration, accounts))
        {
            context.Result = StatusCode(403);
            return;
        }
        if (!ModelState.IsValid) { context.Result = BadRequest("İstek alanlarının biçimi geçersiz."); return; }
        await next();
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var batches = await db.PlacementCohortBatches.AsNoTracking()
            .OrderByDescending(b => b.UploadedAt).Take(100).ToListAsync(HttpContext.RequestAborted);
        return View(batches);
    }

    [HttpGet]
    public async Task<IActionResult> Detail(Guid id)
    {
        var batch = await db.PlacementCohortBatches.AsNoTracking()
            .Include(b => b.Rows).SingleOrDefaultAsync(b => b.Id == id, HttpContext.RequestAborted);
        if (batch == null) return NotFound();
        batch.Rows = batch.Rows.OrderBy(r => r.SourceRow).ToList();
        ViewBag.PilotEnabled = PilotEnvironmentGuard.IsAllowed(configuration, accounts);
        ViewBag.ProvisionEnabled = PilotEnvironmentGuard.IsProvisioningAllowed(configuration, accounts) &&
            PilotEnvironmentGuard.IsProvisioningBatchAllowed(configuration, batch);
        ViewBag.SharedDatabaseStaging = configuration.GetValue<bool>("PlacementCohort:SharedDatabaseStagingEnabled");
        return View(batch);
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Upload(string? period, IFormFile? file)
    {
        if (!ValidPeriod(period)) return BadRequest("Dönem YYYY-YYYY biçiminde ve ardışık yıllar olmalıdır.");
        if (file == null || Path.GetExtension(file.FileName).ToLowerInvariant() != ".xlsx" ||
            file.Length is < 1 or > PlacementCohortImportService.MaximumFileBytes)
            return BadRequest("En fazla 5 MB boyutunda bir .xlsx dosyası seçiniz.");
        PlacementImportPreview preview;
        try
        {
            using var stream = new MemoryStream();
            await file.CopyToAsync(stream, HttpContext.RequestAborted);
            preview = PlacementCohortImportService.Parse(stream.ToArray());
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or FormatException or OverflowException or
            ArgumentException or System.Xml.XmlException or DocumentFormat.OpenXml.Packaging.OpenXmlPackageException)
        { return BadRequest(ex is InvalidDataException ? ex.Message : "Excel dosyası okunamadı."); }

        PlacementCohortBatch batch;
        try
        {
            (batch, _) = await PlacementCohortStageService.StageAsync(db, preview, period!.Trim(),
                file.FileName, access.ActorId, HttpContext.TraceIdentifier,
                clock.GetUtcNow().UtcDateTime, HttpContext.RequestAborted);
        }
        catch (DbUpdateException)
        {
            return Conflict("Bu dosya aynı dönem için zaten yüklendi veya veri bütünlüğü kuralı sağlanamadı.");
        }
        return RedirectToAction(nameof(Detail), new { id = batch.Id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Select(Guid id, Guid[]? rowIds)
    {
        var requested = (rowIds ?? []).ToHashSet();
        if (requested.Count > PlacementCohortImportService.MaximumRows) return BadRequest("Çok fazla satır seçildi.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, HttpContext.RequestAborted);
        var batch = await db.PlacementCohortBatches.Include(b => b.Rows)
            .SingleOrDefaultAsync(b => b.Id == id, HttpContext.RequestAborted);
        if (batch == null) return NotFound();
        if (requested.Any(rowId => batch.Rows.All(r => r.Id != rowId)))
            return BadRequest("Seçim başka bir pakete ait satır içeriyor.");
        if (batch.Rows.Any(r => requested.Contains(r.Id) &&
            (r.ReviewNote.Length > 0 || !r.PilotFacultyConfirmed ||
             string.IsNullOrWhiteSpace(r.PilotFacultyEvidence))))
            return Conflict("Yalnız kaynak hatası olmayan ve fakülte uygunluğu gerekçeyle doğrulanmış satırlar seçilebilir.");
        if (batch.Rows.Any(r => !requested.Contains(r.Id) && r.PilotActive))
            return Conflict("Açılmış pilot hesabı seçimden çıkarılamaz.");
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var row in batch.Rows)
        {
            var selected = requested.Contains(row.Id);
            if (row.Selected == selected) continue;
            row.Selected = selected;
            row.SelectedAt = selected ? now : null;
            row.SelectedBy = selected ? access.ActorId : null;
        }
        Audit("Pilot kohort seçimi", id, $"Seçilen={requested.Count}; toplam={batch.RowCount}");
        await db.SaveChangesAsync(HttpContext.RequestAborted);
        await tx.CommitAsync(HttpContext.RequestAborted);
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmFaculty(Guid id, Guid rowId, string? evidence)
    {
        if (string.IsNullOrWhiteSpace(evidence) || evidence.Trim().Length is < 10 or > 500)
            return BadRequest("Fakülte doğrulama dayanağı 10–500 karakter olmalıdır.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, HttpContext.RequestAborted);
        var row = await db.PlacementCohortRows.SingleOrDefaultAsync(r => r.Id == rowId && r.BatchId == id,
            HttpContext.RequestAborted);
        if (row == null) return NotFound();
        if (row.PilotActive || row.ReviewNote.Length > 0)
            return Conflict("Hesabı oluşturulmuş pilotun veya hatalı kaynak satırının fakültesi bu ekranda doğrulanamaz.");
        row.PilotFacultyConfirmed = true;
        row.PilotFacultyConfirmedAt = clock.GetUtcNow().UtcDateTime;
        row.PilotFacultyConfirmedBy = access.ActorId;
        row.PilotFacultyEvidence = evidence.Trim();
        Audit("Pilot fakülte uygunluğu doğrulandı", row.Id,
            $"Parti={id}; sıra={row.SourceNumber}; dayanak={row.PilotFacultyEvidence}");
        await db.SaveChangesAsync(HttpContext.RequestAborted);
        await tx.CommitAsync(HttpContext.RequestAborted);
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<IActionResult> Prepare(Guid id, IFormFile? manifest)
    {
        if (!PilotEnvironmentGuard.IsAllowed(configuration, accounts)) return StatusCode(403);
        if (manifest == null || Path.GetExtension(manifest.FileName).ToLowerInvariant() != ".json" ||
            manifest.Length is < 1 or > 1024 * 1024)
            return BadRequest("En fazla 1 MB boyutunda JSON manifest dosyası seçiniz.");
        PlacementPilotManifest parsed;
        try
        {
            using var stream = new MemoryStream();
            await manifest.CopyToAsync(stream, HttpContext.RequestAborted);
            parsed = PlacementPilotManifestService.Parse(stream.ToArray());
        }
        catch (InvalidDataException ex) { return BadRequest(ex.Message); }
        try
        {
            await PlacementPilotManifestService.PrepareAsync(db, accounts, configuration, id, parsed,
                access.ActorId, HttpContext.TraceIdentifier, clock.GetUtcNow().UtcDateTime,
                HttpContext.RequestAborted);
        }
        catch (InvalidDataException ex) { return Conflict(ex.Message); }
        catch (InvalidOperationException) { return StatusCode(403); }
        catch (DbUpdateException) { return Conflict("Geçici numara başka bir pakette kullanılıyor."); }
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Provision(Guid id, int? expectedSelectedCount)
    {
        if (!PilotEnvironmentGuard.IsProvisioningAllowed(configuration, accounts)) return StatusCode(403);
        try
        {
            var count = await provisioning.ProvisionSelectedAsync(id, access.ActorId,
                HttpContext.RequestAborted, expectedSelectedCount);
            TempData["SuccessMessage"] = $"{count} seçili sentetik pilot hesabı açıldı.";
            return RedirectToAction(nameof(Detail), new { id });
        }
        catch (InvalidDataException ex) { return Conflict(ex.Message); }
        catch (InvalidOperationException ex) { return Conflict(ex.Message); }
        catch (UnauthorizedAccessException) { return StatusCode(403); }
        catch (DbUpdateException) { return Conflict("Pilot hesapları veri bütünlüğü kuralına uymuyor."); }
    }

    private static bool ValidPeriod(string? period)
    {
        var value = period?.Trim();
        if (value?.Length != 9 || value[4] != '-' ||
            !int.TryParse(value[..4], out var start) || !int.TryParse(value[5..], out var end)) return false;
        return start is >= 2000 and <= 2100 && end == start + 1;
    }

    private void Audit(string action, Guid record, string detail) => db.Audits.Add(new ProgramAudit
    {
        At = clock.GetUtcNow().UtcDateTime, Actor = access.ActorId.ToString(),
        Faculty = ProgramRoles.ProgramFaculty, RequestId = HttpContext.TraceIdentifier,
        Action = action, Record = record.ToString(), Detail = detail
    });
}
