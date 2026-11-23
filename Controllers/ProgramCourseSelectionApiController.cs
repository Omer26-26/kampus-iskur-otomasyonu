using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

public sealed record CourseSelectionPutRequest(IReadOnlyList<Guid>? SubeKimlikleri);

// The catalog is local, maintained by the faculty secretary. It is not a
// university course-system integration.
[ApiController]
[Route("api/v1")]
public sealed class ProgramCourseSelectionApiController(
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
            access.Role is not (ProgramRoles.Secretary or ProgramRoles.Student))
        { context.Result = StatusCode(StatusCodes.Status403Forbidden); return; }
        await next();
    }

    [HttpGet("ders-subeleri")]
    public async Task<IActionResult> Sections([FromQuery] string? donem,
        CancellationToken cancellationToken, [FromQuery] Guid? bolumKimligi = null)
    {
        if (string.IsNullOrWhiteSpace(donem))
            return BadRequest("Akademik dönem zorunludur.");
        if (bolumKimligi.HasValue && !await db.Departments.AsNoTracking().AnyAsync(d =>
                d.Id == bolumKimligi && d.Faculty == ProgramRoles.ProgramFaculty && d.Active,
                cancellationToken))
            return NotFound();
        try
        {
            var catalog = await new ProgramCourseSelectionService(db, access, clock)
                .CatalogAsync(donem.Trim(), cancellationToken);
            if (access.Role == ProgramRoles.Student && catalog.OwnParticipation is null)
                return NotFound();
            if (bolumKimligi.HasValue && access.Role == ProgramRoles.Student &&
                catalog.OwnParticipation!.Student.DepartmentId != bolumKimligi)
                return NotFound();
            var courses = catalog.Courses.Where(c =>
                !bolumKimligi.HasValue || c.DepartmentId == bolumKimligi).ToDictionary(c => c.Id);
            var sessions = catalog.Sessions.GroupBy(s => s.SectionId)
                .ToDictionary(g => g.Key, g => g.ToArray());
            var selected = catalog.Declarations.Select(d => d.SectionId).ToHashSet();
            return Ok(new
            {
                Donem = donem.Trim(),
                KatilimKimligi = catalog.OwnParticipation?.Id,
                Subeler = catalog.Sections.Where(s => courses.ContainsKey(s.CourseId)).Select(s => new
                {
                    s.Id, s.CourseId, DersKodu = courses[s.CourseId].Code,
                    DersAdi = courses[s.CourseId].Name,
                    BolumKimligi = courses[s.CourseId].DepartmentId,
                    s.Code, s.EducationCode, s.Active,
                    Secili = selected.Contains(s.Id),
                    Oturumlar = sessions.GetValueOrDefault(s.Id)?.Select(x => new
                    { x.Weekday, x.StartTime, x.EndTime, x.Place }) ?? []
                })
            });
        }
        catch (ProgramCourseSelectionFailure error)
        { return StatusCode(error.StatusCode, error.Message); }
    }

    // PUT replaces all active sections in the named term. An empty list
    // withdraws all. Repeating the same list is a no-op and creates no audit.
    [HttpPut("katilimlar/{id:guid}/ders-secimleri/{donem}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Replace(Guid id, string donem,
        [FromBody] CourseSelectionPutRequest request,
        CancellationToken cancellationToken)
    {
        if (request.SubeKimlikleri is null)
            return BadRequest("Şube kimlikleri listesi zorunludur.");
        try
        {
            var result = await new ProgramCourseSelectionService(db, access, clock)
                .ReplaceAsync(id, donem, request.SubeKimlikleri,
                    HttpContext.TraceIdentifier, cancellationToken);
            return Ok(new
            {
                KatilimKimligi = result.ParticipationId, Donem = result.Term,
                SubeKimlikleri = result.SectionIds, Degisti = result.Changed,
                EklenenDersSaati = result.AddedEvents,
                KaldirilanGelecekDersSaati = result.RemovedEvents
            });
        }
        catch (ProgramCourseSelectionFailure error)
        { return StatusCode(error.StatusCode, error.Message); }
    }
}
