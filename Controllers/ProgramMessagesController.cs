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
        var inbox = db.Set<ProgramMessage>().AsNoTracking()
            .Where(m => m.Faculty == ProgramRoles.ProgramFaculty &&
                (m.SenderId == access.ActorId || m.RecipientId == access.ActorId));
        // SQL Server orders by datetimeoffset; the SQLite verification provider
        // cannot translate that ordering and sorts its isolated fixture in memory.
        var messages = db.Database.ProviderName?.Contains("Sqlite", StringComparison.Ordinal) == true
            ? (await inbox.ToListAsync(HttpContext.RequestAborted)).OrderByDescending(m => m.SentAt).Take(100).ToList()
            : await inbox.OrderByDescending(m => m.SentAt).Take(100).ToListAsync(HttpContext.RequestAborted);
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
        subject = subject?.Trim() ?? "";
        body = body?.Trim() ?? "";
        if (destination?.Length is not > 0 or > 160 || subject.Length is < 3 or > 150 ||
            body.Length is < 1 or > 4000)
            return BadRequest("Alıcı, konu veya mesaj uzunluğu geçersiz.");
        var destinations = await ProgramMessageRecipients.ForActorAsync(db, accounts, access, Today,
            HttpContext.RequestAborted);
        var recipient = destinations.SingleOrDefault(d => d.Key == destination);
        if (recipient is null) return StatusCode(StatusCodes.Status403Forbidden);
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
        var message = await db.Set<ProgramMessage>().SingleOrDefaultAsync(m =>
            m.Id == id && m.Faculty == ProgramRoles.ProgramFaculty && m.RecipientId == access.ActorId,
            HttpContext.RequestAborted);
        if (message is null) return NotFound();
        if (message.ReadAt is null)
        {
            message.ReadAt = clock.GetUtcNow();
            Audit("Program mesajı okundu", message.Id, new { message.SenderId, message.ParticipationId });
            await db.SaveChangesAsync(HttpContext.RequestAborted);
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
