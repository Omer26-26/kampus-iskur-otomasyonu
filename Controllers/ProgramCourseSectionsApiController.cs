using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace IskurOtomasyonu.Controllers;

public sealed record ProgramCourseSectionSessionRequest(int HaftaGunu,
    TimeOnly BaslangicSaati, TimeOnly BitisSaati, string? Yer);

public sealed record ProgramCourseSectionCreateRequest(Guid DersKimligi,
    string? Donem, string? SubeKodu, string? OgretimTuru,
    IReadOnlyList<ProgramCourseSectionSessionRequest>? Oturumlar);

public sealed record ProgramCourseSectionCreatedResponse(Guid SubeKimligi,
    Guid DersKimligi, string Donem, string SubeKodu, string OgretimTuru,
    IReadOnlyList<ProgramCourseSectionSessionRequest> Oturumlar);

// GET is implemented by ProgramCourseSelectionApiController so the existing
// student catalog visibility and selection rules stay on one read path.
[ApiController]
[Route("api/v1/ders-subeleri")]
public sealed class ProgramCourseSectionsApiController(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock) : Controller
{
    public override async Task OnActionExecutionAsync(
        ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session))
        { context.Result = Unauthorized(); return; }
        if (access.Faculty != ProgramRoles.ProgramFaculty ||
            access.Role != ProgramRoles.Secretary)
        { context.Result = StatusCode(StatusCodes.Status403Forbidden); return; }
        await next();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([FromBody] ProgramCourseSectionCreateRequest request,
        CancellationToken cancellationToken)
    {
        if (request.DersKimligi == Guid.Empty || string.IsNullOrWhiteSpace(request.Donem) ||
            request.Oturumlar is not { Count: > 0 })
            return Problem(statusCode: StatusCodes.Status400BadRequest,
                title: "Ders, dönem ve en az bir oturum zorunludur.");
        try
        {
            var sessions = request.Oturumlar.Select(x =>
                new ProgramCourseSessionDraft(x.HaftaGunu, x.BaslangicSaati,
                    x.BitisSaati, x.Yer)).ToArray();
            var result = await new ProgramCourseSectionService(db, access, clock)
                .CreateAsync(request.DersKimligi, request.Donem,
                    request.SubeKodu, request.OgretimTuru, sessions,
                    HttpContext.TraceIdentifier, cancellationToken);
            var response = new ProgramCourseSectionCreatedResponse(result.SectionId,
                result.CourseId, result.Term, result.Code, result.EducationCode,
                result.Sessions.Select(x => new ProgramCourseSectionSessionRequest(
                    x.Weekday, x.StartTime, x.EndTime, x.Place)).ToArray());
            return Created("/api/v1/ders-subeleri?donem=" +
                Uri.EscapeDataString(result.Term), response);
        }
        catch (ProgramCourseSectionFailure error)
        {
            return Problem(statusCode: error.StatusCode, title: error.Message);
        }
    }
}
