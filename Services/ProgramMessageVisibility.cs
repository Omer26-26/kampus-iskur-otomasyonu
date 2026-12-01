using System.Text.RegularExpressions;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

// A message is visible to its recipient only within the dated program scope in
// which it was sent. Both the MVC inbox and REST notifications use this rule.
public sealed class ProgramMessageVisibility(
    ProgramDbContext db, ApplicationDbContext accounts,
    ProgramAccess access, TimeProvider clock)
{
    private const string Faculty = ProgramRoles.ProgramFaculty;

    public async Task<bool> CanSeeIncomingAsync(ProgramMessage message,
        CancellationToken cancellation = default)
    {
        if (message.Faculty != Faculty || message.RecipientId != access.ActorId ||
            message.RecipientRole != access.Role) return false;
        var date = ProgramRules.Today(message.SentAt);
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
            if (access.Role != ProgramRoles.Student && await participation.AnyAsync(p =>
                SyntheticAccountCatalog.AllSyntheticStudentNumbers.Contains(p.Student.StudentNo) ||
                p.Student.StudentNo.StartsWith("269901"), cancellation)) return false;
            var ownsPeriod = access.Role == ProgramRoles.Student
                ? await participation.AnyAsync(p => p.StudentId == access.ProgramStudentId,
                    cancellation)
                : await access.Scope(participation, date).AnyAsync(cancellation);
            if (!ownsPeriod) return false;
            if (message.UnitId is Guid relatedUnitId &&
                !await ParticipationUnitAsync(participationId, relatedUnitId, date, cancellation))
                return false;
        }
        else if (access.Role == ProgramRoles.Student) return false;

        return message.UnitId is not Guid unitId ||
            await UnitScopeAsync(unitId, date, cancellation);
    }

    public async Task<bool> CanMarkReadAsync(CancellationToken cancellation = default) =>
        access.Role != ProgramRoles.Student ||
        await db.Students.AsNoTracking().AnyAsync(s => s.Id == access.ProgramStudentId &&
            s.Faculty == Faculty && s.Active, cancellation);

    private async Task<bool> ParticipationUnitAsync(Guid participationId, Guid unitId,
        DateOnly date, CancellationToken cancellation)
    {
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
        // Legacy UnitId is a current-day fallback only.
        return date == ProgramRules.Today(clock.GetUtcNow()) &&
            await db.Participations.AsNoTracking().AnyAsync(p => p.Id == participationId &&
                p.UnitId == unitId, cancellation);
    }

    private async Task<bool> UnitScopeAsync(Guid unitId, DateOnly date,
        CancellationToken cancellation)
    {
        if (!await db.Units.AsNoTracking().AnyAsync(u => u.Id == unitId &&
                u.Faculty == Faculty, cancellation)) return false;
        if (access.Role is ProgramRoles.Secretary or ProgramRoles.Student) return true;
        return await db.UnitStaffAssignments.AsNoTracking().AnyAsync(a =>
            a.StaffId == access.ActorId && a.Role == access.Role && a.From <= date &&
            (a.Until == null || a.Until >= date) &&
            (a.UnitId == unitId || access.Role == ProgramRoles.UnitResponsible &&
                db.Units.Any(u => u.Id == unitId && u.ParentUnitId == a.UnitId)), cancellation);
    }

    public static string Redact(string value)
    {
        var iban = Regex.Replace(value, @"(?<![A-Za-z0-9])TR(?:[ \t-]?[0-9]){24}(?![0-9])",
            "[IBAN gizlendi]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromMilliseconds(100));
        return Regex.Replace(iban, @"(?<![0-9])(?:[0-9][ \t-]?){10}[0-9](?![0-9])",
            "[T.C. kimlik no gizlendi]", RegexOptions.CultureInvariant,
            TimeSpan.FromMilliseconds(100));
    }
}
