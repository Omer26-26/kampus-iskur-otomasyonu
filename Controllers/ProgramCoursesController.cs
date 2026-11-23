using System.Data;
using System.Text.Json;
using System.Text.RegularExpressions;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

public sealed class ProgramCoursesController(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock) : Controller
{
    private DateOnly Today => ProgramRules.Today(clock.GetUtcNow());
    private bool Secretary => access.Role == ProgramRoles.Secretary;
    private bool Student => access.Role == ProgramRoles.Student;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session)) { context.Result = Unauthorized(); return; }
        if ((!Secretary && !Student) || access.Faculty != ProgramRoles.ProgramFaculty)
        { context.Result = StatusCode(StatusCodes.Status403Forbidden); return; }
        if (!ModelState.IsValid) { context.Result = BadRequest("İstek alanlarının biçimi geçersiz."); return; }
        await next();
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? term = null)
    {
        if (term is { Length: > 30 }) return BadRequest("Dönem adı çok uzun.");
        var courses = await db.Set<ProgramCourse>().AsNoTracking()
            .Where(c => c.Faculty == ProgramRoles.ProgramFaculty && (term == null || c.Term == term) &&
                (Secretary || c.Active))
            .OrderByDescending(c => c.StartsOn).ThenBy(c => c.Code).ToListAsync();
        Participation? own = null;
        if (Student)
        {
            own = await db.Participations.AsNoTracking().Include(p => p.Student)
                .Where(p => p.StudentId == access.ProgramStudentId && p.Student.Faculty == ProgramRoles.ProgramFaculty &&
                    p.Student.Active && p.Start <= Today && (p.End == null || p.End >= Today))
                .OrderByDescending(p => p.Start).FirstOrDefaultAsync();
            courses = courses.Where(c => own is not null && (c.DepartmentId == null ||
                c.DepartmentId == own.Student.DepartmentId) && c.EndsOn >= Today).ToList();
        }
        var courseIds = courses.Select(c => c.Id).ToArray();
        var sections = await db.Set<ProgramCourseSection>().AsNoTracking()
            .Where(s => courseIds.Contains(s.CourseId) && (Secretary || s.Active))
            .OrderBy(s => s.Code).ToListAsync();
        if (Student)
            sections = own is not null && AccountConventions.TryParseStudentNumber(own.Student.StudentNo, out var parts)
                ? sections.Where(s => s.EducationCode == parts!.EducationCode).ToList()
                : [];
        var sectionIds = sections.Select(s => s.Id).ToArray();
        var sessions = await db.Set<ProgramCourseSession>().AsNoTracking()
            .Where(s => sectionIds.Contains(s.SectionId))
            .OrderBy(s => s.Weekday).ThenBy(s => s.StartTime).ToListAsync();
        var declarations = own is null ? [] : await db.Set<ProgramCourseDeclaration>().AsNoTracking()
            .Where(d => d.ParticipationId == own.Id && d.WithdrawnAt == null)
            .ToListAsync();
        return View(new ProgramCoursesPage
        {
            IsSecretary = Secretary, Today = Today,
            Departments = await db.Departments.AsNoTracking()
                .Where(d => d.Faculty == ProgramRoles.ProgramFaculty && d.Active)
                .OrderBy(d => d.Name).ToListAsync(),
            Courses = courses, Sections = sections, Sessions = sessions,
            Declarations = declarations.OrderBy(d => d.DeclaredAt).ToArray(), OwnParticipation = own
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCourse(Guid? departmentId, string term, DateOnly startsOn,
        DateOnly endsOn, string code, string name)
    {
        if (!Secretary) return StatusCode(StatusCodes.Status403Forbidden);
        term = term?.Trim() ?? "";
        code = code?.Trim().ToUpperInvariant() ?? "";
        name = name?.Trim() ?? "";
        if (!Regex.IsMatch(term, @"^20\d{2}-20\d{2} (Güz|Bahar|Yaz)$") ||
            int.Parse(term.AsSpan(5, 4)) != int.Parse(term.AsSpan(0, 4)) + 1 ||
            startsOn.Year is < 2000 or > 2100 || endsOn < startsOn ||
            startsOn.Year < int.Parse(term.AsSpan(0, 4)) || endsOn.Year > int.Parse(term.AsSpan(5, 4)) ||
            endsOn.DayNumber - startsOn.DayNumber > 200 ||
            !Regex.IsMatch(code, "^[A-Z0-9-]{2,30}$") || name.Length is < 3 or > 150)
            return BadRequest("Dönem, ders kodu, başlığı veya tarih aralığı geçersiz.");
        if (departmentId is { } id && !await db.Departments.AnyAsync(d => d.Id == id &&
            d.Faculty == ProgramRoles.ProgramFaculty && d.Active))
            return BadRequest("Geçerli bir Teknoloji Fakültesi bölümü seçiniz.");
        if (await db.Set<ProgramCourse>().AnyAsync(c => c.Faculty == ProgramRoles.ProgramFaculty &&
            c.Term == term && c.Code == code))
            return Conflict("Bu dönemde ders kodu zaten kayıtlı.");
        var course = new ProgramCourse { Faculty = ProgramRoles.ProgramFaculty, DepartmentId = departmentId,
            Term = term, StartsOn = startsOn, EndsOn = endsOn, Code = code, Name = name };
        db.Set<ProgramCourse>().Add(course);
        Audit("Ders kataloğu kaydı", course.Id, new { course.Term, course.Code, course.DepartmentId });
        await db.SaveChangesAsync();
        TempData["CourseMessage"] = "Ders kataloğa eklendi.";
        return RedirectToAction(nameof(Index), new { term });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateSection(Guid courseId, string code, string educationCode)
    {
        if (!Secretary) return StatusCode(StatusCodes.Status403Forbidden);
        code = code?.Trim().ToUpperInvariant() ?? "";
        if (!Regex.IsMatch(code, "^[A-Z0-9-]{1,20}$") || educationCode is not ("01" or "11"))
            return BadRequest("Şube kodu veya öğretim türü geçersiz.");
        var course = await db.Set<ProgramCourse>().AsNoTracking().SingleOrDefaultAsync(c =>
            c.Id == courseId && c.Faculty == ProgramRoles.ProgramFaculty && c.Active);
        if (course is null) return NotFound();
        if (await db.Set<ProgramCourseSection>().AnyAsync(s => s.CourseId == courseId &&
            s.Code == code && s.EducationCode == educationCode))
            return Conflict("Bu dersin şubesi zaten kayıtlı.");
        var section = new ProgramCourseSection { CourseId = courseId, Code = code,
            EducationCode = educationCode };
        db.Set<ProgramCourseSection>().Add(section);
        Audit("Ders şubesi kaydı", section.Id, new { courseId, code, educationCode });
        await db.SaveChangesAsync();
        TempData["CourseMessage"] = "Şube oluşturuldu; haftalık oturum saatlerini ekleyin.";
        return RedirectToAction(nameof(Index), new { course.Term });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddSession(Guid sectionId, int weekday, TimeOnly startTime,
        TimeOnly endTime, string? place)
    {
        if (!Secretary) return StatusCode(StatusCodes.Status403Forbidden);
        place = place?.Trim() ?? "";
        if (weekday is < 1 or > 7 || startTime < new TimeOnly(7, 0) ||
            endTime > new TimeOnly(23, 59) || startTime >= endTime || place.Length > 100)
            return BadRequest("Ders günü, saati veya yeri geçersiz.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var section = await db.Set<ProgramCourseSection>().AsNoTracking().Include(s => s.Course)
            .SingleOrDefaultAsync(s => s.Id == sectionId && s.Active && s.Course.Active &&
                s.Course.Faculty == ProgramRoles.ProgramFaculty);
        if (section is null) return NotFound();
        if (await db.Set<ProgramCourseDeclaration>().AnyAsync(d => d.SectionId == sectionId && d.WithdrawnAt == null))
            return Conflict("Beyan edilmiş şubenin saatleri değiştirilmez; yeni şube açın.");
        if (await db.Set<ProgramCourseSession>().AnyAsync(s => s.SectionId == sectionId &&
            s.Weekday == weekday && s.StartTime < endTime && startTime < s.EndTime))
            return Conflict("Bu şubede aynı gün ders saatleri çakışıyor.");
        var session = new ProgramCourseSession { SectionId = sectionId, Weekday = weekday,
            StartTime = startTime, EndTime = endTime, Place = place };
        db.Set<ProgramCourseSession>().Add(session);
        Audit("Ders oturumu kaydı", session.Id, new { sectionId, weekday, startTime, endTime });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["CourseMessage"] = "Şubenin haftalık ders saati kaydedildi.";
        return RedirectToAction(nameof(Index), new { term = section.Course.Term });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeclareSection(Guid participationId, Guid sectionId)
    {
        if (!Student) return StatusCode(StatusCodes.Status403Forbidden);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var participation = await db.Participations.AsNoTracking().Include(p => p.Student)
            .SingleOrDefaultAsync(p => p.Id == participationId && p.StudentId == access.ProgramStudentId &&
                p.Student.Faculty == ProgramRoles.ProgramFaculty && p.Student.Active &&
                p.Start <= Today && (p.End == null || p.End >= Today));
        if (participation is null) return NotFound();
        var section = await db.Set<ProgramCourseSection>().AsNoTracking().Include(s => s.Course)
            .SingleOrDefaultAsync(s => s.Id == sectionId && s.Active && s.Course.Active &&
                s.Course.Faculty == ProgramRoles.ProgramFaculty && s.Course.EndsOn >= Today);
        if (section is null || section.Course.DepartmentId is { } dept && dept != participation.Student.DepartmentId ||
            !AccountConventions.TryParseStudentNumber(participation.Student.StudentNo, out var parts) ||
            parts!.EducationCode != section.EducationCode)
            return StatusCode(StatusCodes.Status403Forbidden);
        var sessions = await db.Set<ProgramCourseSession>().AsNoTracking()
            .Where(s => s.SectionId == sectionId).ToListAsync();
        if (sessions.Count == 0) return Conflict("Şubenin ders saatleri henüz tanımlanmamış.");
        var first = Max(section.Course.StartsOn, participation.Start, Today);
        var last = Min(section.Course.EndsOn, participation.End ?? section.Course.EndsOn);
        if (last < first) return Conflict("Ders tarihleri aktif katılım döneminin dışında.");
        var occurrences = CourseScheduleRules.Expand(first, last, sessions);
        if (occurrences.Count == 0) return Conflict("Bu dönemde şubenin ders günü bulunmuyor.");
        var existing = await db.Set<ProgramCourseDeclaration>()
            .Where(d => d.ParticipationId == participationId && d.CourseId == section.CourseId && d.WithdrawnAt == null)
            .SingleOrDefaultAsync();
        if (existing?.SectionId == sectionId) return Conflict("Bu şube zaten beyan edildi.");
        var futureWork = await db.Days.AsNoTracking()
            .Where(d => d.Plan.ParticipationId == participationId && d.Plan.State == "Onaylandı" &&
                d.Date >= first && d.Date <= last)
            .Select(d => new { d.Date, d.Slot, d.StartTime, d.EndTime }).ToListAsync();
        if (occurrences.Any(c => futureWork.Any(w => w.Date == c.Date &&
            (w.StartTime is { } start && w.EndTime is { } end
                ? CourseScheduleRules.Overlaps(c.StartTime, c.EndTime, start, end)
                : w.Slot == "Tam" || w.Slot == "Öğleden önce" && c.StartTime < new TimeOnly(12, 0) ||
                  w.Slot == "Öğleden sonra" && c.EndTime > new TimeOnly(12, 0)))))
            return Conflict("Yeni ders saatleri onaylı çalışma planıyla çakışıyor.");
        var priorIds = await db.Set<ProgramCourseDeclaration>().AsNoTracking()
            .Where(d => d.ParticipationId == participationId && d.WithdrawnAt == null &&
                d.CourseId != section.CourseId).Select(d => d.Id).ToArrayAsync();
        var otherCourseEvents = await db.Set<ProgramCourseEventLink>().AsNoTracking()
            .Where(l => priorIds.Contains(l.DeclarationId) && l.AcademicEvent.Date >= first &&
                l.AcademicEvent.Date <= last)
            .Select(l => new { l.AcademicEvent.Date, l.AcademicEvent.StartTime, l.AcademicEvent.EndTime })
            .ToListAsync();
        if (occurrences.Any(c => otherCourseEvents.Any(e => e.Date == c.Date &&
            CourseScheduleRules.Overlaps(c.StartTime, c.EndTime, e.StartTime, e.EndTime))))
            return Conflict("Seçilen şube başka beyan edilmiş dersle çakışıyor.");
        var manuallyDeclaredClasses = await db.AcademicEvents.AsNoTracking()
            .Where(e => e.ParticipationId == participationId && e.Source == "Declared" &&
                e.Kind == "Class" && e.Date >= first && e.Date <= last)
            .Select(e => new { e.Date, e.StartTime, e.EndTime }).ToListAsync();
        if (occurrences.Any(c => manuallyDeclaredClasses.Any(e => e.Date == c.Date &&
            CourseScheduleRules.Overlaps(c.StartTime, c.EndTime, e.StartTime, e.EndTime))))
            return Conflict("Seçilen şube kendi beyan ettiğiniz başka bir ders saatiyle çakışıyor.");
        if (existing is not null)
        {
            existing.WithdrawnAt = clock.GetUtcNow();
            var oldLinks = await db.Set<ProgramCourseEventLink>().Include(l => l.AcademicEvent)
                .Where(l => l.DeclarationId == existing.Id && l.AcademicEvent.Date >= Today).ToListAsync();
            db.Set<ProgramCourseEventLink>().RemoveRange(oldLinks);
            db.AcademicEvents.RemoveRange(oldLinks.Select(l => l.AcademicEvent));
        }
        var declaration = new ProgramCourseDeclaration
        {
            ParticipationId = participationId, CourseId = section.CourseId, SectionId = sectionId,
            DeclaredAt = clock.GetUtcNow()
        };
        db.Set<ProgramCourseDeclaration>().Add(declaration);
        var title = $"{section.Course.Name} · {section.Code}";
        if (title.Length > 150) title = title[..150];
        foreach (var occurrence in occurrences)
        {
            var academicEvent = new AcademicEvent { ParticipationId = participationId,
                Date = occurrence.Date, Kind = "Class", Title = title, Source = "Catalog",
                StartTime = occurrence.StartTime, EndTime = occurrence.EndTime };
            db.AcademicEvents.Add(academicEvent);
            db.Set<ProgramCourseEventLink>().Add(new ProgramCourseEventLink
            { Declaration = declaration, AcademicEvent = academicEvent });
        }
        Audit("Ders şubesi beyanı", declaration.Id, new { participationId, sectionId,
            section.CourseId, occurrenceCount = occurrences.Count });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["CourseMessage"] = "Ders şubeniz ve saatleri takvime kaydedildi.";
        return RedirectToAction(nameof(Index), new { term = section.Course.Term });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Withdraw(Guid declarationId)
    {
        if (!Student) return StatusCode(StatusCodes.Status403Forbidden);
        var declaration = await db.Set<ProgramCourseDeclaration>().Include(d => d.Course)
            .SingleOrDefaultAsync(d => d.Id == declarationId && d.WithdrawnAt == null &&
                d.Participation.StudentId == access.ProgramStudentId &&
                d.Participation.Student.Faculty == ProgramRoles.ProgramFaculty &&
                d.Participation.Student.Active && d.Participation.Start <= Today &&
                (d.Participation.End == null || d.Participation.End >= Today));
        if (declaration is null) return NotFound();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        declaration.WithdrawnAt = clock.GetUtcNow();
        var links = await db.Set<ProgramCourseEventLink>().Include(l => l.AcademicEvent)
            .Where(l => l.DeclarationId == declarationId && l.AcademicEvent.Date >= Today).ToListAsync();
        db.Set<ProgramCourseEventLink>().RemoveRange(links);
        db.AcademicEvents.RemoveRange(links.Select(l => l.AcademicEvent));
        Audit("Ders beyanı geri çekildi", declaration.Id,
            new { declaration.ParticipationId, declaration.SectionId, removedFutureEvents = links.Count });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["CourseMessage"] = "Gelecek ders kayıtları takvimden kaldırıldı; geçmiş kayıtlar korundu.";
        return RedirectToAction(nameof(Index), new { term = declaration.Course.Term });
    }

    private static DateOnly Max(DateOnly a, DateOnly b, DateOnly c) =>
        a > b ? a > c ? a : c : b > c ? b : c;
    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;

    private void Audit(string action, Guid id, object detail) => db.Audits.Add(new ProgramAudit
    {
        Actor = access.ActorId.ToString(), Faculty = ProgramRoles.ProgramFaculty,
        At = clock.GetUtcNow().UtcDateTime, RequestId = HttpContext.TraceIdentifier,
        Action = action, Record = id.ToString(), Detail = JsonSerializer.Serialize(detail)
    });
}
