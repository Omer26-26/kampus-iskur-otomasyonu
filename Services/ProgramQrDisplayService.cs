using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

// The staff display and the versioned read API share the same unit scope and token clock.
public sealed class ProgramQrDisplayService(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock)
{
    private const string Faculty = ProgramRoles.ProgramFaculty;

    public async Task<bool> CanUseQrUnitAsync(Guid unitId,
        CancellationToken cancellationToken = default)
    {
        if (access.Role is not (ProgramRoles.TechnicalAdmin or ProgramRoles.Secretary or
            ProgramRoles.UnitResponsible or ProgramRoles.ResponsibleStaff))
            return false;
        var unit = await db.Units.AsNoTracking().SingleOrDefaultAsync(u =>
            u.Id == unitId && u.Active && u.Faculty == Faculty, cancellationToken);
        if (unit is null || unit.OutsideFaculty || unit.AttendanceMethod != "QR")
            return false;
        if (access.Role is ProgramRoles.TechnicalAdmin or ProgramRoles.Secretary) return true;
        var today = ProgramRules.Today(clock.GetUtcNow());
        var scoped = access.Scope(db.Participations.Include(p => p.Student));
        return await scoped.AnyAsync(p => p.Student.Active && p.Start <= today &&
            (p.End == null || p.End >= today) &&
            (db.StudentUnitAssignments.Any(a => a.ParticipationId == p.Id &&
                a.Kind == "Actual" && a.UnitId == unitId && a.From <= today &&
                (a.Until == null || a.Until >= today)) ||
             p.UnitId == unitId && !db.StudentUnitAssignments.Any(a =>
                 a.ParticipationId == p.Id && a.Kind == "Actual" &&
                 a.From <= today && (a.Until == null || a.Until >= today))),
            cancellationToken);
    }

    public async Task<ProgramQrCurrentCode> GetCurrentAsync(Guid windowId,
        CancellationToken cancellationToken = default)
    {
        var window = await db.Windows.AsNoTracking().SingleOrDefaultAsync(w =>
            w.Id == windowId && w.Faculty == Faculty, cancellationToken);
        if (window?.UnitId is not Guid unitId ||
            !await CanUseQrUnitAsync(unitId, cancellationToken))
            throw new ProgramQrDisplayFailure(403, "QR ekranı yetki alanınızda değil.");
        var now = clock.GetUtcNow();
        if (now < window.Start || now >= window.End)
            throw new ProgramQrDisplayFailure(400, "QR zaman aralığı kapalı.");
        var expires = Math.Min(window.End.ToUnixTimeSeconds(),
            (now.ToUnixTimeSeconds() / ProgramRules.QrTokenLifetimeSeconds + 1) *
            ProgramRules.QrTokenLifetimeSeconds);
        return new ProgramQrCurrentCode(ProgramRules.Token(window, now), expires);
    }

    public static ProgramQrDisplayResponse BuildResponse(
        ProgramQrCurrentCode code, string url)
    {
        using var generator = new QRCoder.QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCoder.QRCodeGenerator.ECCLevel.Q);
        using var qr = new QRCoder.SvgQRCode(data);
        return new ProgramQrDisplayResponse(code.Token, url, qr.GetGraphic(6), code.Expires);
    }
}

public sealed record ProgramQrCurrentCode(string Token, long Expires);
public sealed record ProgramQrDisplayResponse(string Token, string Url, string Svg, long Expires);
public sealed class ProgramQrDisplayFailure(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
