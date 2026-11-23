using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class ProgramTrainingAnnouncementApiController(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock) : Controller
{
    private bool CanManage => access.Role == ProgramRoles.Secretary &&
        access.Faculty == TrainingRules.ProgramFaculty;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session)) { context.Result = Unauthorized(); return; }
        if (!CanManage) { context.Result = StatusCode(403); return; }
        await next();
    }

    [HttpPost("egitim-gunleri")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([FromBody] ProgramTrainingAnnouncementRequest? request)
    {
        if (!CanManage) return StatusCode(403);
        if (request is null) return BadRequest("Eğitim bilgileri zorunludur.");
        try
        {
            var training = await new ProgramTrainingAnnouncementService(db, access, clock).CreateAsync(
                request.Tarih ?? default, request.Baslik, request.Duyuru,
                HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            return CreatedAtAction(nameof(Get), new { id = training.Id },
                ToResponse(training));
        }
        catch (TrainingAnnouncementFailure error)
        {
            return StatusCode(error.StatusCode, new ProblemDetails
            {
                Status = error.StatusCode,
                Title = error.Message
            });
        }
    }

    [HttpGet("egitim-gunleri/{id:guid}")]
    public async Task<IActionResult> Get(Guid id)
    {
        if (!CanManage) return StatusCode(403);
        var training = await db.Trainings.AsNoTracking().SingleOrDefaultAsync(t =>
            t.Id == id && t.Faculty == TrainingRules.ProgramFaculty);
        return training is null ? NotFound() : Ok(ToResponse(training));
    }

    private static ProgramTrainingAnnouncementResponse ToResponse(ProgramTraining training)
        => new(training.Id, training.Date, training.Title, training.Announcement);
}

public sealed class ProgramTrainingAnnouncementRequest
{
    public DateOnly? Tarih { get; set; }
    public string? Baslik { get; set; }
    public string? Duyuru { get; set; }
}

public sealed record ProgramTrainingAnnouncementResponse(
    Guid EgitimKimligi, DateOnly Tarih, string Baslik, string Duyuru);
