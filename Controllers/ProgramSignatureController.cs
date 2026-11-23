using System.Data;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

// Faculty-external workplaces use a physical signature sheet, not a QR or location claim.
public sealed class ProgramSignatureController(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock,
    ILogger<ProgramSignatureController> logger) : Controller
{
    private DateOnly Today => ProgramRules.Today(clock.GetUtcNow());

    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? date = null, Guid? unitId = null)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (access.Role is not (ProgramRoles.UnitResponsible or ProgramRoles.ResponsibleStaff)) return StatusCode(403);
        var selectedDate = date ?? Today;
        if (selectedDate.Year is < 2000 or > 2100) return BadRequest("Geçersiz tarih.");
        var page = await LoadPage(selectedDate, unitId);
        return View(page);
    }

    [HttpGet]
    public async Task<IActionResult> Print(Guid unitId, DateOnly date)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (access.Role != ProgramRoles.UnitResponsible) return StatusCode(403);
        if (date.Year is < 2000 or > 2100) return BadRequest("Geçersiz tarih.");
        var page = await LoadPage(date, unitId);
        if (page.SelectedUnitId != unitId) return StatusCode(403);
        var unit = page.Units.Single(u => u.Id == unitId);
        if (page.Rows.Count == 0) return NotFound("Bu tarihte birimde onaylı çalışma günü bulunmuyor.");
        var bytes = SignatureSheetDocument.Build(unit, date, page.Rows);
        var safeCode = string.IsNullOrWhiteSpace(unit.Code) ? unit.Id.ToString("N")[..8] : unit.Code;
        return File(bytes, SignatureSheetDocument.ContentType,
            $"iskur-imza-{safeCode}-{date:yyyyMMdd}.docx");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Record(Guid dayId, Guid unitId, string kind,
        TimeOnly signedTime, string? note = null)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (access.Role is not (ProgramRoles.UnitResponsible or ProgramRoles.ResponsibleStaff)) return StatusCode(403);
        if (kind is not ("Entry" or "Exit") || note?.Length > 500)
            return BadRequest("İmza türü veya açıklaması geçersiz.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var day = await db.Days.Include(d => d.Plan).ThenInclude(p => p.Participation)
            .ThenInclude(p => p.Student).SingleOrDefaultAsync(d => d.Id == dayId);
        if (day == null) return NotFound();
        if (day.Date > Today || day.Plan.State != "Onaylandı" ||
            day.Plan.Participation.Student.Faculty != ProgramRoles.ProgramFaculty ||
            !day.Plan.Participation.Student.Active ||
            day.Plan.Participation.Start > day.Date ||
            day.Plan.Participation.End != null && day.Plan.Participation.End < day.Date)
            return BadRequest("Bu gün için geçerli onaylı çalışma planı bulunmuyor.");
        if (!await access.Scope(db.Participations, day.Date)
            .AnyAsync(p => p.Id == day.Plan.ParticipationId)) return StatusCode(403);
        var unit = await db.Units.AsNoTracking().SingleOrDefaultAsync(u => u.Id == unitId &&
            u.Faculty == ProgramRoles.ProgramFaculty && u.OutsideFaculty &&
            u.AttendanceMethod == "Signature");
        if (unit == null) return StatusCode(403);
        var actualUnitId = await ActualUnit(day.Plan.Participation, day.Date);
        if (actualUnitId != unitId) return StatusCode(403);
        if (await db.Leaves.AnyAsync(l => l.ParticipationId == day.Plan.ParticipationId &&
            l.State == "Onaylandı" && l.Start <= day.Date && l.End >= day.Date))
            return Conflict("İzinli çalışma günü için imza kanıtı kaydedilemez.");
        if (await db.Attendance.AnyAsync(a => a.PlannedDayId == day.Id))
            return Conflict("Bu gün için QR veya nihai devam kararı zaten kaydedilmiş.");
        var existing = await db.Set<ProgramSignatureEvent>()
            .Where(e => e.PlannedDayId == day.Id).ToListAsync();
        if (existing.Any(e => e.Kind == kind))
            return Conflict("Bu öğrenci ve gün için aynı imza türü zaten kaydedilmiş.");
        var signedAt = new DateTimeOffset(day.Date.Year, day.Date.Month, day.Date.Day,
            signedTime.Hour, signedTime.Minute, signedTime.Second, TimeSpan.FromHours(3));
        if (signedAt > clock.GetUtcNow()) return BadRequest("Gelecekteki imza saati kaydedilemez.");
        if (kind == "Exit")
        {
            var entry = existing.SingleOrDefault(e => e.Kind == "Entry");
            if (entry == null) return Conflict("Önce giriş imzası doğrulanmalıdır.");
            if (signedAt <= entry.SignedAt) return BadRequest("Çıkış imzası girişten sonra olmalıdır.");
        }
        else if (existing.Any(e => e.Kind == "Exit"))
            return Conflict("Çıkış imzasından sonra giriş kanıtı eklenemez.");
        var eventRow = new ProgramSignatureEvent
        {
            PlannedDayId = day.Id, UnitId = unitId, Kind = kind,
            SignedAt = signedAt, RecordedAt = clock.GetUtcNow(),
            RecordedBy = access.ActorId,
            SheetReference = SignatureSheetDocument.Reference(unit, day.Date),
            Note = note?.Trim() ?? ""
        };
        db.Set<ProgramSignatureEvent>().Add(eventRow);
        db.Audits.Add(new ProgramAudit
        {
            Actor = access.ActorId.ToString(), Faculty = ProgramRoles.ProgramFaculty,
            RequestId = HttpContext.TraceIdentifier,
            Action = kind == "Entry" ? "Fiziksel giriş imzası" : "Fiziksel çıkış imzası",
            Record = day.Id.ToString(),
            Detail = $"UnitId={unitId}; Sheet={eventRow.SheetReference}; SignedAt={signedAt:O}"
        });
        try { await db.SaveChangesAsync(); await tx.CommitAsync(); }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "İmza kanıtı eşzamanlı çakışması: {DayId} {Kind}", day.Id, kind);
            return Conflict("İmza kaydı aynı anda değişti; sayfayı yenileyiniz.");
        }
        TempData["SignatureMessage"] = kind == "Entry"
            ? "Giriş imzası kanıtı kaydedildi. Çıkış imzasını da doğrulayın."
            : "İki imza kanıtı kaydedildi. Nihai günlük devam kararı ayrıca girilecek.";
        return RedirectToAction(nameof(Index), new { date = day.Date, unitId });
    }

    private async Task<ProgramSignaturePage> LoadPage(DateOnly date, Guid? selectedUnitId)
    {
        var ownUnitIds = db.UnitStaffAssignments.AsNoTracking().Where(a =>
            a.StaffId == access.ActorId && a.Role == access.Role &&
            a.From <= date && (a.Until == null || a.Until >= date)).Select(a => a.UnitId);
        var units = await db.Units.AsNoTracking().Where(u =>
            u.Faculty == ProgramRoles.ProgramFaculty && u.OutsideFaculty &&
            u.AttendanceMethod == "Signature" &&
            (ownUnitIds.Contains(u.Id) || access.Role == ProgramRoles.UnitResponsible &&
                u.ParentUnitId != null && ownUnitIds.Contains(u.ParentUnitId.Value)))
            .OrderBy(u => u.Name).ToListAsync();
        var selected = selectedUnitId ?? units.FirstOrDefault()?.Id;
        if (selected == null || units.All(u => u.Id != selected))
            return new ProgramSignaturePage { Date = date, Role = access.Role, Units = units };
        var scopeIds = access.Scope(db.Participations.AsNoTracking(), date).Select(p => p.Id);
        var planned = await db.Days.AsNoTracking().Include(d => d.Plan)
            .ThenInclude(p => p.Participation).ThenInclude(p => p.Student)
            .Where(d => d.Date == date && d.Plan.State == "Onaylandı" &&
                scopeIds.Contains(d.Plan.ParticipationId) &&
                d.Plan.Participation.Student.Faculty == ProgramRoles.ProgramFaculty &&
                d.Plan.Participation.Start <= date &&
                (d.Plan.Participation.End == null || d.Plan.Participation.End >= date))
            .OrderBy(d => d.Plan.Participation.Student.Name).ToListAsync();
        var participationIds = planned.Select(d => d.Plan.ParticipationId).Distinct().ToList();
        var actualAssignments = await db.StudentUnitAssignments.AsNoTracking()
            .Where(a => participationIds.Contains(a.ParticipationId) && a.Kind == "Actual" &&
                a.From <= date && (a.Until == null || a.Until >= date)).ToListAsync();
        var eligible = planned.Where(d =>
        {
            var assignment = actualAssignments.SingleOrDefault(a =>
                a.ParticipationId == d.Plan.ParticipationId);
            return assignment?.UnitId == selected ||
                   assignment == null && date == Today && d.Plan.Participation.UnitId == selected;
        }).ToList();
        var dayIds = eligible.Select(d => d.Id).ToList();
        var leaves = await db.Leaves.AsNoTracking().Where(l =>
            participationIds.Contains(l.ParticipationId) && l.State == "Onaylandı" &&
            l.Start <= date && l.End >= date).Select(l => l.ParticipationId).ToListAsync();
        var signatures = await db.Set<ProgramSignatureEvent>().AsNoTracking()
            .Where(e => dayIds.Contains(e.PlannedDayId)).ToListAsync();
        var attendance = await db.Attendance.AsNoTracking()
            .Where(a => dayIds.Contains(a.PlannedDayId)).ToListAsync();
        var rows = eligible.Where(d => !leaves.Contains(d.Plan.ParticipationId))
            .Select(d => new ProgramSignatureDayRow(d, d.Plan.Participation,
                signatures.FirstOrDefault(e => e.PlannedDayId == d.Id && e.Kind == "Entry"),
                signatures.FirstOrDefault(e => e.PlannedDayId == d.Id && e.Kind == "Exit"),
                attendance.FirstOrDefault(a => a.PlannedDayId == d.Id)))
            .ToList();
        return new ProgramSignaturePage
        {
            Date = date, SelectedUnitId = selected, Role = access.Role,
            Units = units, Rows = rows
        };
    }

    private async Task<Guid?> ActualUnit(Participation participation, DateOnly date)
    {
        var assigned = await db.StudentUnitAssignments.AsNoTracking()
            .Where(a => a.ParticipationId == participation.Id && a.Kind == "Actual" &&
                a.From <= date && (a.Until == null || a.Until >= date))
            .Select(a => (Guid?)a.UnitId).SingleOrDefaultAsync();
        return assigned ?? (date == Today ? participation.UnitId : null);
    }
}
