using System.Data;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

// The MVC form and REST adapter share one authorized final attendance decision.
// QR and signature rows remain evidence only; they never write payable hours here.
public sealed class ProgramAttendanceDecisionService(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock)
{
    public async Task<AttendanceDecisionResult> DecideAsync(Guid dayId, bool present,
        string? reason, decimal? actualHours, string requestId = "",
        CancellationToken cancellationToken = default)
    {
        if (access.Role is not (ProgramRoles.Secretary or ProgramRoles.UnitResponsible
            or ProgramRoles.ResponsibleStaff) || access.Faculty != ProgramRoles.ProgramFaculty)
            throw new AttendanceDecisionFailure(403, "Bu devam kararını verme yetkiniz yok.");
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 2000)
            throw new AttendanceDecisionFailure(400, "Var/yok kararı için gerekçe zorunludur.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var day = await db.Days.Include(d => d.Plan).ThenInclude(p => p.Participation)
            .ThenInclude(p => p.Student).SingleOrDefaultAsync(d => d.Id == dayId &&
                d.Plan.Participation.Student.Faculty == ProgramRoles.ProgramFaculty,
                cancellationToken);
        if (day is null || !await access.Scope(db.Participations, day.Date)
                .AnyAsync(p => p.Id == day.Plan.ParticipationId, cancellationToken))
            throw new AttendanceDecisionFailure(403, "Bu plan günü yetki kapsamınızda değil.");
        if (!day.Plan.Participation.Student.Active ||
            day.Date < day.Plan.Participation.Start ||
            day.Plan.Participation.End is DateOnly end && day.Date > end)
            throw new AttendanceDecisionFailure(409,
                "Pasif veya bitmiş katılımın devamı bu işlemle değiştirilemez.");
        if (day.Plan.State != "Onaylandı" || day.Date > ProgramRules.Today(clock.GetUtcNow()))
            throw new AttendanceDecisionFailure(400,
                "Yalnız Teknoloji Fakültesi katılımcısının bugünkü veya geçmiş onaylı plan günü değerlendirilebilir.");
        if (present && (actualHours is null || actualHours <= 0 || actualHours > day.Hours))
            throw new AttendanceDecisionFailure(400,
                "Gerçekleşen süreyi sıfırdan büyük ve plan saatini aşmayacak şekilde giriniz.");
        if (present && await db.Leaves.AnyAsync(l =>
                l.ParticipationId == day.Plan.ParticipationId && l.State == "Onaylandı" &&
                l.Start <= day.Date && l.End >= day.Date, cancellationToken))
            throw new AttendanceDecisionFailure(409,
                "Onaylı izinli güne var yazılamaz. Önce izin kaydı değerlendirilmelidir.");

        var row = await db.Attendance.SingleOrDefaultAsync(a => a.PlannedDayId == day.Id,
            cancellationToken);
        var hasEvidence = false;
        if (present)
        {
            var datedUnitId = await db.StudentUnitAssignments.AsNoTracking()
                .Where(a => a.ParticipationId == day.Plan.ParticipationId &&
                    a.Kind == "Actual" && a.From <= day.Date &&
                    (a.Until == null || a.Until >= day.Date))
                .OrderByDescending(a => a.From).Select(a => (Guid?)a.UnitId)
                .FirstOrDefaultAsync(cancellationToken);
            var unitId = datedUnitId ?? day.Plan.Participation.UnitId;
            var unit = unitId is null ? null : await db.Units.AsNoTracking()
                .SingleOrDefaultAsync(u => u.Id == unitId, cancellationToken);
            if (unit is null)
                throw new AttendanceDecisionFailure(409,
                    "Çalışma birimi bulunamadı; devam kararı için birim atamasını düzeltiniz.");
            hasEvidence = unit.OutsideFaculty || unit.AttendanceMethod == "Signature"
                ? await db.SignatureEvents.CountAsync(e => e.PlannedDayId == day.Id &&
                    e.UnitId == unit.Id, cancellationToken) == 2
                : row is { CheckoutAt: not null, WindowId: not null } &&
                  row.State is "Evidence" or "Complete";
            if (!hasEvidence && access.Role != ProgramRoles.Secretary)
                throw new AttendanceDecisionFailure(409,
                    "Giriş ve çıkış kanıtları tamamlanmadan var kararı verilemez.");
            if (!hasEvidence && reason.Trim().Length < 10)
                throw new AttendanceDecisionFailure(400,
                    "Kanıt eksikliğine yönelik sekreterlik düzeltmesinde gerekçe en az 10 karakter olmalıdır.");
        }

        var previous = row is null ? null : new
        {
            row.State, row.Hours, row.At, row.CheckoutAt, row.Reason
        };
        if (row is null)
        {
            row = new ProgramAttendance { PlannedDayId = day.Id, At = clock.GetUtcNow() };
            db.Attendance.Add(row);
        }
        row.State = "Corrected";
        row.Hours = present ? actualHours!.Value : 0;
        row.Reason = reason.Trim();
        row.CorrectedBy = access.ActorId;
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime,
            Actor = access.ActorId.ToString(),
            Faculty = day.Plan.Participation.Student.Faculty,
            RequestId = requestId,
            Action = "Devam var/yok düzeltmesi",
            Record = day.Id.ToString(),
            Detail = JsonSerializer.Serialize(new
            {
                Previous = previous, Present = present, Hours = row.Hours,
                Reason = row.Reason, Faculty = day.Plan.Participation.Student.Faculty,
                day.Date,
                PilotTest = SyntheticAccountCatalog.IsSyntheticStudentNo(
                    day.Plan.Participation.Student.StudentNo)
            })
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new AttendanceDecisionFailure(409,
                "Eşzamanlı devam işlemi var. Sayfayı yenileyerek tekrar deneyiniz.");
        }
        return new AttendanceDecisionResult(row.Id, day.Id, present, row.Hours,
            row.Reason, hasEvidence, present && !hasEvidence, row.CorrectedBy!.Value);
    }
}

public sealed record AttendanceDecisionResult(Guid AttendanceId, Guid PlannedDayId,
    bool Present, decimal ActualHours, string Reason, bool HasEvidence,
    bool SecretaryOverride, Guid CorrectedBy);

public sealed class AttendanceDecisionFailure(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
