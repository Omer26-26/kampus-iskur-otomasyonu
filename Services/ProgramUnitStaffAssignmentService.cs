using System.Data;
using System.Text.RegularExpressions;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace IskurOtomasyonu.Services;

// A unit assignment uses an existing, active local staff identity. It does not provision credentials.
public sealed class ProgramUnitStaffAssignmentService(
    ProgramDbContext db, ApplicationDbContext accounts,
    ProgramAccess access, TimeProvider clock)
{
    private DateOnly Today => ProgramRules.Today(clock.GetUtcNow());

    public async Task<ProgramUnitStaffAssignmentResult> AssignAsync(Guid unitId,
        Guid staffId, string? period, DateOnly from, DateOnly? until,
        string requestId = "", CancellationToken cancellationToken = default)
    {
        if (!access.CanManageChildUnits)
            throw new ProgramUnitStaffAssignmentFailure(403,
                "Birim personeli atama yetkiniz yok.");
        if (!ValidDates(period, from, until))
            throw new ProgramUnitStaffAssignmentFailure(400,
                "Dönem veya tarihler geçersiz.");
        var unit = await db.Units.SingleOrDefaultAsync(u => u.Id == unitId &&
            u.Faculty == ProgramRoles.ProgramFaculty && u.Active, cancellationToken);
        if (unit is null)
            throw new ProgramUnitStaffAssignmentFailure(404, "Birim bulunamadı.");
        var role = unit.ParentUnitId is null
            ? ProgramRoles.UnitResponsible : ProgramRoles.ResponsibleStaff;
        if (role == ProgramRoles.UnitResponsible && access.Role != ProgramRoles.Secretary ||
            role == ProgramRoles.ResponsibleStaff && access.Role != ProgramRoles.UnitResponsible)
            throw new ProgramUnitStaffAssignmentFailure(403,
                "Bu birim türüne personel atama yetkiniz yok.");
        if (!await accounts.Staff.AnyAsync(s => s.Id == staffId && s.IsActive &&
            s.Role == role && s.Faculty == ProgramRoles.ProgramFaculty, cancellationToken))
            throw new ProgramUnitStaffAssignmentFailure(400,
                "Bu role uygun aktif personel bulunamadı.");

        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        if (access.Role == ProgramRoles.UnitResponsible &&
            (unit.ParentUnitId is null || from < Today ||
             !await db.UnitStaffAssignments.AnyAsync(a =>
                 a.UnitId == unit.ParentUnitId.Value && a.StaffId == access.ActorId &&
                 a.Role == ProgramRoles.UnitResponsible && a.Period == period &&
                 a.From <= Today && (a.Until == null || a.Until >= Today) &&
                 a.From <= from &&
                 (until.HasValue ? a.Until == null || a.Until >= until.Value : a.Until == null),
                 cancellationToken)))
            throw new ProgramUnitStaffAssignmentFailure(403,
                "Atama tarihleri üst birim yetkinizin dışında.");
        var assignmentUntil = until ?? DateOnly.MaxValue;
        var overlaps = await db.UnitStaffAssignments.Where(a => a.UnitId == unitId &&
            a.Period == period && a.Role == role && a.From <= assignmentUntil &&
            (a.Until == null || a.Until >= from)).ToListAsync(cancellationToken);
        if (role == ProgramRoles.ResponsibleStaff)
            overlaps = overlaps.Where(a => a.StaffId == staffId).ToList();
        if (overlaps.Any(a => a.From >= from || a.StaffId == staffId))
            throw new ProgramUnitStaffAssignmentFailure(409,
                "Çakışan personel ataması var.");
        foreach (var old in overlaps)
            old.Until = from.AddDays(-1);
        var assignment = new ProgramUnitStaffAssignment
        {
            UnitId = unitId, StaffId = staffId, Role = role,
            Period = period!, From = from, Until = until,
            AssignedBy = access.ActorId,
            AssignedAt = clock.GetUtcNow().UtcDateTime
        };
        await SaveAssignmentAsync(tx, assignment, "Birim personeli atandı",
            $"{staffId}; {role}; {from:yyyy-MM-dd}", requestId, cancellationToken);
        return new ProgramUnitStaffAssignmentResult(assignment.Id, unitId, staffId,
            role, period!, from, until, access.ActorId);
    }

    public async Task ChangeUpperResponsibleAsync(Guid unitId, Guid staffId,
        string? period, Guid currentAssignmentId, string requestId,
        CancellationToken cancellationToken = default)
    {
        if (access.Role != ProgramRoles.Secretary || access.Faculty != ProgramRoles.ProgramFaculty)
            throw new ProgramUnitStaffAssignmentFailure(403,
                "Üst birim sorumlusunu yalnız fakülte sekreteri değiştirebilir.");
        var now = clock.GetUtcNow();
        var today = ProgramRules.Today(now);
        if (!ValidDates(period, today, null))
            throw new ProgramUnitStaffAssignmentFailure(400,
                "Üst birim sorumlusu yalnız güncel dönemde değiştirilebilir.");
        if (!await accounts.Staff.AnyAsync(s => s.Id == staffId && s.IsActive &&
            s.Role == ProgramRoles.UnitResponsible && s.Faculty == ProgramRoles.ProgramFaculty,
            cancellationToken))
            throw new ProgramUnitStaffAssignmentFailure(400,
                "Aktif Birim Sorumlusu hesabı seçiniz.");

        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        if (!await db.Units.AnyAsync(u => u.Id == unitId && u.ParentUnitId == null &&
            u.Active && u.Faculty == ProgramRoles.ProgramFaculty, cancellationToken))
            throw new ProgramUnitStaffAssignmentFailure(404, "Aktif üst birim bulunamadı.");
        var activeAssignments = await db.UnitStaffAssignments.Where(a => a.UnitId == unitId &&
            a.Role == ProgramRoles.UnitResponsible && a.Period == period &&
            a.From <= today && (a.Until == null || a.Until >= today)).ToListAsync(cancellationToken);
        if (activeAssignments.Count != 1 || activeAssignments[0].Id != currentAssignmentId)
            throw new ProgramUnitStaffAssignmentFailure(409,
                "Güncel sorumlu kaydı değişti veya bulunamadı. Sayfayı yenileyiniz.");
        var current = activeAssignments[0];
        if (current.StaffId == staffId)
            throw new ProgramUnitStaffAssignmentFailure(400, "Farklı bir sorumlu seçiniz.");

        var assignment = new ProgramUnitStaffAssignment
        {
            UnitId = unitId, StaffId = staffId, Role = ProgramRoles.UnitResponsible,
            Period = period!, From = today, Until = current.Until,
            AssignedBy = access.ActorId, AssignedAt = now.UtcDateTime
        };
        // Day-based records cannot represent two assignments on the same date.
        // A same-day change leaves both the old and new identities in the audit entry.
        if (current.From == today)
            db.UnitStaffAssignments.Remove(current);
        else
            current.Until = today.AddDays(-1);

        await SaveAssignmentAsync(tx, assignment, "Üst birim sorumlusu değiştirildi",
            $"{period}; {today:yyyy-MM-dd}; {current.Id} ({current.StaffId}) → {assignment.Id} ({staffId})",
            requestId, cancellationToken);
    }

    public async Task SetChildResponsibleAsync(Guid unitId, Guid staffId, string? period,
        Guid? currentAssignmentId, string requestId, CancellationToken cancellationToken = default)
    {
        if (access.Role != ProgramRoles.UnitResponsible || access.Faculty != ProgramRoles.ProgramFaculty)
            throw new ProgramUnitStaffAssignmentFailure(403,
                "Alt birim personelini yalnız bağlı Birim Sorumlusu düzenleyebilir.");
        var now = clock.GetUtcNow();
        var today = ProgramRules.Today(now);
        if (!ValidDates(period, today, null))
            throw new ProgramUnitStaffAssignmentFailure(400, "Personel güncel dönem için düzenlenebilir.");

        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var authority = await db.UnitStaffAssignments.Where(a =>
                a.StaffId == access.ActorId && a.Role == ProgramRoles.UnitResponsible &&
                a.Period == period && a.From <= today && (a.Until == null || a.Until >= today) &&
                a.Unit.Active && a.Unit.ParentUnitId == null && a.Unit.Faculty == ProgramRoles.ProgramFaculty &&
                db.Units.Any(u => u.Id == unitId && u.ParentUnitId == a.UnitId && u.Active &&
                    u.Faculty == ProgramRoles.ProgramFaculty))
            .OrderByDescending(a => a.Until == null).ThenByDescending(a => a.Until)
            .FirstOrDefaultAsync(cancellationToken);
        if (authority is null)
            throw new ProgramUnitStaffAssignmentFailure(403, "Alt birim yetki alanınızda değil.");
        if (!await accounts.Staff.AnyAsync(s => s.Id == staffId && s.IsActive &&
            s.Role == ProgramRoles.ResponsibleStaff && s.Faculty == ProgramRoles.ProgramFaculty,
            cancellationToken))
            throw new ProgramUnitStaffAssignmentFailure(400, "Aktif Sorumlu Personel hesabı seçiniz.");

        var assignments = await db.UnitStaffAssignments.Where(a => a.UnitId == unitId && a.Period == period &&
            a.Role == ProgramRoles.ResponsibleStaff && (a.Until == null || a.Until >= today))
            .ToListAsync(cancellationToken);
        var active = assignments.Where(a => a.From <= today).ToList();
        var current = active.Find(a => a.Id == currentAssignmentId);
        if (currentAssignmentId.HasValue ? current is null : active.Count > 0)
            throw new ProgramUnitStaffAssignmentFailure(409,
                "Güncel personel kaydı değişti. Sayfayı yenileyiniz.");

        var until = new DateOnly(int.Parse(period![5..]), 8, 31);
        if (authority.Until is { } authorityEnd && authorityEnd < until) until = authorityEnd;
        if (current?.Until is { } currentEnd && currentEnd < until) until = currentEnd;
        if (current is null && assignments.Count > 0)
        {
            var nextStart = assignments.Min(a => a.From);
            if (nextStart <= until) until = nextStart.AddDays(-1);
        }
        if (assignments.Any(a => a.StaffId == staffId && a.From <= until))
            throw new ProgramUnitStaffAssignmentFailure(409,
                "Seçilen personelin bu alt birimde çakışan bir görevi bulunuyor.");

        var assignment = new ProgramUnitStaffAssignment
        {
            UnitId = unitId, StaffId = staffId, Role = ProgramRoles.ResponsibleStaff,
            Period = period!, From = today, Until = until, AssignedBy = access.ActorId, AssignedAt = now.UtcDateTime
        };
        var action = "Alt birim personeli atandı";
        var detail = $"{period}; {today:yyyy-MM-dd}; {assignment.Id} ({staffId})";
        if (current is not null)
        {
            if (current.From == today) db.UnitStaffAssignments.Remove(current);
            else current.Until = today.AddDays(-1);
            var closedLinks = await EndChildStudentResponsibilitiesAsync(unitId, current.StaffId, today, cancellationToken);
            action = "Alt birim personeli değiştirildi";
            detail = $"{detail}; Önceki: {current.Id} ({current.StaffId}); Kapanan öğrenci sorumluluğu: {closedLinks}";
        }
        await SaveAssignmentAsync(tx, assignment, action, detail, requestId, cancellationToken);
    }

    private async Task<int> EndChildStudentResponsibilitiesAsync(Guid unitId, Guid staffId,
        DateOnly today, CancellationToken cancellationToken)
    {
        // Individual responsibilities granted through this child unit must end with its assignment.
        var links = await db.StudentStaffAssignments.Where(link => link.StaffId == staffId &&
            (link.Until == null || link.Until >= today) &&
            link.Participation.Student.Faculty == ProgramRoles.ProgramFaculty &&
            (db.StudentUnitAssignments.Any(a => a.ParticipationId == link.ParticipationId &&
                a.UnitId == unitId && a.Kind == "Actual" &&
                a.From <= (link.From > today ? link.From : today) &&
                (a.Until == null || a.Until >= (link.From > today ? link.From : today))) ||
             (link.From <= today && link.Participation.UnitId == unitId &&
              !db.StudentUnitAssignments.Any(a => a.ParticipationId == link.ParticipationId &&
                  a.Kind == "Actual" && a.From <= today && (a.Until == null || a.Until >= today)))))
            .ToListAsync(cancellationToken);
        foreach (var link in links)
        {
            if (link.From >= today) db.StudentStaffAssignments.Remove(link);
            else link.Until = today.AddDays(-1);
        }
        return links.Count;
    }

    private async Task SaveAssignmentAsync(IDbContextTransaction tx, ProgramUnitStaffAssignment assignment,
        string action, string detail, string requestId, CancellationToken cancellationToken)
    {
        db.UnitStaffAssignments.Add(assignment);
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime,
            Actor = access.ActorId.ToString(), Faculty = ProgramRoles.ProgramFaculty,
            RequestId = requestId, Action = action,
            Record = assignment.UnitId.ToString(), Detail = detail
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new ProgramUnitStaffAssignmentFailure(409,
                "Atama eşzamanlı bir işlemle çakıştı; kayıtları yenileyiniz.");
        }
    }

    private static bool ValidPeriod(string? period) => period is not null &&
        Regex.IsMatch(period, @"^(20[0-9]{2})-(20[0-9]{2})$") &&
        int.Parse(period[5..]) == int.Parse(period[..4]) + 1;

    private static bool ValidDates(string? period, DateOnly from, DateOnly? until) =>
        ValidPeriod(period) && (until is null || until >= from) &&
        from >= new DateOnly(int.Parse(period![..4]), 9, 1) &&
        (until ?? from) <= new DateOnly(int.Parse(period[5..]), 8, 31);
}

public sealed record ProgramUnitStaffAssignmentResult(Guid AssignmentId, Guid UnitId,
    Guid StaffId, string Role, string Period, DateOnly From, DateOnly? Until,
    Guid AssignedBy);

public sealed class ProgramUnitStaffAssignmentFailure(int statusCode, string message)
    : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
