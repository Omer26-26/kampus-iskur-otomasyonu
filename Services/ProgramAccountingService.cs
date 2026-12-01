using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public sealed class ProgramAccountingService(ProgramDbContext db, ApplicationDbContext accounts, TimeProvider clock)
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private DateOnly Today => ProgramRules.Today(clock.GetUtcNow());

    public async Task<AccountingPreview> PreviewAsync(int year, int month, Guid? versionId = null,
        CancellationToken cancellationToken = default)
    {
        if (year is < 2000 or > 2100 || month is < 1 or > 12)
            throw new InvalidDataException("Geçerli bir ay seçiniz.");
        var first = new DateOnly(year, month, 1);
        var next = first.AddMonths(1);
        var last = next.AddDays(-1);
        var issues = new List<AccountingIssue>();
        var people = await db.Participations.Include(p => p.Student).AsNoTracking()
            .Where(p => p.Student.Faculty == ProgramRoles.ProgramFaculty
                        && !SyntheticAccountCatalog.AllSyntheticStudentNumbers.Contains(p.Student.StudentNo)
                        && !p.Student.StudentNo.StartsWith("269901")
                        && !SyntheticAccountCatalog.ProgramStudentIds.Contains(p.StudentId)
                        && !SyntheticAccountCatalog.ParticipationIds.Contains(p.Id)
                        && p.Start < next && (p.End == null || p.End >= first))
            .OrderBy(p => p.Student.Name).ToListAsync(cancellationToken);
        if (people.Count == 0) issues.Add(new(null, "", "Bu ay Teknoloji Fakültesi katılımcısı bulunmuyor."));
        foreach (var duplicate in people.GroupBy(p => p.StudentId).Where(group => group.Count() > 1))
            issues.Add(new(duplicate.First().Id, duplicate.First().Student.Name,
                "Aynı öğrenci için bu ay birden fazla katılım dönemi var; öğrenci-ay tek satıra indirgenemiyor."));
        var participationIds = people.Select(p => p.Id).ToArray();
        var plans = await db.Plans.Include(p => p.Days).AsNoTracking()
            .Where(p => participationIds.Contains(p.ParticipationId) && p.Year == year && p.Month == month)
            .ToListAsync(cancellationToken);
        var leaves = await db.Leaves.AsNoTracking()
            .Where(l => participationIds.Contains(l.ParticipationId) && l.State == "Onaylandı"
                        && l.Start < next && l.End >= first).ToListAsync(cancellationToken);
        var attendances = await db.Attendance.Include(a => a.PlannedDay).ThenInclude(d => d.Plan).AsNoTracking()
            .Where(a => participationIds.Contains(a.PlannedDay.Plan.ParticipationId)
                        && a.PlannedDay.Date >= first && a.PlannedDay.Date < next)
            .ToListAsync(cancellationToken);
        var training = await db.Set<TrainingAttendance>().Include(a => a.Training).AsNoTracking()
            .Where(a => participationIds.Contains(a.ParticipationId)
                        && a.Training.Faculty == ProgramRoles.ProgramFaculty
                        && a.Training.Date >= first && a.Training.Date < next)
            .ToListAsync(cancellationToken);
        var excuses = await db.Set<TrainingExcuse>().Include(e => e.Training).AsNoTracking()
            .Where(e => participationIds.Contains(e.ParticipationId)
                        && e.Training.Faculty == ProgramRoles.ProgramFaculty
                        && e.Training.Date >= first && e.Training.Date < next)
            .ToListAsync(cancellationToken);
        var allPlannedDates = await db.Days.AsNoTracking()
            .Where(d => participationIds.Contains(d.Plan.ParticipationId) && d.Plan.State == "Onaylandı")
            .Select(d => new { d.Plan.ParticipationId, d.Date }).ToListAsync(cancellationToken);
        var allApprovedLeaves = await db.Leaves.AsNoTracking()
            .Where(l => participationIds.Contains(l.ParticipationId) && l.State == "Onaylandı"
                        && l.Type == "İzin")
            .Select(l => new { l.ParticipationId, l.Start, l.End }).ToListAsync(cancellationToken);
        var allVerifiedTrainingDates = await db.Set<TrainingAttendance>().AsNoTracking()
            .Where(a => participationIds.Contains(a.ParticipationId)
                        && a.Training.Faculty == ProgramRoles.ProgramFaculty)
            .Select(a => new { a.ParticipationId, a.Training.Date }).ToListAsync(cancellationToken);

        var unitAssignments = await db.Set<ProgramStudentUnitAssignment>().Include(a => a.Unit).AsNoTracking()
            .Where(a => participationIds.Contains(a.ParticipationId) && a.Kind == "Actual"
                        && a.From < next && (a.Until == null || a.Until >= first))
            .ToListAsync(cancellationToken);
        var staffAssignments = await db.Set<ProgramStudentStaffAssignment>().AsNoTracking()
            .Where(a => participationIds.Contains(a.ParticipationId)
                        && a.From < next && (a.Until == null || a.Until >= first))
            .ToListAsync(cancellationToken);
        var unitIds = unitAssignments.Select(a => a.UnitId).Distinct().ToArray();
        var unitStaff = await db.Set<ProgramUnitStaffAssignment>().AsNoTracking()
            .Where(a => unitIds.Contains(a.UnitId) && a.From < next
                        && (a.Until == null || a.Until >= first)).ToListAsync(cancellationToken);
        var staffIds = staffAssignments.Select(a => a.StaffId)
            .Concat(unitStaff.Select(a => a.StaffId)).Distinct().ToArray();
        var staffNames = await accounts.Staff.AsNoTracking().Where(s => staffIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.FullName, cancellationToken);

        var rows = new List<ProgramMonthlyCloseRow>();
        foreach (var participation in people)
        {
            var student = participation.Student;
            var plan = plans.SingleOrDefault(p => p.ParticipationId == participation.Id);
            if (plan is null || plan.State != "Onaylandı")
                issues.Add(new(participation.Id, student.Name, "Ayın etkin onaylı çalışma planı bulunmuyor."));
            var plannedDays = plan?.State == "Onaylandı"
                ? plan.Days.Where(d => d.Date >= first && d.Date < next).OrderBy(d => d.Date).ToList()
                : [];
            var ownLeaves = leaves.Where(l => l.ParticipationId == participation.Id).ToList();
            foreach (var legacyLeave in ownLeaves.Where(l => l.Type != "İzin"))
                issues.Add(new(participation.Id, student.Name,
                    $"{legacyLeave.Start:dd.MM.yyyy} tarihinde eski veya farklı izin türü var; günlük kodu ayrıca mutabakat gerektiriyor."));
            var lifetimeLeaveDates = allApprovedLeaves.Where(l => l.ParticipationId == participation.Id)
                .SelectMany(l => Enumerable.Range(0, l.End.DayNumber - l.Start.DayNumber + 1)
                    .Select(offset => l.Start.AddDays(offset)));
            if (ProgramRules.ValidateProgramDateLimit(
                    allPlannedDates.Where(d => d.ParticipationId == participation.Id).Select(d => d.Date),
                    allVerifiedTrainingDates.Where(d => d.ParticipationId == participation.Id).Select(d => d.Date),
                    lifetimeLeaveDates) is string lifetimeError)
                issues.Add(new(participation.Id, student.Name, lifetimeError));
            foreach (var leave in ownLeaves.Where(l => !plannedDays.Any(d => d.Date >= l.Start && d.Date <= l.End)))
                issues.Add(new(participation.Id, student.Name,
                    $"{leave.Start:dd.MM.yyyy} izni etkin plan günüyle eşleşmiyor."));
            var allOwnAttendances = attendances.Where(a => a.PlannedDay.Plan.ParticipationId == participation.Id).ToList();
            foreach (var open in allOwnAttendances.Where(a => a.State is "Open" or "Evidence"))
                issues.Add(new(participation.Id, student.Name,
                    $"{open.PlannedDay.Date:dd.MM.yyyy} QR kanıtı açık; yetkili günlük sonuç bekleniyor."));
            var ownAttendances = allOwnAttendances.Where(a => plannedDays.Any(d => d.Id == a.PlannedDayId))
                .ToDictionary(a => a.PlannedDayId);
            var verifiedTrainingDates = training.Where(a => a.ParticipationId == participation.Id)
                .Select(a => a.Training.Date).ToHashSet();
            var excuseDates = excuses.Where(e => e.ParticipationId == participation.Id)
                .Select(e => e.Training.Date).ToHashSet();
            excuseDates.ExceptWith(verifiedTrainingDates);
            var allDates = plannedDays.Select(d => d.Date).Concat(verifiedTrainingDates)
                .Concat(excuseDates).Distinct().Order().ToArray();
            var dayRows = new List<ProgramMonthlyCloseDay>();
            foreach (var date in allDates)
            {
                var planned = plannedDays.FirstOrDefault(d => d.Date == date);
                var leave = ownLeaves.FirstOrDefault(l => l.Type == "İzin" && l.Start <= date && l.End >= date);
                var actualUnit = unitAssignments.Where(a => a.ParticipationId == participation.Id
                        && a.From <= date && (a.Until == null || a.Until >= date))
                    .OrderByDescending(a => a.From).FirstOrDefault();
                var unitName = actualUnit?.Unit.Name ?? participation.Unit;
                var assignedStaff = staffAssignments.Where(a => a.ParticipationId == participation.Id
                        && a.From <= date && (a.Until == null || a.Until >= date))
                    .OrderByDescending(a => a.From).FirstOrDefault();
                var unitResponsible = actualUnit is null ? null : unitStaff.Where(a => a.UnitId == actualUnit.UnitId
                        && a.From <= date && (a.Until == null || a.Until >= date))
                    .OrderBy(a => a.Role == ProgramRoles.ResponsibleStaff ? 0 : 1)
                    .ThenByDescending(a => a.From).FirstOrDefault();
                var responsibleId = assignedStaff?.StaffId ?? unitResponsible?.StaffId;
                var responsibleName = responsibleId is Guid staffId && staffNames.TryGetValue(staffId, out var foundName)
                    ? foundName : "Atanmadı";
                var code = "";
                var minutes = 0;
                if (planned is not null)
                {
                    if (ownLeaves.Count(l => l.Start <= date && l.End >= date) > 1)
                        issues.Add(new(participation.Id, student.Name,
                            $"{date:dd.MM.yyyy} tarihinde birden fazla etkin izin var."));
                    if (date < participation.Start || participation.End is DateOnly end && date > end)
                        issues.Add(new(participation.Id, student.Name,
                            $"{date:dd.MM.yyyy} planı katılım dönemi dışında."));
                    if (leave is not null) code = "İ";
                    else if (ownAttendances.TryGetValue(planned.Id, out var attendance))
                    {
                        if (attendance.Hours < 0 || attendance.Hours > planned.Hours)
                            issues.Add(new(participation.Id, student.Name,
                                $"{date:dd.MM.yyyy} gerçekleşen süre plan saatini aşıyor veya negatif."));
                        if (attendance.State == "Corrected" && attendance.Hours > 0)
                        {
                            code = "1";
                            minutes = (int)decimal.Round(attendance.Hours * 60m, 0, MidpointRounding.AwayFromZero);
                        }
                        else if (attendance.State is "Legacy" or "Complete")
                            issues.Add(new(participation.Id, student.Name, $"{date:dd.MM.yyyy} eski otomatik devam kaydı yetkili mutabakatı bekliyor."));
                        else if (attendance.State is not ("Open" or "Evidence")) code = "G";
                    }
                    else code = "G";
                    if (leave is not null && ownAttendances.TryGetValue(planned.Id, out var leaveAttendance)
                        && leaveAttendance.Hours > 0)
                        issues.Add(new(participation.Id, student.Name, $"{date:dd.MM.yyyy} izin ve çalışma sonucu çakışıyor."));
                    if (code == "1" && (actualUnit is null || responsibleId is null))
                        issues.Add(new(participation.Id, student.Name, $"{date:dd.MM.yyyy} fiilî birim veya sorumlu ataması eksik."));
                }
                dayRows.Add(new ProgramMonthlyCloseDay
                {
                    Date = date, WorkCode = code, TrainingVerified = verifiedTrainingDates.Contains(date),
                    TrainingExcuse = excuseDates.Contains(date), ActualMinutes = minutes,
                    ActualUnitName = unitName, ResponsibleName = responsibleName
                });
            }

            var verifiedWorkDates = dayRows.Where(d => d.WorkCode == "1").Select(d => d.Date).ToArray();
            if (!TrainingRules.HasMonthlyVerifiedActivity(year, month, verifiedWorkDates, verifiedTrainingDates))
                issues.Add(new(participation.Id, student.Name, "Ayda en az bir doğrulanmış çalışma veya eğitim tarihi bulunmalı."));
            if (!TurkishIban.IsValid(student.Iban)
                || student.IbanVerificationStatus != "Verified"
                || string.IsNullOrWhiteSpace(student.IbanOwnerName)
                || string.IsNullOrWhiteSpace(student.IbanVerificationSource)
                || student.IbanVerifiedAt is null || student.IbanVerifiedBy is null)
                issues.Add(new(participation.Id, student.Name, "IBAN hesap sahipliği ve hesap türü yetkili tarafından doğrulanmalı."));

            var leaveDates = dayRows.Count(d => d.WorkCode == "İ");
            var singleDayLeaves = ownLeaves.Where(l => l.Start == l.End && l.Start >= first && l.Start < next)
                .ToList();
            if (ownLeaves.Any(l => l.Start != l.End))
                issues.Add(new(participation.Id, student.Name, "Eski aralıklı iznin ay payı ayrıca mutabakat gerektiriyor."));
            var row = new ProgramMonthlyCloseRow
            {
                ParticipationId = participation.Id, StudentNo = student.StudentNo, TcNo = student.TcNo,
                StudentName = student.Name, AcademicDepartment = student.Department,
                ActualUnitNames = string.Join(", ", dayRows.Select(d => d.ActualUnitName)
                    .Where(s => !string.IsNullOrWhiteSpace(s)).Distinct()).Truncate(500),
                ResponsibleNames = string.Join(", ", dayRows.Select(d => d.ResponsibleName)
                    .Where(s => !string.IsNullOrWhiteSpace(s)).Distinct()).Truncate(500),
                VerifiedWorkDates = verifiedWorkDates.Length,
                VerifiedWorkMinutes = dayRows.Sum(d => d.ActualMinutes),
                VerifiedTrainingDates = verifiedTrainingDates.Count,
                TrainingExcuseDates = excuseDates.Count, LeaveDates = leaveDates,
                LeaveDebit = singleDayLeaves.Where(l => l.Type == "İzin").Sum(l => l.Days),
                AbsentDates = dayRows.Count(d => d.WorkCode == "G"),
                Iban = student.Iban ?? "", IbanVerificationStatus = student.IbanVerificationStatus ?? "Unverified",
                Amount = null, PaymentReady = false,
                ControlState = verifiedTrainingDates.Count > 0
                    ? "Eğitim ücretlendirmesi bekliyor" : "Tutar kararı bekliyor",
                Days = dayRows
            };
            rows.Add(row);
        }

        if (last >= Today) issues.Add(new(null, "", "Ay bitmeden kapanış yapılamaz."));
        var versions = await db.Set<ProgramMonthlyClose>().AsNoTracking()
            .Where(c => c.Faculty == ProgramRoles.ProgramFaculty && c.Year == year && c.Month == month)
            .OrderByDescending(c => c.Version).ToListAsync(cancellationToken);
        ProgramMonthlyClose? selected = null;
        if (versionId is Guid selectedId)
            selected = await db.Set<ProgramMonthlyClose>().Include(c => c.Rows).ThenInclude(r => r.Days)
                .AsNoTracking().SingleOrDefaultAsync(c => c.Id == selectedId
                    && c.Faculty == ProgramRoles.ProgramFaculty && c.Year == year && c.Month == month,
                    cancellationToken);
        if (selected is not null)
            selected.Rows = selected.Rows.Where(row =>
                !SyntheticAccountCatalog.IsSyntheticStudentNo(row.StudentNo)).ToList();
        return new AccountingPreview
        {
            Year = year, Month = month, Rows = rows, Issues = issues, Versions = versions,
            SelectedLocked = selected, CanLock = issues.Count == 0
        };
    }

    public async Task<ProgramMonthlyClose> LockAsync(int year, int month, string reason, Guid actorId,
        CancellationToken cancellationToken = default)
    {
        reason = reason?.Trim() ?? "";
        if (reason.Length is < 10 or > 1000)
            throw new InvalidDataException("Kapanış gerekçesi 10–1000 karakter olmalıdır.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var preview = await PreviewAsync(year, month, cancellationToken: cancellationToken);
        if (preview.Issues.Count > 0) throw new AccountingValidationException(preview.Issues);
        var hash = SourceHash(preview.Rows);
        var previous = preview.Versions.FirstOrDefault();
        if (previous?.SourceSha256 == hash)
            throw new InvalidDataException("Bu ayın kaynak kayıtları son kilitli sürümle aynı; yeni sürüm gerekmiyor.");
        var close = new ProgramMonthlyClose
        {
            Faculty = ProgramRoles.ProgramFaculty, Year = year, Month = month,
            Version = (previous?.Version ?? 0) + 1, PreviousVersionId = previous?.Id,
            SourceSha256 = hash, Reason = reason, LockedBy = actorId,
            LockedAt = clock.GetUtcNow(), State = "Locked", Rows = preview.Rows.ToList()
        };
        db.Set<ProgramMonthlyClose>().Add(close);
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime, Actor = actorId.ToString(),
            Faculty = ProgramRoles.ProgramFaculty, Action = "Aylık puantaj kilidi",
            Record = close.Id.ToString(), Detail = JsonSerializer.Serialize(new
            {
                close.Year, close.Month, close.Version, close.SourceSha256, RowCount = close.Rows.Count, reason
            })
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return close;
    }

    public async Task<(ProgramMonthlyClose Close, byte[] Csv)?> CsvAsync(Guid closeId,
        CancellationToken cancellationToken = default)
    {
        var close = await db.Set<ProgramMonthlyClose>().Include(c => c.Rows).ThenInclude(r => r.Days)
            .AsNoTracking().SingleOrDefaultAsync(c => c.Id == closeId
                && c.Faculty == ProgramRoles.ProgramFaculty && c.State == "Locked", cancellationToken);
        if (close is null) return null;
        // Keep all consumers of this close, including audit counts, on official rows.
        close.Rows = close.Rows.Where(row =>
            !SyntheticAccountCatalog.IsSyntheticStudentNo(row.StudentNo)).ToList();
        var periodStart = close.Month >= 9 ? close.Year : close.Year - 1;
        var period = $"{periodStart}-{periodStart + 1}";
        var headers = new[]
        {
            "Dönem", "Ay", "Sürüm", "T.C.", "Öğrenci No", "Ad Soyad", "Akademik Bölüm",
            "Fiilî Çalışma Birimi", "Dönem Sorumlusu", "Doğrulanmış Çalışma Günleri",
            "Doğrulanmış Çalışma Dakikası", "Doğrulanmış Eğitim Tarihleri",
            "Eğitim Mazeret Tarihleri", "İzin Günleri", "İzin Gün Karşılığı",
            "Gelmedi Günleri", "Günlük Kodlar", "Eğitim Günleri",
            "Ödemeye Esas Toplam (Doğrulanmış Farklı Tarih)", "IBAN Durumu", "IBAN",
            "Ödemeye Esas Tutar", "Kontrol Durumu"
        };
        var lines = new List<string> { string.Join(';', headers.Select(ProgramRules.Csv)) };
        foreach (var row in close.Rows.OrderBy(r => r.StudentNo)
                     .Where(r => !SyntheticAccountCatalog.IsSyntheticStudentNo(r.StudentNo)))
        {
            var daily = string.Join(' ', row.Days.Where(d => d.WorkCode != "")
                .OrderBy(d => d.Date).Select(d => $"{d.Date:yyyy-MM-dd}:{d.WorkCode}"));
            var education = string.Join(' ', row.Days.Where(d => d.TrainingVerified)
                .OrderBy(d => d.Date).Select(d => d.Date.ToString("yyyy-MM-dd")));
            // Çalışma ve doğrulanmış eğitim aynı tarihteyse yalnız bir tarih sayılır.
            // Bu sayı ücret tutarı değildir; eğitim ücretlendirmesi kurum kararını bekler.
            var verifiedActivityDates = row.Days.Count(d => d.WorkCode == "1" || d.TrainingVerified);
            var values = new[]
            {
                period, $"{close.Year}-{close.Month:00}", close.Version.ToString(Invariant),
                row.TcNo, row.StudentNo, row.StudentName, row.AcademicDepartment,
                row.ActualUnitNames, row.ResponsibleNames,
                row.VerifiedWorkDates.ToString(Invariant), row.VerifiedWorkMinutes.ToString(Invariant),
                row.VerifiedTrainingDates.ToString(Invariant), row.TrainingExcuseDates.ToString(Invariant),
                row.LeaveDates.ToString(Invariant), row.LeaveDebit.ToString(Invariant),
                row.AbsentDates.ToString(Invariant), daily, education,
                verifiedActivityDates.ToString(Invariant),
                row.IbanVerificationStatus, row.Iban, "", row.ControlState
            };
            lines.Add(string.Join(';', values.Select(ProgramRules.Csv)));
        }
        return (close, new UTF8Encoding(true).GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(string.Join("\r\n", lines) + "\r\n")).ToArray());
    }

    public static string SourceHash(IEnumerable<ProgramMonthlyCloseRow> rows)
    {
        var canonical = rows.OrderBy(r => r.StudentNo).Select(r => new
        {
            r.ParticipationId, r.StudentNo, r.TcNo, r.StudentName, r.AcademicDepartment,
            r.ActualUnitNames, r.ResponsibleNames, r.VerifiedWorkDates, r.VerifiedWorkMinutes,
            r.VerifiedTrainingDates, r.TrainingExcuseDates, r.LeaveDates, r.LeaveDebit,
            r.AbsentDates, r.Iban, r.IbanVerificationStatus, r.ControlState,
            Days = r.Days.OrderBy(d => d.Date).Select(d => new
            {
                d.Date, d.WorkCode, d.TrainingVerified, d.TrainingExcuse,
                d.ActualMinutes, d.ActualUnitName, d.ResponsibleName
            })
        });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(canonical))));
    }
}

public sealed class AccountingValidationException(IReadOnlyList<AccountingIssue> issues)
    : Exception("Ay kapanışında giderilmesi gereken kontrol kayıtları var.")
{
    public IReadOnlyList<AccountingIssue> Issues { get; } = issues;
}

file static class AccountingTextExtensions
{
    public static string Truncate(this string value, int maximum)
        => value.Length <= maximum ? value : value[..maximum];
}
