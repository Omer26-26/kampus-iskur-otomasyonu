using System.Data;
using System.Text.Json;
using System.Text.RegularExpressions;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public sealed class ProgramStudentUnitAssignmentService(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock)
{
    private const string Faculty = ProgramRoles.ProgramFaculty;
    private const string Actual = "Actual";

    public async Task<ProgramStudentUnitAssignmentResult> AssignAsync(
        Guid participationId, Guid unitId, string? period, DateOnly from,
        string requestId = "", CancellationToken cancellation = default)
    {
        EnsureCanAssign();
        var now = clock.GetUtcNow();
        var today = ProgramRules.Today(now);
        if (!ValidPeriod(period) || from < today ||
            from < new DateOnly(int.Parse(period![..4]), 9, 1) ||
            from > new DateOnly(int.Parse(period[5..]), 8, 31))
            throw new ProgramStudentUnitAssignmentFailure(400,
                "Atama tarihi bugün veya sonrası ve seçili dönem içinde olmalıdır.");

        var saved = await SaveAsync([participationId], unitId, period, from, now,
            requestId, bulk: false, cancellation);
        return new ProgramStudentUnitAssignmentResult(saved.AssignmentIds.Single(),
            participationId, unitId, period, from, access.ActorId);
    }

    public Task<ProgramStudentUnitCapacityValidator.ProgramStudentUnitValidation> PreviewBulkAsync(
        Guid[] participationIds, Guid unitId, string period, DateOnly from,
        CancellationToken cancellation = default) => ValidateAsync(participationIds, unitId, period,
            from, ProgramRules.Today(clock.GetUtcNow()), cancellation);

    public async Task<(int Count, string UnitName)> AssignBulkAsync(Guid[] participationIds,
        Guid unitId, string period, DateOnly from, string requestId,
        CancellationToken cancellation = default)
    {
        EnsureCanAssign();
        var saved = await SaveAsync(participationIds, unitId, period, from, clock.GetUtcNow(),
            requestId, bulk: true, cancellation);
        return (saved.AssignmentIds.Count, saved.UnitName);
    }

    private async Task<(List<Guid> AssignmentIds, string UnitName)> SaveAsync(Guid[] participationIds,
        Guid unitId, string period, DateOnly from, DateTimeOffset now, string requestId, bool bulk,
        CancellationToken cancellation)
    {
        var today = ProgramRules.Today(now);
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellation);
            if (!bulk && (!await db.Participations.AnyAsync(p => p.Id == participationIds[0] &&
                p.Student.Faculty == Faculty && p.Student.Active && p.Start <= from &&
                (p.End == null || p.End >= from), cancellation) ||
                !await db.Units.AnyAsync(u => u.Id == unitId && u.Faculty == Faculty && u.Active, cancellation)))
                throw new ProgramStudentUnitAssignmentFailure(404,
                    "Etkin öğrenci katılımı veya birim bulunamadı.");

            var validation = await ValidateAsync(participationIds, unitId, period, from, today, cancellation);
            if (validation.Forbidden || validation.Page.Errors.Count > 0)
                throw new ProgramStudentUnitAssignmentFailure(validation.Forbidden ? 403 : 409,
                    string.Join(" ", validation.Page.Errors));
            var target = validation.Page.TargetUnit!;
            var currentUnits = await db.StudentUnitAssignments.Where(a => a.Kind == Actual &&
                participationIds.Contains(a.ParticipationId) && a.From <= from &&
                (a.Until == null || a.Until >= from)).ToDictionaryAsync(a => a.ParticipationId, cancellation);
            var oldPersonnel = await db.StudentStaffAssignments.Where(a =>
                participationIds.Contains(a.ParticipationId) && a.From <= from &&
                (a.Until == null || a.Until >= from)).ToListAsync(cancellation);
            var personnelByParticipant = oldPersonnel.ToLookup(a => a.ParticipationId);
            var trackedParticipants = from == today ? await db.Participations
                .Where(p => participationIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellation) : null;
            var changes = new List<Transfer>();
            foreach (var participant in validation.Page.Participants)
            {
                var current = currentUnits.GetValueOrDefault(participant.Id);
                var previousUnitId = current?.UnitId ?? participant.UnitId;
                var assignment = current is not null && current.From == from ? current :
                    new ProgramStudentUnitAssignment { ParticipationId = participant.Id, Kind = Actual, From = from };
                if (current != assignment)
                {
                    if (current != null) current.Until = from.AddDays(-1);
                    db.StudentUnitAssignments.Add(assignment);
                }
                assignment.UnitId = target.Id;
                assignment.Until = null;
                assignment.AssignedBy = access.ActorId;
                assignment.AssignedAt = now.UtcDateTime;

                var personnel = personnelByParticipant[participant.Id];
                foreach (var previous in personnel)
                {
                    if (previous.From == from) db.StudentStaffAssignments.Remove(previous);
                    else previous.Until = from.AddDays(-1);
                }
                if (trackedParticipants is not null)
                {
                    var tracked = trackedParticipants[participant.Id];
                    tracked.UnitId = target.Id;
                    tracked.Unit = target.Name;
                }
                changes.Add(new Transfer(assignment.Id, participant.Id, previousUnitId,
                    personnel.Select(a => a.StaffId).ToArray()));
            }
            db.Audits.Add(new ProgramAudit
            {
                At = now.UtcDateTime, Actor = access.ActorId.ToString(), Faculty = Faculty,
                RequestId = requestId, Action = bulk ? "Toplu fiilî birim ataması" : "Öğrenci fiilî birime atandı",
                Record = (bulk ? target.Id : participationIds[0]).ToString(),
                Detail = JsonSerializer.Serialize(new { Period = period, From = from, UnitId = unitId, Changes = changes })
            });
            await db.SaveChangesAsync(cancellation);
            await transaction.CommitAsync(cancellation);
            return (changes.Select(change => change.AssignmentId).ToList(), target.Name);
        }
        catch (DbUpdateException error) when (error.InnerException is not SqlException ||
            error.InnerException is SqlException { Number: 1205 or 2601 or 2627 })
        {
            throw new ProgramStudentUnitAssignmentFailure(409,
                "Atama eşzamanlı işlemle çakıştı; kayıtları yenileyiniz.");
        }
        catch (SqlException error) when (error.Number == 1205)
        {
            throw new ProgramStudentUnitAssignmentFailure(409,
                "Atama eşzamanlı işlemle çakıştı; kayıtları yenileyiniz.");
        }
    }

    private async Task<ProgramStudentUnitCapacityValidator.ProgramStudentUnitValidation> ValidateAsync(
        Guid[] participationIds, Guid unitId, string period, DateOnly from, DateOnly today,
        CancellationToken cancellation)
    {
        EnsureCanAssign();
        var allowSameDayReplacement = access.Role == ProgramRoles.UnitResponsible && from == today;
        var validation = await new ProgramStudentUnitCapacityValidator(db, access, clock)
            .ValidateAsync(participationIds, unitId, period, from, allowSameDayReplacement, cancellation);
        var page = validation.Page;
        if (validation.Forbidden || page.Errors.Count > 0) return validation;

        if (from == today && (await db.Attendance.AnyAsync(a => a.PlannedDay.Date == from &&
                participationIds.Contains(a.PlannedDay.Plan.ParticipationId), cancellation) ||
            await db.SignatureEvents.AnyAsync(e => e.PlannedDay.Date == from &&
                participationIds.Contains(e.PlannedDay.Plan.ParticipationId), cancellation)))
            return WithError("Bugüne ait devam kaydı bulunan öğrencinin birimi bugün değiştirilemez.");
        if (await db.StudentStaffAssignments.AnyAsync(a => participationIds.Contains(a.ParticipationId) &&
            a.From >= from && (!allowSameDayReplacement || a.From > from), cancellation))
            return WithError("Atama tarihine denk gelen veya daha sonra başlayan bir sorumlu personel kaydı var.");
        return validation;

        ProgramStudentUnitCapacityValidator.ProgramStudentUnitValidation WithError(string error) => new(new()
        {
            Period = page.Period, From = page.From, TargetUnit = page.TargetUnit, Participants = page.Participants,
            Capacity = page.Capacity, ProjectedOccupancy = page.ProjectedOccupancy, Errors = [error]
        }, false);
    }

    private void EnsureCanAssign()
    {
        if (access.Role is not (ProgramRoles.Secretary or ProgramRoles.UnitResponsible))
            throw new ProgramStudentUnitAssignmentFailure(403, "Öğrenci birimi atama yetkiniz yok.");
    }

    private sealed record Transfer(Guid AssignmentId, Guid ParticipationId, Guid? PreviousUnitId,
        Guid[] PreviousStaffIds);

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
