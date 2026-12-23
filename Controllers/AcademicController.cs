using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AcademicController(ProgramDbContext db, ApplicationDbContext accounts,
    ProgramAccess access, TimeProvider clock) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (!ProgramRoles.IsAcademicRole(access.Role)) return StatusCode(403);

        var departmentId = access.AcademicDepartmentId;
        var leadership = new List<AcademicPerson>();
        var roster = new List<AcademicPerson>();
        var courseCount = 0;
        var participantCount = 0;
        var cancellation = HttpContext.RequestAborted;
        if (departmentId is Guid id)
        {
            var assignments = await db.DepartmentLeadership.AsNoTracking().Where(a => a.DepartmentId == id)
                .ToDictionaryAsync(a => a.StaffId, a => a.Role, cancellation);
            var lecturers = Lecturers(access.Department);
            var isLeader = ProgramRoles.IsDepartmentLeadershipRole(access.Role);
            if (!isLeader)
            {
                var leadershipIds = assignments.Keys.ToArray();
                lecturers = lecturers.Where(s => leadershipIds.Contains(s.Id));
            }
            var staff = await lecturers.OrderBy(s => s.FullName)
                .Select(s => new { s.Id, s.FullName }).ToListAsync(cancellation);
            roster = staff.Select(s => new AcademicPerson(s.Id, s.FullName,
                assignments.GetValueOrDefault(s.Id, ProgramRoles.AcademicStaff))).ToList();
            leadership = roster.Where(s => ProgramRoles.IsDepartmentLeadershipRole(s.Role))
                .OrderBy(s => s.Role != ProgramRoles.DepartmentHead).ThenBy(s => s.Name).ToList();
            if (isLeader)
            {
                var today = ProgramRules.Today(clock.GetUtcNow());
                courseCount = await db.Courses.CountAsync(c => c.Active && c.DepartmentId == id &&
                    c.Faculty == ProgramRoles.ProgramFaculty && c.StartsOn <= today && c.EndsOn >= today, cancellation);
                participantCount = await db.Participations.Where(p => p.Student.Active &&
                    p.Student.Faculty == ProgramRoles.ProgramFaculty &&
                    (p.Student.DepartmentId == id || p.Student.DepartmentId == null && p.Student.Department == access.Department) &&
                    p.Start <= today && (p.End == null || p.End >= today) && !p.IsReserve)
                    .Select(p => p.StudentId).Distinct().CountAsync(cancellation);
            }
            else roster.Clear();
        }

        return View(new AcademicRolePage
        {
            Role = access.Role, FullName = HttpContext.Session.GetString("StaffFullName") ?? "",
            AvailableRoles = access.AvailableAcademicRoles, Department = access.Department,
            DepartmentId = departmentId, Leadership = leadership, FacultyStaff = roster,
            CourseCount = courseCount, ActiveParticipantCount = participantCount
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SwitchRole(string? role)
    {
        if (!await access.SwitchAcademicRoleAsync(HttpContext.Session, role)) return StatusCode(403);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Manage(Guid? departmentId)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (!access.Manager) return StatusCode(403);
        if (!ModelState.IsValid) return BadRequest();
        var cancellation = HttpContext.RequestAborted;
        var departments = await db.Departments.AsNoTracking().Where(d => d.Active &&
            d.Faculty == ProgramRoles.ProgramFaculty).OrderBy(d => d.Name).ToListAsync(cancellation);
        var selected = departmentId is Guid id
            ? departments.SingleOrDefault(d => d.Id == id)
            : departments.FirstOrDefault();
        if (departmentId.HasValue && selected is null) return NotFound();
        if (selected is null) return View(new AcademicManagementPage { Departments = departments });

        var assignments = await db.DepartmentLeadership.AsNoTracking()
            .Where(a => a.DepartmentId == selected.Id).ToListAsync(cancellation);
        var lecturers = await Lecturers(selected.Name).OrderBy(s => s.FullName)
            .Select(s => new AcademicPerson(s.Id, s.FullName, ProgramRoles.AcademicStaff)).ToListAsync(cancellation);
        return View(new AcademicManagementPage
        {
            Departments = departments, SelectedDepartment = selected, Lecturers = lecturers,
            HeadId = assignments.SingleOrDefault(a => a.Role == ProgramRoles.DepartmentHead)?.StaffId,
            DeputyIds = assignments.Where(a => a.Role == ProgramRoles.DepartmentDeputy).Select(a => a.StaffId).ToArray(),
            Revision = Revision(selected.Id, assignments)
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveLeadership(Guid departmentId, Guid? headId, Guid[]? deputyIds, string? revision)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (!access.Manager) return StatusCode(403);
        deputyIds ??= [];
        if (!ModelState.IsValid || departmentId == Guid.Empty || headId == Guid.Empty ||
            deputyIds.Any(id => id == Guid.Empty || id == headId) || deputyIds.Distinct().Count() != deputyIds.Length)
            return InvalidLeadership(departmentId, "Başkan ve yardımcıları için birbirinden farklı öğretim elemanları seçin.");

        var requested = deputyIds.ToDictionary(id => id, _ => ProgramRoles.DepartmentDeputy);
        if (headId is Guid head) requested.Add(head, ProgramRoles.DepartmentHead);
        var cancellation = HttpContext.RequestAborted;
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellation);
            var department = await db.Departments.AsNoTracking().SingleOrDefaultAsync(d => d.Id == departmentId &&
                d.Active && d.Faculty == ProgramRoles.ProgramFaculty, cancellation);
            if (department is null) return NotFound();

            var current = await db.DepartmentLeadership.Where(a => a.DepartmentId == departmentId).ToListAsync(cancellation);
            if (revision != Revision(departmentId, current))
                return InvalidLeadership(departmentId, "Bölüm yönetimi değişti. Güncel listeyi kontrol edip tekrar kaydedin.");
            var requestedIds = requested.Keys.ToArray();
            var eligible = await Lecturers(department.Name).CountAsync(s => requestedIds.Contains(s.Id), cancellation);
            if (eligible != requested.Count)
                return InvalidLeadership(departmentId, "Başkan ve yardımcıları bu bölümün aktif öğretim elemanları arasından seçin.");

            var removed = current.Where(a => !requested.TryGetValue(a.StaffId, out var role) || role != a.Role).ToList();
            var existing = current.ToDictionary(a => a.StaffId, a => a.Role);
            var added = requested.Where(r => !existing.TryGetValue(r.Key, out var role) || role != r.Value).ToList();
            if (removed.Count > 0 || added.Count > 0)
            {
                // Free the unique chair slot before inserting its replacement.
                db.DepartmentLeadership.RemoveRange(removed);
                await db.SaveChangesAsync(cancellation);
                db.DepartmentLeadership.AddRange(added.Select(r => new ProgramDepartmentLeadership
                {
                    DepartmentId = departmentId, StaffId = r.Key, Role = r.Value
                }));
                db.Audits.Add(new ProgramAudit
                {
                    At = clock.GetUtcNow().UtcDateTime, Actor = access.ActorId.ToString(),
                    Faculty = ProgramRoles.ProgramFaculty, RequestId = HttpContext.TraceIdentifier,
                    Action = "Bölüm yönetimi güncellendi", Record = departmentId.ToString(),
                    Detail = JsonSerializer.Serialize(new { Previous = existing, Current = requested })
                });
                await db.SaveChangesAsync(cancellation);
            }
            await transaction.CommitAsync(cancellation);
            TempData["AcademicMessage"] = "Bölüm başkanı ve yardımcıları kaydedildi.";
            return RedirectToAction(nameof(Manage), new { departmentId });
        }
        catch (DbUpdateException)
        {
            return InvalidLeadership(departmentId, "Bölüm yönetimi kaydedilemedi. Güncel listeyi kontrol edip tekrar kaydedin.");
        }
        catch (SqlException error) when (error.Number is 1205 or 2601 or 2627)
        {
            return InvalidLeadership(departmentId, "Aynı bölüm güncelleniyor. Güncel listeyi kontrol edip tekrar kaydedin.");
        }
    }

    private IQueryable<SqlStaffEntity> Lecturers(string department) => accounts.Staff.AsNoTracking()
        .Where(s => s.IsActive && s.Faculty == ProgramRoles.ProgramFaculty &&
            s.Role == ProgramRoles.AcademicStaff && s.Department == department);

    private IActionResult InvalidLeadership(Guid departmentId, string message)
    {
        TempData["AcademicError"] = message;
        return RedirectToAction(nameof(Manage), new { departmentId });
    }

    private static string Revision(Guid departmentId, IEnumerable<ProgramDepartmentLeadership> assignments)
    {
        var state = departmentId + "|" + string.Join("|", assignments.OrderBy(a => a.StaffId)
            .Select(a => $"{a.StaffId}:{a.Role}"));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(state)));
    }
}
