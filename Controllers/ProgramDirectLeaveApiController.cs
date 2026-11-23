using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

// The JSON endpoint shares the MVC leave transaction; the route identifies a planned day,
// while the service validates the owning participation, approved plan, quota and ledger.
[ApiController]
[Route("api/v1")]
public sealed class ProgramDirectLeaveApiController(
    ProgramDbContext db, ApplicationDbContext accounts, ProgramAccess access, TimeProvider clock) : Controller
{
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session)) { context.Result = Unauthorized(); return; }
        if (access.Role != ProgramRoles.Student) { context.Result = StatusCode(403); return; }
        await next();
    }

    [HttpPost("plan-gunleri/{id:guid}/izinler")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Take(Guid id, [FromBody] ProgramDirectLeaveRequest? request)
    {
        if (access.Role != ProgramRoles.Student) return StatusCode(403);
        if (request is null || request.Tur != "KISISEL")
            return BadRequest("İzin türü KISISEL olmalıdır.");

        var day = await db.Days.AsNoTracking().Where(d => d.Id == id)
            .Select(d => new { d.Date, d.Plan.ParticipationId }).SingleOrDefaultAsync();
        if (day is null || !await access.Scope(db.Participations)
                .AnyAsync(p => p.Id == day.ParticipationId))
            return StatusCode(403);

        try
        {
            var result = await new ProgramDirectLeaveService(db, accounts, access, clock).TakeAsync(
                day.ParticipationId, day.Date, day.Date, "İzin", request.Gerekce ?? "",
                HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            return StatusCode(201, new ProgramDirectLeaveResponse(
                result.LeaveId, "ISLENDI", result.UsedDays, result.RemainingDays));
        }
        catch (DirectLeaveFailure error)
        {
            return StatusCode(error.StatusCode, new ProblemDetails
            {
                Status = error.StatusCode,
                Title = error.Message
            });
        }
    }
}

public sealed class ProgramDirectLeaveRequest
{
    public string? Tur { get; set; }
    public string? Gerekce { get; set; }
}

public sealed record ProgramDirectLeaveResponse(
    Guid IzinKimligi, string Durum, decimal KullanilanIzinGunu, decimal KalanIzinGunu);
