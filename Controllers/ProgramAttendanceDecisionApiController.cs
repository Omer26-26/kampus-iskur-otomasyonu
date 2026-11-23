using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace IskurOtomasyonu.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class ProgramAttendanceDecisionApiController(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock) : Controller
{
    private bool CanDecide =>
        access.Role is (ProgramRoles.Secretary or ProgramRoles.UnitResponsible
            or ProgramRoles.ResponsibleStaff) &&
        access.Faculty == ProgramRoles.ProgramFaculty;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session)) { context.Result = Unauthorized(); return; }
        if (!CanDecide) { context.Result = StatusCode(403); return; }
        await next();
    }

    [HttpPatch("plan-gunleri/{id:guid}/devam")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(Guid id,
        [FromBody] ProgramAttendanceDecisionRequest? request)
    {
        if (!CanDecide) return StatusCode(403);
        if (request?.Sonuc is not ("VAR" or "YOK"))
            return BadRequest("Sonuç VAR veya YOK olmalıdır.");
        if (request.GerceklesenDakika is < 0 or > 720)
            return BadRequest("Gerçekleşen süre 0–720 dakika arasında olmalıdır.");
        if (request.Sonuc == "YOK" && request.GerceklesenDakika is > 0)
            return BadRequest("Gelmedi kararı için gerçekleşen dakika sıfır olmalıdır.");
        var actualHours = request.GerceklesenDakika is int minutes
            ? Math.Round(minutes / 60m, 2, MidpointRounding.AwayFromZero)
            : (decimal?)null;
        try
        {
            var result = await new ProgramAttendanceDecisionService(db, access, clock).DecideAsync(
                id, request.Sonuc == "VAR", request.Gerekce, actualHours,
                HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            return Ok(new ProgramAttendanceDecisionResponse(result.AttendanceId,
                result.PlannedDayId, result.Present ? "VAR" : "YOK",
                (int)Math.Round(result.ActualHours * 60m, 0), result.Reason, result.HasEvidence,
                result.SecretaryOverride, result.CorrectedBy));
        }
        catch (AttendanceDecisionFailure error)
        {
            return StatusCode(error.StatusCode, new ProblemDetails
            {
                Status = error.StatusCode,
                Title = error.Message
            });
        }
    }
}

public sealed class ProgramAttendanceDecisionRequest
{
    public string? Sonuc { get; set; }
    public int? GerceklesenDakika { get; set; }
    public string? Gerekce { get; set; }
}

public sealed record ProgramAttendanceDecisionResponse(Guid DevamKimligi,
    Guid PlanGunuKimligi, string Sonuc, int GerceklesenDakika, string Gerekce,
    bool KanitTamam, bool SekreterIstisnasi, Guid KararVerenKimligi);
