using System.Data;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Security;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

// 10 günlük hak ve tek günlük talep, yetkili birim doğrulayıncaya kadar yalnızca demo varsayımıdır.
public sealed record LeavePolicy(int OpeningDays = 10, int LowBalanceWarningDays = 2)
{
    public string? ValidateReason(string? reason) => string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 10
        ? "Gerekçeyi en az 10 karakterle açıklayın. Sağlık tanısı veya hassas bilgi yazmayın."
        : reason.Trim().Length > 500 ? "Gerekçe en fazla 500 karakter olabilir." : null;

    public bool CanRequest(int remainingDays, int pendingDays) => remainingDays - pendingDays > 0;
    public int Remaining(int openingDays, IEnumerable<int> movementDays) => openingDays + movementDays.Sum();
}

public sealed class LeaveService(IskurDbContext db)
{
    public async Task<StudentLeaveViewModel> GetOwnAsync(string email)
    {
        var participation = await ActiveParticipation(email).AsNoTracking().FirstOrDefaultAsync();
        if (participation is null) return new StudentLeaveViewModel();
        var policy = await GetPolicyAsync(participation.StartDate);
        var requests = await db.LeaveRequests.AsNoTracking()
            .Include(x => x.ProgramParticipation)
            .Where(x => x.ProgramParticipationId == participation.Id)
            .OrderByDescending(x => x.RequestedAt).ToListAsync();
        var movements = await db.LeaveBalanceMovements.AsNoTracking()
            .Where(x => x.ProgramParticipationId == participation.Id)
            .OrderByDescending(x => x.OccurredAt).ToListAsync();
        var opening = movements.Any(x => x.Kind == "OpeningGrant")
            ? movements.Where(x => x.Kind == "OpeningGrant").Sum(x => x.Days) : policy.OpeningDays;
        var used = -movements.Where(x => x.Kind == "ApprovedLeave").Sum(x => x.Days);
        var pending = requests.Count(x => x.Status == LeaveStatus.Pending);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var eligible = await db.PlannedWorkDays.AsNoTracking()
            .Where(x => x.MonthlyWorkPlan.ProgramParticipationId == participation.Id
                && x.MonthlyWorkPlan.Status == MonthlyPlanStatus.Approved && x.Date >= today
                && x.DayPart == "Full"
                && (!participation.EndDate.HasValue || x.Date <= participation.EndDate.Value))
            .OrderBy(x => x.Date).Select(x => x.Date).ToListAsync();
        var occupied = requests.Where(x => x.Status is LeaveStatus.Pending or LeaveStatus.Approved)
            .Select(x => x.Date).ToHashSet();
        return new StudentLeaveViewModel
        {
            TermCode = participation.TermCode, EntitlementDays = opening,
            UsedDays = used, RemainingDays = policy.Remaining(opening, movements.Where(x => x.Kind != "OpeningGrant").Select(x => x.Days)), PendingDays = pending,
            LowBalanceWarningDays = policy.LowBalanceWarningDays,
            EligibleDates = eligible.Where(x => !occupied.Contains(x)).ToArray(),
            Requests = requests.Select(x => Row(x, participation.StudentProfile.User)).ToArray(),
            Movements = movements.Select(x => new LeaveMovementRow(x.OccurredAt, x.Kind, x.Days,
                x.Kind == "OpeningGrant" ? "Dönem açılış hakkı · demo" : "Onaylı izin kullanımı")).ToArray()
        };
    }

