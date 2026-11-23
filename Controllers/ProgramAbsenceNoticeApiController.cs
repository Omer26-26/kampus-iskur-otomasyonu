using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

[ApiController]
[Route("api/v1/katilimlar/{id:guid}/devamsizlik-bildirimleri")]
public sealed class ProgramAbsenceNoticeApiController(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock) : Controller
{
    private bool CanRead => access.Faculty == ProgramRoles.ProgramFaculty &&
        access.Role is (ProgramRoles.Secretary or ProgramRoles.UnitResponsible or
            ProgramRoles.ResponsibleStaff);

    public override async Task OnActionExecutionAsync(ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session)) { context.Result = Unauthorized(); return; }
        if (!CanRead) { context.Result = StatusCode(403); return; }
        await next();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Guid id,
        [FromBody] ProgramAbsenceNoticeRequest? request)
    {
        if (access.Role != ProgramRoles.ResponsibleStaff) return StatusCode(403);
        if (request is null || request.PlanGunuKimligi == Guid.Empty)
            return BadRequest("Plan günü kimliği zorunludur.");
        var day = await db.Days.AsNoTracking()
            .Where(d => d.Id == request.PlanGunuKimligi &&
                d.Plan.ParticipationId == id)
            .Select(d => new { d.Id, d.Date }).SingleOrDefaultAsync(HttpContext.RequestAborted);
        if (day is null) return NotFound();
        try
        {
            var result = await new ProgramAbsenceNoticeService(db, access, clock)
                .CreateAsync(id, day.Date, request.Not,
                    HttpContext.TraceIdentifier, day.Id, HttpContext.RequestAborted);
            return CreatedAtAction(nameof(Get),
                new { id, noticeId = result.NoticeId },
                ResponseOf(result));
        }
        catch (ProgramAbsenceNoticeFailure error)
        {
            return StatusCode(error.StatusCode, new ProblemDetails
            {
                Status = error.StatusCode, Title = error.Message
            });
        }
    }

    [HttpGet("{noticeId:guid}")]
    public async Task<IActionResult> Get(Guid id, Guid noticeId)
    {
        var notice = await db.Notices.AsNoTracking()
            .Where(n => n.Id == noticeId && n.ParticipationId == id &&
                n.Participation.Student.Faculty == ProgramRoles.ProgramFaculty)
            .Select(n => new { n.Id, n.ParticipationId, n.Date, n.Message,
                n.State, n.At, n.By }).SingleOrDefaultAsync(HttpContext.RequestAborted);
        if (notice is null || !await access.Scope(db.Participations.AsNoTracking(), notice.Date)
            .AnyAsync(p => p.Id == id, HttpContext.RequestAborted)) return NotFound();
        var dayId = await db.Days.AsNoTracking().Where(d =>
                d.Plan.ParticipationId == id && d.Plan.State == "Onaylandı" &&
                d.Date == notice.Date)
            .Select(d => (Guid?)d.Id).FirstOrDefaultAsync(HttpContext.RequestAborted);
        return Ok(new ProgramAbsenceNoticeResponse(notice.Id, id, dayId,
            notice.Date, notice.Message, notice.State, notice.At, notice.By));
    }

    private static ProgramAbsenceNoticeResponse ResponseOf(ProgramAbsenceNoticeResult result) =>
        new(result.NoticeId, result.ParticipationId, result.PlannedDayId,
            result.Date, result.Note, result.State, result.At, result.CreatedBy);
}

public sealed record ProgramAbsenceNoticeRequest(Guid PlanGunuKimligi, string? Not);
public sealed record ProgramAbsenceNoticeResponse(Guid BildirimKimligi,
    Guid KatilimKimligi, Guid? PlanGunuKimligi, DateOnly Tarih,
    string Not, string Durum, DateTime KayitZamani, Guid BildirenKimligi);
