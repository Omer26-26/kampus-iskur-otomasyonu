using System.Data;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

// The web form and REST endpoints use the same dated authorization and task history.
public sealed class ProgramTaskService(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock)
{
    private DateOnly Today => ProgramRules.Today(clock.GetUtcNow());

    public async Task<IReadOnlyList<ProgramTask>> ListAsync(Guid participationId,
        CancellationToken cancellationToken = default)
    {
        var participation = await db.Participations.AsNoTracking()
            .Include(p => p.Student).SingleOrDefaultAsync(p => p.Id == participationId &&
                p.Student.Faculty == ProgramRoles.ProgramFaculty, cancellationToken);
        if (participation is null)
            throw new ProgramTaskFailure(403, "Katılım yetki kapsamınızda değil.");
        if (access.Role == ProgramRoles.Student)
        {
            if (access.ProgramStudentId != participation.StudentId)
                throw new ProgramTaskFailure(403, "Başka öğrencinin görevleri görülemez.");
        }
        else if (access.Role is not (ProgramRoles.Secretary or
                     ProgramRoles.UnitResponsible or ProgramRoles.ResponsibleStaff or
                     ProgramRoles.TechnicalAdmin))
            throw new ProgramTaskFailure(403, "Görev okuma yetkiniz yok.");

        var tasks = await db.Tasks.AsNoTracking().Include(t => t.Evaluations)
            .Where(t => t.ParticipationId == participationId)
            .OrderBy(t => t.Due).ThenBy(t => t.Id).ToListAsync(cancellationToken);
        if (access.Role is ProgramRoles.UnitResponsible or ProgramRoles.ResponsibleStaff)
        {
            var visibleDates = new HashSet<DateOnly>();
            foreach (var date in tasks.Select(t => t.Due).Distinct())
                if (await access.Scope(db.Participations, date).AnyAsync(
                    p => p.Id == participationId, cancellationToken))
                    visibleDates.Add(date);
            tasks = tasks.Where(t => visibleDates.Contains(t.Due)).ToList();
            if (tasks.Count == 0 &&
                !await access.Scope(db.Participations).AnyAsync(
                    p => p.Id == participationId, cancellationToken))
                throw new ProgramTaskFailure(403, "Katılım yetki kapsamınızda değil.");
        }
        return tasks;
    }

    public async Task<ProgramTask> CreateAsync(Guid participationId,
        string? description, DateOnly due, string requestId = "",
        CancellationToken cancellationToken = default)
    {
        if (!ProgramWorkspace.CanAssignTask(access.Role))
            throw new ProgramTaskFailure(403, "Görev atama yetkiniz yok.");
        if (!ValidText(description) || due < Today)
            throw new ProgramTaskFailure(400, "Görev açıklaması veya son tarih geçersiz.");
        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var participation = await access.Scope(db.Participations.Include(p => p.Student))
            .SingleOrDefaultAsync(p => p.Id == participationId, cancellationToken);
        if (participation is null || !participation.Student.Active ||
            due < participation.Start ||
            participation.End is DateOnly end && due > end ||
            participation.PlannedEnd is DateOnly plannedEnd && due > plannedEnd ||
            !await access.Scope(db.Participations, due).AnyAsync(
                p => p.Id == participationId, cancellationToken))
            throw new ProgramTaskFailure(403,
                "Katılım veya görev tarihi yetki kapsamınızda değil.");
        var task = new ProgramTask
        {
            ParticipationId = participationId,
            Description = description!, Due = due, AssignedBy = access.ActorId,
            AssignedAt = clock.GetUtcNow().UtcDateTime
        };
        db.Tasks.Add(task);
        Audit("Görev atama", task.Id, requestId);
        await SaveAsync(tx, cancellationToken);
        return task;
    }

