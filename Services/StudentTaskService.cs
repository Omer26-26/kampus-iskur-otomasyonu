using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Security;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public static class StudentTaskStatus
{
    public const string Assigned = "Assigned";
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";

    public static bool CanStudentTransition(string current, string next) =>
        current == Assigned && next is InProgress or Completed ||
        current == InProgress && next == Completed;

    public static string Label(string status) => status switch
    {
        Assigned => "Atandı", InProgress => "Üzerinde çalışılıyor",
        Completed => "Tamamlandı", Cancelled => "İptal edildi", _ => status
    };
}

public static class StudentTaskRules
{
    public static bool CanAssign(AppUser actor, StudentProfile student, ProgramParticipation participation) =>
        actor.IsActive && student.User.IsActive && participation.Status == "Active" &&
        participation.StudentProfileId == student.Id && actor.Role switch
        {
            RoleNames.Advisor => participation.AdvisorAssignments.Any(a =>
                a.AdvisorUserId == actor.Id && a.EndDate is null),
            RoleNames.DepartmentHead => actor.DepartmentId.HasValue && actor.DepartmentId == student.DepartmentId,
            RoleNames.FacultySecretary or RoleNames.DeanOffice or RoleNames.FacultyAdministration or
                RoleNames.Coordinator => true,
            _ => false
        };

    public static string? Validate(TaskCreateInput input, ProgramParticipation participation, DateOnly today)
    {
        var title = input.Title?.Trim() ?? string.Empty;
        var description = input.Description?.Trim() ?? string.Empty;
        if (title.Length is < 5 or > 120) return "Görev başlığı 5–120 karakter olmalıdır.";
        if (description.Length is < 10 or > 1500) return "Görev açıklaması 10–1500 karakter olmalıdır.";
        if (input.Priority is not ("Normal" or "High")) return "Geçerli bir öncelik seçin.";
        if (input.DueDate < today || input.DueDate > today.AddYears(1))
            return "Son tarih bugünden itibaren bir yıl içinde olmalıdır.";
        if (input.DueDate < participation.StartDate ||
            participation.EndDate.HasValue && input.DueDate > participation.EndDate.Value)
            return "Son tarih öğrencinin katılım dönemi içinde olmalıdır.";
        return null;
    }
}

public sealed class StudentTaskService(IskurDbContext db)
{
    public async Task<StaffTaskPageViewModel> GetStaffPageAsync(string actorEmail, Guid? selectedStudentId = null)
    {
        var actor = await ActorAsync(actorEmail);
        if (actor is null) return new StaffTaskPageViewModel();
        var scope = ScopedParticipations(actor);
        var activeOptions = await scope.Where(p => p.Status == "Active" && p.StudentProfile.User.IsActive)
            .OrderByDescending(p => p.StartDate)
            .Select(p => new TaskStudentOption(p.StudentProfileId, p.StudentProfile.User.DisplayName,
                p.StudentProfile.StudentNumber, p.StudentProfile.Department.Name,
                p.WorkUnit != null ? p.WorkUnit.Name : "Atanmadı"))
            .AsNoTracking().ToListAsync();
        var students = activeOptions.DistinctBy(s => s.Id).OrderBy(s => s.Name).ToList();
        var tasks = await db.StudentTasks.AsNoTracking()
            .Where(t => scope.Any(p => p.Id == t.ProgramParticipationId))
            .Include(t => t.ProgramParticipation).ThenInclude(p => p.StudentProfile).ThenInclude(s => s.User)
            .Include(t => t.ProgramParticipation).ThenInclude(p => p.WorkUnit)
            .Include(t => t.AssignedByUser)
            .OrderBy(t => t.Status == StudentTaskStatus.Completed || t.Status == StudentTaskStatus.Cancelled ? 1 : 0)
            .ThenBy(t => t.DueDate).ThenByDescending(t => t.CreatedAt)
            .Take(200).ToListAsync();
        return new StaffTaskPageViewModel
        {
            NewTask = new TaskCreateInput
            {
                StudentProfileId = selectedStudentId is Guid id && students.Any(s => s.Id == id) ? id : Guid.Empty,
                DueDate = DateOnly.FromDateTime(DateTime.Today).AddDays(7)
            },
            Students = students,
            Tasks = tasks.Select(Row).ToArray()
        };
    }

    public async Task<StudentTaskPageViewModel> GetOwnPageAsync(string studentEmail)
    {
        var tasks = await db.StudentTasks.AsNoTracking()
            .Where(t => t.ProgramParticipation.StudentProfile.User.Email == studentEmail &&
                t.ProgramParticipation.StudentProfile.User.IsActive)
            .Include(t => t.ProgramParticipation).ThenInclude(p => p.StudentProfile).ThenInclude(s => s.User)
            .Include(t => t.ProgramParticipation).ThenInclude(p => p.WorkUnit)
            .Include(t => t.AssignedByUser)
            .OrderBy(t => t.Status == StudentTaskStatus.Completed || t.Status == StudentTaskStatus.Cancelled ? 1 : 0)
            .ThenBy(t => t.DueDate).ThenByDescending(t => t.CreatedAt)
            .Take(200).ToListAsync();
        return new StudentTaskPageViewModel { Tasks = tasks.Select(Row).ToArray() };
    }

