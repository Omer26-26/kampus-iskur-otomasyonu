using IskurOtomasyonu.Data;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace IskurOtomasyonu.Controllers;

[ApiController]
[Route("api/v1/katilimlar/{id:guid}/birim-atamalari")]
public sealed class ProgramStudentUnitAssignmentApiController(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock) : Controller
{
    public override async Task OnActionExecutionAsync(ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session))
        {
            context.Result = Unauthorized();
            return;
        }
        await next();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Guid id,
        [FromBody] ProgramStudentUnitAssignmentRequest? request)
    {
        if (request is null) return BadRequest("Öğrenci birim ataması bilgileri gereklidir.");
        try
        {
            var result = await new ProgramStudentUnitAssignmentService(db, access, clock)
                .AssignAsync(id, request.BirimKimligi, request.Donem,
                    request.Baslangic, HttpContext.TraceIdentifier,
                    HttpContext.RequestAborted);
            return StatusCode(StatusCodes.Status201Created,
                new ProgramStudentUnitAssignmentResponse(result.AssignmentId,
                    result.ParticipationId, result.UnitId, result.Period,
                    result.From, result.AssignedBy));
        }
        catch (ProgramStudentUnitAssignmentFailure error)
        {
            return StatusCode(error.StatusCode, new ProblemDetails
            { Status = error.StatusCode, Title = error.Message });
        }
    }
}

public sealed record ProgramStudentUnitAssignmentRequest(Guid BirimKimligi,
    string? Donem, DateOnly Baslangic);

public sealed record ProgramStudentUnitAssignmentResponse(Guid AtamaKimligi,
    Guid KatilimKimligi, Guid BirimKimligi, string Donem,
    DateOnly Baslangic, Guid AtayanKimligi);