    // Completion is deliberately excluded here; evaluations are the historical decision ledger.
    public async Task<ProgramTask> UpdateAsync(Guid taskId, string? description,
        DateOnly? due, string? reason, string requestId = "",
        CancellationToken cancellationToken = default)
    {
        if (!ProgramWorkspace.CanAssignTask(access.Role))
            throw new ProgramTaskFailure(403, "Görev düzenleme yetkiniz yok.");
        if (!ValidText(reason) || description is not null && !ValidText(description))
            throw new ProgramTaskFailure(400, "Düzenleme gerekçesi veya açıklama geçersiz.");
        if (description is null && due is null)
            throw new ProgramTaskFailure(400,
                "Açıklama veya son tarih alanlarından biri verilmelidir.");
        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var task = await db.Tasks.Include(t => t.Participation)
            .ThenInclude(p => p.Student).SingleOrDefaultAsync(t => t.Id == taskId,
                cancellationToken);
        if (task is null || task.Participation.Student.Faculty != ProgramRoles.ProgramFaculty)
            throw new ProgramTaskFailure(403, "Görev yetki kapsamınızda değil.");
        var newDue = due ?? task.Due;
        if (!await CanWriteForDate(task.ParticipationId, task.Due, cancellationToken) ||
            !await CanWriteForDate(task.ParticipationId, newDue, cancellationToken))
            throw new ProgramTaskFailure(403, "Görev tarihi yetki kapsamınızda değil.");
        if (!task.Participation.Student.Active ||
            task.Participation.End is DateOnly end && Today > end ||
            task.Participation.PlannedEnd is DateOnly plannedEnd && Today > plannedEnd)
            throw new ProgramTaskFailure(409, "Pasif veya bitmiş katılımın görevi düzenlenemez.");
        if (newDue < Today || newDue < task.Participation.Start ||
            task.Participation.End is DateOnly endDate && newDue > endDate ||
            task.Participation.PlannedEnd is DateOnly plannedEndDate && newDue > plannedEndDate)
            throw new ProgramTaskFailure(400, "Yeni görev tarihi geçerli katılım aralığında ve bugünden itibaren olmalıdır.");
        if (task.Completed || await db.Evaluations.AnyAsync(e => e.TaskId == task.Id,
                cancellationToken))
            throw new ProgramTaskFailure(409,
                "Değerlendirilmiş görev değiştirilemez; geçmiş değerlendirmeler korunur.");
        var newDescription = description ?? task.Description;
        if (newDue == task.Due && newDescription == task.Description)
            throw new ProgramTaskFailure(409, "Görevde değişiklik yok.");
        var before = new { task.Description, task.Due };
        task.Description = newDescription;
        task.Due = newDue;
        Audit("Görev düzenleme", task.Id, requestId,
            JsonSerializer.Serialize(new { Previous = before, task.Description,
                task.Due, Reason = reason!.Trim() }));
        await SaveAsync(tx, cancellationToken);
        return task;
    }

    public async Task<TaskEvaluation> EvaluateAsync(Guid taskId,
        string? note, bool? completed, string requestId = "",
        CancellationToken cancellationToken = default)
    {
        if (access.Role is not (ProgramRoles.UnitResponsible or
                ProgramRoles.ResponsibleStaff))
            throw new ProgramTaskFailure(403, "Görev değerlendirme yetkiniz yok.");
        if (!ValidText(note))
            throw new ProgramTaskFailure(400, "Değerlendirme notu gereklidir.");
        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var task = await db.Tasks.Include(t => t.Participation)
            .ThenInclude(p => p.Student).SingleOrDefaultAsync(t => t.Id == taskId,
                cancellationToken);
        if (task is null || task.Participation.Student.Faculty != ProgramRoles.ProgramFaculty ||
            !await access.Scope(db.Participations).AnyAsync(
                p => p.Id == task.ParticipationId, cancellationToken) ||
            !await access.Scope(db.Participations, task.Due).AnyAsync(
                p => p.Id == task.ParticipationId && p.Student.Active &&
                    task.Due >= p.Start && (p.End == null || task.Due <= p.End),
                cancellationToken))
            throw new ProgramTaskFailure(403,
                "Görevin tarihli öğrenci kapsamı yetkinizde değil.");
        var finalCompleted = completed ?? task.Completed;
        var evaluation = new TaskEvaluation
        {
            TaskId = taskId, By = access.ActorId, Note = note!,
            Completed = finalCompleted, At = clock.GetUtcNow().UtcDateTime
        };
        db.Evaluations.Add(evaluation);
        task.Completed = finalCompleted;
        if (completed is not null)
            task.CompletedAt = finalCompleted ? clock.GetUtcNow().UtcDateTime : null;
        Audit("Görev değerlendirmesi", taskId, requestId);
        await SaveAsync(tx, cancellationToken);
        return evaluation;
    }

    private async Task<bool> CanWriteForDate(Guid participationId, DateOnly date,
        CancellationToken cancellationToken) =>
        await access.Scope(db.Participations).AnyAsync(p => p.Id == participationId,
            cancellationToken) &&
        await access.Scope(db.Participations, date).AnyAsync(p => p.Id == participationId,
            cancellationToken);

    private void Audit(string action, Guid record, string requestId, string detail = "") =>
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime, Actor = access.ActorId.ToString(),
            Faculty = access.Role == ProgramRoles.TechnicalAdmin ? null : access.Faculty,
            RequestId = requestId, Action = action,
            Record = record.ToString(), Detail = detail
        });

    private async Task SaveAsync(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction tx,
        CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new ProgramTaskFailure(409,
                "Eşzamanlı görev işlemi var; sayfayı yenileyiniz.");
        }
    }

    private static bool ValidText(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= 2000;
}

public sealed class ProgramTaskFailure(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
