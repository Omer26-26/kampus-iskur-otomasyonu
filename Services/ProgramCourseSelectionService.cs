using System.Data;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public sealed record ProgramCourseCatalog(
    Participation? OwnParticipation,
    IReadOnlyList<ProgramCourse> Courses,
    IReadOnlyList<ProgramCourseSection> Sections,
    IReadOnlyList<ProgramCourseSession> Sessions,
    IReadOnlyList<ProgramCourseDeclaration> Declarations);

public sealed record ProgramCourseSelectionResult(Guid ParticipationId, string Term,
    IReadOnlyList<Guid> SectionIds, bool Changed, int AddedEvents, int RemovedEvents);

public sealed class ProgramCourseSelectionFailure(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

// A replacement represents the complete active selection for exactly one academic
// term. MVC add/withdraw operations and JSON PUT share this transaction and rules.
public sealed class ProgramCourseSelectionService(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock)
{
    private DateOnly Today => ProgramRules.Today(clock.GetUtcNow());

    public async Task<ProgramCourseCatalog> CatalogAsync(string? term,
        CancellationToken cancellationToken = default)
    {
        if (access.Role is not (ProgramRoles.Secretary or ProgramRoles.Student) ||
            access.Faculty != ProgramRoles.ProgramFaculty)
            throw new ProgramCourseSelectionFailure(403, "Ders kataloğu yetkisi yok.");
        if (term is { Length: > 30 })
            throw new ProgramCourseSelectionFailure(400, "Dönem adı çok uzun.");
        var secretary = access.Role == ProgramRoles.Secretary;
        var courses = await db.Courses.AsNoTracking()
            .Where(c => c.Faculty == ProgramRoles.ProgramFaculty &&
                (term == null || c.Term == term) && (secretary || c.Active))
            .OrderByDescending(c => c.StartsOn).ThenBy(c => c.Code)
            .ToListAsync(cancellationToken);
        Participation? own = null;
        if (!secretary)
        {
            own = await db.Participations.AsNoTracking().Include(p => p.Student)
                .Where(p => p.StudentId == access.ProgramStudentId &&
                    p.Student.Faculty == ProgramRoles.ProgramFaculty && p.Student.Active &&
                    p.Start <= Today && (p.End == null || p.End >= Today))
                .OrderByDescending(p => p.Start).FirstOrDefaultAsync(cancellationToken);
            courses = courses.Where(c => own is not null &&
                (c.DepartmentId == null || c.DepartmentId == own.Student.DepartmentId) &&
                c.EndsOn >= Today).ToList();
        }
        var courseIds = courses.Select(c => c.Id).ToArray();
        var sections = await db.CourseSections.AsNoTracking()
            .Where(s => courseIds.Contains(s.CourseId) && (secretary || s.Active))
            .OrderBy(s => s.Code).ToListAsync(cancellationToken);
        if (!secretary)
            sections = own is not null && AccountConventions.TryParseStudentNumber(
                    own.Student.StudentNo, out var parts)
                ? sections.Where(s => s.EducationCode == parts!.EducationCode).ToList()
                : [];
        var sectionIds = sections.Select(s => s.Id).ToArray();
        var sessions = await db.CourseSessions.AsNoTracking()
            .Where(s => sectionIds.Contains(s.SectionId))
            .OrderBy(s => s.Weekday).ThenBy(s => s.StartTime)
            .ToListAsync(cancellationToken);
        var declarations = own is null ? [] : await db.CourseDeclarations.AsNoTracking()
            .Where(d => d.ParticipationId == own.Id && d.WithdrawnAt == null)
            .ToListAsync(cancellationToken);
        return new ProgramCourseCatalog(own, courses, sections, sessions, declarations);
    }

    public Task<ProgramCourseSelectionResult> ReplaceAsync(Guid participationId, string term,
        IReadOnlyCollection<Guid> sectionIds, string requestId = "",
        CancellationToken cancellationToken = default) =>
        ChangeAsync(participationId, term, sectionIds, null, null, requestId,
            cancellationToken);

    public Task<ProgramCourseSelectionResult> DeclareAsync(Guid participationId, Guid sectionId,
        string requestId = "", CancellationToken cancellationToken = default) =>
        ChangeAsync(participationId, null, null, sectionId, null, requestId,
            cancellationToken);

    public Task<ProgramCourseSelectionResult> WithdrawAsync(Guid declarationId,
        string requestId = "", CancellationToken cancellationToken = default) =>
        ChangeAsync(null, null, null, null, declarationId, requestId,
            cancellationToken);

    private async Task<ProgramCourseSelectionResult> ChangeAsync(Guid? participationId,
        string? term, IReadOnlyCollection<Guid>? replacement, Guid? addSectionId,
        Guid? withdrawDeclarationId, string requestId, CancellationToken cancellationToken)
    {
        if (access.Role != ProgramRoles.Student || access.Faculty != ProgramRoles.ProgramFaculty)
            throw new ProgramCourseSelectionFailure(403, "Ders beyanı yalnız öğrenci içindir.");
        if (replacement is { Count: > 50 } ||
            replacement?.Any(id => id == Guid.Empty) == true ||
            replacement is not null && replacement.Distinct().Count() != replacement.Count)
            throw new ProgramCourseSelectionFailure(400, "Şube kimlikleri geçersiz veya tekrarlı.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        ProgramCourseDeclaration? withdrawn = null;
        ProgramCourseSection? addedSection = null;
        if (withdrawDeclarationId is Guid declarationId)
        {
            withdrawn = await db.CourseDeclarations.Include(d => d.Course)
                .SingleOrDefaultAsync(d => d.Id == declarationId && d.WithdrawnAt == null &&
                    d.Participation.StudentId == access.ProgramStudentId &&
                    d.Participation.Student.Faculty == ProgramRoles.ProgramFaculty,
                    cancellationToken);
            if (withdrawn is null) throw new ProgramCourseSelectionFailure(404,
                "Beyan bulunamadı.");
            participationId = withdrawn.ParticipationId;
            term = withdrawn.Course.Term;
        }
        if (addSectionId is Guid sectionId)
        {
            addedSection = await db.CourseSections.AsNoTracking().Include(s => s.Course)
                .SingleOrDefaultAsync(s => s.Id == sectionId, cancellationToken);
            if (addedSection is null) throw new ProgramCourseSelectionFailure(403,
                "Şube beyan edilemez.");
            term = addedSection.Course.Term;
        }
        if (participationId is null || string.IsNullOrWhiteSpace(term) || term.Length > 30)
            throw new ProgramCourseSelectionFailure(400, "Katılım veya akademik dönem geçersiz.");
        var participation = await db.Participations.AsNoTracking().Include(p => p.Student)
            .SingleOrDefaultAsync(p => p.Id == participationId &&
                p.StudentId == access.ProgramStudentId &&
                p.Student.Faculty == ProgramRoles.ProgramFaculty && p.Student.Active &&
                p.Start <= Today && (p.End == null || p.End >= Today),
                cancellationToken);
        if (participation is null) throw new ProgramCourseSelectionFailure(404,
            "Aktif katılım bulunamadı.");

        var current = await db.CourseDeclarations.Include(d => d.Course)
            .Where(d => d.ParticipationId == participation.Id && d.WithdrawnAt == null &&
                d.Course.Term == term).ToListAsync(cancellationToken);
        Guid[] desired;
        if (replacement is not null) desired = replacement.Order().ToArray();
        else if (addedSection is not null)
        {
            desired = current.Where(d => d.CourseId != addedSection.CourseId)
                .Select(d => d.SectionId).Append(addedSection.Id).Order().ToArray();
        }
        else desired = current.Where(d => d.Id != withdrawn!.Id)
            .Select(d => d.SectionId).Order().ToArray();
        var oldIds = current.Select(d => d.SectionId).Order().ToArray();
        if (oldIds.SequenceEqual(desired))
        {
            if (replacement is null) throw new ProgramCourseSelectionFailure(409,
                "Şube zaten beyan edildi.");
            return new ProgramCourseSelectionResult(participation.Id, term, desired,
                false, 0, 0);
        }

        var selectedSections = await db.CourseSections.AsNoTracking().Include(s => s.Course)
            .Where(s => desired.Contains(s.Id)).ToListAsync(cancellationToken);
        var retainedIds = current.Where(d => desired.Contains(d.SectionId))
            .Select(d => d.SectionId).ToHashSet();
        var addedSections = selectedSections.Where(s => !retainedIds.Contains(s.Id)).ToArray();
        if (selectedSections.Count != desired.Length ||
            !AccountConventions.TryParseStudentNumber(participation.Student.StudentNo,
                out var parts) ||
            selectedSections.Any(s =>
                s.Course.Faculty != ProgramRoles.ProgramFaculty || s.Course.Term != term ||
                s.Course.DepartmentId is Guid departmentId &&
                    departmentId != participation.Student.DepartmentId ||
                s.EducationCode != parts!.EducationCode) ||
            addedSections.Any(s => !s.Active || !s.Course.Active ||
                s.Course.EndsOn < Today))
            throw new ProgramCourseSelectionFailure(403,
                "Şube öğrencinin aktif ders kataloğuna uygun değil.");
        if (selectedSections.GroupBy(s => s.CourseId).Any(g => g.Count() > 1))
            throw new ProgramCourseSelectionFailure(400,
                "Aynı ders için yalnız bir şube seçilebilir.");

        var addedIds = addedSections.Select(s => s.Id).ToArray();
        var allSessions = await db.CourseSessions.AsNoTracking()
            .Where(s => addedIds.Contains(s.SectionId))
            .ToListAsync(cancellationToken);
        var occurrences = new Dictionary<Guid, IReadOnlyList<CourseOccurrence>>();
        foreach (var section in addedSections)
        {
            var sessions = allSessions.Where(s => s.SectionId == section.Id).ToArray();
            if (sessions.Length == 0) throw new ProgramCourseSelectionFailure(409,
                "Şubenin ders saatleri henüz tanımlanmamış.");
            var first = Max(section.Course.StartsOn, participation.Start, Today);
            var last = Min(section.Course.EndsOn,
                participation.End ?? section.Course.EndsOn);
            if (last < first) throw new ProgramCourseSelectionFailure(409,
                "Ders tarihleri aktif katılım döneminin dışında.");
            IReadOnlyList<CourseOccurrence> expanded;
            try { expanded = CourseScheduleRules.Expand(first, last, sessions); }
            catch (ArgumentException) { throw new ProgramCourseSelectionFailure(409,
                "Şubenin haftalık ders saatleri geçersiz."); }
            if (expanded.Count == 0) throw new ProgramCourseSelectionFailure(409,
                "Bu dönemde şubenin ders günü bulunmuyor.");
            occurrences[section.Id] = expanded;
        }

        var proposed = occurrences.SelectMany(pair => pair.Value.Select(o =>
            new { SectionId = pair.Key, o.Date, o.StartTime, o.EndTime })).ToArray();
        if (proposed.GroupBy(o => o.Date).Any(group =>
            group.Any(a => group.Any(b => a.SectionId != b.SectionId &&
                CourseScheduleRules.Overlaps(a.StartTime, a.EndTime,
                    b.StartTime, b.EndTime)))))
            throw new ProgramCourseSelectionFailure(409,
                "Seçilen şubeler kendi aralarında çakışıyor.");
        if (proposed.Length > 0)
        {
        var firstDate = proposed.Min(o => o.Date);
        var lastDate = proposed.Max(o => o.Date);
        var approvedWork = await db.Days.AsNoTracking()
            .Where(d => d.Plan.ParticipationId == participation.Id &&
                d.Plan.State == "Onaylandı" && d.Date >= firstDate && d.Date <= lastDate)
            .Select(d => new { d.Date, d.Slot, d.StartTime, d.EndTime })
            .ToListAsync(cancellationToken);
        if (proposed.Any(c => approvedWork.Any(w => w.Date == c.Date &&
            (w.StartTime is { } start && w.EndTime is { } end
                ? CourseScheduleRules.Overlaps(c.StartTime, c.EndTime, start, end)
                : w.Slot == "Tam" ||
                  w.Slot == "Öğleden önce" && c.StartTime < new TimeOnly(12, 0) ||
                  w.Slot == "Öğleden sonra" && c.EndTime > new TimeOnly(12, 0)))))
            throw new ProgramCourseSelectionFailure(409,
                "Yeni ders saatleri onaylı çalışma planıyla çakışıyor.");
        var manuallyDeclared = await db.AcademicEvents.AsNoTracking()
            .Where(e => e.ParticipationId == participation.Id && e.Source == "Declared" &&
                e.Kind == "Class" && e.Date >= firstDate && e.Date <= lastDate)
            .Select(e => new { e.Date, e.StartTime, e.EndTime })
            .ToListAsync(cancellationToken);
        if (proposed.Any(c => manuallyDeclared.Any(e => e.Date == c.Date &&
            CourseScheduleRules.Overlaps(c.StartTime, c.EndTime,
                e.StartTime, e.EndTime))))
            throw new ProgramCourseSelectionFailure(409,
                "Seçilen şube kendi beyan ettiğiniz başka bir ders saatiyle çakışıyor.");
        var removedCurrentIds = current.Where(d => !desired.Contains(d.SectionId))
            .Select(d => d.Id).ToArray();
        var retainedDeclarationIds = await db.CourseDeclarations.AsNoTracking()
            .Where(d => d.ParticipationId == participation.Id && d.WithdrawnAt == null &&
                !removedCurrentIds.Contains(d.Id))
            .Select(d => d.Id).ToArrayAsync(cancellationToken);
        var otherCourseEvents = await db.CourseEventLinks.AsNoTracking()
            .Where(l => retainedDeclarationIds.Contains(l.DeclarationId) &&
                l.AcademicEvent.Date >= firstDate && l.AcademicEvent.Date <= lastDate)
            .Select(l => new { l.AcademicEvent.Date, l.AcademicEvent.StartTime,
                l.AcademicEvent.EndTime }).ToListAsync(cancellationToken);
        if (proposed.Any(c => otherCourseEvents.Any(e => e.Date == c.Date &&
            CourseScheduleRules.Overlaps(c.StartTime, c.EndTime,
                e.StartTime, e.EndTime))))
            throw new ProgramCourseSelectionFailure(409,
                "Seçilen şube başka beyan edilmiş dersle çakışıyor.");
        }

        var removed = current.Where(d => !desired.Contains(d.SectionId)).ToArray();
        var removedIds = removed.Select(d => d.Id).ToArray();
        var oldLinks = await db.CourseEventLinks.Include(l => l.AcademicEvent)
            .Where(l => removedIds.Contains(l.DeclarationId) && l.AcademicEvent.Date >= Today)
            .ToListAsync(cancellationToken);
        foreach (var item in removed) item.WithdrawnAt = clock.GetUtcNow();
        db.CourseEventLinks.RemoveRange(oldLinks);
        db.AcademicEvents.RemoveRange(oldLinks.Select(l => l.AcademicEvent));
        // Release the filtered unique (participation, course) key before a new
        // section of the same course is inserted; the transaction stays atomic.
        await db.SaveChangesAsync(cancellationToken);

        var addedEvents = 0;
        foreach (var section in addedSections)
        {
            var declaration = new ProgramCourseDeclaration
            {
                ParticipationId = participation.Id, CourseId = section.CourseId,
                SectionId = section.Id, DeclaredAt = clock.GetUtcNow()
            };
            db.CourseDeclarations.Add(declaration);
            var title = $"{section.Course.Name} · {section.Code}";
            if (title.Length > 150) title = title[..150];
            foreach (var occurrence in occurrences[section.Id])
            {
                var academicEvent = new AcademicEvent
                {
                    ParticipationId = participation.Id, Date = occurrence.Date,
                    Kind = "Class", Title = title, Source = "Catalog",
                    StartTime = occurrence.StartTime, EndTime = occurrence.EndTime
                };
                db.AcademicEvents.Add(academicEvent);
                db.CourseEventLinks.Add(new ProgramCourseEventLink
                { Declaration = declaration, AcademicEvent = academicEvent });
                addedEvents++;
            }
        }
        db.Audits.Add(new ProgramAudit
        {
            Actor = access.ActorId.ToString(), Faculty = ProgramRoles.ProgramFaculty,
            At = clock.GetUtcNow().UtcDateTime, RequestId = requestId,
            Action = replacement is not null ? "Ders seçimleri yenilendi" :
                addedSection is not null ? "Ders şubesi beyanı" :
                "Ders beyanı geri çekildi",
            Record = participation.Id.ToString(),
            Detail = JsonSerializer.Serialize(new
            {
                Term = term, Before = oldIds, After = desired,
                AddedEvents = addedEvents, RemovedEvents = oldLinks.Count
            })
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ProgramCourseSelectionResult(participation.Id, term, desired,
            true, addedEvents, oldLinks.Count);
    }

    private static DateOnly Max(DateOnly a, DateOnly b, DateOnly c) =>
        a > b ? a > c ? a : c : b > c ? b : c;
    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;
}
