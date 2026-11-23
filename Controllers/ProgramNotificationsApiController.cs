using System.Text.Json;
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
    private ProgramMessageVisibility Visibility => new(db, accounts, access, clock);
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
                    allowed = await Visibility.CanSeeIncomingAsync(message,
                        HttpContext.RequestAborted);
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
        if (!await Visibility.CanMarkReadAsync(HttpContext.RequestAborted))
            return StatusCode(StatusCodes.Status403Forbidden);
        var message = await db.Messages.AsNoTracking().SingleOrDefaultAsync(m =>
            m.Id == id && m.Faculty == Faculty && m.RecipientId == access.ActorId &&
            m.RecipientRole == access.Role, HttpContext.RequestAborted);
        // The same 404 covers an unknown ID and a message outside the actor's
        // dated participation or unit scope.
        if (message is null || !await Visibility.CanSeeIncomingAsync(message,
                HttpContext.RequestAborted)) return NotFound();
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

    private static ProgramApiNotification ToDto(ProgramMessage message) => new(
        message.Id, ProgramMessageVisibility.Redact(message.Subject),
        ProgramMessageVisibility.Redact(message.Body),
        message.SenderRole, message.SentAt, message.ReadAt);
}

public sealed record ProgramApiNotification(Guid BildirimKimligi, string Konu, string Icerik,
    string GonderenRol, DateTimeOffset GonderimZamani, DateTimeOffset? OkunmaZamani);
