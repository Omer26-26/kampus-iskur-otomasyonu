using System.Text.RegularExpressions;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public sealed class ProgramStudentUnitCapacityValidator(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock)
{
    private DateOnly Today => ProgramRules.Today(clock.GetUtcNow());
    public sealed record ProgramStudentUnitValidation(UnitHierarchyBulkPreview Page, bool Forbidden);

    public async Task<ProgramStudentUnitValidation> ValidateAsync(Guid[] participationIds, Guid unitId,
        string period, DateOnly from, bool allowSameDayReplacement = false)
    {
        participationIds ??= [];
        var errors = new List<string>();
        UnitHierarchyBulkPreview WithErrors(IEnumerable<string> values) => new()
        {
            Period = period, From = from, Errors = values.ToList()
        };
        if (!ValidDates(period, from, null) || from < Today)
            errors.Add("Başlangıç tarihi bugün veya sonrası ve seçili dönem içinde olmalıdır.");
        if (participationIds.Length is 0 or > 200 ||
            participationIds.Distinct().Count() != participationIds.Length)
            errors.Add("1–200 benzersiz öğrenci seçiniz.");
        if (errors.Count > 0)
            return new ProgramStudentUnitValidation(WithErrors(errors), false);
        var target = await db.Units.AsNoTracking().SingleOrDefaultAsync(u =>
            u.Id == unitId && u.Active && u.Faculty == ProgramRoles.ProgramFaculty);
        if (target == null) return new ProgramStudentUnitValidation(WithErrors(["Hedef birim bulunamadı."]), true);
        if (access.Role == ProgramRoles.Secretary)
        {
            if (target.ParentUnitId != null && !target.OutsideFaculty)
                return new ProgramStudentUnitValidation(WithErrors(["Fakülte içi alt birimi yalnız Birim Sorumlusu atayabilir."]), true);
        }
        else if (target.ParentUnitId == null ||
            !await IsCurrentUnitManager(target.ParentUnitId.Value, period))
            return new ProgramStudentUnitValidation(WithErrors(["Hedef alt birim yetki alanı dışında."]), true);

        var selected = await db.Participations.AsNoTracking().Include(p => p.Student)
            .Where(p => participationIds.Contains(p.Id) &&
                p.Student.Faculty == ProgramRoles.ProgramFaculty).ToListAsync();
        if (selected.Count != participationIds.Length)
            return new ProgramStudentUnitValidation(WithErrors(["Seçili öğrenci yetki alanı dışında."]), true);
        var scopedIds = await access.Scope(db.Participations.AsNoTracking(), from)
            .Where(p => participationIds.Contains(p.Id)).Select(p => p.Id).ToListAsync();
        if (scopedIds.Count != selected.Count)
            return new ProgramStudentUnitValidation(WithErrors(["Seçili öğrenci yetki alanı dışında."]), true);
        var current = await db.StudentUnitAssignments.AsNoTracking()
            .Include(a => a.Unit).Where(a => participationIds.Contains(a.ParticipationId) &&
                a.Kind == "Actual" && a.From <= from && (a.Until == null || a.Until >= from))
            .ToListAsync();
        var upcoming = await db.StudentUnitAssignments.AsNoTracking().Where(a =>
            participationIds.Contains(a.ParticipationId) && a.Kind == "Actual" &&
            a.From >= from).ToListAsync();
        foreach (var participant in selected)
        {
            if (!participant.Student.Active || participant.Start > from ||
                participant.End != null && participant.End < from)
                errors.Add($"{participant.Student.StudentNo}: öğrenci veya katılım etkin değil.");
            if (upcoming.Any(a => a.ParticipationId == participant.Id &&
                (!allowSameDayReplacement || a.From > from)))
                errors.Add($"{participant.Student.StudentNo}: aynı veya sonraki tarihte birim ataması var.");
            var actual = current.SingleOrDefault(a => a.ParticipationId == participant.Id);
            if ((actual?.UnitId ?? participant.UnitId) == target.Id)
                errors.Add($"{participant.Student.StudentNo}: hedef birimde zaten çalışıyor.");
            if (access.Role == ProgramRoles.UnitResponsible)
            {
                var currentUnitId = actual?.UnitId ?? participant.UnitId;
                var sameUpper = currentUnitId.HasValue && await db.Units.AnyAsync(u =>
                    u.Id == currentUnitId &&
                    (u.Id == target.ParentUnitId || u.ParentUnitId == target.ParentUnitId));
                var initialScope = !currentUnitId.HasValue && await db.StudentUnitAssignments.AnyAsync(a =>
                    a.ParticipationId == participant.Id && a.Kind == "Initial" &&
                    a.UnitId == target.ParentUnitId && a.From <= from &&
                    (a.Until == null || a.Until >= from));
                if (!sameUpper && !initialScope)
                    return new ProgramStudentUnitValidation(WithErrors(["Öğrenci başka fiilî birimden taşınamaz."]), true);
            }
        }

        var capacityUnits = new List<ProgramWorkUnit> { target };
        if (target.ParentUnitId.HasValue)
        {
            var parent = await db.Units.AsNoTracking().SingleAsync(u => u.Id == target.ParentUnitId);
            capacityUnits.Add(parent);
        }
        var targetProjected = 0;
        var periodEnd = new DateOnly(int.Parse(period[5..]), 8, 31);
        var selectedIds = participationIds.ToHashSet();
        foreach (var capacityUnit in capacityUnits)
        {
            var relevantUnitIds = capacityUnit.Id == target.Id && target.ParentUnitId.HasValue
                ? new List<Guid> { target.Id }
                : await db.Units.AsNoTracking()
                    .Where(u => u.Id == capacityUnit.Id || u.ParentUnitId == capacityUnit.Id)
                    .Select(u => u.Id).ToListAsync();
            var assigned = await db.StudentUnitAssignments.AsNoTracking()
                .Include(a => a.Participation).ThenInclude(p => p.Student)
                .Where(a => a.Kind == "Actual" && relevantUnitIds.Contains(a.UnitId) &&
                    a.From <= periodEnd && (a.Until == null || a.Until >= from) &&
                    a.Participation.Student.Faculty == ProgramRoles.ProgramFaculty &&
                    !SyntheticAccountCatalog.AllSyntheticStudentNumbers.Contains(a.Participation.Student.StudentNo) &&
                    !a.Participation.Student.StudentNo.StartsWith("269901") &&
                    a.Participation.Student.Active && a.Participation.Start <= periodEnd &&
                    (a.Participation.End == null || a.Participation.End >= from))
                .ToListAsync();
            var legacy = await db.Participations.AsNoTracking().Include(p => p.Student).Where(p =>
                p.UnitId != null && relevantUnitIds.Contains(p.UnitId.Value) &&
                p.Student.Faculty == ProgramRoles.ProgramFaculty &&
                !SyntheticAccountCatalog.AllSyntheticStudentNumbers.Contains(p.Student.StudentNo) &&
                !p.Student.StudentNo.StartsWith("269901") &&
                p.Student.Active && p.Start <= periodEnd && (p.End == null || p.End >= from))
                .ToListAsync();
            var legacyIds = legacy.Select(p => p.Id).ToList();
            var otherActual = await db.StudentUnitAssignments.AsNoTracking().Where(a =>
                legacyIds.Contains(a.ParticipationId) && a.Kind == "Actual" &&
                a.From <= periodEnd && (a.Until == null || a.Until >= from)).ToListAsync();
            var checkpoints = new HashSet<DateOnly> { from };
            void Boundary(DateOnly candidate)
            {
                if (candidate >= from && candidate <= periodEnd) checkpoints.Add(candidate);
            }
            foreach (var a in assigned.Concat(otherActual))
            {
                Boundary(a.From);
                if (a.Until.HasValue && a.Until.Value < periodEnd) Boundary(a.Until.Value.AddDays(1));
            }
            foreach (var p in legacy.Concat(selected))
            {
                Boundary(p.Start);
                if (p.End.HasValue && p.End.Value < periodEnd) Boundary(p.End.Value.AddDays(1));
            }
            foreach (var a in assigned)
            {
                Boundary(a.Participation.Start);
                if (a.Participation.End.HasValue && a.Participation.End.Value < periodEnd)
                    Boundary(a.Participation.End.Value.AddDays(1));
            }
            var maximum = 0;
            foreach (var checkpoint in checkpoints.Order())
            {
                var assignedAt = assigned.Where(a => !selectedIds.Contains(a.ParticipationId) &&
                    a.From <= checkpoint && (a.Until == null || a.Until >= checkpoint) &&
                    a.Participation.Start <= checkpoint &&
                    (a.Participation.End == null || a.Participation.End >= checkpoint))
                    .Select(a => a.ParticipationId);
                var legacyAt = legacy.Where(p => !selectedIds.Contains(p.Id) &&
                    p.Start <= checkpoint && (p.End == null || p.End >= checkpoint) &&
                    !otherActual.Any(a => a.ParticipationId == p.Id && a.From <= checkpoint &&
                        (a.Until == null || a.Until >= checkpoint))).Select(p => p.Id);
                var occupied = assignedAt.Concat(legacyAt).Distinct().Count();
                // Pilot assignments can exercise the workflow without consuming real seats.
                var arriving = selected.Count(p =>
                    !SyntheticAccountCatalog.IsSyntheticStudentNo(p.Student.StudentNo) &&
                    (p.End == null || p.End >= checkpoint));
                var projected = occupied + arriving;
                maximum = Math.Max(maximum, projected);
                if (capacityUnit.Capacity.HasValue && projected > capacityUnit.Capacity)
                {
                    errors.Add($"{capacityUnit.Name}: {checkpoint:dd.MM.yyyy} tarihinde kapasite {capacityUnit.Capacity}, atama sonrası {projected} öğrenci olur.");
                    break;
                }
            }
            if (capacityUnit.Id == target.Id) targetProjected = maximum;
        }
        return new ProgramStudentUnitValidation(new UnitHierarchyBulkPreview
        {
            Period = period, From = from, TargetUnit = target,
            Participants = selected.OrderBy(p => p.Student.Name).ToList(),
            Errors = errors, Capacity = target.Capacity,
            ProjectedOccupancy = targetProjected
        }, false);
    }

    private async Task<bool> IsCurrentUnitManager(Guid upperUnitId, string period) =>
        await db.UnitStaffAssignments.AnyAsync(a => a.UnitId == upperUnitId &&
            a.StaffId == access.ActorId && a.Role == ProgramRoles.UnitResponsible &&
            a.Period == period && a.From <= Today && (a.Until == null || a.Until >= Today));

    private static bool ValidPeriod(string? period) => period != null &&
        Regex.IsMatch(period, @"^(20[0-9]{2})-(20[0-9]{2})$") &&
        int.Parse(period[5..]) == int.Parse(period[..4]) + 1;

    private static bool ValidDates(string? period, DateOnly from, DateOnly? until) =>
        ValidPeriod(period) && (until == null || until >= from) &&
        from >= new DateOnly(int.Parse(period![..4]), 9, 1) &&
        (until ?? from) <= new DateOnly(int.Parse(period[5..]), 8, 31);
}
