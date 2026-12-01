using System.Data;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

// A signed paper sheet is evidence. Only the separate attendance decision can credit work hours.
public sealed class ProgramSignatureEvidenceService(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock, ILogger? logger = null)
{
    private DateOnly Today => ProgramRules.Today(clock.GetUtcNow());

    public async Task<SignatureDocumentResult> PrintAsync(Guid unitId, DateOnly date,
        CancellationToken cancellationToken = default)
    {
        if (access.Role != ProgramRoles.UnitResponsible ||
            access.Faculty != ProgramRoles.ProgramFaculty)
            throw new SignatureEvidenceFailure(403, "İmza föyü için birim sorumlusu yetkisi gerekir.");
        if (date.Year is < 2000 or > 2100)
            throw new SignatureEvidenceFailure(400, "Geçersiz tarih.");
        var page = await LoadPageAsync(date, unitId, cancellationToken);
        if (page.SelectedUnitId != unitId)
            throw new SignatureEvidenceFailure(403, "Birim tarihli yetki kapsamınızda değil.");
        var unit = page.Units.Single(u => u.Id == unitId);
        var officialRows = page.Rows.Where(row =>
            !SyntheticAccountCatalog.IsSyntheticStudentNo(row.Participation.Student.StudentNo))
            .ToList();
        if (officialRows.Count == 0)
            throw new SignatureEvidenceFailure(404,
                "Bu tarihte birimde resmî imza föyüne alınacak çalışma günü bulunmuyor.");
        var bytes = SignatureSheetDocument.Build(unit, date, officialRows);
        var safeCode = string.IsNullOrWhiteSpace(unit.Code)
            ? unit.Id.ToString("N")[..8] : unit.Code;
        return new SignatureDocumentResult(bytes,
            $"iskur-imza-{safeCode}-{date:yyyyMMdd}.docx");
    }

