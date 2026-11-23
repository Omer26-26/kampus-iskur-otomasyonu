using System.Text.Json;
using System.Text.RegularExpressions;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

// Recipient-only REST view of the existing program message inbox. The MVC
// conversation and send workflow remains the source of message creation.
[ApiController]
[Route("api/v1")]
public sealed class ProgramNotificationsApiController(
    ProgramDbContext db, ApplicationDbContext accounts,
    ProgramAccess access, TimeProvider clock) : Controller
{
    private const string Faculty = ProgramRoles.ProgramFaculty;
    private bool AllowedRole => access.Role is ProgramRoles.Student or ProgramRoles.Secretary or
        ProgramRoles.UnitResponsible or ProgramRoles.ResponsibleStaff;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session)) { context.Result = Unauthorized(); return; }
        if (!AllowedRole || access.Faculty != Faculty)
        { context.Result = StatusCode(StatusCodes.Status403Forbidden); return; }
        if (!ModelState.IsValid) { context.Result = BadRequest("İstek biçimi geçersiz."); return; }
        await next();
    }

    [HttpGet("bildirimler")]
    public async Task<IActionResult> List()
    {
        if (!AllowedRole) return StatusCode(StatusCodes.Status403Forbidden);
        var query = db.Messages.AsNoTracking().Where(m => m.Faculty == Faculty &&
            m.RecipientId == access.ActorId && m.RecipientRole == access.Role);
        const int maxVisible = 100;
        const int batchSize = 200;
        var visible = new List<ProgramApiNotification>(maxVisible);
        var scopeCache = new Dictionary<(Guid SenderId, string SenderRole,
            Guid? ParticipationId, Guid? UnitId, DateOnly Date), bool>();
        async Task CollectAsync(IEnumerable<ProgramMessage> batch)
        {
            foreach (var message in batch)
            {
                var key = (message.SenderId, message.SenderRole, message.ParticipationId,
                    message.UnitId, ProgramRules.Today(message.SentAt));
                if (!scopeCache.TryGetValue(key, out var allowed))
                {
                    allowed = await InScopeAsync(message);
                    scopeCache[key] = allowed;
                }
                if (allowed) visible.Add(ToDto(message));
                if (visible.Count == maxVisible) break;
            }
        }
        // Filter before applying the 100-visible-item limit. Otherwise a newer
        // block of out-of-scope messages can hide older valid notifications.
        if (db.Database.ProviderName?.Contains("Sqlite", StringComparison.Ordinal) == true)
        {
            // SQLite cannot translate DateTimeOffset ordering in isolated tests.
            var all = await query.ToListAsync(HttpContext.RequestAborted);
            await CollectAsync(all.OrderByDescending(m => m.SentAt)
                .ThenByDescending(m => m.Id));
        }
        else
        {
            for (var offset = 0; visible.Count < maxVisible; offset += batchSize)
            {
                var batch = await query.OrderByDescending(m => m.SentAt)
                    .ThenByDescending(m => m.Id).Skip(offset).Take(batchSize)
                    .ToArrayAsync(HttpContext.RequestAborted);
                if (batch.Length == 0) break;
                await CollectAsync(batch);
                if (batch.Length < batchSize) break;
            }
        }
        return Ok(visible);
    }

    [HttpPatch("bildirimler/{id:guid}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(Guid id)
    {
        if (!AllowedRole) return StatusCode(StatusCodes.Status403Forbidden);
        // An ended student's old inbox remains readable, but an inactive profile
        // cannot mutate that history.
        if (access.Role == ProgramRoles.Student &&
            !await db.Students.AsNoTracking().AnyAsync(s => s.Id == access.ProgramStudentId &&
                s.Faculty == Faculty && s.Active, HttpContext.RequestAborted))
            return StatusCode(StatusCodes.Status403Forbidden);
        var message = await db.Messages.AsNoTracking().SingleOrDefaultAsync(m =>
            m.Id == id && m.Faculty == Faculty && m.RecipientId == access.ActorId &&
            m.RecipientRole == access.Role, HttpContext.RequestAborted);
        // The same 404 covers an unknown ID and a message outside the actor's
        // dated participation or unit scope.
        if (message is null || !await InScopeAsync(message)) return NotFound();
        if (message.ReadAt is not null) return Ok(ToDto(message));

        await using var transaction = await db.Database.BeginTransactionAsync(HttpContext.RequestAborted);
        var readAt = clock.GetUtcNow();
        var changed = await db.Messages.Where(m => m.Id == id && m.Faculty == Faculty &&
                m.RecipientId == access.ActorId && m.RecipientRole == access.Role && m.ReadAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(m => m.ReadAt, readAt),
                HttpContext.RequestAborted);
        if (changed == 1)
        {
            db.Audits.Add(new ProgramAudit
            {
                Actor = access.ActorId.ToString(), Faculty = Faculty,
                At = readAt.UtcDateTime, RequestId = HttpContext.TraceIdentifier,
                Action = "Program mesajı okundu", Record = id.ToString(),
                Detail = JsonSerializer.Serialize(new { message.SenderId, message.ParticipationId })
            });
            await db.SaveChangesAsync(HttpContext.RequestAborted);
            message.ReadAt = readAt;
        }
        else
        {
            message.ReadAt = await db.Messages.AsNoTracking().Where(m => m.Id == id)
                .Select(m => m.ReadAt).SingleAsync(HttpContext.RequestAborted);
        }
        await transaction.CommitAsync(HttpContext.RequestAborted);
        return Ok(ToDto(message));
    }

    private async Task<bool> InScopeAsync(ProgramMessage message)
    {
        if (message.Faculty != Faculty || message.RecipientId != access.ActorId ||
            message.RecipientRole != access.Role) return false;
        var date = ProgramRules.Today(message.SentAt);
        var cancellation = HttpContext.RequestAborted;
        if (message.SenderRole == ProgramRoles.Student)
        {
            if (message.ParticipationId is not Guid senderPeriodId) return false;
            var linkedStudentId = await accounts.AccountLinks.AsNoTracking()
                .Where(l => l.AccountId == message.SenderId)
                .Select(l => (Guid?)l.ProgramStudentId).SingleOrDefaultAsync(cancellation);
            if (linkedStudentId is null || !await db.Participations.AsNoTracking().AnyAsync(p =>
                    p.Id == senderPeriodId && p.StudentId == linkedStudentId &&
                    p.Student.Faculty == Faculty, cancellation)) return false;
        }
        else if (message.SenderRole is ProgramRoles.Secretary or ProgramRoles.UnitResponsible or
                 ProgramRoles.ResponsibleStaff)
        {
            if (!await accounts.Staff.AsNoTracking().AnyAsync(s => s.Id == message.SenderId &&
                    s.Faculty == Faculty, cancellation)) return false;
        }
        else return false;

        if (message.ParticipationId is Guid participationId)
        {
            var participation = db.Participations.AsNoTracking().Where(p =>
                p.Id == participationId && p.Student.Faculty == Faculty &&
                p.Start <= date && (p.End == null || p.End >= date));
            var ownsPeriod = access.Role == ProgramRoles.Student
                ? await participation.AnyAsync(p => p.StudentId == access.ProgramStudentId,
                    cancellation)
                : await access.Scope(participation, date).AnyAsync(cancellation);
            if (!ownsPeriod) return false;
            if (message.UnitId is Guid relatedUnitId &&
                !await ParticipationUnitAsync(participationId, relatedUnitId, date)) return false;
        }
        else if (access.Role == ProgramRoles.Student) return false;

        return message.UnitId is not Guid unitId || await UnitScopeAsync(unitId, date);
    }

    private async Task<bool> ParticipationUnitAsync(Guid participationId, Guid unitId,
        DateOnly date)
    {
        var cancellation = HttpContext.RequestAborted;
        if (!await db.Units.AsNoTracking().AnyAsync(u => u.Id == unitId &&
                u.Faculty == Faculty, cancellation)) return false;
        var actual = db.StudentUnitAssignments.AsNoTracking().Where(a =>
            a.ParticipationId == participationId && a.Kind == "Actual" &&
            a.From <= date && (a.Until == null || a.Until >= date));
        if (await actual.AnyAsync(cancellation))
            return await actual.AnyAsync(a => a.UnitId == unitId, cancellation);
        var initial = db.StudentUnitAssignments.AsNoTracking().Where(a =>
            a.ParticipationId == participationId && a.Kind == "Initial" &&
            a.From <= date && (a.Until == null || a.Until >= date));
        if (await initial.AnyAsync(cancellation))
            return await initial.AnyAsync(a => a.UnitId == unitId, cancellation);
        // The legacy UnitId fallback is deliberately current-day only, matching
        // the existing ProgramAccess and message-recipient rules.
        return date == ProgramRules.Today(clock.GetUtcNow()) &&
            await db.Participations.AsNoTracking().AnyAsync(p => p.Id == participationId &&
                p.UnitId == unitId, cancellation);
    }

    private async Task<bool> UnitScopeAsync(Guid unitId, DateOnly date)
    {
        var cancellation = HttpContext.RequestAborted;
        if (!await db.Units.AsNoTracking().AnyAsync(u => u.Id == unitId &&
                u.Faculty == Faculty, cancellation)) return false;
        if (access.Role is ProgramRoles.Secretary or ProgramRoles.Student) return true;
        return await db.UnitStaffAssignments.AsNoTracking().AnyAsync(a =>
            a.StaffId == access.ActorId && a.Role == access.Role && a.From <= date &&
            (a.Until == null || a.Until >= date) &&
            (a.UnitId == unitId || access.Role == ProgramRoles.UnitResponsible &&
                db.Units.Any(u => u.Id == unitId && u.ParentUnitId == a.UnitId)), cancellation);
    }

    private static ProgramApiNotification ToDto(ProgramMessage message) => new(
        message.Id, Redact(message.Subject), Redact(message.Body),
        message.SenderRole, message.SentAt, message.ReadAt);

    private static string Redact(string value)
    {
        var iban = Regex.Replace(value, @"(?<![A-Za-z0-9])TR(?:[ \t-]?[0-9]){24}(?![0-9])",
            "[IBAN gizlendi]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromMilliseconds(100));
        return Regex.Replace(iban, @"(?<![0-9])(?:[0-9][ \t-]?){10}[0-9](?![0-9])",
            "[T.C. kimlik no gizlendi]", RegexOptions.CultureInvariant,
            TimeSpan.FromMilliseconds(100));
    }
}

public sealed record ProgramApiNotification(Guid BildirimKimligi, string Konu, string Icerik,
    string GonderenRol, DateTimeOffset GonderimZamani, DateTimeOffset? OkunmaZamani);
