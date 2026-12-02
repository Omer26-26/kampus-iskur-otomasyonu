using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

public sealed class ProgramAccountingController(
    ProgramDbContext db, ApplicationDbContext accounts, ProgramAccess access, TimeProvider clock) : Controller
{
    private bool Authorized => access.Role == ProgramRoles.Secretary
                               && access.Faculty == ProgramRoles.ProgramFaculty;
    private ProgramAccountingService Accounting => new(db, accounts, clock);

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
        if (!Authorized) { context.Result = StatusCode(403); return; }
        if (!ModelState.IsValid) { context.Result = BadRequest("İstek alanlarının biçimi geçersiz."); return; }
        await next();
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? year, int? month, Guid? versionId)
    {
        if (!Authorized) return StatusCode(403);
        var previous = ProgramRules.Today(clock.GetUtcNow()).AddMonths(-1);
        var selectedYear = year ?? previous.Year;
        var selectedMonth = month ?? previous.Month;
        if (selectedYear is < 2000 or > 2100 || selectedMonth is < 1 or > 12)
            return BadRequest("Geçerli bir ay seçiniz.");
        try
        {
            var preview = await Accounting.PreviewAsync(selectedYear, selectedMonth,
                versionId, HttpContext.RequestAborted);
            if (versionId.HasValue && preview.SelectedLocked is null) return NotFound();
            return View(ProgramAccountingMatrix.Build(preview,
                ProgramRules.Today(clock.GetUtcNow())));
        }
        catch (InvalidDataException ex)
        {
            return View(new AccountingMatrixPage
            {
                Year = selectedYear, Month = selectedMonth,
                Error = ex.Message
            });
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Lock(int year, int month, string reason)
    {
        if (!Authorized) return StatusCode(403);
        try
        {
            var close = await Accounting.LockAsync(year, month, reason, access.ActorId,
                HttpContext.RequestAborted);
            TempData["AccountingMessage"] = $"{year}-{month:00} ayı v{close.Version} olarak kilitlendi. Tutar ve ödeme hazırlığı kurum kararı bekliyor.";
            return RedirectToAction(nameof(Index), new { year, month, versionId = close.Id });
        }
        catch (AccountingValidationException ex)
        {
            TempData["AccountingError"] = ex.Message;
            return RedirectToAction(nameof(Index), new { year, month });
        }
        catch (InvalidDataException ex) { return Conflict(ex.Message); }
        catch (DbUpdateException) { return Conflict("Eşzamanlı ay kapanışı oluştu. Dönemi yenileyiniz."); }
    }

    [HttpGet]
    public async Task<IActionResult> MatrixExcel(int? year, int? month, Guid? versionId)
    {
        if (!Authorized) return StatusCode(403);
        var previous = ProgramRules.Today(clock.GetUtcNow()).AddMonths(-1);
        var selectedYear = year ?? previous.Year;
        var selectedMonth = month ?? previous.Month;
        if (selectedYear is < 2000 or > 2100 || selectedMonth is < 1 or > 12)
            return BadRequest("Geçerli bir ay seçiniz.");
        try
        {
            var preview = await Accounting.PreviewAsync(selectedYear, selectedMonth,
                versionId, HttpContext.RequestAborted);
            if (versionId.HasValue && preview.SelectedLocked is null) return NotFound();
            var page = ProgramAccountingMatrix.Build(preview,
                ProgramRules.Today(clock.GetUtcNow()));
            var bytes = ProgramAccountingWorkbook.BuildMatrix(page);
            db.Audits.Add(new ProgramAudit
            {
                At = clock.GetUtcNow().UtcDateTime, Actor = access.ActorId.ToString(),
                Faculty = ProgramRoles.ProgramFaculty, RequestId = HttpContext.TraceIdentifier,
                Action = "Aylık matris Excel indirme",
                Record = $"{selectedYear}-{selectedMonth:00}",
                Detail = JsonSerializer.Serialize(new
                {
                    page.VersionId, Students = page.Rows.Count
                })
            });
            await db.SaveChangesAsync(HttpContext.RequestAborted);
            var versionSuffix = preview.SelectedLocked is { } locked
                ? $"-v{locked.Version}" : "-guncel";
            return File(bytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"iskur-aylik-matris-{selectedYear}-{selectedMonth:00}{versionSuffix}.xlsx");
        }
        catch (InvalidDataException ex) { return Conflict(ex.Message); }
    }

    [HttpGet]
    public async Task<IActionResult> Csv(Guid id)
    {
        if (!Authorized) return StatusCode(403);
        var result = await Accounting.CsvAsync(id, HttpContext.RequestAborted);
        if (result is null) return NotFound();
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime, Actor = access.ActorId.ToString(),
            Faculty = ProgramRoles.ProgramFaculty, RequestId = HttpContext.TraceIdentifier,
            Action = "Muhasebe CSV indirme", Record = id.ToString(),
            Detail = JsonSerializer.Serialize(new
            {
                result.Value.Close.Year, result.Value.Close.Month, result.Value.Close.Version,
                Rows = result.Value.Close.Rows.Count
            })
        });
        await db.SaveChangesAsync();
        var close = result.Value.Close;
        return File(result.Value.Csv, "text/csv; charset=utf-8",
            $"iskur-muhasebe-{close.Year}-{close.Month:00}-v{close.Version}.csv");
    }

    [HttpGet]
    public async Task<IActionResult> Excel(Guid id)
    {
        if (!Authorized) return StatusCode(403);
        var result = await Accounting.CsvAsync(id, HttpContext.RequestAborted);
        if (result is null) return NotFound();
        var close = result.Value.Close;
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime, Actor = access.ActorId.ToString(),
            Faculty = ProgramRoles.ProgramFaculty, RequestId = HttpContext.TraceIdentifier,
            Action = "Puantaj Excel indirme", Record = id.ToString(),
            Detail = JsonSerializer.Serialize(new { close.Year, close.Month, close.Version, Rows = close.Rows.Count })
        });
        await db.SaveChangesAsync();
        return File(ProgramAccountingWorkbook.Build(close),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"iskur-puantaj-{close.Year}-{close.Month:00}-v{close.Version}.xlsx");
    }
}
