using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

public sealed class ProgramMessagesController(
    ProgramDbContext db, ApplicationDbContext accounts, ProgramAccess access, TimeProvider clock) : Controller
{
    private DateOnly Today => ProgramRules.Today(clock.GetUtcNow());
    private ProgramMessageVisibility Visibility => new(db, accounts, access, clock);
    private bool AllowedRole => access.Role is ProgramRoles.Student or ProgramRoles.Secretary or
        ProgramRoles.UnitResponsible or ProgramRoles.ResponsibleStaff;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session)) { context.Result = Unauthorized(); return; }
        if (!AllowedRole || access.Faculty != ProgramRoles.ProgramFaculty)
        { context.Result = StatusCode(StatusCodes.Status403Forbidden); return; }
        if (!ModelState.IsValid) { context.Result = BadRequest("İstek alanlarının biçimi geçersiz."); return; }
        await next();
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var destinations = await ProgramMessageRecipients.ForActorAsync(db, accounts, access, Today,
            HttpContext.RequestAborted);
        var inbox = db.Messages.AsNoTracking().Where(m =>
            m.Faculty == ProgramRoles.ProgramFaculty &&
            (m.SenderId == access.ActorId && m.SenderRole == access.Role ||
             m.RecipientId == access.ActorId && m.RecipientRole == access.Role));
        const int maxVisible = 100;
        const int batchSize = 200;
        var messages = new List<ProgramMessage>(maxVisible);
        var scopeCache = new Dictionary<(Guid SenderId, string SenderRole,
            Guid? ParticipationId, Guid? UnitId, DateOnly Date), bool>();
        async Task CollectAsync(IEnumerable<ProgramMessage> batch)
        {
            foreach (var message in batch)
            {
                if (message.RecipientId == access.ActorId && message.RecipientRole == access.Role)
                {
                    var key = (message.SenderId, message.SenderRole, message.ParticipationId,
                        message.UnitId, ProgramRules.Today(message.SentAt));
                    if (!scopeCache.TryGetValue(key, out var allowed))
                    {
                        allowed = await Visibility.CanSeeIncomingAsync(message,
                            HttpContext.RequestAborted);
                        scopeCache[key] = allowed;
                    }
                    if (!allowed) continue;
                }
                // These are detached EF objects; rendering redacted copies does
                // not modify the stored message or the sender's audit trail.
                message.Subject = ProgramMessageVisibility.Redact(message.Subject);
                message.Body = ProgramMessageVisibility.Redact(message.Body);
                messages.Add(message);
                if (messages.Count == maxVisible) break;
            }
        }
        if (db.Database.ProviderName?.Contains("Sqlite", StringComparison.Ordinal) == true)
        {
            var all = await inbox.ToListAsync(HttpContext.RequestAborted);
            await CollectAsync(all.OrderByDescending(m => m.SentAt)
                .ThenByDescending(m => m.Id));
        }
        else
        {
            for (var offset = 0; messages.Count < maxVisible; offset += batchSize)
            {
                var batch = await inbox.OrderByDescending(m => m.SentAt)
                    .ThenByDescending(m => m.Id).Skip(offset).Take(batchSize)
                    .ToArrayAsync(HttpContext.RequestAborted);
                if (batch.Length == 0) break;
                await CollectAsync(batch);
                if (batch.Length < batchSize) break;
            }
        }
        var accountIds = messages.SelectMany(m => new[] { m.SenderId, m.RecipientId }).Distinct().ToArray();
        var staffNames = await accounts.Staff.AsNoTracking().Where(s => accountIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.FullName, HttpContext.RequestAborted);
        var studentNames = await accounts.Students.AsNoTracking().Where(s => accountIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => (s.FirstName + " " + s.LastName).Trim(), HttpContext.RequestAborted);
        string Name(Guid id) => staffNames.GetValueOrDefault(id) ?? studentNames.GetValueOrDefault(id) ?? "Kayıtlı kullanıcı";
        return View(new ProgramMessagesPage
        {
            Role = access.Role,
            Destinations = destinations,
            Items = messages.Select(m => new ProgramMessageItem(m,
                Name(m.SenderId == access.ActorId ? m.RecipientId : m.SenderId),
                m.RecipientId == access.ActorId)).ToArray()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(string destination, string subject, string body,
        string? relatedKind = null, Guid? relatedRecordId = null)
    {
        if (access.Role == ProgramRoles.Student && await db.Students.AsNoTracking().AnyAsync(s =>
                s.Id == access.ProgramStudentId &&
                (SyntheticAccountCatalog.AllSyntheticStudentNumbers.Contains(s.StudentNo) ||
                 s.StudentNo.StartsWith("269901")), HttpContext.RequestAborted))
            return StatusCode(403, "Pilot test hesabından gerçek personele manuel mesaj gönderilemez.");
        subject = subject?.Trim() ?? "";
        body = body?.Trim() ?? "";
        if (destination?.Length is not > 0 or > 160 || subject.Length is < 3 or > 150 ||
            body.Length is < 1 or > 4000)
            return BadRequest("Alıcı, konu veya mesaj uzunluğu geçersiz.");
        var destinations = await ProgramMessageRecipients.ForActorAsync(db, accounts, access, Today,
            HttpContext.RequestAborted);
        var recipient = destinations.SingleOrDefault(d => d.Key == destination);
        if (recipient is null) return StatusCode(StatusCodes.Status403Forbidden);
        if (recipient.ParticipationId is Guid participantId &&
            await db.Participations.AsNoTracking().AnyAsync(p => p.Id == participantId &&
                (SyntheticAccountCatalog.AllSyntheticStudentNumbers.Contains(p.Student.StudentNo) ||
                 p.Student.StudentNo.StartsWith("269901")), HttpContext.RequestAborted))
            return StatusCode(403, "Pilot test katılımına gerçek personel mesajı gönderilemez.");
        if (relatedKind is not null || relatedRecordId is not null)
        {
            if (recipient.ParticipationId is null || relatedRecordId is null ||
                !await ValidRelatedRecord(recipient.ParticipationId.Value, relatedKind, relatedRecordId.Value))
                return BadRequest("İlgili kayıt bu görüşme için geçerli değil.");
        }

        var message = new ProgramMessage
        {
            Faculty = ProgramRoles.ProgramFaculty,
            SenderId = access.ActorId, SenderRole = access.Role,
            RecipientId = recipient.RecipientId, RecipientRole = recipient.RecipientRole,
            ParticipationId = recipient.ParticipationId, UnitId = recipient.UnitId,
            RelatedKind = relatedKind, RelatedRecordId = relatedRecordId,
            Subject = subject, Body = body, SentAt = clock.GetUtcNow()
        };
        db.Set<ProgramMessage>().Add(message);
        Audit("Program mesajı gönderildi", message.Id, new
        {
            message.RecipientId, message.RecipientRole, message.ParticipationId,
            message.UnitId, message.RelatedKind, message.RelatedRecordId
        });
        await db.SaveChangesAsync(HttpContext.RequestAborted);
        TempData["MessageNotice"] = "Mesaj gönderildi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(Guid id)
    {
        if (!await Visibility.CanMarkReadAsync(HttpContext.RequestAborted))
            return StatusCode(StatusCodes.Status403Forbidden);
        var message = await db.Messages.AsNoTracking().SingleOrDefaultAsync(m =>
            m.Id == id && m.Faculty == ProgramRoles.ProgramFaculty &&
            m.RecipientId == access.ActorId && m.RecipientRole == access.Role,
            HttpContext.RequestAborted);
        if (message is null || !await Visibility.CanSeeIncomingAsync(message,
                HttpContext.RequestAborted)) return NotFound();
        if (message.ReadAt is null)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(HttpContext.RequestAborted);
            var readAt = clock.GetUtcNow();
            var changed = await db.Messages.Where(m => m.Id == id && m.Faculty ==
                    ProgramRoles.ProgramFaculty && m.RecipientId == access.ActorId &&
                    m.RecipientRole == access.Role && m.ReadAt == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(m => m.ReadAt,
                    readAt), HttpContext.RequestAborted);
            if (changed == 1)
            {
                Audit("Program mesajı okundu", message.Id,
                    new { message.SenderId, message.ParticipationId });
                await db.SaveChangesAsync(HttpContext.RequestAborted);
            }
            await transaction.CommitAsync(HttpContext.RequestAborted);
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> ValidRelatedRecord(Guid participationId, string? kind, Guid id) => kind switch
    {
        "Plan" => await db.Plans.AsNoTracking().AnyAsync(p => p.Id == id && p.ParticipationId == participationId),
        "Leave" => await db.Leaves.AsNoTracking().AnyAsync(l => l.Id == id && l.ParticipationId == participationId),
        "Task" => await db.Tasks.AsNoTracking().AnyAsync(t => t.Id == id && t.ParticipationId == participationId),
        "Attendance" => await db.Attendance.AsNoTracking().AnyAsync(a =>
            a.Id == id && a.PlannedDay.Plan.ParticipationId == participationId),
        "Training" => await db.Trainings.AsNoTracking().AnyAsync(t => t.Id == id &&
            t.Faculty == ProgramRoles.ProgramFaculty && db.Participations.Any(p =>
                p.Id == participationId && p.Start <= t.Date && (p.End == null || p.End >= t.Date))),
        _ => false
    };

    private void Audit(string action, Guid id, object detail) => db.Audits.Add(new ProgramAudit
    {
        Actor = access.ActorId.ToString(),
        Faculty = ProgramRoles.ProgramFaculty,
        At = clock.GetUtcNow().UtcDateTime,
        RequestId = HttpContext.TraceIdentifier,
        Action = action, Record = id.ToString(), Detail = JsonSerializer.Serialize(detail)
    });
}
