using System.Data;
using System.Globalization;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

public sealed class TrainingController(ProgramDbContext db, ProgramAccess access, TimeProvider clock) : Controller
{
    private bool IsSecretary => access.Role == "SECRETARY" && access.Faculty == TrainingRules.ProgramFaculty;
    private bool IsStudent => access.Role == "STUDENT" && access.Faculty == TrainingRules.ProgramFaculty;
    private DateOnly Today => ProgramRules.Today(clock.GetUtcNow());

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session))
        {
            context.Result = HttpMethods.IsGet(Request.Method)
                ? RedirectToAction("Index", "Iskur", new { tab = "login", redirect = Request.Path + Request.QueryString })
                : StatusCode(401);
            return;
        }
        if (!IsSecretary && !IsStudent) { context.Result = StatusCode(403); return; }
        if (!ModelState.IsValid) { context.Result = BadRequest("İstek alanlarının biçimi geçersiz."); return; }
        await next();
    }

    private void Audit(string action, object record, object detail) => db.Audits.Add(new ProgramAudit
    {
        At = clock.GetUtcNow().UtcDateTime,
        Actor = access.ActorId.ToString(),
        Faculty = TrainingRules.ProgramFaculty,
        RequestId = HttpContext.TraceIdentifier,
        Action = action,
        Record = record.ToString() ?? "",
        Detail = JsonSerializer.Serialize(detail)
    });

    private IActionResult Done(DateOnly date, Guid trainingId, string message)
    {
        TempData["TrainingMessage"] = message;
        return RedirectToAction(nameof(Index), new { month = date.ToString("yyyy-MM"), trainingId });
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? month, Guid? trainingId, DateOnly? draftDate = null)
    {
        if (!IsStudent && !IsSecretary) return StatusCode(403);
        var first = new DateOnly(Today.Year, Today.Month, 1);
        if (!string.IsNullOrWhiteSpace(month)
            && !DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out first)) return BadRequest("Ay biçimi geçersiz.");
        if (first.Year is < 2000 or > 2100) return BadRequest("Ay izin verilen dönem dışında.");
        var next = first.AddMonths(1);
        var trainings = await db.Set<ProgramTraining>().AsNoTracking()
            .Where(t => t.Faculty == TrainingRules.ProgramFaculty && t.Date >= first && t.Date < next)
            .OrderBy(t => t.Date).ThenBy(t => t.Title).ToListAsync();

        if (IsStudent)
        {
            var ownId = access.ProgramStudentId;
            if (ownId is null) return StatusCode(403);
            var periods = await db.Participations.Include(p => p.Student).AsNoTracking()
                .Where(p => p.StudentId == ownId && p.Student.Faculty == TrainingRules.ProgramFaculty).ToListAsync();
            var visible = trainings.Select(t => (Training: t, Participation: periods.FirstOrDefault(p =>
                p.Start <= t.Date && (p.End is null || p.End >= t.Date))))
                .Where(x => x.Participation is not null).ToList();
            var ids = periods.Select(p => p.Id).ToArray();
            var trainingIds = visible.Select(x => x.Training.Id).ToArray();
            var attendances = await db.Set<TrainingAttendance>().AsNoTracking()
                .Where(a => ids.Contains(a.ParticipationId) && trainingIds.Contains(a.TrainingId)).ToListAsync();
            var excuses = await db.Set<TrainingExcuse>().AsNoTracking()
                .Where(e => ids.Contains(e.ParticipationId) && trainingIds.Contains(e.TrainingId)).ToListAsync();
            return View(new TrainingPageViewModel
            {
                Year = first.Year, Month = first.Month,
                Items = visible.Select(x =>
                {
                    var p = x.Participation!;
                    var attendance = attendances.FirstOrDefault(a => a.TrainingId == x.Training.Id && a.ParticipationId == p.Id);
                    var excuse = excuses.FirstOrDefault(e => e.TrainingId == x.Training.Id && e.ParticipationId == p.Id);
                    return new TrainingPageItem(x.Training, p.Id, TrainingRules.IsEligible(p, x.Training.Date)
                        && attendance is null && excuse is null, attendance, excuse);
                }).ToList()
            });
        }

        var selected = trainingId is null ? trainings.FirstOrDefault() : trainings.FirstOrDefault(t => t.Id == trainingId);
        if (trainingId is not null && selected is null) return NotFound();
        IReadOnlyList<TrainingParticipantRow> roster = [];
        if (selected is not null)
        {
            var participants = await db.Participations.Include(p => p.Student).AsNoTracking()
                .Where(p => p.Student.Faculty == TrainingRules.ProgramFaculty
                            && p.Start <= selected.Date
                            && (p.End == null || p.End >= selected.Date))
                .OrderBy(p => p.Student.Name).ToListAsync();
            participants = participants.Where(p => TrainingRules.IsEligible(p, selected.Date)).ToList();
            var ids = participants.Select(p => p.Id).ToArray();
            var attendances = await db.Set<TrainingAttendance>().AsNoTracking()
                .Where(a => a.TrainingId == selected.Id && ids.Contains(a.ParticipationId)).ToListAsync();
            var excuses = await db.Set<TrainingExcuse>().AsNoTracking()
                .Where(e => e.TrainingId == selected.Id && ids.Contains(e.ParticipationId)).ToListAsync();
            roster = participants.Select(p => new TrainingParticipantRow(p,
                attendances.FirstOrDefault(a => a.ParticipationId == p.Id),
                excuses.FirstOrDefault(e => e.ParticipationId == p.Id))).ToList();
        }
        return View(new TrainingPageViewModel
        {
            Year = first.Year, Month = first.Month, IsSecretary = true,
            DraftDate = draftDate is DateOnly proposed && proposed.Year is >= 2000 and <= 2100
                ? proposed : null,
            Items = trainings.Select(t => new TrainingPageItem(t, null, false, null, null)).ToList(),
            SelectedTraining = selected, Participants = roster
        });
    }

    [HttpGet]
    public async Task<IActionResult> Preview(DateOnly date)
    {
        if (!IsSecretary) return StatusCode(403);
        if (date == default || date.Year is < 2000 or > 2100)
            return BadRequest("Eğitim tarihi geçersiz.");

        var active = db.Participations.AsNoTracking().Where(p =>
            p.Student.Active && p.Student.Faculty == TrainingRules.ProgramFaculty &&
            p.Start <= date && (p.End == null || p.End >= date));
        var withWork = active.Where(p => db.Days.Any(day =>
            day.Plan.ParticipationId == p.Id && day.Plan.State == "Onaylandı" &&
            day.Date == date));
        var withLeave = active.Where(p => db.Leaves.Any(leave =>
            leave.ParticipationId == p.Id && leave.State == "Onaylandı" &&
            leave.Start <= date && leave.End >= date));
        var withEither = active.Where(p =>
            db.Days.Any(day => day.Plan.ParticipationId == p.Id &&
                day.Plan.State == "Onaylandı" && day.Date == date) ||
            db.Leaves.Any(leave => leave.ParticipationId == p.Id &&
                leave.State == "Onaylandı" && leave.Start <= date && leave.End >= date));
        var activeCount = await active.CountAsync();
        var workCount = await withWork.CountAsync();
        var leaveCount = await withLeave.CountAsync();
        var affectedCount = await withEither.CountAsync();
        const int rowLimit = 50;
        var rows = await withEither.OrderBy(p => p.Student.Name)
            .ThenBy(p => p.Student.StudentNo)
            .Select(p => new TrainingPreviewStudent(
                p.Student.StudentNo, p.Student.Name,
                db.Days.Any(day => day.Plan.ParticipationId == p.Id &&
                    day.Plan.State == "Onaylandı" && day.Date == date),
                db.Leaves.Any(leave => leave.ParticipationId == p.Id &&
                    leave.State == "Onaylandı" && leave.Start <= date && leave.End >= date)))
            .Take(rowLimit).ToListAsync();

        return View(new TrainingPreviewViewModel
        {
            Date = date, ActiveParticipantCount = activeCount,
            ApprovedWorkCount = workCount, ApprovedLeaveCount = leaveCount,
            AffectedParticipantCount = affectedCount, Students = rows
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(DateOnly date, string title, string? announcement)
    {
        if (!IsSecretary) return StatusCode(403);
        title = title?.Trim() ?? "";
        announcement = announcement?.Trim() ?? "";
        if (date == default || date.Year is < 2000 or > 2100 || title.Length is < 3 or > 150
            || announcement.Length > 2000) return BadRequest("Tarih, başlık veya duyuru geçersiz.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (await db.Set<ProgramTraining>().AnyAsync(t => t.Faculty == TrainingRules.ProgramFaculty && t.Date == date))
            return Conflict("Bu tarihte ortak eğitim zaten kayıtlı.");
        var training = new ProgramTraining
        {
            Faculty = TrainingRules.ProgramFaculty, Date = date, Title = title,
            Announcement = announcement, CreatedBy = access.ActorId, CreatedAt = clock.GetUtcNow()
        };
        db.Set<ProgramTraining>().Add(training);
        Audit("Ortak eğitim ilanı", training.Id, new { training.Date, training.Title });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Done(date, training.Id, "Ortak eğitim tüm aktif Teknoloji Fakültesi katılımcılarına duyuruldu.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Verify(Guid trainingId, Guid participationId, string? note)
    {
        if (!IsSecretary) return StatusCode(403);
        note = note?.Trim() ?? "";
        if (note.Length > 500) return BadRequest("Not en fazla 500 karakter olabilir.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var training = await db.Set<ProgramTraining>().SingleOrDefaultAsync(t => t.Id == trainingId
            && t.Faculty == TrainingRules.ProgramFaculty);
        if (training is null) return NotFound();
        if (training.Date > Today) return Conflict("Gelecek eğitim için katılım doğrulanamaz.");
        var participant = await db.Participations.Include(p => p.Student)
            .SingleOrDefaultAsync(p => p.Id == participationId && p.Student.Faculty == TrainingRules.ProgramFaculty);
        if (participant is null) return NotFound();
        if (!TrainingRules.IsEligible(participant, training.Date)) return Conflict("Öğrenci eğitim tarihinde aktif katılımcı değil.");
        if (await db.Set<TrainingAttendance>().AnyAsync(a => a.TrainingId == trainingId && a.ParticipationId == participationId))
            return Conflict("Katılım zaten doğrulanmış.");
        var plannedDates = await db.Days.AsNoTracking()
            .Where(d => d.Plan.ParticipationId == participationId && d.Plan.State == "Onaylandı")
            .Select(d => d.Date).ToListAsync();
        var approvedLeaves = await db.Leaves.AsNoTracking()
            .Where(l => l.ParticipationId == participationId && l.State == "Onaylandı"
                        && l.Type == "İzin")
            .Select(l => new { l.Start, l.End }).ToListAsync();
        var leaveDates = approvedLeaves.SelectMany(l => Enumerable.Range(0, l.End.DayNumber - l.Start.DayNumber + 1)
            .Select(offset => l.Start.AddDays(offset)));
        var verifiedTrainingDates = await db.Set<TrainingAttendance>().AsNoTracking()
            .Where(a => a.ParticipationId == participationId && a.Training.Faculty == TrainingRules.ProgramFaculty)
            .Select(a => a.Training.Date).ToListAsync();
        if (ProgramRules.ValidateProgramDateLimit(plannedDates, verifiedTrainingDates.Append(training.Date), leaveDates)
            is string limitError) return Conflict(limitError);
        db.Set<TrainingAttendance>().Add(new TrainingAttendance
        {
            TrainingId = trainingId, ParticipationId = participationId,
            VerifiedBy = access.ActorId, VerifiedAt = clock.GetUtcNow(), Note = note
        });
        Audit("Eğitim katılımı doğrulama", trainingId, new { participationId, training.Date });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Done(training.Date, training.Id, "Eğitim katılımı doğrulandı.");
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> SubmitExcuse(Guid trainingId, Guid participationId, string explanation,
        IFormFile? document, [FromServices] IWebHostEnvironment env)
    {
        if (!IsStudent || access.ProgramStudentId is null) return StatusCode(403);
        explanation = explanation?.Trim() ?? "";
        if (explanation.Length is < 10 or > 1000)
            return BadRequest("Mazereti 10–1000 karakter arasında açıklayın; sağlık tanısı yazmayın.");
        if (TrainingDocumentFiles.ValidateMetadata(document) is string fileError) return BadRequest(fileError);
        if (document is not null && !await TrainingDocumentFiles.HasExpectedSignatureAsync(document, HttpContext.RequestAborted))
            return BadRequest("Dosyanın içeriği seçilen PDF veya görsel biçimiyle uyuşmuyor.");

        var training = await db.Set<ProgramTraining>().AsNoTracking().SingleOrDefaultAsync(t => t.Id == trainingId
            && t.Faculty == TrainingRules.ProgramFaculty);
        if (training is null) return NotFound();
        var participant = await db.Participations.Include(p => p.Student).AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == participationId && p.StudentId == access.ProgramStudentId);
        if (participant is null) return StatusCode(403);
        if (!TrainingRules.IsEligible(participant, training.Date)) return Conflict("Bu eğitim için aktif katılım bulunmuyor.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (await db.Set<TrainingExcuse>().AnyAsync(e => e.TrainingId == trainingId && e.ParticipationId == participationId))
            return Conflict("Bu eğitim için mazeret zaten kaydedilmiş.");
        if (await db.Set<TrainingAttendance>().AnyAsync(a => a.TrainingId == trainingId && a.ParticipationId == participationId))
            return Conflict("Doğrulanmış katılıma mazeret eklenemez.");

        string? storedName = null;
        string? storedPath = null;
        var committed = false;
        try
        {
            if (document is not null)
            {
                var folder = Path.Combine(env.ContentRootPath, "App_Data", "training-excuses");
                Directory.CreateDirectory(folder);
                storedName = TrainingDocumentFiles.NewStoredName(document.FileName);
                storedPath = Path.Combine(folder, storedName);
                await using var output = new FileStream(storedPath, FileMode.CreateNew, FileAccess.Write,
                    FileShare.None, 81920, FileOptions.Asynchronous);
                await document.CopyToAsync(output, HttpContext.RequestAborted);
                if (output.Length != document.Length || output.Length > TrainingDocumentFiles.MaximumBytes)
                    throw new InvalidDataException("Yüklenen rapor boyutu beklenen değerle uyuşmuyor.");
            }
            var excuse = new TrainingExcuse
            {
                TrainingId = trainingId, ParticipationId = participationId,
                Explanation = explanation, StoredFileName = storedName,
                OriginalFileName = document is null ? null : TrainingDocumentFiles.SafeOriginalName(document.FileName),
                SubmittedAt = clock.GetUtcNow()
            };
            db.Set<TrainingExcuse>().Add(excuse);
            Audit("Eğitim mazeret beyanı", excuse.Id, new { trainingId, participationId, HasDocument = storedName is not null });
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            committed = true;
        }
        finally
        {
            if (!committed && storedPath is not null && System.IO.File.Exists(storedPath))
                System.IO.File.Delete(storedPath);
        }
        return Done(training.Date, training.Id, "Eğitim mazereti kaydedildi. Belge onay kuyruğu oluşturulmadı.");
    }

    [HttpGet]
    public async Task<IActionResult> ExcuseDocument(Guid id, [FromServices] IWebHostEnvironment env)
    {
        var excuse = await db.Set<TrainingExcuse>().AsNoTracking()
            .Include(e => e.Training).Include(e => e.Participation).ThenInclude(p => p.Student)
            .SingleOrDefaultAsync(e => e.Id == id && e.Training.Faculty == TrainingRules.ProgramFaculty);
        if (excuse is null) return NotFound();
        if (IsStudent && excuse.Participation.StudentId != access.ProgramStudentId) return StatusCode(403);
        if (!IsStudent && !IsSecretary) return StatusCode(403);
        if (!TrainingDocumentFiles.IsSafeStoredName(excuse.StoredFileName)) return NotFound();
        var path = Path.Combine(env.ContentRootPath, "App_Data", "training-excuses", excuse.StoredFileName!);
        if (!System.IO.File.Exists(path)) return NotFound();
        Audit("Eğitim mazeret raporu indirme", id, new { excuse.TrainingId, excuse.ParticipationId });
        await db.SaveChangesAsync();
        return PhysicalFile(path, "application/octet-stream", excuse.OriginalFileName ?? "egitim-raporu");
    }
}
