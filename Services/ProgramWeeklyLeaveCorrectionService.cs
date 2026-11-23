using System.Data;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public sealed class WeeklyLeaveCorrectionFailure(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public sealed record WeeklyLeavePlanVersion(Guid PlanId, int Version);
public sealed record WeeklyLeaveCorrectionResult(Guid ParticipationId,
    DateOnly WeekStart, DateOnly KeptDate, IReadOnlyList<DateOnly> RemovedDates,
    decimal RefundedDays, decimal PreviousBalance, decimal NewBalance,
    IReadOnlyList<WeeklyLeavePlanVersion> PlanVersions,
    int ProgramDatesBefore, int ProgramDatesAfter);

public sealed class ProgramWeeklyLeaveCorrectionService(
    ProgramDbContext db, ApplicationDbContext accounts,
    ProgramAccess access, TimeProvider clock)
{
    public async Task<WeeklyLeaveCorrectionResult> ResolveAsync(Guid participationId,
        DateOnly keepDate, string? reason,
        IReadOnlyCollection<WeeklyLeavePlanVersion>? expectedVersions,
        string requestId, CancellationToken cancellationToken = default)
    {
        try
        {
            return await ResolveCoreAsync(participationId, keepDate, reason,
                expectedVersions, requestId, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new WeeklyLeaveCorrectionFailure(409,
                "Haftalık plan eşzamanlı değişti; verileri yenileyiniz.");
        }
        catch (DbUpdateException error) when (IsConcurrentWrite(error))
        {
            throw new WeeklyLeaveCorrectionFailure(409,
                "Haftalık plan eşzamanlı değişti; verileri yenileyiniz.");
        }
        catch (SqlException error) when (error.Number == 1205)
        {
            throw new WeeklyLeaveCorrectionFailure(409,
                "Haftalık plan eşzamanlı değişti; verileri yenileyiniz.");
        }
    }

    private static bool IsConcurrentWrite(DbUpdateException error) =>
        error.InnerException is SqlException sql &&
        sql.Number is 1205 or 2601 or 2627;

    private async Task<WeeklyLeaveCorrectionResult> ResolveCoreAsync(Guid participationId,
        DateOnly keepDate, string? reason,
        IReadOnlyCollection<WeeklyLeavePlanVersion>? expectedVersions,
        string requestId, CancellationToken cancellationToken)
    {
        if (access.Role is not (ProgramRoles.Secretary or ProgramRoles.UnitResponsible) ||
            access.Faculty != ProgramRoles.ProgramFaculty)
            throw new WeeklyLeaveCorrectionFailure(403, "Haftalık izin düzeltme yetkisi yok.");
        if (ProgramLeaveRules.ValidateReason(reason) is string reasonError)
            throw new WeeklyLeaveCorrectionFailure(400, reasonError);
        var trimmed = reason!.Trim();
        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var participant = await db.Participations.Include(p => p.Student)
            .SingleOrDefaultAsync(p => p.Id == participationId &&
                p.Student.Faculty == ProgramRoles.ProgramFaculty, cancellationToken);
        if (participant is null || !participant.Student.Active)
            throw new WeeklyLeaveCorrectionFailure(403, "Aktif katılım kapsam dışında.");
        var weekStart = AttendanceService.Monday(keepDate);
        var weekEnd = weekStart.AddDays(7);
        var plans = await db.Plans.Include(p => p.Days).Include(p => p.Exclusions)
            .Where(p => p.ParticipationId == participationId &&
                p.State == "Onaylandı" &&
                p.Days.Any(d => d.Date >= weekStart && d.Date < weekEnd))
            .ToListAsync(cancellationToken);
        var weekDays = plans.SelectMany(p => p.Days)
            .Where(d => d.Date >= weekStart && d.Date < weekEnd).ToArray();
        if (weekDays.Any(day => day.Date < participant.Start ||
            participant.End is DateOnly end && day.Date > end ||
            participant.PlannedEnd is DateOnly plannedEnd && day.Date > plannedEnd))
            throw new WeeklyLeaveCorrectionFailure(403,
                "Plan günleri katılım dönemi dışında.");
        if (access.Role == ProgramRoles.UnitResponsible)
            foreach (var date in weekDays.Select(day => day.Date).Distinct())
                if (!await access.Scope(db.Participations.AsNoTracking(), date)
                    .AnyAsync(p => p.Id == participationId, cancellationToken) ||
                    !await db.StudentUnitAssignments.AsNoTracking().AnyAsync(a =>
                        a.ParticipationId == participationId && a.Kind == "Actual" &&
                        a.From <= date && (a.Until == null || a.Until >= date) &&
                        db.UnitStaffAssignments.Any(s =>
                            s.StaffId == access.ActorId &&
                            s.Role == ProgramRoles.UnitResponsible &&
                            s.From <= date && (s.Until == null || s.Until >= date) &&
                            (s.UnitId == a.UnitId || s.UnitId == a.Unit.ParentUnitId)),
                        cancellationToken))
                    throw new WeeklyLeaveCorrectionFailure(403,
                        "Bu tarihte öğrencinin fiilî biriminden sorumlu değilsiniz.");
        var planVersions = plans.OrderBy(p => p.Id)
            .Select(p => new WeeklyLeavePlanVersion(p.Id, p.Version)).ToArray();
        if (expectedVersions is not null &&
            (expectedVersions.Count != planVersions.Length ||
             expectedVersions.Select(v => v.PlanId).Distinct().Count() != expectedVersions.Count ||
             planVersions.Any(actual => !expectedVersions.Any(expected =>
                 expected.PlanId == actual.PlanId && expected.Version == actual.Version))))
            throw new WeeklyLeaveCorrectionFailure(412,
                "Plan sürümleri değişti; haftayı yeniden yükleyiniz.");
        var monthKeys = plans.Select(p => p.Year * 100 + p.Month).ToArray();
        if (await db.MonthlyCloses.AnyAsync(c => c.Faculty == ProgramRoles.ProgramFaculty &&
            c.State == "Locked" && monthKeys.Contains(c.Year * 100 + c.Month),
            cancellationToken))
            throw new WeeklyLeaveCorrectionFailure(409,
                "Kapanmış ayın plan günleri değiştirilemez.");
        var planIds = plans.Select(p => p.Id).ToArray();
        if (await db.PlanChangeRequests.AnyAsync(r => planIds.Contains(r.PlanId) &&
            r.State == "Bekliyor", cancellationToken))
            throw new WeeklyLeaveCorrectionFailure(409,
                "Plan için bekleyen düzeltme talebi önce sonuçlandırılmalıdır.");
        var weekLeaves = await db.Leaves.Where(l => l.ParticipationId == participationId &&
            l.Type == "İzin" && l.State == "Onaylandı" && l.Start >= weekStart &&
            l.Start < weekEnd && l.End == l.Start).ToListAsync(cancellationToken);
        var plannedDates = weekDays.Select(d => d.Date).ToHashSet();
        var relevantLeaves = weekLeaves.Where(l => plannedDates.Contains(l.Start)).ToArray();
        var resolution = ProgramLeaveRules.ResolveThreeLeaveWeek(
            weekDays.Select(d => d.Date), relevantLeaves.Select(l => l.Start), keepDate);
        if (resolution is null || relevantLeaves.Length != 3 ||
            relevantLeaves.Select(l => l.Start).Distinct().Count() != 3 ||
            relevantLeaves.Any(l => l.Days != 1m))
            throw new WeeklyLeaveCorrectionFailure(409,
                "Aynı haftada tam üç planlı ve üç tek günlük izinli tarih bulunmalıdır.");
        if (resolution.RemovedDates.Count != 2 ||
            resolution.RemovedDates.Any(d => d < ProgramRules.Today(clock.GetUtcNow())))
            throw new WeeklyLeaveCorrectionFailure(409,
                "Geçmiş çalışma haftası veya eksik tarih bu işlemle değiştirilemez.");
        var removedDays = weekDays.Where(d => resolution.RemovedDates.Contains(d.Date))
            .ToArray();
        var removedIds = removedDays.Select(d => d.Id).ToArray();
        if (removedDays.Length != 2 ||
            await db.Attendance.AnyAsync(a => removedIds.Contains(a.PlannedDayId),
                cancellationToken))
            throw new WeeklyLeaveCorrectionFailure(409,
                "Çıkarılacak tarihte devam kaydı var veya plan verisi eksik.");

        var allLeaves = await db.Leaves.Where(l => l.ParticipationId == participationId)
            .ToListAsync(cancellationToken);
        var entitlement = ProgramLeaveRules.Entitlement(participant);
        var previousBalance = ProgramLeaveRules.Available(entitlement, allLeaves);
        var allWork = await db.Days.AsNoTracking().Where(d =>
            d.Plan.ParticipationId == participationId && d.Plan.State != "Reddedildi")
            .Select(d => d.Date).ToListAsync(cancellationToken);
        var verifiedTraining = await db.TrainingAttendance.AsNoTracking()
            .Where(a => a.ParticipationId == participationId)
            .Select(a => a.Training.Date).ToListAsync(cancellationToken);
        var approvedLeaveDates = allLeaves.Where(l => l.Type == "İzin" &&
            l.State == "Onaylandı").SelectMany(l =>
            Enumerable.Range(0, l.End.DayNumber - l.Start.DayNumber + 1)
                .Select(offset => l.Start.AddDays(offset))).ToHashSet();
        int Occupied(IEnumerable<DateOnly> work, IEnumerable<DateOnly> leave) =>
            work.Where(d => !leave.Contains(d)).Concat(verifiedTraining).Distinct().Count();
        var beforeCount = Occupied(allWork, approvedLeaveDates);
        var afterWork = allWork.Where(d => !resolution.RemovedDates.Contains(d)).ToArray();
        var afterLeaves = approvedLeaveDates.Except(resolution.RemovedDates).ToArray();
        var afterCount = Occupied(afterWork, afterLeaves);
        if (afterCount > beforeCount ||
            beforeCount <= 140 && ProgramRules.ValidateProgramDateLimit(
                afterWork, verifiedTraining, afterLeaves) is not null)
            throw new WeeklyLeaveCorrectionFailure(409,
                "Düzeltme programın 140 günlük sınırını artıramaz.");

        foreach (var plan in plans.Where(p => removedDays.Any(d => d.PlanId == p.Id)))
        {
            if (!await db.PlanRevisions.AnyAsync(r => r.PlanId == plan.Id &&
                r.Version == plan.Version, cancellationToken))
                RecordRevision(plan, "LegacyBaseline", "Üç izinli gün düzeltmesi öncesi plan");
            foreach (var day in removedDays.Where(d => d.PlanId == plan.Id))
            { plan.Days.Remove(day); db.Days.Remove(day); }
            plan.Version++;
            plan.ChangedAt = clock.GetUtcNow().UtcDateTime;
            RecordRevision(plan, "LeaveWeekCorrection", trimmed);
        }
        foreach (var date in resolution.RemovedDates)
        {
            var leave = relevantLeaves.Single(l => l.Start == date);
            leave.State = "İade edildi";
            leave.ReviewNote = trimmed;
            leave.ReviewedBy = access.ActorId;
            leave.ReviewedAt = clock.GetUtcNow().UtcDateTime;
            db.LeaveMovements.Add(new ProgramLeaveMovement
            {
                ParticipationId = participationId, LeaveId = leave.Id,
                Delta = 1m, Kind = "Refund", Reason = trimmed,
                ActorId = access.ActorId, At = clock.GetUtcNow()
            });
        }
        var newBalance = ProgramLeaveRules.Available(entitlement, allLeaves);
        var studentAccountId = await accounts.AccountLinks.AsNoTracking()
            .Where(link => link.ProgramStudentId == participant.StudentId)
            .Select(link => (Guid?)link.AccountId)
            .FirstOrDefaultAsync(cancellationToken);
        if (studentAccountId is Guid recipient)
            db.Messages.Add(new ProgramMessage
            {
                Faculty = ProgramRoles.ProgramFaculty, SenderId = access.ActorId,
                SenderRole = access.Role, RecipientId = recipient,
                RecipientRole = ProgramRoles.Student,
                ParticipationId = participationId, RelatedKind = "Leave",
                Subject = "Haftalık izin ve çalışma planı düzeltildi",
                Body = $"{weekStart:dd.MM.yyyy} haftasında iki izinli plan tarihi kaldırıldı. Gerekçe: {trimmed}",
                SentAt = clock.GetUtcNow()
            });
        var newVersions = plans.OrderBy(p => p.Id)
            .Select(p => new WeeklyLeavePlanVersion(p.Id, p.Version)).ToArray();
        db.Audits.Add(new ProgramAudit
        {
            Actor = access.ActorId.ToString(), Faculty = ProgramRoles.ProgramFaculty,
            At = clock.GetUtcNow().UtcDateTime, RequestId = requestId,
            Action = "Üç izinli gün düzeltmesi", Record = participationId.ToString(),
            Detail = JsonSerializer.Serialize(new
            {
                Week = weekStart, Kept = keepDate,
                Removed = resolution.RemovedDates, PreviousBalance = previousBalance,
                NewBalance = newBalance, PlanVersions = newVersions,
                ProgramDatesBefore = beforeCount, ProgramDatesAfter = afterCount,
                Reason = trimmed
            })
        });
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new(participationId, weekStart, keepDate,
            resolution.RemovedDates, 2m, previousBalance, newBalance,
            newVersions, beforeCount, afterCount);
    }

    private void RecordRevision(MonthlyPlan plan, string action, string reason)
    {
        var snapshot = JsonSerializer.Serialize(new
        {
            plan.Year, plan.Month, plan.State, plan.Explanation, plan.ProfileSnapshot,
            Days = plan.Days.OrderBy(d => d.Date).Select(d => new
            { d.Date, d.Slot, d.Hours, d.HasClass, d.StartTime, d.EndTime }),
            Exclusions = plan.Exclusions.OrderBy(e => e.Date)
                .Select(e => new { e.Date, e.Reason })
        });
        db.PlanRevisions.Add(new ProgramPlanRevision
        {
            PlanId = plan.Id, Version = plan.Version, Action = action,
            State = plan.State, SnapshotJson = snapshot, Reason = reason,
            ActorId = access.ActorId, At = clock.GetUtcNow()
        });
    }
}