    public async Task<SignatureEvidenceResult> RecordAsync(Guid dayId, Guid unitId,
        string? kind, TimeOnly signedTime, string? note, string requestId = "",
        CancellationToken cancellationToken = default)
    {
        if (access.Role is not (ProgramRoles.UnitResponsible or
                ProgramRoles.ResponsibleStaff) ||
            access.Faculty != ProgramRoles.ProgramFaculty)
            throw new SignatureEvidenceFailure(403, "İmza kanıtı kayıt yetkiniz yok.");
        if (kind is not ("Entry" or "Exit") || note?.Length > 500)
            throw new SignatureEvidenceFailure(400, "İmza türü veya açıklaması geçersiz.");
        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var day = await db.Days.Include(d => d.Plan).ThenInclude(p => p.Participation)
            .ThenInclude(p => p.Student).SingleOrDefaultAsync(d => d.Id == dayId,
                cancellationToken);
        if (day is null)
            throw new SignatureEvidenceFailure(404, "Plan günü bulunamadı.");
        if (day.Date > Today || day.Plan.State != "Onaylandı" ||
            day.Plan.Participation.Student.Faculty != ProgramRoles.ProgramFaculty ||
            !day.Plan.Participation.Student.Active ||
            day.Plan.Participation.Start > day.Date ||
            day.Plan.Participation.End is DateOnly end && end < day.Date)
            throw new SignatureEvidenceFailure(400,
                "Bu gün için geçerli onaylı çalışma planı bulunmuyor.");
        if (!await access.Scope(db.Participations, day.Date)
                .AnyAsync(p => p.Id == day.Plan.ParticipationId, cancellationToken))
            throw new SignatureEvidenceFailure(403,
                "Öğrencinin bu tarihli plan günü yetki kapsamınızda değil.");
        var unit = await db.Units.AsNoTracking().SingleOrDefaultAsync(u =>
            u.Id == unitId && u.Faculty == ProgramRoles.ProgramFaculty &&
            u.OutsideFaculty && u.AttendanceMethod == "Signature", cancellationToken);
        if (unit is null || await ActualUnitAsync(day.Plan.Participation, day.Date,
                cancellationToken) != unitId)
            throw new SignatureEvidenceFailure(403,
                "İmza birimi çalışma günündeki fiilî birimle eşleşmiyor.");
        if (await db.Leaves.AnyAsync(l => l.ParticipationId == day.Plan.ParticipationId &&
            l.State == "Onaylandı" && l.Start <= day.Date && l.End >= day.Date,
            cancellationToken))
            throw new SignatureEvidenceFailure(409,
                "İzinli çalışma günü için imza kanıtı kaydedilemez.");
        if (await db.Attendance.AnyAsync(a => a.PlannedDayId == day.Id,
                cancellationToken))
            throw new SignatureEvidenceFailure(409,
                "Bu gün için QR veya nihai devam kararı zaten kaydedilmiş.");
        var existing = await db.SignatureEvents.Where(e => e.PlannedDayId == day.Id)
            .ToListAsync(cancellationToken);
        if (existing.Any(e => e.Kind == kind))
            throw new SignatureEvidenceFailure(409,
                "Bu öğrenci ve gün için aynı imza türü zaten kaydedilmiş.");
        var signedAt = new DateTimeOffset(day.Date.Year, day.Date.Month, day.Date.Day,
            signedTime.Hour, signedTime.Minute, signedTime.Second, TimeSpan.FromHours(3));
        if (signedAt > clock.GetUtcNow())
            throw new SignatureEvidenceFailure(400,
                "Gelecekteki imza saati kaydedilemez.");
        if (kind == "Exit")
        {
            var entry = existing.SingleOrDefault(e => e.Kind == "Entry");
            if (entry is null)
                throw new SignatureEvidenceFailure(409,
                    "Önce giriş imzası doğrulanmalıdır.");
            if (signedAt <= entry.SignedAt)
                throw new SignatureEvidenceFailure(400,
                    "Çıkış imzası girişten sonra olmalıdır.");
        }
        else if (existing.Any(e => e.Kind == "Exit"))
            throw new SignatureEvidenceFailure(409,
                "Çıkış imzasından sonra giriş kanıtı eklenemez.");
        var eventRow = new ProgramSignatureEvent
        {
            PlannedDayId = day.Id, UnitId = unitId, Kind = kind,
            SignedAt = signedAt, RecordedAt = clock.GetUtcNow(),
            RecordedBy = access.ActorId,
            SheetReference = SignatureSheetDocument.Reference(unit, day.Date),
            Note = note?.Trim() ?? ""
        };
        db.SignatureEvents.Add(eventRow);
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime,
            Actor = access.ActorId.ToString(), Faculty = ProgramRoles.ProgramFaculty,
            RequestId = requestId,
            Action = kind == "Entry" ? "Fiziksel giriş imzası" : "Fiziksel çıkış imzası",
            Record = day.Id.ToString(),
            Detail = $"UnitId={unitId}; Sheet={eventRow.SheetReference}; SignedAt={signedAt:O}; PilotTest={SyntheticAccountCatalog.IsSyntheticStudentNo(day.Plan.Participation.Student.StudentNo)}"
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            logger?.LogWarning(ex,
                "İmza kanıtı eşzamanlı çakışması: {DayId} {Kind}", day.Id, kind);
            throw new SignatureEvidenceFailure(409,
                "İmza kaydı aynı anda değişti; sayfayı yenileyiniz.");
        }
        return new SignatureEvidenceResult(eventRow.Id, day.Id, unitId, day.Date,
            kind, signedAt, eventRow.RecordedBy, eventRow.SheetReference,
            kind == "Exit" ? "Kanıt tamamlandı" : "Çıkış imzası bekleniyor");
    }

    public async Task<ProgramSignaturePage> LoadPageAsync(DateOnly date, Guid? selectedUnitId,
        CancellationToken cancellationToken = default)
    {
        var ownUnitIds = db.UnitStaffAssignments.AsNoTracking().Where(a =>
            a.StaffId == access.ActorId && a.Role == access.Role &&
            a.From <= date && (a.Until == null || a.Until >= date)).Select(a => a.UnitId);
        var units = await db.Units.AsNoTracking().Where(u =>
            u.Faculty == ProgramRoles.ProgramFaculty && u.OutsideFaculty &&
            u.AttendanceMethod == "Signature" &&
            (ownUnitIds.Contains(u.Id) || access.Role == ProgramRoles.UnitResponsible &&
                u.ParentUnitId != null && ownUnitIds.Contains(u.ParentUnitId.Value)))
            .OrderBy(u => u.Name).ToListAsync(cancellationToken);
        var selected = selectedUnitId ?? units.FirstOrDefault()?.Id;
        if (selected is null || units.All(u => u.Id != selected))
            return new ProgramSignaturePage { Date = date, Role = access.Role, Units = units };
        var scopeIds = access.Scope(db.Participations.AsNoTracking(), date)
            .Select(p => p.Id);
        var planned = await db.Days.AsNoTracking().Include(d => d.Plan)
            .ThenInclude(p => p.Participation).ThenInclude(p => p.Student)
            .Where(d => d.Date == date && d.Plan.State == "Onaylandı" &&
                scopeIds.Contains(d.Plan.ParticipationId) &&
                d.Plan.Participation.Student.Faculty == ProgramRoles.ProgramFaculty &&
                d.Plan.Participation.Start <= date &&
                (d.Plan.Participation.End == null || d.Plan.Participation.End >= date))
            .OrderBy(d => d.Plan.Participation.Student.Name)
            .ToListAsync(cancellationToken);
        var participationIds = planned.Select(d => d.Plan.ParticipationId).Distinct().ToList();
        var actualAssignments = await db.StudentUnitAssignments.AsNoTracking()
            .Where(a => participationIds.Contains(a.ParticipationId) && a.Kind == "Actual" &&
                a.From <= date && (a.Until == null || a.Until >= date))
            .ToListAsync(cancellationToken);
        var eligible = planned.Where(d =>
        {
            var assignment = actualAssignments.SingleOrDefault(a =>
                a.ParticipationId == d.Plan.ParticipationId);
            return assignment?.UnitId == selected ||
                   assignment is null && date == Today &&
                   d.Plan.Participation.UnitId == selected;
        }).ToList();
        var dayIds = eligible.Select(d => d.Id).ToList();
        var leaves = await db.Leaves.AsNoTracking().Where(l =>
            participationIds.Contains(l.ParticipationId) && l.State == "Onaylandı" &&
            l.Start <= date && l.End >= date).Select(l => l.ParticipationId)
            .ToListAsync(cancellationToken);
        var signatures = await db.SignatureEvents.AsNoTracking()
            .Where(e => dayIds.Contains(e.PlannedDayId)).ToListAsync(cancellationToken);
        var attendance = await db.Attendance.AsNoTracking()
            .Where(a => dayIds.Contains(a.PlannedDayId)).ToListAsync(cancellationToken);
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

    private async Task<Guid?> ActualUnitAsync(Participation participation, DateOnly date,
        CancellationToken cancellationToken)
    {
        var assigned = await db.StudentUnitAssignments.AsNoTracking()
            .Where(a => a.ParticipationId == participation.Id && a.Kind == "Actual" &&
                a.From <= date && (a.Until == null || a.Until >= date))
            .Select(a => (Guid?)a.UnitId).SingleOrDefaultAsync(cancellationToken);
        return assigned ?? (date == Today ? participation.UnitId : null);
    }
}

public sealed record SignatureDocumentResult(byte[] Bytes, string FileName);
public sealed record SignatureEvidenceResult(Guid EventId, Guid PlannedDayId, Guid UnitId,
    DateOnly Date, string Kind, DateTimeOffset SignedAt, Guid RecordedBy,
    string SheetReference, string EvidenceStatus);

public sealed class SignatureEvidenceFailure(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
