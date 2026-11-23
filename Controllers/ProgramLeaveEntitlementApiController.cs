using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace IskurOtomasyonu.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class ProgramLeaveEntitlementApiController(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock) : Controller
{
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session)) { context.Result = Unauthorized(); return; }
        if (access.Role != ProgramRoles.Secretary || access.Faculty != ProgramRoles.ProgramFaculty)
        { context.Result = StatusCode(403); return; }
        await next();
    }

    [HttpPatch("katilimlar/{id:guid}/izin-kotasi")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(Guid id, [FromBody] ProgramLeaveEntitlementRequest? request)
    {
        if (access.Role != ProgramRoles.Secretary || access.Faculty != ProgramRoles.ProgramFaculty)
            return StatusCode(403);
        // Participation has no version/rowversion column. Do not silently imply ETag protection.
        if (Request.Headers.ContainsKey("If-Match"))
            return BadRequest("If-Match desteklenmiyor; katılımda sürüm alanı bulunmuyor.");
        if (request?.ToplamGun is not decimal totalDays)
            return BadRequest("Toplam izin günü zorunludur.");
        try
        {
            var updated = await new ProgramLeaveEntitlementService(db, access, clock).UpdateAsync(
                id, totalDays, request.Gerekce, HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            return Ok(new ProgramLeaveEntitlementResponse(updated.ParticipationId,
                updated.PreviousTotalDays, updated.TotalDays, updated.AllocatedDays,
                updated.RemainingDays));
        }
        catch (LeaveEntitlementFailure error)
        {
            return StatusCode(error.StatusCode, new ProblemDetails
            {
                Status = error.StatusCode,
                Title = error.Message
            });
        }
    }
}

public sealed class ProgramLeaveEntitlementRequest
{
    public decimal? ToplamGun { get; set; }
    public string? Gerekce { get; set; }
}

public sealed record ProgramLeaveEntitlementResponse(Guid KatilimKimligi,
    decimal OncekiToplamGun, decimal ToplamGun, decimal KullanilanVeBekleyenGun,
    decimal KalanGun);
