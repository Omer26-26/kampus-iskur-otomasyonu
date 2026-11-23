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
        ProgramCourseCatalog catalog;
        try { catalog = await new ProgramCourseSelectionService(db, access, clock).CatalogAsync(term); }
        catch (ProgramCourseSelectionFailure error)
        { return CourseFailure(error); }
        return View(new ProgramCoursesPage
        {
            IsSecretary = Secretary, Today = Today,
            Departments = await db.Departments.AsNoTracking()
                .Where(d => d.Faculty == ProgramRoles.ProgramFaculty && d.Active)
                .OrderBy(d => d.Name).ToListAsync(),
            Courses = catalog.Courses, Sections = catalog.Sections, Sessions = catalog.Sessions,
            Declarations = catalog.Declarations.OrderBy(d => d.DeclaredAt).ToArray(),
            OwnParticipation = catalog.OwnParticipation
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
        try
        {
            var result = await new ProgramCourseSelectionService(db, access, clock)
                .DeclareAsync(participationId, sectionId, HttpContext.TraceIdentifier);
            TempData["CourseMessage"] = "Ders şubeniz ve saatleri takvime kaydedildi.";
            return RedirectToAction(nameof(Index), new { term = result.Term });
        }
        catch (ProgramCourseSelectionFailure error)
        { return CourseFailure(error); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Withdraw(Guid declarationId)
    {
        try
        {
            var result = await new ProgramCourseSelectionService(db, access, clock)
                .WithdrawAsync(declarationId, HttpContext.TraceIdentifier);
            TempData["CourseMessage"] =
                "Gelecek ders kayıtları takvimden kaldırıldı; geçmiş kayıtlar korundu.";
            return RedirectToAction(nameof(Index), new { term = result.Term });
        }
        catch (ProgramCourseSelectionFailure error)
        { return CourseFailure(error); }
    }

    private IActionResult CourseFailure(ProgramCourseSelectionFailure error) =>
        error.StatusCode switch
        {
            StatusCodes.Status400BadRequest => BadRequest(error.Message),
            StatusCodes.Status403Forbidden => StatusCode(StatusCodes.Status403Forbidden),
            StatusCodes.Status404NotFound => NotFound(),
            StatusCodes.Status409Conflict => Conflict(error.Message),
            _ => StatusCode(error.StatusCode, error.Message)
        };

    private void Audit(string action, Guid id, object detail) => db.Audits.Add(new ProgramAudit
    {
        Actor = access.ActorId.ToString(), Faculty = ProgramRoles.ProgramFaculty,
        At = clock.GetUtcNow().UtcDateTime, RequestId = HttpContext.TraceIdentifier,
        Action = action, Record = id.ToString(), Detail = JsonSerializer.Serialize(detail)
    });
}
