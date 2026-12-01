using System.Data;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

// One transaction and one eligibility rule for the MVC scanner and the JSON API.
// A scan is evidence of presence, never a final worked-day or payment decision.
public sealed class ProgramQrScanService(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock,
    ILogger<ProgramQrScanService> logger)
{
    private const string Faculty = ProgramRoles.ProgramFaculty;

    public async Task<ProgramQrScanResult> ScanAsync(
        string? token, Guid? expectedDayId, string requestId, CancellationToken cancellationToken = default)
    {
        if (access.Role != ProgramRoles.Student)
            return new(403, "Bu işlem yalnız öğrenciye açıktır.");
        if (string.IsNullOrEmpty(token) || token.Length > 200 ||
            !Guid.TryParseExact(token.Split('.')[0], "N", out var windowId))
        {
            AddAudit("QR reddi", "Geçersiz istek", "QR içeriği eksik veya biçimi geçersiz.", requestId);
            await db.SaveChangesAsync(cancellationToken);
            return new(400, "QR içeriği geçersiz.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var window = await db.Windows.SingleOrDefaultAsync(w => w.Id == windowId, cancellationToken);
        var now = clock.GetUtcNow();

        async Task<ProgramQrScanResult> Reject(string message, int status = 400)
        {
            await tx.RollbackAsync(cancellationToken);
            await tx.DisposeAsync();
            AddAudit("QR reddi", windowId,
                JsonSerializer.Serialize(new { Reason = message, Operation = window?.Operation }), requestId);
            await db.SaveChangesAsync(cancellationToken);
            return new(status, message);
        }

        if (window?.UnitId == null || window.Faculty != Faculty ||
            !ProgramRules.ValidToken(window, token, now) ||
            window.Operation is not ("Entry" or "Exit"))
            return await Reject("QR geçersiz veya süresi dolmuş.");

        var today = ProgramRules.Today(now);
        var scopedIds = access.Scope(db.Participations, today).Select(p => p.Id);
        var days = await db.Days.Include(d => d.Plan).ThenInclude(p => p.Participation)
            .ThenInclude(p => p.Student)
            .Where(d => d.Date == today && d.Plan.State == "Onaylandı" &&
                        d.Plan.Participation.Student.Faculty == Faculty &&
                        scopedIds.Contains(d.Plan.ParticipationId) &&
                        (expectedDayId == null || d.Id == expectedDayId))
            .ToListAsync(cancellationToken);
        var participationIds = days.Select(d => d.Plan.ParticipationId).Distinct().ToArray();
        var datedUnits = await db.StudentUnitAssignments.AsNoTracking()
            .Where(a => participationIds.Contains(a.ParticipationId) && a.Kind == "Actual" &&
                        a.From <= today && (a.Until == null || a.Until >= today))
            .OrderByDescending(a => a.From).ToListAsync(cancellationToken);
        var eligibleDays = days.Where(d => d.Plan.Participation.Student.Active &&
            (datedUnits.FirstOrDefault(a => a.ParticipationId == d.Plan.ParticipationId)?.UnitId ??
             d.Plan.Participation.UnitId) == window.UnitId &&
            d.Date >= d.Plan.Participation.Start &&
            (d.Plan.Participation.End == null || d.Date <= d.Plan.Participation.End)).ToList();
        if (eligibleDays.Count > 1)
            return await Reject("Bugün için birden fazla uygun plan kaydı var. Yetkili birimle iletişime geçiniz.");
        var day = eligibleDays.SingleOrDefault();
        if (day == null) return await Reject("Bugün onaylı planınız veya uygun katılımınız yok.");
        var unit = await db.Units.AsNoTracking().SingleOrDefaultAsync(u =>
            u.Id == window.UnitId && u.Active && u.Faculty == Faculty, cancellationToken);
        if (unit == null || unit.OutsideFaculty || unit.AttendanceMethod != "QR")
            return await Reject("Bu çalışma biriminde QR ile devam kullanılmıyor.");
        if (await db.Leaves.AnyAsync(l => l.ParticipationId == day.Plan.ParticipationId &&
            l.State == "Onaylandı" && l.Start <= today && l.End >= today, cancellationToken))
            return await Reject("Onaylı izin var.", 409);

        var attendance = await db.Attendance.SingleOrDefaultAsync(a => a.PlannedDayId == day.Id,
            cancellationToken);
        if (window.Operation == "Entry")
        {
            if (attendance != null)
                return await Reject("Bu gün için giriş veya yetkili devam kararı zaten var.", 409);
            attendance = new ProgramAttendance
            {
                PlannedDayId = day.Id, WindowId = windowId, At = now, Hours = 0,
                State = "Open", Reason = "QR girişi alındı; yetkili değerlendirmesi bekleniyor"
            };
            db.Attendance.Add(attendance);
        }
        else
        {
            if (attendance == null)
                return await Reject("Çıkıştan önce geçerli bir giriş kaydı gerekir.", 409);
            if (attendance.State != "Open" || attendance.CheckoutAt != null)
                return await Reject("Çıkış zaten kaydedildi veya yetkili devam kararı var.", 409);
            if (now <= attendance.At)
                return await Reject("Çıkış zamanı girişten sonra olmalıdır.");
            var entryWindow = await db.Windows.AsNoTracking()
                .SingleOrDefaultAsync(w => w.Id == attendance.WindowId, cancellationToken);
            if (window.GroupId == null || entryWindow?.GroupId != window.GroupId ||
                entryWindow.UnitId != window.UnitId)
                return await Reject("Giriş kaydı bu birimin giriş/çıkış oturumuna ait değil. Yetkili düzeltmesi gerekir.", 409);
            attendance.CheckoutAt = now;
            attendance.CheckoutWindowId = windowId;
            attendance.State = "Evidence";
            attendance.Hours = 0;
            attendance.Reason = "QR giriş ve çıkış kanıtı alındı; yetkili günlük kararı bekleniyor";
        }

        AddAudit(window.Operation == "Entry" ? "QR giriş" : "QR çıkış", day.Id,
            JsonSerializer.Serialize(new
            {
                AttendanceId = attendance.Id, WindowId = windowId,
                UnitId = window.UnitId, attendance.State, attendance.Hours,
                PilotTest = SyntheticAccountCatalog.IsSyntheticStudentNo(
                    day.Plan.Participation.Student.StudentNo)
            }), requestId);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException error)
        {
            logger.LogWarning(error, "Concurrent QR scan for planned day {DayId}", day.Id);
            await tx.RollbackAsync(cancellationToken);
            await tx.DisposeAsync();
            db.ChangeTracker.Clear();
            AddAudit("QR kayıt çakışması", day.Id,
                "Eşzamanlı veya mükerrer işlem; kayıt tamamlanmadı.", requestId);
            await db.SaveChangesAsync(cancellationToken);
            return new(409, "Devam zaten kayıtlı veya veri bütünlüğü hatası.");
        }
        return new(201,
            window.Operation == "Entry"
                ? "Giriş kanıtı kaydedildi. Çıkış QR'ını da okutunuz."
                : "Çıkış kanıtı kaydedildi. Günlük çalışma kaydı yetkili tarafından değerlendirilecek.",
            day.Id, attendance.Id, window.Operation, attendance.State, now);
    }

    private void AddAudit(string action, object record, string detail, string requestId) =>
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime, Actor = access.ActorId.ToString(),
            Faculty = access.Faculty, RequestId = requestId,
            Action = action, Record = record.ToString() ?? "", Detail = detail
        });
}

public sealed record ProgramQrScanResult(int StatusCode, string Message,
    Guid? PlannedDayId = null, Guid? AttendanceId = null,
    string? Operation = null, string? State = null,
    DateTimeOffset? RecordedAt = null);
