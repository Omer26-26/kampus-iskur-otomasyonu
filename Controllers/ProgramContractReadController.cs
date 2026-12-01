using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

// These resources expose a versioned read contract without changing the existing
// MVC workflows. Reports always read an immutable, locked monthly snapshot.
[ApiController]
[Route("api/v1")]
public sealed class ProgramContractReadController(
    ProgramDbContext db, ApplicationDbContext accounts,
    ProgramAccess access, TimeProvider clock) : Controller
{
    private const string Faculty = ProgramRoles.ProgramFaculty;
    private bool CanRead => access.Faculty == Faculty && (access.Role is
        ProgramRoles.Secretary or ProgramRoles.UnitResponsible or
        ProgramRoles.ResponsibleStaff or ProgramRoles.Student);
    private bool CanReadReports => access.Faculty == Faculty && access.Role == ProgramRoles.Secretary;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session)) { context.Result = Unauthorized(); return; }
        if (!CanRead) { context.Result = StatusCode(StatusCodes.Status403Forbidden); return; }
        await next();
    }

    [HttpGet("birimler/{id:guid}/agac")]
    public async Task<IActionResult> UnitTree(Guid id, [FromQuery] DateOnly? tarih = null)
    {
        if (!CanRead) return StatusCode(StatusCodes.Status403Forbidden);
        var date = tarih ?? ProgramRules.Today(clock.GetUtcNow());
        if (date.Year is < 2000 or > 2100) return BadRequest("Tarih aralığı geçersiz.");
        var currentDate = date == ProgramRules.Today(clock.GetUtcNow());
        var units = await db.Units.AsNoTracking().Where(u => u.Faculty == Faculty).ToListAsync();
        var root = units.SingleOrDefault(u => u.Id == id);
        if (root is null) return NotFound();
        var datedUnits = currentDate ? null : await DatedUnitEvidence(date);
        var allowed = await AllowedUnits(date, units, datedUnits);
        if (!allowed.Contains(id)) return NotFound();
        if (root.ParentUnitId.HasValue && datedUnits is not null && !datedUnits.Contains(id))
            return NotFound();
        var children = units.Where(u => u.ParentUnitId.HasValue)
            .GroupBy(u => u.ParentUnitId!.Value)
            .ToDictionary(g => g.Key, g => g.OrderBy(u => u.Name).ToArray());

        ProgramApiUnitTree Build(ProgramWorkUnit unit, HashSet<Guid> path)
        {
            path.Add(unit.Id);
            var descendants = children.GetValueOrDefault(unit.Id) ?? [];
            var visible = descendants.Where(child => allowed.Contains(child.Id) &&
                (datedUnits is null || datedUnits.Contains(child.Id)) && !path.Contains(child.Id))
                .Select(child => Build(child, new HashSet<Guid>(path))).ToArray();
            return new ProgramApiUnitTree(unit.Id, unit.Name, unit.Code,
                unit.ParentUnitId is Guid parentId && allowed.Contains(parentId) ? parentId : null,
                unit.Active, unit.LocationType, unit.AttendanceMethod, visible);
        }
        return Ok(Build(root, []));
    }

    private async Task<HashSet<Guid>> DatedUnitEvidence(DateOnly date)
    {
        // Units have no creation date. An assignment effective by the requested date is
        // the available evidence that a child already existed; an ended assignment
        // still establishes its earlier existence.
        var staffUnits = await db.UnitStaffAssignments.AsNoTracking()
            .Where(a => a.From <= date && a.Unit.Faculty == Faculty)
            .Select(a => a.UnitId).Distinct().ToArrayAsync();
        var studentUnits = await db.StudentUnitAssignments.AsNoTracking()
            .Where(a => a.From <= date && a.Unit.Faculty == Faculty)
            .Select(a => a.UnitId).Distinct().ToArrayAsync();
        return staffUnits.Concat(studentUnits).ToHashSet();
    }

    private async Task<HashSet<Guid>> AllowedUnits(DateOnly date,
        IReadOnlyList<ProgramWorkUnit> units, HashSet<Guid>? datedUnits)
    {
        if (access.Role == ProgramRoles.Secretary) return units.Select(u => u.Id).ToHashSet();
        var start = date.Month >= 9 ? date.Year : date.Year - 1;
        var period = $"{start}-{start + 1}";
        if (access.Role == ProgramRoles.UnitResponsible)
        {
            var assigned = await db.UnitStaffAssignments.AsNoTracking()
                .Where(a => a.StaffId == access.ActorId && a.Role == ProgramRoles.UnitResponsible &&
                            a.Period == period && a.From <= date && (a.Until == null || a.Until >= date))
                .Select(a => a.UnitId).ToArrayAsync();
            var allowed = assigned.Where(id => units.Any(u => u.Id == id)).ToHashSet();
            // Only today's tree may expand to children without historical evidence.
            for (var previous = -1; previous != allowed.Count;)
            {
                previous = allowed.Count;
                foreach (var child in units.Where(u => u.ParentUnitId.HasValue &&
                             allowed.Contains(u.ParentUnitId.Value) &&
                             (datedUnits is null || datedUnits.Contains(u.Id)))) allowed.Add(child.Id);
            }
            return allowed;
        }
        if (access.Role == ProgramRoles.ResponsibleStaff)
        {
            var assigned = await db.UnitStaffAssignments.AsNoTracking()
                .Where(a => a.StaffId == access.ActorId && a.Role == ProgramRoles.ResponsibleStaff &&
                            a.Period == period && a.From <= date && (a.Until == null || a.Until >= date))
                .Select(a => a.UnitId).ToArrayAsync();
            var allowed = assigned.Where(id => units.Any(u => u.Id == id)).ToHashSet();
            var ownParticipations = await db.StudentStaffAssignments.AsNoTracking()
                .Where(a => a.StaffId == access.ActorId && a.From <= date &&
                            (a.Until == null || a.Until >= date) &&
                            a.Participation.Student.Faculty == Faculty && a.Participation.Start <= date &&
                            (a.Participation.End == null || a.Participation.End >= date))
                .Select(a => a.ParticipationId).ToArrayAsync();
            allowed.UnionWith(await DatedStudentUnits(ownParticipations, date));
            return allowed;
        }
        if (access.ProgramStudentId is not Guid studentId) return [];
        var participations = await db.Participations.AsNoTracking()
            .Where(p => p.StudentId == studentId && p.Student.Faculty == Faculty &&
                        p.Start <= date && (p.End == null || p.End >= date))
            .Select(p => new { p.Id, p.UnitId }).ToListAsync();
        var own = await DatedStudentUnits(participations.Select(p => p.Id).ToArray(), date);
        if (date == ProgramRules.Today(clock.GetUtcNow()) && own.Count == 0)
            own.UnionWith(participations.Where(p => p.UnitId.HasValue).Select(p => p.UnitId!.Value));
        own.IntersectWith(units.Select(u => u.Id));
        return own;
    }

    private async Task<HashSet<Guid>> DatedStudentUnits(Guid[] participationIds, DateOnly date)
    {
        if (participationIds.Length == 0) return [];
        var assignments = await db.StudentUnitAssignments.AsNoTracking()
            .Where(a => participationIds.Contains(a.ParticipationId) && a.From <= date &&
                        (a.Until == null || a.Until >= date))
            .Select(a => new { a.ParticipationId, a.UnitId, a.Kind }).ToListAsync();
        return assignments.GroupBy(a => a.ParticipationId)
            .SelectMany(group => group.Any(a => a.Kind == "Actual")
                ? group.Where(a => a.Kind == "Actual")
                : group.Where(a => a.Kind == "Initial"))
            .Select(a => a.UnitId).ToHashSet();
    }

    [HttpGet("puantaj-surumleri")]
    public async Task<IActionResult> CloseVersions([FromQuery] int? yil = null, [FromQuery] int? ay = null)
    {
        if (!CanReadReports) return StatusCode(StatusCodes.Status403Forbidden);
        if ((yil.HasValue != ay.HasValue) || yil is < 2000 or > 2100 || ay is < 1 or > 12)
            return BadRequest("Yıl ve ay birlikte, geçerli biçimde verilmelidir.");
        var query = db.MonthlyCloses.AsNoTracking().Where(c => c.Faculty == Faculty && c.State == "Locked");
        if (yil.HasValue) query = query.Where(c => c.Year == yil && c.Month == ay);
        var versions = await query.OrderByDescending(c => c.Year).ThenByDescending(c => c.Month)
            .ThenByDescending(c => c.Version).Take(100)
            .Select(c => new ProgramApiCloseVersion(c.Id, c.Year, c.Month, c.Version,
                c.PreviousVersionId, c.LockedAt, c.Reason, c.SourceSha256,
                c.Rows.Count(r => !SyntheticAccountCatalog.AllSyntheticStudentNumbers.Contains(r.StudentNo)
                    && !r.StudentNo.StartsWith("269901"))))
            .ToArrayAsync();
        return Ok(versions);
    }

    [HttpGet("raporlar/puantaj")]
    public async Task<IActionResult> Payroll([FromQuery] int yil, [FromQuery] int ay,
        [FromQuery] string bicim = "json", [FromQuery] Guid? surumKimligi = null,
        [FromQuery] Guid? bolumKimligi = null, [FromQuery] Guid? birimKimligi = null,
        [FromQuery] Guid? ogrenciKimligi = null, [FromQuery] int sayfa = 1,
        [FromQuery] int sayfaBoyutu = 100)
    {
        if (string.Equals(bicim, "csv", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(bicim, "xlsx", StringComparison.OrdinalIgnoreCase))
        {
            if (!CanReadReports) return StatusCode(StatusCodes.Status403Forbidden);
            if (yil is < 2000 or > 2100 || ay is < 1 or > 12)
                return BadRequest("Yıl veya ay geçersiz.");
            var filterQuery = Request.Query.Keys.Any(key =>
                key.Equals("bolumKimligi", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("birimKimligi", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("ogrenciKimligi", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("sayfa", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("sayfaBoyutu", StringComparison.OrdinalIgnoreCase));
            if (filterQuery || bolumKimligi.HasValue || birimKimligi.HasValue ||
                ogrenciKimligi.HasValue || sayfa != 1 || sayfaBoyutu != 100)
                return BadRequest("Dosya çıktısı tam kilitli ayı içerir. Filtre veya sayfalama olmadan isteyin.");
            var query = db.MonthlyCloses.AsNoTracking().Where(c => c.Faculty == Faculty &&
                c.State == "Locked" && c.Year == yil && c.Month == ay);
            if (surumKimligi.HasValue) query = query.Where(c => c.Id == surumKimligi.Value);
            var closeId = await query.OrderByDescending(c => c.Version)
                .Select(c => (Guid?)c.Id).FirstOrDefaultAsync();
            if (!closeId.HasValue) return NotFound();
            var output = await new ProgramAccountingService(db, accounts, clock)
                .CsvAsync(closeId.Value, HttpContext.RequestAborted);
            if (output is null) return NotFound();
            var exportClose = output.Value.Close;
            var isExcel = string.Equals(bicim, "xlsx", StringComparison.OrdinalIgnoreCase);
            var content = isExcel ? ProgramAccountingWorkbook.Build(exportClose) : output.Value.Csv;
            db.Audits.Add(new ProgramAudit
            {
                At = clock.GetUtcNow().UtcDateTime, Actor = access.ActorId.ToString(),
                Faculty = Faculty, RequestId = HttpContext.TraceIdentifier,
                Action = isExcel ? "API puantaj Excel indirme" : "API puantaj CSV indirme",
                Record = exportClose.Id.ToString(),
                Detail = JsonSerializer.Serialize(new
                {
                    exportClose.Year, exportClose.Month, exportClose.Version,
                    Bicim = isExcel ? "xlsx" : "csv", RowCount = exportClose.Rows.Count
                })
            });
            await db.SaveChangesAsync(HttpContext.RequestAborted);
            return File(content,
                isExcel ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
                    : "text/csv; charset=utf-8",
                $"iskur-puantaj-{exportClose.Year}-{exportClose.Month:00}-v{exportClose.Version}.{(isExcel ? "xlsx" : "csv")}");
        }
        var selected = await SelectReport(yil, ay, bicim, surumKimligi, bolumKimligi,
            birimKimligi, ogrenciKimligi, sayfa, sayfaBoyutu);
        if (selected.Error is not null) return selected.Error;
        var (close, rows, total) = selected.Value!.Value;
        var ids = rows.Select(r => r.ParticipationId).ToArray();
        var students = await db.Participations.AsNoTracking().Where(p => ids.Contains(p.Id) &&
                p.Student.Faculty == Faculty)
            .Select(p => new { p.Id, p.StudentId }).ToDictionaryAsync(p => p.Id, p => p.StudentId);
        return Ok(new ProgramApiPayrollReport(close.Year, close.Month, close.Id, close.Version,
            close.LockedAt, total, sayfa, sayfaBoyutu,
            rows.Select(row => new ProgramApiPayrollRow(
                students.TryGetValue(row.ParticipationId, out var studentId) ? studentId : (Guid?)null,
                row.ParticipationId,
                row.StudentNo, row.StudentName, MaskTc(row.TcNo), row.AcademicDepartment,
                row.ActualUnitNames, row.ResponsibleNames, MaskIban(row.Iban),
                row.IbanVerificationStatus, row.ControlState,
                row.Days.OrderBy(d => d.Date).Select(day => new ProgramApiPayrollDay(day.Date,
                    day.WorkCode, day.ActualMinutes, day.TrainingVerified, day.TrainingExcuse,
                    day.ActualUnitName)).ToArray())).ToArray()));
    }

    [HttpGet("raporlar/icmal")]
    public async Task<IActionResult> Summary([FromQuery] int yil, [FromQuery] int ay,
        [FromQuery] string bicim = "json", [FromQuery] Guid? surumKimligi = null,
        [FromQuery] Guid? bolumKimligi = null, [FromQuery] Guid? birimKimligi = null,
        [FromQuery] Guid? ogrenciKimligi = null, [FromQuery] int sayfa = 1,
        [FromQuery] int sayfaBoyutu = 100)
    {
        if (string.Equals(bicim, "csv", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(bicim, "xlsx", StringComparison.OrdinalIgnoreCase))
        {
            if (!CanReadReports) return StatusCode(StatusCodes.Status403Forbidden);
            if (yil is < 2000 or > 2100 || ay is < 1 or > 12)
                return BadRequest("Yıl veya ay geçersiz.");
            var hasExplicitFilter = Request.Query.Keys.Any(key =>
                key.Equals("bolumKimligi", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("birimKimligi", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("ogrenciKimligi", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("sayfa", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("sayfaBoyutu", StringComparison.OrdinalIgnoreCase));
            if (hasExplicitFilter || bolumKimligi.HasValue || birimKimligi.HasValue ||
                ogrenciKimligi.HasValue || sayfa != 1 || sayfaBoyutu != 100)
                return BadRequest(
                    "Dosya çıktısı tam kilitli ayı içerir. Filtre veya sayfalama olmadan isteyin.");
            var query = db.MonthlyCloses.AsNoTracking().Where(c =>
                c.Faculty == Faculty && c.State == "Locked" &&
                c.Year == yil && c.Month == ay);
            if (surumKimligi.HasValue)
                query = query.Where(c => c.Id == surumKimligi.Value);
            var exportClose = await query.OrderByDescending(c => c.Version)
                .Include(c => c.Rows).ThenInclude(r => r.Days)
                .FirstOrDefaultAsync(HttpContext.RequestAborted);
            if (exportClose is null) return NotFound();
            exportClose.Rows = exportClose.Rows.Where(row =>
                !SyntheticAccountCatalog.IsSyntheticStudentNo(row.StudentNo)).ToList();
            var isExcel = string.Equals(bicim, "xlsx", StringComparison.OrdinalIgnoreCase);
            var content = isExcel
                ? ProgramAccountingSummaryExport.BuildXlsx(exportClose)
                : ProgramAccountingSummaryExport.BuildCsv(exportClose);
            db.Audits.Add(new ProgramAudit
            {
                At = clock.GetUtcNow().UtcDateTime,
                Actor = access.ActorId.ToString(), Faculty = Faculty,
                RequestId = HttpContext.TraceIdentifier,
                Action = isExcel ? "API icmal Excel indirme" : "API icmal CSV indirme",
                Record = exportClose.Id.ToString(),
                Detail = JsonSerializer.Serialize(new
                {
                    exportClose.Year, exportClose.Month, exportClose.Version,
                    Bicim = isExcel ? "xlsx" : "csv",
                    RowCount = exportClose.Rows.Count, Scope = "Tam kilitli ay"
                })
            });
            await db.SaveChangesAsync(HttpContext.RequestAborted);
            return File(content,
                isExcel
                    ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
                    : "text/csv; charset=utf-8",
                $"iskur-icmal-{exportClose.Year}-{exportClose.Month:00}-v{exportClose.Version}.{(isExcel ? "xlsx" : "csv")}");
        }
        var selected = await SelectReport(yil, ay, bicim, surumKimligi, bolumKimligi,
            birimKimligi, ogrenciKimligi, sayfa, sayfaBoyutu);
        if (selected.Error is not null) return selected.Error;
        var (close, rows, total) = selected.Value!.Value;
        return Ok(new ProgramApiSummaryReport(close.Year, close.Month, close.Id, close.Version,
            close.LockedAt, total, sayfa, sayfaBoyutu,
            rows.Select(row => new ProgramApiSummaryRow(row.ParticipationId,
                row.StudentNo, row.StudentName, MaskTc(row.TcNo), row.AcademicDepartment,
                row.ActualUnitNames, row.Days.Count(d => !string.IsNullOrEmpty(d.WorkCode)),
                row.VerifiedWorkDates, row.LeaveDates, row.AbsentDates,
                row.VerifiedTrainingDates, row.TrainingExcuseDates, row.VerifiedWorkMinutes,
                MaskIban(row.Iban), row.IbanVerificationStatus, row.Amount,
                row.PaymentReady, row.ControlState)).ToArray()));
    }

    private async Task<(IActionResult? Error,
        (ProgramMonthlyClose Close, ProgramMonthlyCloseRow[] Rows, int Total)? Value)> SelectReport(
        int year, int month, string? format, Guid? versionId, Guid? departmentId,
        Guid? unitId, Guid? studentId, int page, int pageSize)
    {
        if (!CanReadReports) return (StatusCode(StatusCodes.Status403Forbidden), null);
        if (year is < 2000 or > 2100 || month is < 1 or > 12 || page is < 1 or > 100000 ||
            pageSize is < 1 or > 200) return (BadRequest("Yıl, ay veya sayfalama geçersiz."), null);
        if (!string.Equals(format, "json", StringComparison.OrdinalIgnoreCase))
            return (StatusCode(StatusCodes.Status415UnsupportedMediaType,
                "Bu rapor biçimi desteklenmiyor."), null);
        var query = db.MonthlyCloses.AsNoTracking()
            .Where(c => c.Faculty == Faculty && c.State == "Locked" && c.Year == year && c.Month == month);
        if (versionId.HasValue) query = query.Where(c => c.Id == versionId.Value);
        var close = await query.OrderByDescending(c => c.Version)
            .Include(c => c.Rows).ThenInclude(r => r.Days).FirstOrDefaultAsync();
        if (close is null) return (NotFound(), null);

        // Older locked snapshots may predate the synthetic-account exclusion.
        IEnumerable<ProgramMonthlyCloseRow> rows = close.Rows.Where(row =>
            !SyntheticAccountCatalog.IsSyntheticStudentNo(row.StudentNo));
        if (departmentId.HasValue)
        {
            var department = await db.Departments.AsNoTracking()
                .Where(d => d.Id == departmentId && d.Faculty == Faculty)
                .Select(d => d.Name).SingleOrDefaultAsync();
            if (department is null) return (NotFound(), null);
            rows = rows.Where(row => string.Equals(row.AcademicDepartment, department,
                StringComparison.OrdinalIgnoreCase));
        }
        if (unitId.HasValue)
        {
            var unit = await db.Units.AsNoTracking().Where(u => u.Id == unitId && u.Faculty == Faculty)
                .Select(u => u.Name).SingleOrDefaultAsync();
            if (unit is null) return (NotFound(), null);
            rows = rows.Where(row => row.Days.Any(day =>
                string.Equals(day.ActualUnitName, unit, StringComparison.OrdinalIgnoreCase)));
        }
        if (studentId.HasValue)
        {
            var participationIds = await db.Participations.AsNoTracking()
                .Where(p => p.StudentId == studentId && p.Student.Faculty == Faculty)
                .Select(p => p.Id).ToArrayAsync();
            if (participationIds.Length == 0) return (NotFound(), null);
            rows = rows.Where(row => participationIds.Contains(row.ParticipationId));
        }
        var ordered = rows.OrderBy(row => row.StudentNo, StringComparer.Ordinal).ToArray();
        var offset = (long)(page - 1) * pageSize;
        return (null, (close, ordered.Skip((int)Math.Min(offset, ordered.Length)).Take(pageSize).ToArray(),
            ordered.Length));
    }

    private static string MaskTc(string value) => value.Length < 2 ? "" :
        new string('*', value.Length - 2) + value[^2..];

    private static string MaskIban(string value) => value.Length < 6 ? "" :
        value[..2] + new string('*', value.Length - 6) + value[^4..];
}

public sealed record ProgramApiUnitTree(Guid BirimKimligi, string Ad, string BirimKodu,
    Guid? UstBirimKimligi, bool EtkinMi, string KonumTuru, string DevamYontemi,
    IReadOnlyList<ProgramApiUnitTree> AltBirimler);

public sealed record ProgramApiCloseVersion(Guid SurumKimligi, int Yil, int Ay, int SurumNo,
    Guid? OncekiSurumKimligi, DateTimeOffset KilitlenmeZamani, string Gerekce,
    string KaynakOzeti, int SatirSayisi);

public sealed record ProgramApiPayrollReport(int Yil, int Ay, Guid SurumKimligi, int SurumNo,
    DateTimeOffset KilitlenmeZamani, int ToplamSatir, int Sayfa, int SayfaBoyutu,
    IReadOnlyList<ProgramApiPayrollRow> Satirlar);

public sealed record ProgramApiPayrollRow(Guid? OgrenciKimligi, Guid KatilimKimligi,
    string OgrenciNo, string AdSoyad, string TcKimlikNoMaskeli, string AkademikBolum,
    string Birim, string Sorumlu, string IbanMaskeli, string IbanDogrulamaDurumu,
    string KontrolDurumu, IReadOnlyList<ProgramApiPayrollDay> Gunler);

public sealed record ProgramApiPayrollDay(DateOnly Tarih, string Kod, int GerceklesenDakika,
    bool EgitimDogrulandi, bool EgitimMazereti, string Birim);

public sealed record ProgramApiSummaryReport(int Yil, int Ay, Guid SurumKimligi, int SurumNo,
    DateTimeOffset KilitlenmeZamani, int ToplamSatir, int Sayfa, int SayfaBoyutu,
    IReadOnlyList<ProgramApiSummaryRow> Satirlar);

public sealed record ProgramApiSummaryRow(Guid KatilimKimligi, string OgrenciNo,
    string AdSoyad, string TcKimlikNoMaskeli, string AkademikBolum, string Birim,
    int PlanlananGun, int CalisilanGun, int IzinGunu, int GelmediGunu,
    int EgitimGunu, int MazeretGunu, int ToplamDakika, string IbanMaskeli,
    string IbanDogrulamaDurumu, decimal? Tutar, bool OdemeyeHazirMi,
    string KontrolDurumu);
