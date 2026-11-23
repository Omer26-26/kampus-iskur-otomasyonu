using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

[ApiController]
[Route("api/v1/plan-gunleri/{id:guid}/karekod-okutmalari")]
public sealed class ProgramQrScanApiController(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock,
    ILogger<ProgramQrScanService> logger) : Controller
{
    public override async Task OnActionExecutionAsync(ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session)) { context.Result = Unauthorized(); return; }
        if (access.Role != ProgramRoles.Student) { context.Result = StatusCode(403); return; }
        await next();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> Scan(Guid id, [FromBody] ProgramQrScanRequest? request)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.KarekodBelirteci))
            return BadRequest("Karekod belirteci zorunludur.");
        var scanner = new ProgramQrScanService(db, access, clock, logger);
        var result = await scanner.ScanAsync(request.KarekodBelirteci, id,
            HttpContext.TraceIdentifier, HttpContext.RequestAborted);
        if (result.StatusCode != 201)
            return StatusCode(result.StatusCode, new ProblemDetails
            {
                Status = result.StatusCode, Title = result.Message
            });
        return CreatedAtAction(nameof(Get), new { id, scanId = result.AttendanceId },
            new ProgramQrScanResponse(result.AttendanceId!.Value, result.PlannedDayId!.Value,
                WindowName(result.Operation!), result.RecordedAt!.Value,
                result.State!, result.Message));
    }

    [HttpGet("{scanId:guid}")]
    public async Task<IActionResult> Get(Guid id, Guid scanId)
    {
        var scopedIds = access.Scope(db.Participations.AsNoTracking()).Select(p => p.Id);
        var attendance = await db.Attendance.AsNoTracking()
            .Where(a => a.Id == scanId && a.PlannedDayId == id &&
                        a.PlannedDay.Plan.Participation.Student.Faculty == ProgramRoles.ProgramFaculty &&
                        scopedIds.Contains(a.PlannedDay.Plan.ParticipationId))
            .Select(a => new
            {
                a.Id, a.PlannedDayId, a.State, a.At, a.CheckoutAt
            }).SingleOrDefaultAsync(HttpContext.RequestAborted);
        if (attendance is null) return NotFound();
        return Ok(new ProgramQrScanResponse(attendance.Id, attendance.PlannedDayId,
            attendance.CheckoutAt.HasValue ? "CIKIS" : "GIRIS",
            attendance.CheckoutAt ?? attendance.At,
            attendance.State, "QR kanıtının güncel durumu"));
    }

    private static string WindowName(string operation) => operation == "Entry" ? "GIRIS" : "CIKIS";
}

public sealed record ProgramQrScanRequest(string? KarekodBelirteci);
public sealed record ProgramQrScanResponse(Guid DevamOlayKimligi, Guid PlanGunuKimligi,
    string Pencere, DateTimeOffset KayitZamani, string Durum, string Aciklama);
