using System.Data;
using System.Text.RegularExpressions;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public sealed class ProgramStudentUnitAssignmentService(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock)
{
    private DateOnly Today => ProgramRules.Today(clock.GetUtcNow());

    public async Task<ProgramStudentUnitAssignmentResult> AssignAsync(
        Guid participationId, Guid unitId, string? period, DateOnly from,
        string requestId = "", CancellationToken cancellation = default)
    {
        if (access.Role is not (ProgramRoles.Secretary or ProgramRoles.UnitResponsible))
            throw new ProgramStudentUnitAssignmentFailure(403,
                "Öğrenci birimi atama yetkiniz yok.");
        if (!ValidPeriod(period) || from < Today ||
            from < new DateOnly(int.Parse(period![..4]), 9, 1) ||
            from > new DateOnly(int.Parse(period[5..]), 8, 31))
            throw new ProgramStudentUnitAssignmentFailure(400,
                "Atama tarihi bugün veya sonrası ve seçili dönem içinde olmalıdır.");

        var participant = await db.Participations.Include(p => p.Student)
            .SingleOrDefaultAsync(p => p.Id == participationId &&
                p.Student.Faculty == ProgramRoles.ProgramFaculty && p.Student.Active &&
                p.Start <= from && (p.End == null || p.End >= from), cancellation);
        var unit = await db.Units.SingleOrDefaultAsync(u => u.Id == unitId &&
            u.Faculty == ProgramRoles.ProgramFaculty && u.Active, cancellation);
        if (participant is null || unit is null)
            throw new ProgramStudentUnitAssignmentFailure(404,
                "Etkin öğrenci katılımı veya birim bulunamadı.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellation);
        var validation = await new ProgramStudentUnitCapacityValidator(db, access, clock)
            .ValidateAsync([participationId], unitId, period, from);
        if (validation.Forbidden)
            throw new ProgramStudentUnitAssignmentFailure(403,
                string.Join(" ", validation.Page.Errors));
        if (validation.Page.Errors.Count > 0)
            throw new ProgramStudentUnitAssignmentFailure(409,
                string.Join(" ", validation.Page.Errors));

        var overlaps = await db.StudentUnitAssignments.Where(a =>
            a.ParticipationId == participationId && a.Kind == "Actual" &&
            a.From < from && (a.Until == null || a.Until >= from))
            .ToListAsync(cancellation);
        foreach (var old in overlaps) old.Until = from.AddDays(-1);
        if (overlaps.Any(a => a.UnitId != unitId))
        {
            var previousPersonnel = await db.StudentStaffAssignments.Where(a =>
                a.ParticipationId == participationId && a.From < from &&
                (a.Until == null || a.Until >= from)).ToListAsync(cancellation);
            foreach (var old in previousPersonnel) old.Until = from.AddDays(-1);
        }
        var assignment = new ProgramStudentUnitAssignment
        {
            ParticipationId = participationId, UnitId = unitId, Kind = "Actual",
            From = from, AssignedBy = access.ActorId,
            AssignedAt = clock.GetUtcNow().UtcDateTime
        };
        db.StudentUnitAssignments.Add(assignment);
        if (from == Today)
        {
            participant.UnitId = unit.Id;
            participant.Unit = unit.Name;
        }
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime,
            Actor = access.ActorId.ToString(), Faculty = ProgramRoles.ProgramFaculty,
            RequestId = requestId, Action = "Öğrenci fiilî birime atandı",
            Record = participationId.ToString(), Detail = $"{unitId}; {from:yyyy-MM-dd}"
        });
        try
        {
            await db.SaveChangesAsync(cancellation);
            await transaction.CommitAsync(cancellation);
        }
        catch (DbUpdateException)
        {
            throw new ProgramStudentUnitAssignmentFailure(409,
                "Atama eşzamanlı işlemle çakıştı; kayıtları yenileyiniz.");
        }
        return new ProgramStudentUnitAssignmentResult(assignment.Id,
            participationId, unitId, period, from, assignment.AssignedBy);
    }

    private static bool ValidPeriod(string? period) => period is not null &&
        Regex.IsMatch(period, @"^(20[0-9]{2})-(20[0-9]{2})$") &&
        int.Parse(period[5..]) == int.Parse(period[..4]) + 1;
}

public sealed record ProgramStudentUnitAssignmentResult(Guid AssignmentId,
    Guid ParticipationId, Guid UnitId, string Period, DateOnly From, Guid AssignedBy);

public sealed class ProgramStudentUnitAssignmentFailure(int statusCode, string message)
    : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