    public async Task<string?> RequestAsync(string email, DateOnly date, string? reason)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var participation = await ActiveParticipation(email).FirstOrDefaultAsync();
        if (participation is null) return "Aktif katılım kaydı bulunamadı.";
        var policy = await GetPolicyAsync(participation.StartDate);
        var reasonError = policy.ValidateReason(reason);
        if (reasonError is not null) return reasonError;
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (date < today || date < participation.StartDate ||
            (participation.EndDate.HasValue && date > participation.EndDate.Value))
            return "İzin tarihi gelecekte ve aktif katılım dönemi içinde olmalıdır.";
        if (!await db.PlannedWorkDays.AnyAsync(x => x.Date == date
            && x.MonthlyWorkPlan.ProgramParticipationId == participation.Id
            && x.MonthlyWorkPlan.Status == MonthlyPlanStatus.Approved && x.DayPart == "Full"))
            return "Yalnızca onaylı plandaki tam çalışma günü için izin istenebilir (demo varsayımı).";
        if (await db.LeaveRequests.AnyAsync(x => x.ProgramParticipationId == participation.Id && x.Date == date
            && (x.Status == LeaveStatus.Pending || x.Status == LeaveStatus.Approved)))
            return "Bu gün için zaten açık veya onaylı bir izin talebi var.";
        var remaining = await BalanceAsync(participation.Id, policy);
        var pending = await db.LeaveRequests.CountAsync(x => x.ProgramParticipationId == participation.Id && x.Status == LeaveStatus.Pending);
        if (!policy.CanRequest(remaining, pending)) return "Açık talepler düşüldüğünde kullanılabilir demo izin hakkı kalmıyor.";
        await EnsureOpeningAsync(participation.Id, policy, participation.StudentProfile.UserId);
        var request = new LeaveRequest
        {
            Id = Guid.NewGuid(), ProgramParticipationId = participation.Id, Date = date,
            Reason = reason!.Trim(), Status = LeaveStatus.Pending, RequestedAt = DateTimeOffset.UtcNow
        };
        db.LeaveRequests.Add(request);
        db.AuditEvents.Add(Audit(participation.StudentProfile.UserId, "LeaveRequested", request.Id, date.ToString("yyyy-MM-dd")));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return null;
    }

    public async Task<LeaveReviewViewModel> GetReviewAsync()
    {
        var requests = await db.LeaveRequests.AsNoTracking()
            .Include(x => x.ProgramParticipation).ThenInclude(x => x.StudentProfile).ThenInclude(x => x.User)
            .OrderBy(x => x.Status == LeaveStatus.Pending ? 0 : 1).ThenByDescending(x => x.RequestedAt)
            .Take(100).ToListAsync();
        return new LeaveReviewViewModel
        {
            Requests = requests.Select(x => Row(x, x.ProgramParticipation.StudentProfile.User)).ToArray()
        };
    }

    public async Task<string?> DecideAsync(Guid id, string actorEmail, string decision, string? note)
    {
        var actor = await db.Users.FirstOrDefaultAsync(x => x.Email == actorEmail && x.IsActive);
        if (actor is null || !MonthlyPlanStatus.IsReviewer(actor.Role)) return "İzin kararı için yetkiniz yok.";
        if (decision is not (LeaveStatus.Approved or LeaveStatus.Rejected)) return "Geçerli karar seçin.";
        var trimmedNote = note?.Trim();
        if (trimmedNote?.Length > 500) return "Karar notu en fazla 500 karakter olabilir.";
        if (decision == LeaveStatus.Rejected && string.IsNullOrWhiteSpace(trimmedNote))
            return "Ret için gerekçe yazın.";
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var request = await db.LeaveRequests.Include(x => x.ProgramParticipation)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (request is null) return "İzin talebi bulunamadı.";
        if (request.Status != LeaveStatus.Pending) return "Yalnızca karar bekleyen talep sonuçlandırılabilir.";
        if (decision == LeaveStatus.Approved)
        {
            var policy = await GetPolicyAsync(request.ProgramParticipation.StartDate);
            await EnsureOpeningAsync(request.ProgramParticipationId, policy, actor.Id);
            if (await BalanceAsync(request.ProgramParticipationId, policy) < 1)
                return "Dönem izin bakiyesi yetersiz; onay verilemez.";
            db.LeaveBalanceMovements.Add(new LeaveBalanceMovement
            {
                Id = Guid.NewGuid(), ProgramParticipationId = request.ProgramParticipationId,
                LeaveRequestId = request.Id, Days = -1, Kind = "ApprovedLeave",
                OccurredAt = DateTimeOffset.UtcNow, ActorUserId = actor.Id
            });
        }
        request.Status = decision;
        request.DecisionNote = trimmedNote;
        request.DecidedAt = DateTimeOffset.UtcNow;
        request.DecidedByUserId = actor.Id;
        db.AuditEvents.Add(Audit(actor.Id, decision == LeaveStatus.Approved ? "LeaveApproved" : "LeaveRejected",
            request.Id, trimmedNote));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return null;
    }

    private IQueryable<ProgramParticipation> ActiveParticipation(string email) => db.ProgramParticipations
        .Include(x => x.StudentProfile).ThenInclude(x => x.User)
        .Where(x => x.StudentProfile.User.Email == email && x.Status == "Active")
        .OrderByDescending(x => x.StartDate);

    private async Task<LeavePolicy> GetPolicyAsync(DateOnly date)
    {
        var settings = await db.ProgramSettings.AsNoTracking()
            .Where(x => x.Key.StartsWith("Leave.") && x.EffectiveFrom <= date &&
                (x.EffectiveUntil == null || x.EffectiveUntil >= date))
            .OrderByDescending(x => x.EffectiveFrom).ToListAsync();
        var values = settings.GroupBy(x => x.Key).ToDictionary(x => x.Key, x => x.First().Value);
        int Number(string key, int fallback, int min) => values.TryGetValue("Leave." + key, out var raw)
            && int.TryParse(raw, out var value) && value >= min && value <= 365 ? value : fallback;
        return new LeavePolicy(Number("OpeningDays", 10, 1), Number("LowBalanceWarningDays", 2, 0));
    }

    private async Task<int> BalanceAsync(Guid participationId, LeavePolicy policy)
    {
        var movements = await db.LeaveBalanceMovements.AsNoTracking()
            .Where(x => x.ProgramParticipationId == participationId).ToListAsync();
        var opening = movements.Any(x => x.Kind == "OpeningGrant")
            ? movements.Where(x => x.Kind == "OpeningGrant").Sum(x => x.Days) : policy.OpeningDays;
        return policy.Remaining(opening, movements.Where(x => x.Kind != "OpeningGrant").Select(x => x.Days));
    }

    private async Task EnsureOpeningAsync(Guid participationId, LeavePolicy policy, Guid actorId)
    {
        if (await db.LeaveBalanceMovements.AnyAsync(x => x.ProgramParticipationId == participationId && x.Kind == "OpeningGrant"))
            return;
        db.LeaveBalanceMovements.Add(new LeaveBalanceMovement
        {
            Id = Guid.NewGuid(), ProgramParticipationId = participationId, Kind = "OpeningGrant",
            Days = policy.OpeningDays, OccurredAt = DateTimeOffset.UtcNow, ActorUserId = actorId
        });
        await db.SaveChangesAsync();
    }

    private static LeaveRequestRow Row(LeaveRequest request, AppUser user) => new(request.Id,
        user.DisplayName, user.Email, request.ProgramParticipation.TermCode, request.Date,
        request.Reason, request.Status, request.RequestedAt, request.DecidedAt, request.DecisionNote);

    private static AuditEvent Audit(Guid actorId, string action, Guid id, string? reason) => new()
    {
        Id = Guid.NewGuid(), ActorUserId = actorId, Action = action, EntityType = "LeaveRequest",
        EntityId = id.ToString(), Reason = reason, OccurredAt = DateTimeOffset.UtcNow
    };
}
