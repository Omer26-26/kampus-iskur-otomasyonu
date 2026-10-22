using IskurOtomasyonu.Data;
using IskurOtomasyonu.Security;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public static class MonthlyPlanStatus
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string Approved = "Approved";
    public const string NeedsRevision = "NeedsRevision";

    public static bool CanEdit(string status) => status is Draft or NeedsRevision;
    public static bool CanSubmit(string status, int days) => CanEdit(status) && days > 0;
    public static bool CanReview(string status) => status == Submitted;
    public static bool IsReviewer(string role) => role is RoleNames.FacultySecretary or RoleNames.DeanOffice
        or RoleNames.FacultyAdministration or RoleNames.Coordinator;
    public static string Label(string status) => status switch
    {
        Draft => "Taslak", Submitted => "İncelemede", Approved => "Onaylandı",
        NeedsRevision => "Düzeltme istendi", _ => status
    };
}

public sealed record MonthlyPlanOverview(Guid Id, int Year, int Month, string Status, int DayCount,
    decimal Hours, string? ReviewNote, DateTimeOffset UpdatedAt);

public sealed class MonthlyPlanWorkflow(IskurDbContext db, WorkPlanPolicyProvider policies)
{
    public async Task<MonthlyPlanOverview?> GetOwnMonthAsync(string email, int year, int month)
    {
        var plan = await db.MonthlyWorkPlans.AsNoTracking().Include(x => x.Days)
            .Include(x => x.ProgramParticipation).ThenInclude(x => x.StudentProfile).ThenInclude(x => x.User)
            .FirstOrDefaultAsync(x => x.ProgramParticipation.StudentProfile.User.Email == email
                && x.Year == year && x.Month == month);
        return plan is null ? null : await ToOverviewAsync(plan);
    }

    public async Task<IReadOnlyList<MonthlyPlanOverview>> GetStudentPlansAsync(Guid studentId)
    {
        var plans = await db.MonthlyWorkPlans.AsNoTracking().Include(x => x.Days)
            .Where(x => x.ProgramParticipation.StudentProfileId == studentId)
            .OrderByDescending(x => x.Year).ThenByDescending(x => x.Month).ToListAsync();
        var result = new List<MonthlyPlanOverview>(plans.Count);
        foreach (var plan in plans) result.Add(await ToOverviewAsync(plan));
        return result;
    }

    public async Task<string?> SubmitAsync(string email, int year, int month)
    {
        var actor = await db.Users.FirstOrDefaultAsync(x => x.Email == email && x.IsActive && x.Role == RoleNames.Student);
        if (actor is null) return "Öğrenci hesabı bulunamadı.";
        var plan = await db.MonthlyWorkPlans.Include(x => x.Days)
            .FirstOrDefaultAsync(x => x.ProgramParticipation.StudentProfile.UserId == actor.Id
                && x.Year == year && x.Month == month);
        if (plan is null || plan.Days.Count == 0) return "Göndermek için bu aya en az bir çalışma günü ekleyin.";
        if (!MonthlyPlanStatus.CanSubmit(plan.Status, plan.Days.Count)) return "Yalnızca taslak veya düzeltme istenen plan gönderilebilir.";
        var policy = await policies.GetAsync(new DateOnly(year, month, 1));
        if (!policy.IsMonthEditable(new DateOnly(year, month, 1), DateOnly.FromDateTime(DateTime.Today)))
            return "Bu ayın plan gönderim aralığı kapalı (demo varsayımı).";
        // Ayın ilk/son haftası komşu aydaki günlerle birlikte değerlendirilir.
        var touchedWeeks = plan.Days.Select(x => DemoScheduleService.StartOfWeek(x.Date)).ToHashSet();
        var from = touchedWeeks.Min();
        var through = touchedWeeks.Max().AddDays(6);
        var weekDays = await db.PlannedWorkDays.AsNoTracking()
            .Where(x => x.MonthlyWorkPlan.ProgramParticipationId == plan.ProgramParticipationId
                && x.Date >= from && x.Date <= through).ToListAsync();
        var weekError = policy.ValidateActiveWeeks(weekDays
            .Where(x => touchedWeeks.Contains(DemoScheduleService.StartOfWeek(x.Date)))
            .Select(x => (x.Date, (int)(x.EndTime - x.StartTime).TotalMinutes)));
        if (weekError is not null) return weekError;

        var now = DateTimeOffset.UtcNow;
        plan.Status = MonthlyPlanStatus.Submitted;
        plan.SubmittedAt = now;
        plan.UpdatedAt = now;
        db.AuditEvents.Add(Audit(actor.Id, "MonthlyPlanSubmitted", plan.Id));
        await db.SaveChangesAsync();
        return null;
    }

    public async Task<string?> ReviewAsync(Guid planId, string actorEmail, string decision, string? note)
    {
        var actor = await db.Users.FirstOrDefaultAsync(x => x.Email == actorEmail && x.IsActive);
        if (actor is null || !MonthlyPlanStatus.IsReviewer(actor.Role)) return "Plan inceleme yetkiniz yok.";
        if (decision is not (MonthlyPlanStatus.Approved or MonthlyPlanStatus.NeedsRevision)) return "Geçerli bir karar seçin.";
        var trimmedNote = note?.Trim();
        if (trimmedNote?.Length > 1000) return "Gerekçe en fazla 1000 karakter olabilir.";
        if (decision == MonthlyPlanStatus.NeedsRevision && string.IsNullOrWhiteSpace(trimmedNote))
            return "Düzeltme için gerekçe yazın.";

        var plan = await db.MonthlyWorkPlans.FirstOrDefaultAsync(x => x.Id == planId);
        if (plan is null) return "Plan bulunamadı.";
        if (!MonthlyPlanStatus.CanReview(plan.Status)) return "Yalnızca incelemedeki plan için karar verilebilir.";
        var now = DateTimeOffset.UtcNow;
        plan.Status = decision;
        plan.UpdatedAt = now;
        plan.ApprovedAt = decision == MonthlyPlanStatus.Approved ? now : null;
        plan.ApprovedByUserId = decision == MonthlyPlanStatus.Approved ? actor.Id : null;
        var audit = Audit(actor.Id, decision == MonthlyPlanStatus.Approved ? "MonthlyPlanApproved" : "MonthlyPlanRevisionRequested", plan.Id);
        audit.Reason = trimmedNote;
        db.AuditEvents.Add(audit);
        await db.SaveChangesAsync();
        return null;
    }

    private async Task<MonthlyPlanOverview> ToOverviewAsync(MonthlyWorkPlan plan)
    {
        string? note = null;
        if (plan.Status == MonthlyPlanStatus.NeedsRevision)
            note = await db.AuditEvents.AsNoTracking()
                .Where(x => x.EntityType == "MonthlyWorkPlan" && x.EntityId == plan.Id.ToString()
                    && x.Action == "MonthlyPlanRevisionRequested")
                .OrderByDescending(x => x.OccurredAt).Select(x => x.Reason).FirstOrDefaultAsync();
        return new MonthlyPlanOverview(plan.Id, plan.Year, plan.Month, plan.Status, plan.Days.Count,
            plan.Days.Sum(x => (decimal)(x.EndTime - x.StartTime).TotalHours), note, plan.UpdatedAt);
    }

    private static AuditEvent Audit(Guid actorId, string action, Guid planId) => new()
    {
        Id = Guid.NewGuid(), ActorUserId = actorId, Action = action,
        EntityType = "MonthlyWorkPlan", EntityId = planId.ToString(), OccurredAt = DateTimeOffset.UtcNow
    };
}
