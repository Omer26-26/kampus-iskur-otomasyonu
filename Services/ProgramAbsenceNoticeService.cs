using System.Data;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

// An absence notice is a dated staff report, not a final attendance decision.
// MVC and REST use the same scope, approved-day and personal-leave checks.
public sealed class ProgramAbsenceNoticeService(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock)
{
    public async Task<ProgramAbsenceNoticeResult> CreateAsync(Guid participationId,
        DateOnly date, string? note, string requestId = "",
        Guid? expectedDayId = null, CancellationToken cancellationToken = default)
    {
        if (access.Role != ProgramRoles.ResponsibleStaff ||
            access.Faculty != ProgramRoles.ProgramFaculty)
            throw new ProgramAbsenceNoticeFailure(403,
                "Devamsızlık bildirimini yalnız sorumlu personel oluşturabilir.");
        if (string.IsNullOrWhiteSpace(note) || note.Length > 2000 ||
            date == default || date > ProgramRules.Today(clock.GetUtcNow()))
            throw new ProgramAbsenceNoticeFailure(400,
                "Geçmiş veya bugünkü çalışma günü için açıklama giriniz.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var participation = await access.Scope(db.Participations, date)
            .AnyAsync(p => p.Id == participationId && p.Student.Active &&
                p.Start <= date && (p.End == null || p.End >= date), cancellationToken);
        if (!participation)
            throw new ProgramAbsenceNoticeFailure(403,
                "Öğrenci bu tarihte yetki kapsamınızda değil.");

        var plannedDay = await db.Days.AsNoTracking()
            .Where(d => d.Plan.ParticipationId == participationId && d.Date == date &&
                (expectedDayId == null || d.Id == expectedDayId))
            .Select(d => new { d.Id, d.Plan.State }).SingleOrDefaultAsync(cancellationToken);
        if (expectedDayId.HasValue && plannedDay is null)
            throw new ProgramAbsenceNoticeFailure(404, "Plan günü bulunamadı.");
        if (plannedDay is null || plannedDay.State != "Onaylandı" ||
            await db.Leaves.AnyAsync(l => l.ParticipationId == participationId &&
                l.State == "Onaylandı" && l.Type == "İzin" &&
                l.Start <= date && l.End >= date, cancellationToken))
            throw new ProgramAbsenceNoticeFailure(409,
                "Devamsızlık bildirimi yalnız izinli olmayan onaylı çalışma günü için yapılabilir.");

        var notice = new ProgramNotice
        {
            ParticipationId = participationId, Date = date,
            Message = note, By = access.ActorId,
            State = "Birimde", At = clock.GetUtcNow().UtcDateTime
        };
        db.Notices.Add(notice);
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime,
            Actor = access.ActorId.ToString(), Faculty = ProgramRoles.ProgramFaculty,
            RequestId = requestId, Action = "Birime devamsızlık bildirimi",
            Record = participationId.ToString(),
            Detail = JsonSerializer.Serialize(new
            { NoticeId = notice.Id, Date = date, PlannedDayId = plannedDay.Id })
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            throw new ProgramAbsenceNoticeFailure(409,
                "Bildirim kaydı aynı anda değişti; lütfen tekrar deneyiniz.");
        }
        return new ProgramAbsenceNoticeResult(notice.Id, participationId,
            plannedDay.Id, date, notice.Message, notice.State, notice.At,
            notice.By);
    }
}

public sealed record ProgramAbsenceNoticeResult(Guid NoticeId, Guid ParticipationId,
    Guid PlannedDayId, DateOnly Date, string Note, string State, DateTime At,
    Guid CreatedBy);

public sealed class ProgramAbsenceNoticeFailure(int statusCode, string message)
    : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
