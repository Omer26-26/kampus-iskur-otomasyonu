using System.Data;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

// The MVC form and JSON endpoint announce a training through the same transaction.
public sealed class ProgramTrainingAnnouncementService(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock)
{
    public async Task<ProgramTraining> CreateAsync(DateOnly date, string? title,
        string? announcement, string requestId = "", CancellationToken cancellationToken = default)
    {
        if (access.Role != ProgramRoles.Secretary || access.Faculty != TrainingRules.ProgramFaculty)
            throw new TrainingAnnouncementFailure(403,
                "Ortak eğitimi yalnız Teknoloji Fakültesi sekreteri ilan edebilir.");
        title = title?.Trim() ?? "";
        announcement = announcement?.Trim() ?? "";
        if (date == default || date.Year is < 2000 or > 2100 ||
            title.Length is < 3 or > 150 || announcement.Length > 2000)
            throw new TrainingAnnouncementFailure(400, "Tarih, başlık veya duyuru geçersiz.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        if (await db.Trainings.AnyAsync(t =>
                t.Faculty == TrainingRules.ProgramFaculty && t.Date == date,
                cancellationToken))
            throw new TrainingAnnouncementFailure(409, "Bu tarihte ortak eğitim zaten kayıtlı.");

        var training = new ProgramTraining
        {
            Faculty = TrainingRules.ProgramFaculty,
            Date = date, Title = title, Announcement = announcement,
            CreatedBy = access.ActorId, CreatedAt = clock.GetUtcNow()
        };
        db.Trainings.Add(training);
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime,
            Actor = access.ActorId.ToString(),
            Faculty = TrainingRules.ProgramFaculty,
            RequestId = requestId,
            Action = "Ortak eğitim ilanı",
            Record = training.Id.ToString(),
            Detail = JsonSerializer.Serialize(new { training.Date, training.Title })
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return training;
    }
}

public sealed class TrainingAnnouncementFailure(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
