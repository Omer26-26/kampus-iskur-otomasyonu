using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

// Read-only archive. A dated final decision outranks older sources; signature
// observations are shown separately and never establish a worked day.
public sealed class ProgramArchiveYearService(
    ProgramDbContext db, IDbContextFactory<LegacyDbContext> legacyFactory,
    ProgramAccess access, TimeProvider clock)
{
    private const string Faculty = ProgramRoles.ProgramFaculty;
    private const int ImportedPriority = 1;
    private const int LegacyPriority = 2;
    private const int AttendancePriority = 3;
    private const int LockedClosePriority = 4;

    public async Task<ProgramArchiveYearPage> ReadAsync(int? year,
        CancellationToken cancellationToken = default)
    {
        if (access.Role is not (ProgramRoles.Secretary or ProgramRoles.UnitResponsible) ||
            access.Faculty != Faculty || access.ActorId == Guid.Empty)
            throw new UnauthorizedAccessException("Arşiv görüntüleme yetkisi bulunamadı.");

        var currentYear = ProgramRules.Today(clock.GetUtcNow()).Year;
        var selectedYear = year ?? currentYear;
        if (selectedYear is < 2000 or > 2100)
            throw new ArgumentOutOfRangeException(nameof(year), "Yıl 2000–2100 arasında olmalıdır.");
        var first = new DateOnly(selectedYear, 1, 1);
        var last = new DateOnly(selectedYear, 12, 31);
        var secretary = access.Role == ProgramRoles.Secretary;
        var people = new Dictionary<(string StudentNo, string TcNo), PersonState>();

        PersonState? Person(string? studentNo, string? tcNo, string? name,
            string? department, int detailPriority)
        {
            studentNo = studentNo?.Trim() ?? "";
            tcNo = tcNo?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(studentNo) ||
                SyntheticAccountCatalog.IsSyntheticStudentNo(studentNo)) return null;
            var key = (studentNo, tcNo);
            if (!people.TryGetValue(key, out var state))
            {
                state = new PersonState(studentNo);
                people.Add(key, state);
            }
            state.SetDetails(name, department, detailPriority);
            return state;
        }

        var modernParticipants = await db.Participations.AsNoTracking()
            .Include(p => p.Student)
            .Where(p => p.Student.Faculty == Faculty)
            .ToDictionaryAsync(p => p.Id, cancellationToken);
        var visibleModernByDate = new Dictionary<DateOnly, HashSet<Guid>>();
        async Task<bool> CanSeeModern(Guid participationId, DateOnly date)
        {
            if (!modernParticipants.ContainsKey(participationId)) return false;
            if (secretary) return true;
            if (!visibleModernByDate.TryGetValue(date, out var visible))
            {
                visible = (await access.Scope(db.Participations.AsNoTracking(), date)
                    .Select(p => p.Id).ToListAsync(cancellationToken)).ToHashSet();
                visibleModernByDate.Add(date, visible);
            }
            return visible.Contains(participationId);
        }

        // Imported and legacy rows have no durable unit ID. Show them to a unit
        // manager only when a unique unit name resolves to a dated assignment.
        List<ProgramWorkUnit> units = [];
        List<ProgramUnitStaffAssignment> managerAssignments = [];
        if (!secretary)
        {
            units = await db.Units.AsNoTracking().Where(u => u.Faculty == Faculty)
                .ToListAsync(cancellationToken);
            managerAssignments = await db.UnitStaffAssignments.AsNoTracking()
                .Where(a => a.StaffId == access.ActorId &&
                    a.Role == ProgramRoles.UnitResponsible && a.From <= last &&
                    (a.Until == null || a.Until >= first))
                .ToListAsync(cancellationToken);
        }
        bool CanSeeHistorical(string? unitName, DateOnly date)
        {
            if (secretary) return true;
            if (string.IsNullOrWhiteSpace(unitName)) return false;
            var matches = units.Where(u => string.Equals(u.Name, unitName.Trim(),
                StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
            if (matches.Length != 1) return false;
            var unit = matches[0];
            return managerAssignments.Any(a => a.From <= date &&
                (a.Until == null || a.Until >= date) &&
                (a.UnitId == unit.Id || a.UnitId == unit.ParentUnitId));
        }

        var imports = await db.ArchiveEvents.AsNoTracking()
            .Where(e => e.Faculty == Faculty && e.Active &&
                e.Batch.Status == "Imported" && e.Date >= first && e.Date <= last &&
                (e.Kind == ProgramArchiveKinds.Work || e.Kind == ProgramArchiveKinds.Leave))
            .ToListAsync(cancellationToken);
        foreach (var item in imports)
        {
            if (item.Kind == ProgramArchiveKinds.Work && item.ActualMinutes is <= 0)
                continue;
            if (!CanSeeHistorical(item.WorkUnitName, item.Date)) continue;
            var person = Person(item.StudentNo, item.TcNo, item.StudentName,
                item.AcademicDepartment, ImportedPriority);
            if (person is null) continue;
            var reference = secretary ? item.SourceReference : "";
            var record = new ArchiveDatedRecord(item.Date, "Tarihsel arşiv kaydı", reference);
            if (item.Kind == ProgramArchiveKinds.Leave)
                person.AddLeave(record, ImportedPriority);
            else person.AddWork(record, ImportedPriority);
        }

        await using (var legacy = await legacyFactory.CreateDbContextAsync(cancellationToken))
        {
            var yearPrefix = selectedYear.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-";
            var months = await legacy.Months.AsNoTracking()
                .Where(m => m.Locked && m.Faculty == Faculty &&
                    m.Month.StartsWith(yearPrefix))
                .ToListAsync(cancellationToken);
            var byMonth = months.ToDictionary(m => m.Id);
            var monthIds = months.Select(m => m.Id).ToArray();
            if (monthIds.Length > 0)
            {
                var snapshots = await legacy.Snapshots.AsNoTracking()
                    .Where(s => monthIds.Contains(s.MonthId))
                    .ToListAsync(cancellationToken);
                var bySnapshot = snapshots.ToDictionary(s => s.Id);
                var snapshotIds = bySnapshot.Keys.ToArray();
                var cells = await legacy.Cells.AsNoTracking()
                    .Where(c => snapshotIds.Contains(c.SnapshotId) &&
                        c.Date >= first && c.Date <= last)
                    .ToListAsync(cancellationToken);
                foreach (var cell in cells)
                {
                    var snapshot = bySnapshot[cell.SnapshotId];
                    if (byMonth[snapshot.MonthId].Month !=
                        cell.Date.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture))
                        continue;
                    var member = snapshot.Member;
                    if (!CanSeeHistorical(snapshot.Unit, cell.Date)) continue;
                    var person = Person(member.StudentNo, member.TcNo,
                        member.FirstName + " " + member.LastName,
                        member.Department, LegacyPriority);
                    if (person is null) continue;
                    var record = new ArchiveDatedRecord(cell.Date,
                        "Kilitli eski puantaj", "");
                    if (cell.Status == "İ") person.AddLeave(record, LegacyPriority);
                    else if (cell.Status == "1") person.AddWork(record, LegacyPriority);
                    else person.Suppress(cell.Date, LegacyPriority);
                }
            }
        }

        var closes = await db.MonthlyCloses.AsNoTracking().AsSplitQuery()
            .Include(c => c.Rows).ThenInclude(r => r.Days)
            .Where(c => c.Faculty == Faculty && c.Year == selectedYear && c.State == "Locked")
            .ToListAsync(cancellationToken);
        var latestCloses = closes.GroupBy(c => c.Month)
            .Select(group => group.OrderByDescending(c => c.Version)
                .ThenByDescending(c => c.LockedAt).First())
            .ToArray();
        var closedParticipantMonths = latestCloses.SelectMany(c => c.Rows
            .Select(r => (r.ParticipationId, c.Month))).ToHashSet();
        foreach (var close in latestCloses)
            foreach (var row in close.Rows)
                foreach (var day in row.Days.Where(d => d.Date.Year == selectedYear &&
                             d.Date.Month == close.Month))
                {
                    if (!await CanSeeModern(row.ParticipationId, day.Date)) continue;
                    var person = Person(row.StudentNo, row.TcNo, row.StudentName,
                        row.AcademicDepartment, LockedClosePriority);
                    if (person is null) continue;
                    var record = new ArchiveDatedRecord(day.Date,
                        "Kilitli ay puantajı", "");
                    if (day.WorkCode == "İ") person.AddLeave(record, LockedClosePriority);
                    else if (day.WorkCode == "1") person.AddWork(record, LockedClosePriority);
                    else person.Suppress(day.Date, LockedClosePriority);
                }

        var approvedDays = await db.Days.AsNoTracking()
            .Where(d => d.Date >= first && d.Date <= last &&
                d.Plan.State == "Onaylandı" &&
                d.Plan.Participation.Student.Faculty == Faculty)
            .Select(d => new { d.Id, d.Date, d.Plan.ParticipationId })
            .ToListAsync(cancellationToken);
        var daysByParticipation = approvedDays.GroupBy(d => d.ParticipationId)
            .ToDictionary(g => g.Key, g => g.Select(d => d.Date).ToHashSet());

        var attendances = await db.Attendance.AsNoTracking()
            .Where(a => a.State == "Corrected" &&
                a.PlannedDay.Date >= first && a.PlannedDay.Date <= last &&
                a.PlannedDay.Plan.State == "Onaylandı" &&
                a.PlannedDay.Plan.Participation.Student.Faculty == Faculty)
            .Select(a => new { a.PlannedDay.Date, a.PlannedDay.Plan.ParticipationId,
                a.Hours })
            .ToListAsync(cancellationToken);
        foreach (var attendance in attendances.Where(a =>
                     !closedParticipantMonths.Contains((a.ParticipationId, a.Date.Month))))
        {
            if (!await CanSeeModern(attendance.ParticipationId, attendance.Date)) continue;
            var participant = modernParticipants[attendance.ParticipationId];
            var person = Person(participant.Student.StudentNo, participant.Student.TcNo,
                participant.Student.Name, participant.Student.Department, AttendancePriority);
            if (person is null) continue;
            if (attendance.Hours > 0)
                person.AddWork(new ArchiveDatedRecord(attendance.Date,
                    "Nihai devam kararı", ""), AttendancePriority);
            else person.Suppress(attendance.Date, AttendancePriority);
        }

        var leaves = await db.Leaves.AsNoTracking()
            .Where(l => l.State == "Onaylandı" && l.Type == "İzin" &&
                l.Start <= last && l.End >= first &&
                l.Participation.Student.Faculty == Faculty)
            .Select(l => new { l.Start, l.End, l.ParticipationId })
            .ToListAsync(cancellationToken);
        foreach (var leave in leaves)
        {
            if (!daysByParticipation.TryGetValue(leave.ParticipationId, out var planned))
                continue;
            foreach (var date in planned.Where(d => d >= leave.Start && d <= leave.End &&
                         !closedParticipantMonths.Contains((leave.ParticipationId, d.Month))))
            {
                if (!await CanSeeModern(leave.ParticipationId, date)) continue;
                var participant = modernParticipants[leave.ParticipationId];
                var person = Person(participant.Student.StudentNo, participant.Student.TcNo,
                    participant.Student.Name, participant.Student.Department, AttendancePriority);
                person?.AddLeave(new ArchiveDatedRecord(date,
                    "Onaylı izin", ""), AttendancePriority);
            }
        }

        var signatures = await db.SignatureEvents.AsNoTracking()
            .Where(s => s.PlannedDay.Date >= first && s.PlannedDay.Date <= last &&
                s.PlannedDay.Plan.Participation.Student.Faculty == Faculty)
            .Select(s => new
            {
                s.PlannedDay.Date, s.PlannedDay.Plan.ParticipationId,
                s.Kind, s.SignedAt, s.SheetReference
            }).ToListAsync(cancellationToken);
        foreach (var signature in signatures)
        {
            if (!await CanSeeModern(signature.ParticipationId, signature.Date)) continue;
            var participant = modernParticipants[signature.ParticipationId];
            var person = Person(participant.Student.StudentNo, participant.Student.TcNo,
                participant.Student.Name, participant.Student.Department, AttendancePriority);
            person?.Signatures.Add(new ArchiveSignatureRecord(signature.Date,
                signature.Kind, signature.SignedAt,
                secretary ? signature.SheetReference : ""));
        }

        var availableYears = Enumerable.Range(2000,
            Math.Max(currentYear, selectedYear) - 1999).Reverse().ToArray();
        return new ProgramArchiveYearPage
        {
            SelectedYear = selectedYear,
            AvailableYears = availableYears,
            People = people.Values.Select(person => person.ToRow())
                .Where(person => person.WorkedDayCount > 0 ||
                    person.LeaveDayCount > 0 || person.SignatureCount > 0)
                .OrderBy(person => person.Name).ThenBy(person => person.StudentNo)
                .ToArray()
        };
    }

    private sealed class PersonState(string studentNo)
    {
        private int detailPriority;
        private readonly Dictionary<DateOnly, (ArchiveDatedRecord? Record, int Priority,
            Decision Decision)> dates = [];
        public string StudentNo { get; } = studentNo;
        public string Name { get; private set; } = "";
        public string Department { get; private set; } = "";
        public List<ArchiveSignatureRecord> Signatures { get; } = [];

        public void SetDetails(string? name, string? department, int priority)
        {
            if (priority < detailPriority) return;
            if (!string.IsNullOrWhiteSpace(name)) Name = name.Trim();
            if (!string.IsNullOrWhiteSpace(department)) Department = department.Trim();
            detailPriority = priority;
        }

        public void AddWork(ArchiveDatedRecord record, int priority)
        {
            SetDecision(record.Date, record, priority, Decision.Work);
        }

        public void AddLeave(ArchiveDatedRecord record, int priority)
        {
            SetDecision(record.Date, record, priority, Decision.Leave);
        }

        public void Suppress(DateOnly date, int priority) =>
            SetDecision(date, null, priority, Decision.None);

        private void SetDecision(DateOnly date, ArchiveDatedRecord? record,
            int priority, Decision decision)
        {
            if (!dates.TryGetValue(date, out var old) || priority > old.Priority ||
                priority == old.Priority && decision > old.Decision)
                dates[date] = (record, priority, decision);
        }

        public ProgramArchivePersonRow ToRow() => new()
        {
            StudentNo = StudentNo,
            Name = string.IsNullOrWhiteSpace(Name) ? StudentNo : Name,
            Department = Department,
            WorkedDates = dates.Values.Where(x => x.Decision == Decision.Work)
                .Select(x => x.Record!).OrderBy(x => x.Date).ToArray(),
            LeaveDates = dates.Values.Where(x => x.Decision == Decision.Leave)
                .Select(x => x.Record!).OrderBy(x => x.Date).ToArray(),
            Signatures = Signatures.OrderBy(x => x.Date).ThenBy(x => x.SignedAt)
                .ThenBy(x => x.Kind).ToArray()
        };

        private enum Decision { None, Work, Leave }
    }
}
