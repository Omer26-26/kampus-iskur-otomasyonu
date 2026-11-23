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

public sealed class LeaveEntitlementFailure(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
