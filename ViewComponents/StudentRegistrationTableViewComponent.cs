using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.ViewComponents;

[ViewComponent(Name = "StudentRegistrationTable")]
public sealed class StudentRegistrationTableViewComponent(ProgramDbContext db, ProgramAccess access) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        if (access.Role != ProgramRoles.Secretary || access.Faculty != ProgramRoles.ProgramFaculty)
            return Content("");
        var rows = await db.StudentRegistrationRows.AsNoTracking().Include(row => row.Batch).Include(row => row.Student)
            .Where(row => row.Batch.Faculty == ProgramRoles.ProgramFaculty)
            .OrderByDescending(row => row.Batch.UploadedAt).ThenBy(row => row.SourceRow)
            .Take(20).ToListAsync(ViewContext.HttpContext.RequestAborted);
        var ids = rows.Where(row => row.StudentId != null).Select(row => row.StudentId!.Value)
            .Distinct().ToArray();
        var links = await db.Participations.AsNoTracking().Where(p => ids.Contains(p.StudentId))
            .Select(p => new { p.StudentId, p.Id, p.Start })
            .ToListAsync(ViewContext.HttpContext.RequestAborted);
        var participationIds = links.GroupBy(p => p.StudentId).ToDictionary(group => group.Key,
            group => group.OrderByDescending(p => p.Start).First().Id);
        return View(new StudentRegistrationRecentPage(rows, participationIds));
    }
}
