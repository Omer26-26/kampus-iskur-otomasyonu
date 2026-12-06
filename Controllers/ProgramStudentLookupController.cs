using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

[Route("ProgramStudentLookup")]
public sealed class ProgramStudentLookupController(ProgramDbContext db, ProgramAccess access) : Controller
{
    [HttpGet("Search")]
    public async Task<IActionResult> Search(string? q, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store, private";
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        var term = q?.Trim();
        if (string.IsNullOrWhiteSpace(term) || term.Length < 2) return Json(Array.Empty<object>());
        if (term.Length > 80) return BadRequest();

        var matches = await access.Scope(db.Participations.AsNoTracking())
            .Where(p => p.Student.StudentNo != HostedDemoAccountCatalog.StudentOneNumber &&
                (p.Student.Name.Contains(term) || p.Student.StudentNo.Contains(term)))
            .OrderBy(p => p.Student.Name).ThenByDescending(p => p.Start)
            .Select(p => new { id = (Guid?)p.Id, studentId = p.StudentId, name = p.Student.Name,
                studentNo = p.Student.StudentNo, department = p.Student.Department, unit = p.Unit })
            .Take(100).ToListAsync(cancellationToken);
        if (access.Manager)
        {
            var unstarted = await db.Students.AsNoTracking()
                .Where(s => s.Faculty == ProgramRoles.ProgramFaculty &&
                    s.StudentNo != HostedDemoAccountCatalog.StudentOneNumber &&
                    (s.Name.Contains(term) || s.StudentNo.Contains(term)) &&
                    !db.Participations.Any(p => p.StudentId == s.Id))
                .OrderBy(s => s.Name)
                .Select(s => new { id = (Guid?)null, studentId = s.Id, name = s.Name,
                    studentNo = s.StudentNo, department = s.Department, unit = "Katılım başlamadı" })
                .Take(100).ToListAsync(cancellationToken);
            matches.AddRange(unstarted);
        }
        return Json(matches.OrderBy(p => p.name).DistinctBy(p => p.studentId).Take(12));
    }

    [HttpGet("Detail")]
    public async Task<IActionResult> Detail(Guid? id, DateOnly? date,
        CancellationToken cancellationToken, Guid? studentId = null)
    {
        Response.Headers.CacheControl = "no-store, private";
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (id == Guid.Empty || studentId == Guid.Empty) return BadRequest();
        if (id is null && studentId is null) return BadRequest();

        var scoped = access.Scope(db.Participations.AsNoTracking().Include(p => p.Student), date);
        var participation = id is Guid participationId
            ? await scoped.SingleOrDefaultAsync(p => p.Id == participationId, cancellationToken)
            : await scoped.Where(p => p.StudentId == studentId)
                .OrderByDescending(p => p.Start).FirstOrDefaultAsync(cancellationToken);
        if (participation is null && id is null && studentId is Guid profileId && access.Manager)
        {
            var profile = await db.Students.AsNoTracking()
                .Where(s => s.Id == profileId && s.Faculty == ProgramRoles.ProgramFaculty &&
                    !db.Participations.Any(p => p.StudentId == s.Id))
                .Select(s => new StudentProfileQuickDetail(s.Id, s.Name, s.StudentNo,
                    s.Faculty, s.Department, s.Active))
                .SingleOrDefaultAsync(cancellationToken);
            return profile is null ? NotFound() : PartialView("_UnstartedDetail", profile);
        }
        if (participation is null) return NotFound();

        var asOf = date ?? ProgramRules.Today(TimeProvider.System.GetUtcNow());
        var latestPlan = await db.Plans.AsNoTracking()
            .Where(p => p.ParticipationId == participation.Id &&
                (p.Year < asOf.Year || p.Year == asOf.Year && p.Month <= asOf.Month))
            .OrderByDescending(p => p.Year).ThenByDescending(p => p.Month)
            .Select(p => p.State)
            .FirstOrDefaultAsync(cancellationToken);
        var openTasks = await db.Tasks.AsNoTracking()
            .CountAsync(t => t.ParticipationId == participation.Id && !t.Completed,
                cancellationToken);
        var assignment = await db.StudentUnitAssignments.AsNoTracking()
            .Where(a => a.ParticipationId == participation.Id && a.From <= asOf &&
                (a.Until == null || a.Until >= asOf))
            .OrderByDescending(a => a.Kind == "Actual").ThenByDescending(a => a.From)
            .Select(a => a.Unit.Name)
            .FirstOrDefaultAsync(cancellationToken);
        var result = new StudentQuickDetail(participation.Id, participation.StudentId,
            participation.Student.Name, participation.Student.StudentNo, participation.Student.Faculty,
            participation.Student.Department, assignment ?? participation.Unit, participation.Start, participation.End,
            participation.Student.Active, latestPlan, openTasks);
        ViewData["WorkspaceRole"] = access.Role;
        return PartialView("_Detail", result);
    }
}
