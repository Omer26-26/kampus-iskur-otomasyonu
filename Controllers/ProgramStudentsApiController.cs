using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

[ApiController]
[Route("api/v1/ogrenciler")]
public sealed class ProgramStudentsApiController(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock) : Controller
{
    private const int PageSize = 50;
    private const string Faculty = ProgramRoles.ProgramFaculty;
    private bool DateScopedStaff => access.Role is ProgramRoles.UnitResponsible or
        ProgramRoles.ResponsibleStaff;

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
        if (access.Role != ProgramRoles.TechnicalAdmin && access.Faculty != Faculty)
        {
            context.Result = StatusCode(StatusCodes.Status403Forbidden);
            return;
        }
        await next();
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? yil, [FromQuery] int? ay,
        [FromQuery] Guid? bolumKimligi, [FromQuery] Guid? birimKimligi,
        [FromQuery] string? durum = "tum", [FromQuery] int sayfa = 1,
        [FromQuery] bool testKayitlari = false)
    {
        if (!TryMonth(yil, ay, out var monthStart, out var asOf) ||
            sayfa is < 1 or > 1000 || durum is not ("tum" or "aktif" or "pasif" or "gelecek"))
            return BadRequest("Yıl, ay, durum veya sayfa geçersiz.");
        if (bolumKimligi is Guid departmentId &&
            !await db.Departments.AsNoTracking().AnyAsync(d => d.Id == departmentId &&
                d.Faculty == Faculty, HttpContext.RequestAborted))
            return BadRequest("Bölüm filtresi geçersiz.");
        if (birimKimligi is Guid unitId &&
            !await db.Units.AsNoTracking().AnyAsync(u => u.Id == unitId &&
                u.Faculty == Faculty, HttpContext.RequestAborted))
            return BadRequest("Birim filtresi geçersiz.");

        var selected = Participations(monthStart, asOf);
        if (!testKayitlari && access.Role != ProgramRoles.Student)
            selected = selected.Where(p =>
                !SyntheticAccountCatalog.AllSyntheticStudentNumbers.Contains(p.Student.StudentNo) &&
                !p.Student.StudentNo.StartsWith("269901"));
        if (bolumKimligi is Guid filterDepartment)
            selected = selected.Where(p => p.Student.DepartmentId == filterDepartment);
        selected = Status(selected, durum!, asOf);
        var dated = WithDatedUnit(selected, asOf);
        if (birimKimligi is Guid filterUnit)
            dated = dated.Where(p => p.UnitId == filterUnit);
        var count = await dated.CountAsync(HttpContext.RequestAborted);
        var page = await dated.OrderBy(p => p.Participation.Student.Name)
            .ThenBy(p => p.Participation.Student.StudentNo)
            .ThenBy(p => p.Participation.StudentId)
            .Skip((sayfa - 1) * PageSize).Take(PageSize)
            .Select(p => new ProgramStudentQueryRow(
                p.Participation.StudentId, p.Participation.Student.StudentNo,
                p.Participation.Student.Name, p.Participation.Student.DepartmentId,
                p.Participation.Student.Department, p.Participation.Student.Active,
                p.Participation.Id, p.Participation.Start, p.Participation.End,
                p.UnitId))
            .ToListAsync(HttpContext.RequestAborted);
        var units = await UnitNames(page.Select(p => p.UnitId));
        return Ok(new ProgramStudentsPageResponse(monthStart.Year, monthStart.Month,
            asOf, durum!, sayfa, PageSize, count,
            page.Select(p => ToDto(p, units, asOf)).ToArray()));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id,
        [FromQuery] int? yil, [FromQuery] int? ay,
        [FromQuery] bool testKayitlari = false)
    {
        if (!TryMonth(yil, ay, out var monthStart, out var asOf))
            return BadRequest("Yıl veya ay geçersiz.");
        var selected = Participations(monthStart, asOf).Where(p => p.StudentId == id);
        if (!testKayitlari && access.Role != ProgramRoles.Student)
            selected = selected.Where(p =>
                !SyntheticAccountCatalog.AllSyntheticStudentNumbers.Contains(p.Student.StudentNo) &&
                !p.Student.StudentNo.StartsWith("269901"));
        var row = await WithDatedUnit(selected, asOf)
            .Select(p => new ProgramStudentQueryRow(
                p.Participation.StudentId, p.Participation.Student.StudentNo,
                p.Participation.Student.Name, p.Participation.Student.DepartmentId,
                p.Participation.Student.Department, p.Participation.Student.Active,
                p.Participation.Id, p.Participation.Start, p.Participation.End,
                p.UnitId))
            .SingleOrDefaultAsync(HttpContext.RequestAborted);
        if (row is null) return NotFound();
        var units = await UnitNames([row.UnitId]);
        return Ok(ToDto(row, units, asOf));
    }

    private IQueryable<Participation> Participations(DateOnly monthStart,
        DateOnly asOf)
    {
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var source = db.Participations.AsNoTracking().Where(p =>
            p.Student.Faculty == Faculty && p.Start <= monthEnd &&
            (p.End == null || p.End >= monthStart));
        if (DateScopedStaff)
            source = source.Where(p => p.Start <= asOf &&
                (p.End == null || p.End >= asOf));
        var scoped = access.Scope(source, asOf);
        // A student can have several historical participations. Return one row
        // per student: the latest participation intersecting the selected month.
        var latestIds = scoped.GroupBy(p => p.StudentId)
            .Select(g => g.OrderByDescending(p => p.Start)
                .ThenByDescending(p => p.Id).Select(p => p.Id).First());
        return db.Participations.AsNoTracking()
            .Where(p => latestIds.Contains(p.Id));
    }

    private static IQueryable<Participation> Status(IQueryable<Participation> query,
        string status, DateOnly asOf) => status switch
    {
        "aktif" => query.Where(p => p.Student.Active && p.Start <= asOf &&
            (p.End == null || p.End >= asOf)),
        "gelecek" => query.Where(p => p.Student.Active && p.Start > asOf),
        "pasif" => query.Where(p => !p.Student.Active || p.Start <= asOf &&
            p.End != null && p.End < asOf),
        _ => query
    };

    private IQueryable<ProgramStudentDatedUnit> WithDatedUnit(
        IQueryable<Participation> query, DateOnly asOf)
    {
        var currentDay = asOf == ProgramRules.Today(clock.GetUtcNow());
        return query.Select(p => new ProgramStudentDatedUnit
        {
            Participation = p,
            UnitId = db.StudentUnitAssignments.AsNoTracking()
                .Where(a => a.ParticipationId == p.Id && a.Kind == "Actual" &&
                    a.From <= asOf && (a.Until == null || a.Until >= asOf))
                .OrderByDescending(a => a.From).Select(a => (Guid?)a.UnitId)
                .FirstOrDefault() ??
                db.StudentUnitAssignments.AsNoTracking()
                    .Where(a => a.ParticipationId == p.Id && a.Kind == "Initial" &&
                        a.From <= asOf && (a.Until == null || a.Until >= asOf))
                    .OrderByDescending(a => a.From).Select(a => (Guid?)a.UnitId)
                    .FirstOrDefault() ??
                (currentDay ? p.UnitId : null)
        });
    }

    private async Task<Dictionary<Guid, string>> UnitNames(IEnumerable<Guid?> ids)
    {
        var selected = ids.Where(id => id.HasValue).Select(id => id!.Value)
            .Distinct().ToArray();
        return await db.Units.AsNoTracking().Where(u => selected.Contains(u.Id) &&
            u.Faculty == Faculty).ToDictionaryAsync(u => u.Id, u => u.Name,
            HttpContext.RequestAborted);
    }

    private static ProgramStudentResponse ToDto(ProgramStudentQueryRow row,
        IReadOnlyDictionary<Guid, string> unitNames, DateOnly asOf) => new(
        row.StudentId, row.StudentNo, row.Name, row.DepartmentId,
        row.Department, row.ParticipationId, row.Start, row.End,
        row.UnitId, row.UnitId is Guid unitId ? unitNames.GetValueOrDefault(unitId) : null,
        !row.Active || row.End < asOf ? "pasif" : row.Start > asOf ? "gelecek" : "aktif",
        SyntheticAccountCatalog.IsSyntheticStudentNo(row.StudentNo));

    private bool TryMonth(int? year, int? month,
        out DateOnly monthStart, out DateOnly asOf)
    {
        var today = ProgramRules.Today(clock.GetUtcNow());
        monthStart = default;
        asOf = default;
        if (year.HasValue != month.HasValue || year is < 2000 or > 2100 ||
            month is < 1 or > 12) return false;
        monthStart = new DateOnly(year ?? today.Year, month ?? today.Month, 1);
        var last = monthStart.AddMonths(1).AddDays(-1);
        asOf = monthStart.Year == today.Year && monthStart.Month == today.Month
            ? today : last;
        return true;
    }

    private sealed class ProgramStudentDatedUnit
    {
        public Participation Participation { get; init; } = null!;
        public Guid? UnitId { get; init; }
    }

    private sealed record ProgramStudentQueryRow(Guid StudentId, string StudentNo,
        string Name, Guid? DepartmentId, string Department, bool Active,
        Guid ParticipationId, DateOnly Start, DateOnly? End, Guid? UnitId);
}

public sealed record ProgramStudentResponse(Guid OgrenciKimligi, string OgrenciNo,
    string AdSoyad, Guid? BolumKimligi, string Bolum, Guid KatilimKimligi,
    DateOnly Baslangic, DateOnly? Bitis, Guid? BirimKimligi,
    string? Birim, string Durum, bool TestKaydi = false);

public sealed record ProgramStudentsPageResponse(int Yil, int Ay,
    DateOnly GorunumTarihi, string Durum, int Sayfa, int SayfaBoyutu,
    int ToplamKayit, IReadOnlyList<ProgramStudentResponse> Ogrenciler);
