using System.Data;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

// MVC and REST use one training attendance decision, date-limit check and audit transaction.
public sealed class ProgramTrainingVerificationService(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock)
{
    public async Task<TrainingVerificationResult> VerifyAsync(Guid trainingId,
        Guid participationId, string? note, string requestId = "",
        CancellationToken cancellationToken = default)
    {
        if (access.Role != ProgramRoles.Secretary || access.Faculty != TrainingRules.ProgramFaculty)
            throw new TrainingVerificationFailure(403,
                "Eğitim katılımını yalnız Teknoloji Fakültesi sekreteri doğrulayabilir.");
        note = note?.Trim() ?? "";
        if (note.Length > 500)
            throw new TrainingVerificationFailure(400, "Not en fazla 500 karakter olabilir.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var training = await db.Trainings.SingleOrDefaultAsync(t =>
            t.Id == trainingId && t.Faculty == TrainingRules.ProgramFaculty,
            cancellationToken);
        if (training is null)
            throw new TrainingVerificationFailure(404, "Eğitim bulunamadı.");
        if (training.Date > ProgramRules.Today(clock.GetUtcNow()))
            throw new TrainingVerificationFailure(409,
                "Gelecek eğitim için katılım doğrulanamaz.");
        var participant = await db.Participations.Include(p => p.Student)
            .SingleOrDefaultAsync(p => p.Id == participationId &&
                p.Student.Faculty == TrainingRules.ProgramFaculty, cancellationToken);
        if (participant is null)
            throw new TrainingVerificationFailure(404, "Katılım bulunamadı.");
        if (!TrainingRules.IsEligible(participant, training.Date))
            throw new TrainingVerificationFailure(409,
                "Öğrenci eğitim tarihinde aktif katılımcı değil.");
        if (await db.TrainingAttendance.AnyAsync(a => a.TrainingId == trainingId &&
            a.ParticipationId == participationId, cancellationToken))
            throw new TrainingVerificationFailure(409, "Katılım zaten doğrulanmış.");

        var plannedDates = await db.Days.AsNoTracking()
            .Where(d => d.Plan.ParticipationId == participationId && d.Plan.State == "Onaylandı")
            .Select(d => d.Date).ToListAsync(cancellationToken);
        var approvedLeaves = await db.Leaves.AsNoTracking()
            .Where(l => l.ParticipationId == participationId && l.State == "Onaylandı"
                        && l.Type == "İzin")
            .Select(l => new { l.Start, l.End }).ToListAsync(cancellationToken);
        var leaveDates = approvedLeaves.SelectMany(l =>
            Enumerable.Range(0, l.End.DayNumber - l.Start.DayNumber + 1)
                .Select(offset => l.Start.AddDays(offset)));
        var verifiedTrainingDates = await db.TrainingAttendance.AsNoTracking()
            .Where(a => a.ParticipationId == participationId &&
                a.Training.Faculty == TrainingRules.ProgramFaculty)
            .Select(a => a.Training.Date).ToListAsync(cancellationToken);
        if (ProgramRules.ValidateProgramDateLimit(
                plannedDates, verifiedTrainingDates.Append(training.Date), leaveDates)
            is string limitError)
            throw new TrainingVerificationFailure(409, limitError);

        var attendance = new TrainingAttendance
        {
            TrainingId = trainingId, ParticipationId = participationId,
            VerifiedBy = access.ActorId, VerifiedAt = clock.GetUtcNow(), Note = note
        };
        db.TrainingAttendance.Add(attendance);
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime,
            Actor = access.ActorId.ToString(),
            Faculty = TrainingRules.ProgramFaculty,
            RequestId = requestId,
            Action = "Eğitim katılımı doğrulama",
            Record = trainingId.ToString(),
            Detail = JsonSerializer.Serialize(new { participationId, training.Date,
                PilotTest = SyntheticAccountCatalog.IsSyntheticStudentNo(participant.Student.StudentNo) })
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new TrainingVerificationResult(attendance.Id, trainingId,
            participationId, training.Date, attendance.VerifiedAt, attendance.Note);
    }
}

public sealed record TrainingVerificationResult(Guid VerificationId, Guid TrainingId,
    Guid ParticipationId, DateOnly Date, DateTimeOffset VerifiedAt, string Note);

public sealed class TrainingVerificationFailure(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
