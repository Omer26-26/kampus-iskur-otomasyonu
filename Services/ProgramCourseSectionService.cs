using System.Data;
using System.Text.Json;
using System.Text.RegularExpressions;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public sealed record ProgramCourseSessionDraft(int Weekday, TimeOnly StartTime,
    TimeOnly EndTime, string? Place);

public sealed record ProgramCourseSectionResult(Guid SectionId, Guid CourseId,
    string Term, string Code, string EducationCode,
    IReadOnlyList<ProgramCourseSessionDraft> Sessions);

public sealed class ProgramCourseSectionFailure(int statusCode, string message)
    : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

// Used by the secretary's MVC form and the JSON API. The local course catalog
// does not imply any external student-information-system integration.
public sealed class ProgramCourseSectionService(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock)
{
    public async Task<ProgramCourseSectionResult> CreateAsync(Guid courseId,
        string? term, string? code, string? educationCode,
        IReadOnlyList<ProgramCourseSessionDraft> sessions, string requestId = "",
        CancellationToken cancellationToken = default)
    {
        if (access.Role != ProgramRoles.Secretary ||
            access.Faculty != ProgramRoles.ProgramFaculty)
            throw new ProgramCourseSectionFailure(403, "Ders şubesi oluşturma yetkisi yok.");
        var normalizedCode = code?.Trim().ToUpperInvariant() ?? "";
        if (!Regex.IsMatch(normalizedCode, "^[A-Z0-9-]{1,20}$") ||
            educationCode is not ("01" or "11") ||
            term is { Length: > 30 })
            throw new ProgramCourseSectionFailure(400,
                "Şube kodu, öğretim türü veya dönem geçersiz.");
        if (sessions.Count > 14)
            throw new ProgramCourseSectionFailure(400, "Bir şubede en fazla 14 oturum olabilir.");
        var normalizedSessions = sessions.Select(s => s with
        { Place = s.Place?.Trim() ?? "" }).ToArray();
        foreach (var session in normalizedSessions)
            if (session.Weekday is < 1 or > 7 ||
                session.StartTime < new TimeOnly(7, 0) ||
                session.EndTime > new TimeOnly(23, 59) ||
                session.StartTime >= session.EndTime || session.Place!.Length > 100)
                throw new ProgramCourseSectionFailure(400,
                    "Ders günü, saati veya yeri geçersiz.");
        foreach (var group in normalizedSessions.GroupBy(s => s.Weekday))
        {
            var ordered = group.OrderBy(s => s.StartTime).ToArray();
            if (ordered.Zip(ordered.Skip(1)).Any(pair =>
                pair.First.EndTime > pair.Second.StartTime))
                throw new ProgramCourseSectionFailure(409,
                    "Şube oturumları aynı gün çakışıyor.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var course = await db.Courses.AsNoTracking().SingleOrDefaultAsync(c =>
            c.Id == courseId && c.Faculty == ProgramRoles.ProgramFaculty && c.Active,
            cancellationToken);
        if (course is null) throw new ProgramCourseSectionFailure(404,
            "Etkin Teknoloji Fakültesi dersi bulunamadı.");
        if (term is not null && term.Trim() != course.Term)
            throw new ProgramCourseSectionFailure(409,
                "Ders ve akademik dönem eşleşmiyor.");
        if (await db.CourseSections.AnyAsync(s => s.CourseId == courseId &&
            s.Code == normalizedCode && s.EducationCode == educationCode,
            cancellationToken))
            throw new ProgramCourseSectionFailure(409,
                "Bu dersin şubesi zaten kayıtlı.");

        var section = new ProgramCourseSection
        {
            CourseId = courseId, Code = normalizedCode,
            EducationCode = educationCode!
        };
        db.CourseSections.Add(section);
        foreach (var session in normalizedSessions)
            db.CourseSessions.Add(new ProgramCourseSession
            {
                SectionId = section.Id, Weekday = session.Weekday,
                StartTime = session.StartTime, EndTime = session.EndTime,
                Place = session.Place!
            });
        db.Audits.Add(new ProgramAudit
        {
            Actor = access.ActorId.ToString(), Faculty = ProgramRoles.ProgramFaculty,
            At = clock.GetUtcNow().UtcDateTime, RequestId = requestId,
            Action = "Ders şubesi kaydı", Record = section.Id.ToString(),
            Detail = JsonSerializer.Serialize(new
            {
                courseId, code = normalizedCode, educationCode,
                Oturumlar = normalizedSessions
            })
        });
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException error) when (IsUniqueConflict(error))
        {
            throw new ProgramCourseSectionFailure(409,
                "Bu dersin şubesi zaten kayıtlı.");
        }
        await tx.CommitAsync(cancellationToken);
        return new ProgramCourseSectionResult(section.Id, courseId, course.Term,
            normalizedCode, educationCode!, normalizedSessions);
    }

    private static bool IsUniqueConflict(DbUpdateException error) =>
        error.InnerException is Microsoft.Data.SqlClient.SqlException
        { Number: 2601 or 2627 };
}
