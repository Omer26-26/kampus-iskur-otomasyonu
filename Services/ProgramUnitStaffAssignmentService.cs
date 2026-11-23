using System.Data;
using System.Text.RegularExpressions;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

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
        db.UnitStaffAssignments.Add(assignment);
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime,
            Actor = access.ActorId.ToString(), Faculty = ProgramRoles.ProgramFaculty,
            RequestId = requestId, Action = "Birim personeli atandı",
            Record = unitId.ToString(),
            Detail = $"{staffId}; {role}; {from:yyyy-MM-dd}"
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
        return new ProgramUnitStaffAssignmentResult(assignment.Id, unitId, staffId,
            role, period!, from, until, access.ActorId);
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
