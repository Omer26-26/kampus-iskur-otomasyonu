using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class ProgramTrainingVerificationApiController(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock) : Controller
{
    private bool CanVerify => access.Role == ProgramRoles.Secretary &&
        access.Faculty == TrainingRules.ProgramFaculty;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session)) { context.Result = Unauthorized(); return; }
        if (!CanVerify) { context.Result = StatusCode(403); return; }
        await next();
    }

    [HttpPost("egitim-gunleri/{id:guid}/katilim-dogrulamalari")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Guid id,
        [FromBody] ProgramTrainingVerificationRequest? request)
    {
        if (!CanVerify) return StatusCode(403);
        if (request is null || request.KatilimKimligi == Guid.Empty)
            return BadRequest("Katılım kimliği zorunludur.");
        try
        {
            var result = await new ProgramTrainingVerificationService(db, access, clock).VerifyAsync(
                id, request.KatilimKimligi, request.Not,
                HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            return CreatedAtAction(nameof(Get),
                new { id, verificationId = result.VerificationId }, ToResponse(result));
        }
        catch (TrainingVerificationFailure error)
        {
            return StatusCode(error.StatusCode, new ProblemDetails
            {
                Status = error.StatusCode,
                Title = error.Message
            });
        }
    }

    [HttpGet("egitim-gunleri/{id:guid}/katilim-dogrulamalari/{verificationId:guid}")]
    public async Task<IActionResult> Get(Guid id, Guid verificationId)
    {
        if (!CanVerify) return StatusCode(403);
        var row = await db.TrainingAttendance.AsNoTracking()
            .Where(a => a.Id == verificationId && a.TrainingId == id &&
                a.Training.Faculty == TrainingRules.ProgramFaculty &&
                a.Participation.Student.Faculty == TrainingRules.ProgramFaculty)
            .Select(a => new ProgramTrainingVerificationResponse(a.Id, a.TrainingId,
                a.ParticipationId, a.Training.Date, a.VerifiedAt, a.Note))
            .SingleOrDefaultAsync();
        return row is null ? NotFound() : Ok(row);
    }

    private static ProgramTrainingVerificationResponse ToResponse(TrainingVerificationResult result)
        => new(result.VerificationId, result.TrainingId, result.ParticipationId,
            result.Date, result.VerifiedAt, result.Note);
}

public sealed class ProgramTrainingVerificationRequest
{
    public Guid KatilimKimligi { get; set; }
    public string? Not { get; set; }
}

public sealed record ProgramTrainingVerificationResponse(
    Guid DogrulamaKimligi, Guid EgitimKimligi, Guid KatilimKimligi,
    DateOnly Tarih, DateTimeOffset DogrulandiUTC, string Not);
