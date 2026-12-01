using System.Data;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

// MVC and JSON API use the same transaction and business checks for a direct leave.
public sealed class ProgramDirectLeaveService(
    ProgramDbContext db, ApplicationDbContext accounts, ProgramAccess access, TimeProvider clock)
{
    private const string Faculty = ProgramRoles.ProgramFaculty;

    public async Task<DirectLeaveResult> TakeAsync(Guid participationId, DateOnly start, DateOnly end,
        string type, string reason, string requestId = "", CancellationToken cancellationToken = default)
    {
        if (access.Role != ProgramRoles.Student || type != "İzin" || start == default || end != start)
            throw new DirectLeaveFailure(400, "İzin yalnız seçili bir plan günü için alınabilir.");
        if (ProgramLeaveRules.ValidateReason(reason) is string reasonError)
            throw new DirectLeaveFailure(400, reasonError);
        if (start < ProgramRules.Today(clock.GetUtcNow()))
            throw new DirectLeaveFailure(400, "Geçmiş plan gününe izin alınamaz.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var participant = await access.Scope(db.Participations.Include(p => p.Student))
            .SingleOrDefaultAsync(p => p.Id == participationId, cancellationToken);
        if (participant is null || !participant.Student.Active || start < participant.Start
            || participant.End is DateOnly participationEnd && end > participationEnd)
            throw new DirectLeaveFailure(403, "Bu katılımın izin işlemi yapılamaz.");

        if (await db.Leaves.AnyAsync(l => l.ParticipationId == participationId &&
            (l.State == "Bekliyor" || l.State == "Onaylandı") && l.Start <= end && l.End >= start,
            cancellationToken))
            throw new DirectLeaveFailure(409, "Çakışan izin talebi var.");
        var days = await db.Days.Where(d => d.Plan.ParticipationId == participationId &&
            d.Plan.State == "Onaylandı" && d.Date == start).ToListAsync(cancellationToken);
        if (days.Count == 0)
            throw new DirectLeaveFailure(400, "Tarihlerde onaylı çalışma günü yok.");
        var dayIds = days.Select(d => d.Id).ToArray();
        if (await db.Attendance.AnyAsync(a => dayIds.Contains(a.PlannedDayId), cancellationToken))
            throw new DirectLeaveFailure(400, "Devam kaydı olan güne izin istenemez.");
        var holidays = (await db.Holidays.Where(h => h.Date >= start && h.Date <= end)
            .Select(h => h.Date).ToListAsync(cancellationToken)).ToHashSet();
        var requestedDays = ProgramLeaveRules.CountDays(days, holidays);
        if (requestedDays <= 0)
            throw new DirectLeaveFailure(400, "Tarihlerde izin kullanılabilecek iş günü yok.");
        var existingLeaves = await db.Leaves.Where(l => l.ParticipationId == participationId)
            .ToListAsync(cancellationToken);
        var entitlement = ProgramLeaveRules.Entitlement(participant);
        if (!ProgramLeaveRules.CanRequest(entitlement, existingLeaves, requestedDays))
            throw new DirectLeaveFailure(400,
                "İzin hakkınız yetersiz. Öğrenciye özel kota tanımlanmadıysa dönem hakkı 10 gündür.");
        var remaining = ProgramLeaveRules.Available(entitlement, existingLeaves) - requestedDays;
        if (!ProgramLeaveRules.CanUseInFinalMonth(start, participant.PlannedEnd ?? participant.End,
            remaining))
            throw new DirectLeaveFailure(400, "Katılımın son ayında izin hakkının tamamı tüketilemez.");

        var pilot = SyntheticAccountCatalog.IsSyntheticStudentNo(participant.Student.StudentNo);
        var recipient = pilot ? null : await NotificationRecipient(participant, start, cancellationToken);
        if (!pilot && recipient is null)
            throw new DirectLeaveFailure(409,
                "İzin bildirimi için etkin sorumlu personel, birim sorumlusu veya fakülte sekreteri bulunamadı. İzin kaydedilmedi.");

        var leave = new ProgramLeave
        {
            ParticipationId = participationId, Start = start, End = end, Type = type,
            Reason = reason.Trim(), Days = requestedDays, State = "Onaylandı",
            ReviewedBy = null, ReviewedAt = clock.GetUtcNow().UtcDateTime,
            ReviewNote = "Plan gününden doğrudan alındı"
        };
        db.Leaves.Add(leave);
        db.LeaveMovements.Add(new ProgramLeaveMovement
        {
            ParticipationId = participationId, LeaveId = leave.Id, Delta = -requestedDays,
            Kind = "Use", Reason = reason.Trim(), ActorId = access.ActorId, At = clock.GetUtcNow()
        });
        if (recipient is { } staffRecipient)
            db.Messages.Add(new ProgramMessage
            {
                Faculty = Faculty, SenderId = access.ActorId, SenderRole = ProgramRoles.Student,
                RecipientId = staffRecipient.StaffId, RecipientRole = staffRecipient.Role,
                ParticipationId = participationId, UnitId = staffRecipient.UnitId,
                RelatedKind = "Leave", RelatedRecordId = leave.Id,
                Subject = $"İzin alındı · {start:dd.MM.yyyy}",
                Body = $"{participant.Student.Name}, {start:dd.MM.yyyy} tarihindeki çalışma günü için izin aldı.",
                SentAt = clock.GetUtcNow()
            });
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime, Actor = access.ActorId.ToString(),
            Faculty = Faculty, RequestId = requestId, Action = "Doğrudan izin",
            Record = leave.Id.ToString(),
            Detail = JsonSerializer.Serialize(new
            {
                Date = start, Days = requestedDays, Remaining = remaining,
                PilotTest = pilot,
                NotificationRecipient = recipient?.StaffId,
                NotificationRole = recipient?.Role
            })
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new DirectLeaveResult(leave.Id, participant.Id, requestedDays, remaining);
    }

    private async Task<(Guid StaffId, string Role, Guid? UnitId)?> NotificationRecipient(
        Participation participant, DateOnly date, CancellationToken cancellationToken)
    {
        var personalIds = await db.StudentStaffAssignments.AsNoTracking()
            .Where(a => a.ParticipationId == participant.Id && a.From <= date &&
                (a.Until == null || a.Until >= date))
            .OrderByDescending(a => a.From).Select(a => a.StaffId).ToListAsync(cancellationToken);
        foreach (var staffId in personalIds)
            if (await accounts.Staff.AsNoTracking().AnyAsync(s => s.Id == staffId && s.IsActive &&
                s.Faculty == Faculty && s.Role == ProgramRoles.ResponsibleStaff, cancellationToken))
                return (staffId, ProgramRoles.ResponsibleStaff, null);

        var datedUnit = await db.StudentUnitAssignments.AsNoTracking()
            .Where(a => a.ParticipationId == participant.Id && a.From <= date &&
                (a.Until == null || a.Until >= date))
            .OrderByDescending(a => a.Kind == "Actual").ThenByDescending(a => a.From)
            .Select(a => (Guid?)a.UnitId).FirstOrDefaultAsync(cancellationToken);
        var unitId = datedUnit ?? participant.UnitId;
        if (unitId is not null)
        {
            var unit = await db.Units.AsNoTracking().SingleOrDefaultAsync(u => u.Id == unitId &&
                u.Faculty == Faculty && u.Active, cancellationToken);
            if (unit is not null)
            {
                var managerUnitId = unit.ParentUnitId ?? unit.Id;
                var managerIds = await db.UnitStaffAssignments.AsNoTracking()
                    .Where(a => a.UnitId == managerUnitId && a.Role == ProgramRoles.UnitResponsible &&
                        a.From <= date && (a.Until == null || a.Until >= date))
                    .OrderByDescending(a => a.From).Select(a => a.StaffId).ToListAsync(cancellationToken);
                foreach (var staffId in managerIds)
                    if (await accounts.Staff.AsNoTracking().AnyAsync(s => s.Id == staffId && s.IsActive &&
                        s.Faculty == Faculty && s.Role == ProgramRoles.UnitResponsible,
                        cancellationToken))
                        return (staffId, ProgramRoles.UnitResponsible, managerUnitId);
            }
        }
        var secretaryId = await accounts.Staff.AsNoTracking()
            .Where(s => s.IsActive && s.Faculty == Faculty && s.Role == ProgramRoles.Secretary)
            .OrderBy(s => s.Username).Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (secretaryId is Guid id) return (id, ProgramRoles.Secretary, unitId);
        return null;
    }
}

public sealed record DirectLeaveResult(Guid LeaveId, Guid ParticipationId,
    decimal UsedDays, decimal RemainingDays);

public sealed class DirectLeaveFailure(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
