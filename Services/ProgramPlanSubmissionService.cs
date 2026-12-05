using System.Data;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public sealed class ProgramPlanFailure(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public sealed record ProgramPublishedPlanDay(DateOnly Date, string Slot,
    decimal Hours, TimeOnly? StartTime, TimeOnly? EndTime);

public sealed record ProgramPublishedPlan(Guid Id, Guid ParticipationId,
    int Year, int Month, int Version, string State,
    IReadOnlyList<ProgramPublishedPlanDay> Days,
    IReadOnlyList<DateOnly> Exams);

public sealed record ProgramPlanDraftState(Guid? DraftId, int DraftRevision,
    Guid? PublishedPlanId, int PlanVersion, string PlanState,
    ProgramPlanDraftSnapshot? Snapshot,
    IReadOnlyList<ProgramPublishedPlanDay> PublishedDays,
    IReadOnlyList<DateOnly> PublishedExams)
{
    public string ETag => ProgramPlanSubmissionService.ETag(DraftRevision, PlanVersion);
}

public sealed record ProgramPlanSubmissionResult(Guid PlanId, int Version,
    string State, int SelectedDays, Guid? ChangeRequestId = null);

// MVC form submission and REST draft submission share one server-side rule set.
public sealed class ProgramPlanSubmissionService(
    ProgramDbContext db, ApplicationDbContext accounts,
    ProgramAccess access, TimeProvider clock)
{
    private DateOnly Today => ProgramRules.Today(clock.GetUtcNow());
    private IQueryable<Participation> Scoped => access.Scope(db.Participations.Include(p => p.Student));
    private static string ProgramFaculty => ProgramRoles.ProgramFaculty;
    public static string ETag(int draftRevision, int planVersion) =>
        $"\"d{draftRevision}-p{planVersion}\"";

    public async Task<ProgramPlanDraftState> ReadDraftAsync(Guid participationId, int year, int month,
        CancellationToken cancellationToken = default)
    {
        RequireStudent();
        ValidateMonth(year, month);
        await OwnParticipation(participationId, cancellationToken);
        var plan = await db.Plans.AsNoTracking().Include(p => p.Days)
            .Include(p => p.Exclusions).SingleOrDefaultAsync(p =>
            p.ParticipationId == participationId && p.Year == year && p.Month == month,
            cancellationToken);
        var draft = await db.PlanDrafts.AsNoTracking().SingleOrDefaultAsync(d =>
            d.ParticipationId == participationId && d.Year == year && d.Month == month,
            cancellationToken);
        return new(draft?.Id, draft?.Revision ?? 0, plan?.Id,
            plan?.Version ?? 0, plan?.State ?? "Yok",
            draft is null ? null : Decode(draft.SnapshotJson),
            plan?.Days.OrderBy(d => d.Date).Select(d =>
                new ProgramPublishedPlanDay(d.Date, d.Slot, d.Hours,
                    d.StartTime, d.EndTime)).ToArray() ?? [],
            plan?.Exclusions.OrderBy(e => e.Date).Select(e => e.Date).ToArray() ?? []);
    }

    public async Task<ProgramPublishedPlan> ReadPublishedPlanAsync(Guid id,
        CancellationToken cancellationToken = default)
    {
        if (access.Role is not (ProgramRoles.Student or ProgramRoles.Secretary) ||
            access.Faculty != ProgramFaculty)
            throw new ProgramPlanFailure(403, "Plan okuma yetkisi yok.");
        var plan = await db.Plans.AsNoTracking().Include(p => p.Days)
            .Include(p => p.Exclusions).Include(p => p.Participation)
            .ThenInclude(p => p.Student).SingleOrDefaultAsync(p => p.Id == id &&
                p.Participation.Student.Faculty == ProgramFaculty,
                cancellationToken);
        if (plan is null || access.Role == ProgramRoles.Student &&
            plan.Participation.StudentId != access.ProgramStudentId)
            throw new ProgramPlanFailure(404, "Plan bulunamadı.");
        return new(plan.Id, plan.ParticipationId, plan.Year, plan.Month,
            plan.Version, plan.State,
            plan.Days.OrderBy(d => d.Date).Select(d =>
                new ProgramPublishedPlanDay(d.Date, d.Slot, d.Hours,
                    d.StartTime, d.EndTime)).ToArray(),
            plan.Exclusions.OrderBy(e => e.Date).Select(e => e.Date).ToArray());
    }

    public async Task<ProgramPlanDraftState> SaveDraftAsync(Guid participationId,
        int year, int month, ProgramPlanDraftSnapshot candidate, string ifMatch,
        string requestId, CancellationToken cancellationToken = default)
    {
        RequireStudent();
        ValidateMonth(year, month);
        ValidateShape(candidate, year, month, final: false);
        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var participation = await OwnParticipation(participationId, cancellationToken);
        var plan = await db.Plans.SingleOrDefaultAsync(p => p.ParticipationId == participationId &&
            p.Year == year && p.Month == month, cancellationToken);
        var draft = await db.PlanDrafts.SingleOrDefaultAsync(d => d.ParticipationId == participationId &&
            d.Year == year && d.Month == month, cancellationToken);
        if (ifMatch != ETag(draft?.Revision ?? 0, plan?.Version ?? 0))
            throw new ProgramPlanFailure(412, "Taslak veya gönderilmiş plan sürümü değişti.");
        if (await db.MonthlyCloses.AnyAsync(c => c.Faculty == ProgramFaculty &&
            c.Year == year && c.Month == month && c.State == "Locked", cancellationToken))
            throw new ProgramPlanFailure(409, "Kapanmış ay için taslak değiştirilemez.");
        var policy = await Policy(cancellationToken);
        var monthError = ProgramRules.ValidatePlanMonthAccess(year, month, policy,
            clock.GetUtcNow(), manager: false, requestedEdit: plan?.State == "Düzenleme İstendi");
        if (monthError is not null)
            throw new ProgramPlanFailure(409, monthError);
        if (plan?.State == "Düzenleme İstendi" && participation.End is not null)
            throw new ProgramPlanFailure(409, "Pasif katılımın taslağı düzenlenemez.");
        var normalized = Normalize(candidate);
        var snapshot = JsonSerializer.Serialize(normalized);
        if (draft is not null && draft.SnapshotJson == snapshot &&
            draft.BasePlanVersion == (plan?.Version ?? 0))
            return new(draft.Id, draft.Revision, plan?.Id,
                plan?.Version ?? 0, plan?.State ?? "Yok", normalized,
                [], []);
        if (draft is null)
        {
            draft = new ProgramPlanDraft { ParticipationId = participationId,
                Year = year, Month = month, BasePlanVersion = plan?.Version ?? 0 };
            db.PlanDrafts.Add(draft);
        }
        else draft.Revision++;
        draft.BasePlanVersion = plan?.Version ?? 0;
        draft.SnapshotJson = snapshot;
        draft.ChangedBy = access.ActorId;
        draft.ChangedAt = clock.GetUtcNow();
        Audit("Plan taslağı kaydedildi", draft.Id, requestId,
            new { draft.Revision, draft.BasePlanVersion, DayCount = normalized.Days.Count });
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        { throw new ProgramPlanFailure(412, "Taslak başka bir oturumda değişti."); }
        await tx.CommitAsync(cancellationToken);
        return new(draft.Id, draft.Revision, plan?.Id,
            plan?.Version ?? 0, plan?.State ?? "Yok", normalized,
            [], []);
    }

    public async Task<ProgramPlanSubmissionResult> SubmitDraftAsync(Guid draftId,
        string ifMatch, string requestId, bool requireApprovedCorrection = false,
        Guid? expectedPlanId = null,
        CancellationToken cancellationToken = default)
    {
        RequireStudent();
        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var draft = await db.PlanDrafts.SingleOrDefaultAsync(d => d.Id == draftId,
            cancellationToken);
        if (draft is null) throw new ProgramPlanFailure(404, "Taslak bulunamadı.");
        await OwnParticipation(draft.ParticipationId, cancellationToken);
        var plan = await db.Plans.Include(p => p.Days).Include(p => p.Exclusions)
            .SingleOrDefaultAsync(p => p.ParticipationId == draft.ParticipationId &&
                p.Year == draft.Year && p.Month == draft.Month, cancellationToken);
        if (expectedPlanId is Guid expected && plan?.Id != expected)
            throw new ProgramPlanFailure(404, "Plan bulunamadı.");
        if (ifMatch != ETag(draft.Revision, plan?.Version ?? 0) ||
            draft.BasePlanVersion != (plan?.Version ?? 0))
            throw new ProgramPlanFailure(412, "Taslak veya plan sürümü değişti.");
        if (requireApprovedCorrection && plan?.State != "Onaylandı")
            throw new ProgramPlanFailure(409, "Yalnız onaylı plan için düzeltme talebi açılabilir.");
        var result = await SubmitCoreAsync(draft.ParticipationId, draft.Year, draft.Month,
            Decode(draft.SnapshotJson), plan, requestId, cancellationToken);
        db.PlanDrafts.Remove(draft);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return result;
    }

    // Existing MVC form keeps its submit-on-save behavior, using the same core.
    public async Task<ProgramPlanSubmissionResult> SubmitDirectAsync(Guid participationId,
        int year, int month, ProgramPlanDraftSnapshot candidate, string requestId,
        CancellationToken cancellationToken = default)
    {
        if (access.Role is not (ProgramRoles.Student or ProgramRoles.Secretary))
            throw new ProgramPlanFailure(403, "Plan gönderme yetkisi yok.");
        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var plan = await db.Plans.Include(p => p.Days).Include(p => p.Exclusions)
            .SingleOrDefaultAsync(p => p.ParticipationId == participationId &&
                p.Year == year && p.Month == month, cancellationToken);
        var result = await SubmitCoreAsync(participationId, year, month, candidate,
            plan, requestId, cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return result;
    }

    public async Task<(Guid PlanId, int Version)> RequestEditAsync(Guid planId,
        string? note, string requestId, CancellationToken cancellationToken = default)
    {
        if (access.Role is not (ProgramRoles.Secretary or ProgramRoles.UnitResponsible))
            throw new ProgramPlanFailure(403, "Plan düzenleme isteği yetkisi yok.");
        if (string.IsNullOrWhiteSpace(note) || note.Length > 2000)
            throw new ProgramPlanFailure(400, "Düzenleme isteği için 1–2000 karakterlik gerekçe giriniz.");
        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var plan = await db.Plans.Include(p => p.Days).Include(p => p.Exclusions)
            .Include(p => p.Participation).ThenInclude(p => p.Student)
            .SingleOrDefaultAsync(p => p.Id == planId &&
                p.Participation.Student.Faculty == ProgramFaculty, cancellationToken);
        if (plan is null) throw new ProgramPlanFailure(403, "Plan kapsam dışında.");
        if (plan.Days.Count == 0) throw new ProgramPlanFailure(409, "Çalışma günü bulunmayan plan incelenemez.");
        if (access.Role == ProgramRoles.UnitResponsible)
            foreach (var date in plan.Days.Select(day => day.Date).Distinct())
                if (!await access.Scope(db.Participations.AsNoTracking(), date)
                    .AnyAsync(p => p.Id == plan.ParticipationId, cancellationToken))
                    throw new ProgramPlanFailure(403, "Planın tüm günleri birim yetki alanınızda olmalıdır.");
        if (plan.State != "Bekliyor") throw new ProgramPlanFailure(409,
            "Yalnız bekleyen ilk plan için düzenleme istenebilir.");
        if (!plan.Participation.Student.Active || plan.Participation.End is not null)
            throw new ProgramPlanFailure(409, "Pasif katılımın planı düzenlemeye gönderilemez.");
        var now = clock.GetUtcNow();
        if (ProgramRules.PlanMonthHasStarted(plan.Year, plan.Month, ProgramRules.Today(now)))
            throw new ProgramPlanFailure(409, "Ay başladığı için öğrenciden yeni bir plan düzenlemesi istenemez.");
        if (await db.MonthlyCloses.AnyAsync(c => c.Faculty == ProgramFaculty &&
            c.Year == plan.Year && c.Month == plan.Month && c.State == "Locked", cancellationToken))
            throw new ProgramPlanFailure(409, "Kapanmış ayın planı değiştirilemez.");
        if (await db.Attendance.AnyAsync(a => a.PlannedDay.PlanId == plan.Id,
            cancellationToken))
            throw new ProgramPlanFailure(409, "Devam kanıtı bulunan plan düzenlemeye gönderilemez.");
        if (!await db.PlanRevisions.AnyAsync(r => r.PlanId == plan.Id &&
            r.Version == plan.Version, cancellationToken))
            RecordRevision(plan, "LegacyBaseline", "İlk değerlendirme öncesi mevcut plan");
        plan.Version++;
        plan.State = "Düzenleme İstendi";
        plan.ApprovedBy = null;
        plan.ChangedAt = now.UtcDateTime;
        RecordRevision(plan, "RevisionRequested", note.Trim());
        var studentAccount = await accounts.AccountLinks.AsNoTracking()
            .Where(link => link.ProgramStudentId == plan.Participation.StudentId)
            .Select(link => (Guid?)link.AccountId)
            .FirstOrDefaultAsync(cancellationToken);
        if (studentAccount is Guid recipient)
            db.Messages.Add(new ProgramMessage
            {
                Faculty = ProgramFaculty, SenderId = access.ActorId,
                SenderRole = access.Role, RecipientId = recipient,
                RecipientRole = ProgramRoles.Student,
                ParticipationId = plan.ParticipationId,
                RelatedKind = "Plan", RelatedRecordId = plan.Id,
                Subject = "Çalışma planında düzenleme istendi",
                Body = note.Trim(), SentAt = now
            });
        Audit("Plan düzenleme istendi", plan.Id, requestId,
            new { plan.Version, Reason = note.Trim() });
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return (plan.Id, plan.Version);
    }

    private async Task<ProgramPlanSubmissionResult> SubmitCoreAsync(Guid participationId,
        int year, int month, ProgramPlanDraftSnapshot candidate, MonthlyPlan? plan,
        string requestId, CancellationToken cancellationToken)
    {
        ValidateMonth(year, month);
        ValidateShape(candidate, year, month, final: true);
        var p = await Scoped.SingleOrDefaultAsync(p => p.Id == participationId,
            cancellationToken);
        if (p is null || !p.Student.Active || p.Student.Faculty != ProgramFaculty)
            throw new ProgramPlanFailure(403, "Aktif katılım kapsam dışında.");
        var now = clock.GetUtcNow();
        var policy = await Policy(cancellationToken);
        var requestedEdit = access.Role == ProgramRoles.Student && plan?.State == "Düzenleme İstendi";
        var monthError = ProgramRules.ValidatePlanMonthAccess(year, month, policy,
            now, access.Role == ProgramRoles.Secretary, requestedEdit);
        if (monthError is not null)
            throw new ProgramPlanFailure(400, monthError);
        if (plan?.State == "Düzenleme İstendi" && access.Role != ProgramRoles.Student)
            throw new ProgramPlanFailure(403, "Düzenleme isteğine yalnız öğrenci yanıt verir.");
        var hasCatalog = await db.CourseDeclarations.AnyAsync(d =>
            d.ParticipationId == participationId && d.WithdrawnAt == null, cancellationToken);
        var weekly = await db.WeeklyClasses.AsNoTracking().Where(c =>
            c.StudentId == p.StudentId).ToDictionaryAsync(c => c.Weekday, cancellationToken);
        if (!hasCatalog && weekly.Count != 5) throw new ProgramPlanFailure(400,
            "Önce ders/şube beyanını veya haftalık ders formunu tamamlayınız.");
        var events = await db.AcademicEvents.AsNoTracking().Where(e =>
            e.ParticipationId == participationId && e.Date.Year == year &&
            e.Date.Month == month).ToListAsync(cancellationToken);
        var classes = events.Where(e => e.Kind == "Class").GroupBy(e => e.Date)
            .ToDictionary(g => g.Key, g => g.ToList());
        var occupied = classes.Where(g =>
            g.Value.Any(e => e.StartTime < new TimeOnly(12, 0) &&
                e.EndTime > new TimeOnly(8, 0)) &&
            g.Value.Any(e => e.StartTime < new TimeOnly(17, 0) &&
                e.EndTime > new TimeOnly(13, 0)))
            .Select(g => g.Key).ToHashSet();
        var selections = candidate.Days.Select(d => new PlanSelection(d.Date, d.Slot,
            hasCatalog ? classes.ContainsKey(d.Date) :
                weekly.TryGetValue((int)d.Date.DayOfWeek, out var c) &&
                (c.MorningClass || c.AfternoonClass))).ToList();
        var holidays = await db.Holidays.AsNoTracking().ToListAsync(cancellationToken);
        var error = ProgramRules.ValidatePlan(p, year, month, selections,
            holidays, policy, now, access.Role == ProgramRoles.Secretary,
            candidate.Declaration, candidate.Explanation, candidate.Exams,
            hasCatalog ? null : weekly, hasCatalog ? occupied : null, requestedEdit);
        if (error is not null) throw new ProgramPlanFailure(400, error);
        if (hasCatalog)
        {
            var blocked = holidays.Select(h => h.Date).Concat(candidate.Exams)
                .Concat(occupied).ToHashSet();
            foreach (var selected in selections.Where(s => s.HasClass))
            {
                var monday = AttendanceService.Monday(selected.Date);
                var emptyDates = Enumerable.Range(0, 5).Select(offset => monday.AddDays(offset))
                    .Where(d => d.Year == year && d.Month == month && d >= p.Start &&
                        (p.End == null || d <= p.End) && !blocked.Contains(d) &&
                        !classes.ContainsKey(d)).ToHashSet();
                if (emptyDates.Count > 0 && !candidate.Days.Any(d => emptyDates.Contains(d.Date)))
                    throw new ProgramPlanFailure(400,
                        "Bu haftada derssiz gün varken önce en az bir derssiz çalışma tarihi seçiniz.");
            }
        }
        foreach (var day in candidate.Days)
        {
            var hours = ProgramRules.Hours(day.Slot, policy.DailyHours);
            var timeError = ProgramRules.ValidateWorkTime(day.StartTime, day.EndTime,
                hours, day.Slot);
            if (timeError is not null) throw new ProgramPlanFailure(400,
                $"{day.Date:dd.MM.yyyy}: {timeError}");
            if (events.Any(e => e.Date == day.Date && e.Kind == "Exam"))
                throw new ProgramPlanFailure(400,
                    $"{day.Date:dd.MM.yyyy} sınav tarihi olarak beyan edildi; çalışma seçilemez.");
            if (events.Any(e => e.Date == day.Date && e.Kind == "Class" &&
                CourseScheduleRules.Overlaps(day.StartTime, day.EndTime,
                    e.StartTime, e.EndTime)))
                throw new ProgramPlanFailure(400,
                    $"{day.Date:dd.MM.yyyy} çalışma saatleri beyan edilen dersle çakışıyor.");
        }
        if (await db.MonthlyCloses.AnyAsync(c => c.Faculty == ProgramFaculty &&
            c.Year == year && c.Month == month && c.State == "Locked", cancellationToken))
            throw new ProgramPlanFailure(409, "Kapanmış ayın çalışma planı değiştirilemez.");
        if (plan is not null && plan.State != "Onaylandı" &&
            await db.Attendance.AnyAsync(a => a.PlannedDay.PlanId == plan.Id,
                cancellationToken))
            throw new ProgramPlanFailure(400, "Devam kaydı bulunan plan değiştirilemez.");
        var monthEnd = new DateOnly(year, month, 1).AddMonths(1).AddDays(-1);
        if (plan is not null && plan.State != "Onaylandı" &&
            await db.Leaves.AnyAsync(l => l.ParticipationId == participationId &&
                (l.State == "Bekliyor" || l.State == "Onaylandı") &&
                l.Start <= monthEnd && l.End >= new DateOnly(year, month, 1),
                cancellationToken))
            throw new ProgramPlanFailure(400, "Bu ayın izin talepleri varken plan değiştirilemez.");
        var other = await db.Days.AsNoTracking().Where(d =>
            d.Plan.ParticipationId == participationId &&
            (d.Plan.Year != year || d.Plan.Month != month) && d.Plan.State != "Reddedildi")
            .Select(d => new { d.Date, d.Hours }).ToListAsync(cancellationToken);
        var allWork = other.Select(d => new ProgramRules.WorkAllocation(d.Date, d.Hours))
            .Concat(selections.Select(d => new ProgramRules.WorkAllocation(d.Date,
                ProgramRules.Hours(d.Slot, policy.DailyHours)))).ToList();
        if (ProgramRules.ValidateWeeklyCapacity(allWork) is string capacityError)
            throw new ProgramPlanFailure(400, capacityError);
        var leaves = await db.Leaves.AsNoTracking().Where(l =>
            l.ParticipationId == participationId && l.State == "Onaylandı")
            .Select(l => new { l.Start, l.End, l.Type }).ToListAsync(cancellationToken);
        var leaveDates = leaves.Where(l => l.Type == "İzin")
            .SelectMany(l => Enumerable.Range(0, l.End.DayNumber - l.Start.DayNumber + 1)
                .Select(offset => l.Start.AddDays(offset)));
        var trainingDates = await db.TrainingAttendance.AsNoTracking().Where(a =>
            a.ParticipationId == participationId).Select(a => a.Training.Date)
            .ToListAsync(cancellationToken);
        if (ProgramRules.ValidateProgramDateLimit(allWork.Select(d => d.Date),
            trainingDates, leaveDates) is string limitError)
            throw new ProgramPlanFailure(400, limitError);
        if (plan?.State == "Onaylandı")
            return await CreateCorrectionAsync(plan, p, candidate, selections,
                policy, requestId, cancellationToken);
        var resubmission = plan?.State == "Düzenleme İstendi";
        if (plan is null)
        {
            plan = new MonthlyPlan { ParticipationId = participationId, Year = year, Month = month };
            db.Plans.Add(plan);
        }
        else
        {
            if (!await db.PlanRevisions.AnyAsync(r => r.PlanId == plan.Id &&
                r.Version == plan.Version, cancellationToken))
                RecordRevision(plan, "LegacyBaseline",
                    "İlk sürüm kaydı; mevcut plan korunarak düzenlendi");
            Audit("Önceki plan", plan.Id, requestId,
                plan.Days.Select(d => new { d.Date, d.Slot, d.Hours,
                    d.StartTime, d.EndTime }));
            db.Days.RemoveRange(plan.Days);
            db.Exclusions.RemoveRange(plan.Exclusions);
            plan.Version++;
            // Unique (plan,date) keys must be released inside this transaction.
            await db.SaveChangesAsync(cancellationToken);
        }
        plan.Exclusions = candidate.Exams.Distinct()
            .Select(d => new PlanExcludedDay { Date = d }).ToList();
        plan.Days = candidate.Days.Select((d, index) => new PlannedDay
        {
            Date = d.Date, Slot = d.Slot, HasClass = selections[index].HasClass,
            Hours = ProgramRules.Hours(d.Slot, policy.DailyHours),
            StartTime = d.StartTime, EndTime = d.EndTime
        }).ToList();
        db.Days.AddRange(plan.Days);
        db.Exclusions.AddRange(plan.Exclusions);
        plan.State = "Bekliyor";
        plan.ApprovedBy = null;
        plan.Explanation = candidate.Explanation;
        plan.ChangedAt = now.UtcDateTime;
        plan.ProfileSnapshot = JsonSerializer.Serialize(new { p.Student.Name,
            p.Student.TcNo, p.Student.Iban, p.Student.Department, p.Unit, p.AdvisorId });
        RecordRevision(plan, resubmission ? "Resubmitted" : "Submitted",
            candidate.Explanation);
        Audit(resubmission ? "Plan yeniden gönderildi" : "Aylık plan kaydı",
            plan.Id, requestId, new { plan.Version, Count = plan.Days.Count });
        await db.SaveChangesAsync(cancellationToken);
        return new(plan.Id, plan.Version, plan.State, plan.Days.Count);
    }

    private async Task<ProgramPlanSubmissionResult> CreateCorrectionAsync(MonthlyPlan plan,
        Participation participation, ProgramPlanDraftSnapshot candidate,
        IReadOnlyList<PlanSelection> selections, ProgramPolicy policy,
        string requestId, CancellationToken cancellationToken)
    {
        var oldEvidence = await db.Attendance.AsNoTracking()
            .Where(a => a.PlannedDay.PlanId == plan.Id)
            .Select(a => a.PlannedDayId).ToArrayAsync(cancellationToken);
        var approvedLeaves = await db.Leaves.AsNoTracking()
            .Where(l => l.ParticipationId == participation.Id && l.State == "Onaylandı")
            .Select(l => new { l.Start, l.End }).ToListAsync(cancellationToken);
        bool Protected(DateOnly date) => date <= Today ||
            approvedLeaves.Any(l => l.Start <= date && l.End >= date);
        foreach (var old in plan.Days.Where(d => Protected(d.Date) ||
            oldEvidence.Contains(d.Id)))
        {
            var newer = candidate.Days.FirstOrDefault(d => d.Date == old.Date);
            if (newer is null || newer.Slot != old.Slot ||
                newer.StartTime != old.StartTime || newer.EndTime != old.EndTime)
                throw new ProgramPlanFailure(409,
                    "Geçmiş, izinli veya devam kanıtı olan plan günü değiştirilemez.");
        }
        if (candidate.Days.Any(d => d.Date <= Today &&
            !plan.Days.Any(old => old.Date == d.Date)))
            throw new ProgramPlanFailure(409,
                "Geçmiş tarihe yeni çalışma günü eklenemez.");
        if (await db.PlanChangeRequests.AnyAsync(r => r.PlanId == plan.Id &&
            r.State == "Bekliyor", cancellationToken))
            throw new ProgramPlanFailure(409,
                "Bu plan için bekleyen düzeltme talebi var.");
        var proposal = new ProgramPlanChangeSnapshot(
            candidate.Days.Select((d, index) => new ProgramPlanChangeDay(
                d.Date, d.Slot, selections[index].HasClass,
                ProgramRules.Hours(d.Slot, policy.DailyHours),
                d.StartTime, d.EndTime)).ToArray(),
            candidate.Exams.Distinct().ToArray(), candidate.Explanation.Trim());
        var request = new ProgramPlanChangeRequest
        {
            PlanId = plan.Id, BaseVersion = plan.Version,
            SnapshotJson = JsonSerializer.Serialize(proposal),
            Reason = proposal.Explanation, SubmittedBy = access.ActorId,
            SubmittedAt = clock.GetUtcNow()
        };
        db.PlanChangeRequests.Add(request);
        Audit("Plan düzeltme talebi", request.Id, requestId,
            new { request.PlanId, request.BaseVersion, request.Reason });
        await db.SaveChangesAsync(cancellationToken);
        return new(plan.Id, plan.Version, "Düzeltme Talebi", candidate.Days.Count,
            request.Id);
    }

    private async Task<Participation> OwnParticipation(Guid id,
        CancellationToken cancellationToken)
    {
        var own = await Scoped.SingleOrDefaultAsync(p => p.Id == id &&
            p.StudentId == access.ProgramStudentId && p.Student.Active &&
            p.Student.Faculty == ProgramFaculty && p.Start <= Today &&
            (p.End == null || p.End >= Today), cancellationToken);
        return own ?? throw new ProgramPlanFailure(404, "Aktif katılım bulunamadı.");
    }

    private void RequireStudent()
    {
        if (access.Role != ProgramRoles.Student || access.Faculty != ProgramFaculty)
            throw new ProgramPlanFailure(403, "Plan taslağı yalnız öğrenci içindir.");
    }

    private static void ValidateMonth(int year, int month)
    {
        if (year is < 2000 or > 2100 || month is < 1 or > 12)
            throw new ProgramPlanFailure(400, "Geçersiz ay veya yıl.");
    }

    private static void ValidateShape(ProgramPlanDraftSnapshot candidate,
        int year, int month, bool final)
    {
        if (candidate.Days is null || candidate.Exams is null ||
            candidate.Days.Count > 31 || final && candidate.Days.Count == 0 ||
            candidate.Explanation is null || candidate.Explanation.Length > 2000 ||
            candidate.Days.Select(d => d.Date).Distinct().Count() != candidate.Days.Count ||
            candidate.Days.Any(d => d.Date.Year != year || d.Date.Month != month ||
                d.Slot is not ("Tam" or "Öğleden önce" or "Öğleden sonra")) ||
            candidate.Exams.Any(d => d.Year != year || d.Month != month))
            throw new ProgramPlanFailure(400, "Plan taslağı günleri veya açıklaması geçersiz.");
    }

    private static ProgramPlanDraftSnapshot Normalize(ProgramPlanDraftSnapshot candidate) =>
        new(candidate.Days.OrderBy(d => d.Date).ToArray(),
            candidate.Exams.Distinct().Order().ToArray(), candidate.Declaration,
            candidate.Explanation.Trim());

    private static ProgramPlanDraftSnapshot Decode(string json) =>
        JsonSerializer.Deserialize<ProgramPlanDraftSnapshot>(json) ??
        throw new ProgramPlanFailure(409, "Taslak okunamıyor.");

    private async Task<ProgramPolicy> Policy(CancellationToken cancellationToken) =>
        await db.Policies.SingleOrDefaultAsync(p => p.Id == 1, cancellationToken) ?? new();

    private void RecordRevision(MonthlyPlan plan, string action, string reason = "")
    {
        var snapshot = JsonSerializer.Serialize(new
        {
            plan.Year, plan.Month, plan.State, plan.Explanation, plan.ProfileSnapshot,
            Days = plan.Days.OrderBy(d => d.Date).Select(d => new
            { d.Date, d.Slot, d.Hours, d.HasClass, d.StartTime, d.EndTime }),
            Exclusions = plan.Exclusions.OrderBy(e => e.Date)
                .Select(e => new { e.Date, e.Reason })
        });
        db.PlanRevisions.Add(new ProgramPlanRevision
        {
            PlanId = plan.Id, Version = plan.Version, Action = action,
            State = plan.State, SnapshotJson = snapshot, Reason = reason,
            ActorId = access.ActorId, At = clock.GetUtcNow()
        });
    }

    private void Audit(string action, Guid id, string requestId, object detail) =>
        db.Audits.Add(new ProgramAudit
        {
            Actor = access.ActorId.ToString(), Faculty = ProgramFaculty,
            At = clock.GetUtcNow().UtcDateTime, RequestId = requestId,
            Action = action, Record = id.ToString(),
            Detail = JsonSerializer.Serialize(detail)
        });
}
