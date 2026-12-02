using System.Data;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

// MVC and JSON writes use one serializable quota decision and one audit record.
public sealed class ProgramLeaveEntitlementService(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock)
{
    public async Task<LeaveEntitlementBulkPreview> PreviewBulkAsync(
        LeaveEntitlementBulkCommand command, CancellationToken cancellationToken = default)
    {
        ValidateBulkCommand(command);
        var rows = await BuildBulkRowsAsync(command, cancellationToken);
        return new LeaveEntitlementBulkPreview(rows, rows.All(row => row.Error is null));
    }

    public async Task<IReadOnlyList<LeaveEntitlementBulkRow>> UpdateBulkAsync(
        LeaveEntitlementBulkCommand command, IReadOnlyDictionary<Guid, decimal> expectedTotals,
        string requestId = "", CancellationToken cancellationToken = default)
    {
        ValidateBulkCommand(command);
        if (expectedTotals.Count != command.ParticipationIds.Count ||
            command.ParticipationIds.Any(id => !expectedTotals.ContainsKey(id)))
            throw new LeaveEntitlementFailure(400, "Önizleme kayıtları eksik. İşlemi yeniden önizleyin.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var rows = await BuildBulkRowsAsync(command, cancellationToken);
        if (rows.Any(row => row.Error is not null))
            throw new LeaveEntitlementFailure(409,
                "Seçilen öğrencilerin birinde izin hakkı kuralı sağlanmıyor. İşlemi yeniden önizleyin.");
        if (rows.Any(row => expectedTotals[row.ParticipationId] != row.PreviousTotalDays))
            throw new LeaveEntitlementFailure(409,
                "Önizlemeden sonra bir izin hakkı değişti. İşlemi yeniden önizleyin.");

        var byId = await access.Scope(db.Participations.Include(p => p.Student))
            .Where(p => command.ParticipationIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, cancellationToken);
        var bulkId = Guid.NewGuid();
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var row in rows.Where(row => row.PreviousTotalDays != row.TotalDays))
        {
            byId[row.ParticipationId].LeaveEntitlement = row.TotalDays;
            db.Audits.Add(new ProgramAudit
            {
                At = now,
                Actor = access.ActorId.ToString(),
                Faculty = ProgramRoles.ProgramFaculty,
                RequestId = requestId,
                Action = "Toplu öğrenci izin kotası",
                Record = row.ParticipationId.ToString(),
                Detail = JsonSerializer.Serialize(new
                {
                    BulkId = bulkId,
                    Operation = command.Operation,
                    Amount = command.Amount,
                    Previous = row.PreviousTotalDays,
                    Current = row.TotalDays,
                    Allocated = row.AllocatedDays,
                    Reason = command.Reason.Trim()
                })
            });
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return rows;
    }

    private void ValidateBulkCommand(LeaveEntitlementBulkCommand command)
    {
        if (access.Role != ProgramRoles.Secretary || access.Faculty != ProgramRoles.ProgramFaculty)
            throw new LeaveEntitlementFailure(403, "İzin kotasını yalnız fakülte sekreteri düzenleyebilir.");
        if (command.ParticipationIds.Count is < 1 or > 200 ||
            command.ParticipationIds.Count != command.ParticipationIds.Distinct().Count())
            throw new LeaveEntitlementFailure(400, "1–200 farklı öğrenci seçin.");
        if (command.Operation is not ("increase" or "decrease" or "set"))
            throw new LeaveEntitlementFailure(400, "Değişiklik türü geçersiz.");
        if (command.Amount < (command.Operation == "set" ? 0m : 1m) ||
            command.Amount > 140m || command.Amount != decimal.Truncate(command.Amount))
            throw new LeaveEntitlementFailure(400, "Gün sayısı 0–140 arasında tam sayı olmalı; artış ve azalış en az 1 gün olmalıdır.");
        if (ProgramLeaveRules.ValidateReason(command.Reason) is string error)
            throw new LeaveEntitlementFailure(400, error);
        if (command.PeriodEnd < command.PeriodStart)
            throw new LeaveEntitlementFailure(400, "Dönem tarihleri geçersiz.");
    }

    private async Task<IReadOnlyList<LeaveEntitlementBulkRow>> BuildBulkRowsAsync(
        LeaveEntitlementBulkCommand command, CancellationToken cancellationToken)
    {
        var participations = await access.Scope(db.Participations.AsNoTracking()
                .Include(p => p.Student)
                .Where(p => command.ParticipationIds.Contains(p.Id)))
            .ToListAsync(cancellationToken);
        if (participations.Count != command.ParticipationIds.Count ||
            participations.Any(p => p.Start > command.PeriodEnd ||
                p.End is DateOnly end && end < command.PeriodStart ||
                SyntheticAccountCatalog.AllSyntheticStudentNumbers.Contains(p.Student.StudentNo) ||
                SyntheticAccountCatalog.IsSyntheticParticipation(p.Id)))
            throw new LeaveEntitlementFailure(403,
                "Seçilen katılımlardan biri dönem veya yetki kapsamı dışında.");

        var activeLeaves = await db.Leaves.AsNoTracking()
            .Where(l => command.ParticipationIds.Contains(l.ParticipationId) &&
                l.Type == "İzin" && (l.State == "Bekliyor" || l.State == "Onaylandı"))
            .ToListAsync(cancellationToken);
        var leaves = activeLeaves.GroupBy(l => l.ParticipationId)
            .ToDictionary(group => group.Key, group => group.Sum(l => l.Days));
        return participations.OrderBy(p => p.Student.Name)
            .Select(p =>
            {
                var previous = ProgramLeaveRules.Entitlement(p);
                var next = command.Operation switch
                {
                    "increase" => previous + command.Amount,
                    "decrease" => previous - command.Amount,
                    _ => command.Amount
                };
                var allocated = leaves.GetValueOrDefault(p.Id);
                var error = next < 0m || next > 140m
                    ? "Yeni hak 0–140 gün aralığı dışında."
                    : next < allocated
                        ? "Yeni hak kullanılan veya bekleyen izinlerden az."
                        : null;
                return new LeaveEntitlementBulkRow(p.Id, p.Student.Name,
                    p.Student.StudentNo, previous, next, allocated, error);
            }).ToArray();
    }

    public async Task<LeaveEntitlementUpdate> UpdateAsync(Guid participationId, decimal totalDays,
        string? reason, string requestId = "", CancellationToken cancellationToken = default)
    {
        if (access.Role != ProgramRoles.Secretary || access.Faculty != ProgramRoles.ProgramFaculty)
            throw new LeaveEntitlementFailure(403, "İzin kotasını yalnız fakülte sekreteri düzenleyebilir.");
        if (totalDays < 0 || totalDays > 140 || totalDays != decimal.Truncate(totalDays))
            throw new LeaveEntitlementFailure(400, "İzin hakkı 0–140 arasında tam gün olmalıdır.");
        if (ProgramLeaveRules.ValidateReason(reason) is string error)
            throw new LeaveEntitlementFailure(400, error);

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var participation = await access.Scope(db.Participations.Include(p => p.Student))
            .SingleOrDefaultAsync(p => p.Id == participationId, cancellationToken);
        if (participation is null)
            throw new LeaveEntitlementFailure(403, "Katılım izin kotası kapsamınızda değil.");

        var leaves = await db.Leaves.AsNoTracking()
            .Where(l => l.ParticipationId == participationId && l.Type == "İzin" &&
                        (l.State == "Bekliyor" || l.State == "Onaylandı"))
            .ToListAsync(cancellationToken);
        var allocated = leaves.Sum(l => l.Days);
        if (totalDays < allocated)
            throw new LeaveEntitlementFailure(409,
                "Yeni izin kotası kullanılan veya bekleyen izin günlerinden az olamaz.");

        var previous = ProgramLeaveRules.Entitlement(participation);
        participation.LeaveEntitlement = totalDays;
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime,
            Actor = access.ActorId.ToString(),
            Faculty = ProgramRoles.ProgramFaculty,
            RequestId = requestId,
            Action = "Öğrenci izin kotası",
            Record = participationId.ToString(),
            Detail = JsonSerializer.Serialize(new
            {
                Previous = previous, Current = totalDays, Reason = reason!.Trim()
            })
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new LeaveEntitlementUpdate(participationId, previous, totalDays,
            allocated, totalDays - allocated);
    }
}

public sealed record LeaveEntitlementUpdate(Guid ParticipationId, decimal PreviousTotalDays,
    decimal TotalDays, decimal AllocatedDays, decimal RemainingDays);

public sealed record LeaveEntitlementBulkCommand(IReadOnlyList<Guid> ParticipationIds,
    string Operation, decimal Amount, string Reason, DateOnly PeriodStart, DateOnly PeriodEnd);

public sealed record LeaveEntitlementBulkRow(Guid ParticipationId, string StudentName,
    string StudentNo, decimal PreviousTotalDays, decimal TotalDays, decimal AllocatedDays,
    string? Error);

public sealed record LeaveEntitlementBulkPreview(IReadOnlyList<LeaveEntitlementBulkRow> Rows,
    bool CanApply);

public sealed class LeaveEntitlementFailure(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
