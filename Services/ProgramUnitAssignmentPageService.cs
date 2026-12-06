using System.Data;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public sealed class ProgramUnitAssignmentPageService(
    ProgramDbContext db, ApplicationDbContext accounts, ProgramAccess access, TimeProvider clock)
{
    private const string Faculty = ProgramRoles.ProgramFaculty;
    private const string Actual = "Actual";

    public async Task<ProgramUnitAssignmentPage> ReadAsync(ProgramUnitAssignmentForm form,
        string? error, string? success, CancellationToken cancellation)
    {
        var today = ProgramRules.Today(clock.GetUtcNow());
        var period = Period(today);
        var currentAssignments = CurrentAssignments(today);
        var students = await ActiveParticipations(today).AsNoTracking()
            .OrderBy(p => p.Student.Name).ThenBy(p => p.Student.StudentNo)
            .Select(p => new
            {
                p.Id, p.Student.Name, p.Student.StudentNo, p.Student.Department, p.Unit,
                CurrentUnitId = currentAssignments.Where(a => a.ParticipationId == p.Id)
                    .OrderByDescending(a => a.From).ThenByDescending(a => a.AssignedAt)
                    .Select(a => (Guid?)a.UnitId).FirstOrDefault() ?? p.UnitId
            }).ToListAsync(cancellation);
        var allUnits = await db.Units.AsNoTracking().Where(u => u.Faculty == Faculty)
            .OrderBy(u => u.Name).ToListAsync(cancellation);
        var names = allUnits.ToDictionary(unit => unit.Id, unit => unit.Name);
        var targets = allUnits.Where(u => u.Active &&
            u.Name != HostedDemoAccountCatalog.StudentOneDemoUnitName &&
            (u.ParentUnitId == null || u.OutsideFaculty)).ToList();
        var currentStaff = await db.UnitStaffAssignments.AsNoTracking().Where(a =>
            a.Unit.Faculty == Faculty && a.Period == period && a.From <= today &&
            (a.Until == null || a.Until >= today)).ToListAsync(cancellation);
        var staffIds = currentStaff.Select(a => a.StaffId).Distinct().ToList();
        var staffNames = await accounts.Staff.AsNoTracking().Where(s =>
            staffIds.Contains(s.Id) && s.IsActive && s.Faculty == Faculty)
            .ToDictionaryAsync(s => s.Id, s => s.FullName, cancellation);
        var headcounts = students.Where(s => s.CurrentUnitId.HasValue &&
                !SyntheticAccountCatalog.IsSyntheticStudentNo(s.StudentNo))
            .GroupBy(s => s.CurrentUnitId!.Value).ToDictionary(g => g.Key, g => g.Count());

        string? Responsible(ProgramWorkUnit unit)
        {
            var role = unit.ParentUnitId == null ? ProgramRoles.UnitResponsible : ProgramRoles.ResponsibleStaff;
            var staff = currentStaff.Where(a => a.UnitId == unit.Id && a.Role == role &&
                staffNames.ContainsKey(a.StaffId)).ToList();
            if (staff.Count == 0 && unit.ParentUnitId is Guid parentId)
                staff = currentStaff.Where(a => a.UnitId == parentId &&
                    a.Role == ProgramRoles.UnitResponsible && staffNames.ContainsKey(a.StaffId)).ToList();
            return staff.Count == 0
                ? null
                : string.Join(", ", staff.Select(a => staffNames[a.StaffId]).Distinct().Order());
        }

        return new ProgramUnitAssignmentPage
        {
            Form = form, Error = error, Success = success,
            Students = students.Select(s => new ProgramUnitAssignmentStudent(s.Id,
                s.Name, s.StudentNo, s.Department, s.CurrentUnitId,
                s.CurrentUnitId is Guid unitId ? names.GetValueOrDefault(unitId) ??
                    (string.IsNullOrWhiteSpace(s.Unit) || s.Unit == "Atanmadı" ? "Adı belirsiz birim" : s.Unit)
                    : null)).ToList(),
            Units = targets.Select(u =>
            {
                var count = headcounts.GetValueOrDefault(u.Id) + allUnits
                    .Where(child => child.ParentUnitId == u.Id)
                    .Sum(child => headcounts.GetValueOrDefault(child.Id));
                return new ProgramUnitAssignmentUnit(u.Id, u.Name, Responsible(u), count,
                    u.Capacity, u.Capacity is int capacity ? Math.Max(0, capacity - count) : null);
            }).ToList()
        };
    }

    public async Task<(int Count, string UnitName)> AssignAsync(ProgramUnitAssignmentForm form,
        string requestId, CancellationToken cancellation)
    {
        if (access.Role != ProgramRoles.Secretary || access.Faculty != Faculty)
            throw new ProgramStudentUnitAssignmentFailure(403, "Birim atama yetkiniz yok.");
        var ids = form.SelectedIds ?? [];
        if (form.UnitId is not Guid unitId || unitId == Guid.Empty)
            throw new ProgramStudentUnitAssignmentFailure(400, "Bir çalışma birimi seçiniz.");
        if (ids.Length is 0 or > 200 || ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Length)
            throw new ProgramStudentUnitAssignmentFailure(400, "1–200 benzersiz öğrenci seçiniz.");
        var reason = form.Reason?.Trim();
        if (reason?.Length > 500)
            throw new ProgramStudentUnitAssignmentFailure(400, "Gerekçe en fazla 500 karakter olabilir.");

        var timestamp = clock.GetUtcNow();
        var today = ProgramRules.Today(timestamp);
        var period = Period(today);
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellation);
            var selected = await ActiveParticipations(today).Where(p => ids.Contains(p.Id))
                .ToListAsync(cancellation);
            if (selected.Count != ids.Length)
                throw new ProgramStudentUnitAssignmentFailure(409,
                    "Seçilen öğrencilerden biri artık atanabilecek durumda değil. Listeyi kontrol ediniz.");
            var currentRows = await CurrentAssignments(today)
                .Where(a => ids.Contains(a.ParticipationId)).ToListAsync(cancellation);
            if (currentRows.GroupBy(a => a.ParticipationId).Any(group => group.Count() > 1))
                throw new ProgramStudentUnitAssignmentFailure(409,
                    "Seçilen öğrencilerden birinin çakışan birim atamaları var.");

            var currentById = currentRows.ToDictionary(a => a.ParticipationId);
            Guid? CurrentUnit(Participation p) => currentById.GetValueOrDefault(p.Id)?.UnitId ?? p.UnitId;
            var changed = selected.Where(p => CurrentUnit(p) != unitId).ToList();
            if (changed.Count == 0)
                throw new ProgramStudentUnitAssignmentFailure(409,
                    "Seçilen öğrenciler zaten bu birimde çalışıyor.");
            var changedIds = changed.Select(p => p.Id).ToArray();
            var movedIds = changed.Where(p => CurrentUnit(p).HasValue).Select(p => p.Id).ToArray();
            if (movedIds.Length > 0 && string.IsNullOrWhiteSpace(reason))
                throw new ProgramStudentUnitAssignmentFailure(400,
                    "Mevcut birimi değişen öğrenciler için değişiklik gerekçesi yazınız.");

            var validation = await new ProgramStudentUnitCapacityValidator(db, access, clock)
                .ValidateAsync(changedIds, unitId, period, today, allowSameDayReplacement: true);
            if (validation.Forbidden)
                throw new ProgramStudentUnitAssignmentFailure(403,
                    string.Join(" ", validation.Page.Errors));
            if (validation.Page.Errors.Count > 0)
                throw new ProgramStudentUnitAssignmentFailure(409,
                    string.Join(" ", validation.Page.Errors));
            var target = validation.Page.TargetUnit!;
            if (target.Name == HostedDemoAccountCatalog.StudentOneDemoUnitName)
                throw new ProgramStudentUnitAssignmentFailure(403, "Bu çalışma birimine atama yapılamaz.");

            if (await db.Attendance.AnyAsync(a => a.PlannedDay.Date == today &&
                    movedIds.Contains(a.PlannedDay.Plan.ParticipationId), cancellation) ||
                await db.SignatureEvents.AnyAsync(e => e.PlannedDay.Date == today &&
                    movedIds.Contains(e.PlannedDay.Plan.ParticipationId), cancellation))
                throw new ProgramStudentUnitAssignmentFailure(409,
                    "Bugüne ait devam kaydı bulunan öğrencinin birimi bugün değiştirilemez.");

            var oldStaff = await db.StudentStaffAssignments.Where(a =>
                movedIds.Contains(a.ParticipationId) && (a.Until == null || a.Until >= today))
                .ToListAsync(cancellation);
            if (oldStaff.Any(a => a.From >= today))
                throw new ProgramStudentUnitAssignmentFailure(409,
                    "Bugün başlayan veya ileri tarihli sorumlu personel ataması var. Önce bu kaydı düzenleyiniz.");
            foreach (var assignment in oldStaff) assignment.Until = today.AddDays(-1);

            foreach (var participant in changed)
            {
                var previous = CurrentUnit(participant);
                if (currentById.TryGetValue(participant.Id, out var current) && current.From == today)
                {
                    // A day can have a single workplace. Retain the previous unit in the audit.
                    current.UnitId = target.Id;
                    current.AssignedBy = access.ActorId;
                    current.AssignedAt = timestamp.UtcDateTime;
                    current.Until = null;
                }
                else
                {
                    if (current is not null)
                        current.Until = today.AddDays(-1);
                    db.StudentUnitAssignments.Add(NewAssignment(participant.Id,
                        target.Id, today, timestamp));
                }
                participant.UnitId = target.Id;
                participant.Unit = target.Name;
                db.Audits.Add(new ProgramAudit
                {
                    At = timestamp.UtcDateTime, Actor = access.ActorId.ToString(),
                    Faculty = Faculty, RequestId = requestId, Record = participant.Id.ToString(),
                    Action = previous.HasValue ? "Öğrencinin fiilî birimi değiştirildi" : "Öğrenci fiilî birime atandı",
                    Detail = JsonSerializer.Serialize(new
                    {
                        PreviousUnitId = previous, NewUnitId = target.Id,
                        Day = today, Period = period, Reason = previous.HasValue ? reason : null
                    })
                });
            }
            await db.SaveChangesAsync(cancellation);
            await transaction.CommitAsync(cancellation);
            return (changed.Count, target.Name);
        }
        catch (DbUpdateException error) when (error.InnerException is not SqlException ||
            error.InnerException is SqlException { Number: 1205 or 2601 or 2627 })
        {
            throw new ProgramStudentUnitAssignmentFailure(409,
                "Yazma işlemi bir başka atamayla çakıştı. Listeyi yenileyip yeniden deneyiniz.");
        }
        catch (SqlException error) when (error.Number == 1205)
        {
            throw new ProgramStudentUnitAssignmentFailure(409,
                "Yazma işlemi bir başka atamayla çakıştı. Listeyi yenileyip yeniden deneyiniz.");
        }
    }

    private IQueryable<Participation> ActiveParticipations(DateOnly today) =>
        access.Scope(db.Participations, today).Where(p =>
            p.Student.Active && p.Student.StudentNo != HostedDemoAccountCatalog.StudentOneNumber &&
            p.Start <= today && (p.End == null || p.End >= today));

    private IQueryable<ProgramStudentUnitAssignment> CurrentAssignments(DateOnly today) =>
        db.StudentUnitAssignments.Where(a => a.Kind == Actual && a.From <= today &&
            (a.Until == null || a.Until >= today));

    private ProgramStudentUnitAssignment NewAssignment(Guid participationId, Guid unitId,
        DateOnly from, DateTimeOffset timestamp) => new()
        {
            ParticipationId = participationId, UnitId = unitId, Kind = Actual, From = from,
            AssignedBy = access.ActorId, AssignedAt = timestamp.UtcDateTime
        };

    private static string Period(DateOnly day) => day.Month >= 9
        ? $"{day.Year}-{day.Year + 1}"
        : $"{day.Year - 1}-{day.Year}";
}