    public async Task<string?> CreateAsync(string actorEmail, TaskCreateInput input)
    {
        var actor = await ActorAsync(actorEmail);
        if (actor is null) return "Oturum kullanıcısı bulunamadı.";
        var participation = await ScopedParticipations(actor)
            .Include(p => p.StudentProfile).ThenInclude(s => s.User)
            .Include(p => p.AdvisorAssignments)
            .Where(p => p.StudentProfileId == input.StudentProfileId && p.Status == "Active")
            .OrderByDescending(p => p.StartDate).FirstOrDefaultAsync();
        if (participation is null ||
            !StudentTaskRules.CanAssign(actor, participation.StudentProfile, participation))
            return "Bu öğrenciye görev atama yetkiniz yok veya aktif katılımı bulunamadı.";
        var error = StudentTaskRules.Validate(input, participation, DateOnly.FromDateTime(DateTime.Today));
        if (error is not null) return error;
        var task = new StudentTask
        {
            Id = Guid.NewGuid(), ProgramParticipationId = participation.Id,
            AssignedByUserId = actor.Id, Title = input.Title.Trim(),
            Description = input.Description.Trim(), DueDate = input.DueDate,
            Priority = input.Priority, Status = StudentTaskStatus.Assigned,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.StudentTasks.Add(task);
        db.AuditEvents.Add(Audit(actor.Id, "StudentTaskAssigned", task.Id,
            $"StudentProfile={input.StudentProfileId};DueDate={input.DueDate:yyyy-MM-dd}"));
        await db.SaveChangesAsync();
        return null;
    }

    public async Task<string?> SetOwnStatusAsync(string studentEmail, Guid taskId, string nextStatus)
    {
        var task = await db.StudentTasks
            .Include(t => t.ProgramParticipation).ThenInclude(p => p.StudentProfile).ThenInclude(s => s.User)
            .FirstOrDefaultAsync(t => t.Id == taskId &&
                t.ProgramParticipation.StudentProfile.User.Email == studentEmail &&
                t.ProgramParticipation.StudentProfile.User.IsActive);
        if (task is null) return "Görev bulunamadı.";
        if (!StudentTaskStatus.CanStudentTransition(task.Status, nextStatus))
            return "Bu durum değişikliği yapılamaz.";
        var now = DateTimeOffset.UtcNow;
        task.Status = nextStatus;
        if (nextStatus == StudentTaskStatus.InProgress) task.StartedAt = now;
        if (nextStatus == StudentTaskStatus.Completed) task.CompletedAt = now;
        db.AuditEvents.Add(Audit(task.ProgramParticipation.StudentProfile.UserId,
            nextStatus == StudentTaskStatus.Completed ? "StudentTaskCompleted" : "StudentTaskStarted", task.Id, null));
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return "Görev başka bir oturumda değişti; sayfayı yenileyin."; }
        return null;
    }

    public async Task<string?> CancelAsync(string actorEmail, Guid taskId)
    {
        var actor = await ActorAsync(actorEmail);
        if (actor is null) return "Oturum kullanıcısı bulunamadı.";
        var scope = ScopedParticipations(actor);
        var task = await db.StudentTasks.FirstOrDefaultAsync(t => t.Id == taskId &&
            scope.Any(p => p.Id == t.ProgramParticipationId));
        if (task is null) return "Görev bulunamadı veya erişim izniniz yok.";
        if (task.Status is StudentTaskStatus.Completed or StudentTaskStatus.Cancelled)
            return "Tamamlanan veya iptal edilen görev yeniden iptal edilemez.";
        task.Status = StudentTaskStatus.Cancelled;
        task.CancelledAt = DateTimeOffset.UtcNow;
        db.AuditEvents.Add(Audit(actor.Id, "StudentTaskCancelled", task.Id, null));
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return "Görev başka bir oturumda değişti; sayfayı yenileyin."; }
        return null;
    }

    private Task<AppUser?> ActorAsync(string email) => db.Users.AsNoTracking()
        .FirstOrDefaultAsync(u => u.Email == email && u.IsActive);

    private IQueryable<ProgramParticipation> ScopedParticipations(AppUser actor)
    {
        var query = db.ProgramParticipations.AsQueryable();
        return actor.Role switch
        {
            RoleNames.Advisor => query.Where(p => p.AdvisorAssignments.Any(a =>
                a.AdvisorUserId == actor.Id && a.EndDate == null)),
            RoleNames.DepartmentHead when actor.DepartmentId.HasValue =>
                query.Where(p => p.StudentProfile.DepartmentId == actor.DepartmentId),
            RoleNames.Coordinator or RoleNames.FacultySecretary or RoleNames.DeanOffice or
                RoleNames.FacultyAdministration => query,
            _ => query.Where(_ => false)
        };
    }

    private static StudentTaskRow Row(StudentTask task) => new(task.Id,
        task.ProgramParticipation.StudentProfileId,
        task.ProgramParticipation.StudentProfile.User.DisplayName,
        task.ProgramParticipation.StudentProfile.StudentNumber,
        task.ProgramParticipation.WorkUnit?.Name ?? "Atanmadı",
        task.AssignedByUser.DisplayName, task.Title, task.Description, task.DueDate,
        task.Priority, task.Status, task.CreatedAt, task.StartedAt, task.CompletedAt);

    private static AuditEvent Audit(Guid actorId, string action, Guid taskId, string? reason) => new()
    {
        Id = Guid.NewGuid(), ActorUserId = actorId, Action = action,
        EntityType = "StudentTask", EntityId = taskId.ToString(),
        OccurredAt = DateTimeOffset.UtcNow, Reason = reason
    };
}
