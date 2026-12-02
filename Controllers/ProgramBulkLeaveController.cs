using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

// A secretary-only batch screen. Every write is rechecked in the service under
// one serializable transaction; filters never expand the secretary's scope.
public sealed class ProgramBulkLeaveController(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock) : Controller
{
    public override async Task OnActionExecutionAsync(ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session)) { context.Result = Unauthorized(); return; }
        if (access.Role != ProgramRoles.Secretary || access.Faculty != ProgramRoles.ProgramFaculty)
        { context.Result = StatusCode(403); return; }
        await next();
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? period = null, string? department = null,
        Guid? unitId = null, string status = "active", string? search = null)
    {
        if (!ModelState.IsValid) return BadRequest("Filtre biçimi geçersiz.");
        var today = ProgramRules.Today(clock.GetUtcNow());
        period ??= today.Month >= 9 ? $"{today.Year}-{today.Year + 1}" :
            $"{today.Year - 1}-{today.Year}";
        var form = new ProgramBulkLeaveForm
        {
            Period = period,
            Department = department,
            UnitId = unitId,
            Status = status,
            Search = search
        };
        if (!ValidFilter(form, out var start, out var end))
            return BadRequest("Dönem veya filtre geçersiz.");
        return View(await BuildPageAsync(form, start, end));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Preview(ProgramBulkLeaveForm form)
    {
        if (!ModelState.IsValid || !ValidFilter(form, out var start, out var end))
            return BadRequest("Dönem veya filtre geçersiz.");
        try
        {
            var command = Command(form, start, end);
            var preview = await new ProgramLeaveEntitlementService(db, access, clock)
                .PreviewBulkAsync(command, HttpContext.RequestAborted);
            return View("Index", await BuildPageAsync(form, start, end, preview));
        }
        catch (LeaveEntitlementFailure error)
        {
            Response.StatusCode = error.StatusCode;
            return View("Index", await BuildPageAsync(form, start, end, error: error.Message));
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Apply(ProgramBulkLeaveForm form)
    {
        if (!ModelState.IsValid || !ValidFilter(form, out var start, out var end))
            return BadRequest("Dönem veya filtre geçersiz.");
        try
        {
            var expected = new Dictionary<Guid, decimal>();
            foreach (var row in form.Expected ?? [])
                if (!expected.TryAdd(row.ParticipationId, row.TotalDays))
                    throw new LeaveEntitlementFailure(400,
                        "Önizleme kayıtları tekrar ediyor. İşlemi yeniden önizleyin.");
            var updated = await new ProgramLeaveEntitlementService(db, access, clock)
                .UpdateBulkAsync(Command(form, start, end), expected,
                    HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            var changed = updated.Count(row => row.PreviousTotalDays != row.TotalDays);
            TempData["BulkLeaveSuccess"] =
                $"{changed} öğrencinin izin hakkı güncellendi. İşlem denetim kaydına işlendi.";
            return RedirectToAction(nameof(Index), new
            {
                form.Period, form.Department, form.UnitId, form.Status, form.Search
            });
        }
        catch (LeaveEntitlementFailure error)
        {
            Response.StatusCode = error.StatusCode;
            return View("Index", await BuildPageAsync(form, start, end, error: error.Message));
        }
    }

    private static LeaveEntitlementBulkCommand Command(ProgramBulkLeaveForm form,
        DateOnly start, DateOnly end) => new(form.SelectedIds ?? [], form.Operation ?? "",
        form.Amount ?? -1m, form.Reason ?? "", start, end);

    private static bool ValidFilter(ProgramBulkLeaveForm form, out DateOnly start,
        out DateOnly end)
    {
        start = end = default;
        if (form.Period is null || form.Period.Length != 9 || form.Period[4] != '-' ||
            !int.TryParse(form.Period[..4], out var year) ||
            !int.TryParse(form.Period[5..], out var next) ||
            year is < 2000 or > 2098 || next != year + 1 ||
            form.Status is not ("all" or "active" or "inactive") ||
            form.Department?.Length > 150 || form.Search?.Length > 100)
            return false;
        start = new DateOnly(year, 9, 1);
        end = new DateOnly(next, 8, 31);
        form.Department = string.IsNullOrWhiteSpace(form.Department) ? null : form.Department.Trim();
        form.Search = string.IsNullOrWhiteSpace(form.Search) ? null : form.Search.Trim();
        return true;
    }

    private async Task<ProgramBulkLeavePage> BuildPageAsync(ProgramBulkLeaveForm form,
        DateOnly periodStart, DateOnly periodEnd,
        LeaveEntitlementBulkPreview? preview = null, string? error = null)
    {
        var today = ProgramRules.Today(clock.GetUtcNow());
        var effectiveDate = today < periodStart ? periodStart :
            today > periodEnd ? periodEnd : today;
        var participations = await access.Scope(db.Participations.AsNoTracking()
                .Include(p => p.Student)
                .Where(p => p.Start <= periodEnd &&
                    (p.End == null || p.End >= periodStart)), effectiveDate)
            .OrderBy(p => p.Student.Name)
            .ToListAsync(HttpContext.RequestAborted);
        // Explicit demo accounts are excluded from an official quota batch.
        participations = participations.Where(p =>
            !SyntheticAccountCatalog.AllSyntheticStudentNumbers.Contains(p.Student.StudentNo) &&
            !SyntheticAccountCatalog.IsSyntheticParticipation(p.Id)).ToList();
        var ids = participations.Select(p => p.Id).ToArray();
        var assignments = await db.StudentUnitAssignments.AsNoTracking()
            .Where(a => ids.Contains(a.ParticipationId) && a.From <= effectiveDate &&
                (a.Until == null || a.Until >= effectiveDate))
            .ToListAsync(HttpContext.RequestAborted);
        var unitOptions = await db.Units.AsNoTracking()
            .Where(u => u.Faculty == ProgramRoles.ProgramFaculty)
            .OrderBy(u => u.Name)
            .Select(u => new ProgramBulkLeaveUnit(u.Id, u.Name))
            .ToListAsync(HttpContext.RequestAborted);
        var unitNames = unitOptions.ToDictionary(u => u.Id, u => u.Name);
        var activeLeaves = await db.Leaves.AsNoTracking()
            .Where(l => ids.Contains(l.ParticipationId) && l.Type == "İzin" &&
                (l.State == "Bekliyor" || l.State == "Onaylandı"))
            .ToListAsync(HttpContext.RequestAborted);
        var allocated = activeLeaves.GroupBy(l => l.ParticipationId)
            .ToDictionary(group => group.Key, group => group.Sum(l => l.Days));
        var departments = participations.Select(p => p.Student.Department)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct().OrderBy(name => name).ToArray();

        var rows = participations.Select(p =>
        {
            var dated = assignments.Where(a => a.ParticipationId == p.Id);
            var unitId = dated.Where(a => a.Kind == "Actual")
                    .OrderByDescending(a => a.From).Select(a => (Guid?)a.UnitId).FirstOrDefault()
                ?? dated.Where(a => a.Kind == "Initial")
                    .OrderByDescending(a => a.From).Select(a => (Guid?)a.UnitId).FirstOrDefault()
                ?? p.UnitId;
            var unitName = unitId is Guid id && unitNames.TryGetValue(id, out var name)
                ? name : p.Unit;
            return new ProgramBulkLeaveCandidate(p.Id, p.Student.Name,
                p.Student.StudentNo, p.Student.Department, unitName, unitId,
                p.Student.Active && (p.End is null || p.End >= today) && p.Start <= today,
                ProgramLeaveRules.Entitlement(p), allocated.GetValueOrDefault(p.Id));
        });
        if (form.Department is not null)
            rows = rows.Where(row => row.Department == form.Department);
        if (form.UnitId is Guid selectedUnit)
            rows = rows.Where(row => row.UnitId == selectedUnit);
        if (form.Status == "active") rows = rows.Where(row => row.Active);
        if (form.Status == "inactive") rows = rows.Where(row => !row.Active);
        if (form.Search is not null)
            rows = rows.Where(row => row.StudentName.Contains(form.Search,
                    StringComparison.CurrentCultureIgnoreCase) ||
                row.StudentNo.Contains(form.Search, StringComparison.OrdinalIgnoreCase));

        return new ProgramBulkLeavePage
        {
            Form = form,
            Departments = departments,
            Units = unitOptions,
            Rows = rows.ToArray(),
            Preview = preview,
            Error = error,
            Success = TempData["BulkLeaveSuccess"] as string
        };
    }
}
