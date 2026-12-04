using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public sealed class ProgramUnitCreateService(
    ProgramDbContext db, ApplicationDbContext accounts,
    ProgramAccess access, TimeProvider clock)
{
    private const string Faculty = ProgramRoles.ProgramFaculty;
    private DateOnly Today => ProgramRules.Today(clock.GetUtcNow());

    public async Task<ProgramUnitCreateResult> CreateUpperAsync(
        string? name, string? code, string? locationDescription,
        bool outsideFaculty, Guid? academicDepartmentId, Guid responsibleStaffId,
        string? period, DateOnly from, DateOnly? until,
        string requestId, CancellationToken cancellationToken = default)
    {
        if (access.Role != ProgramRoles.Secretary || access.Faculty != Faculty)
            throw new ProgramUnitCreateFailure(403, "Üst birimi yalnız fakülte sekreteri oluşturabilir.");
        name = name?.Trim() ?? "";
        code = code?.Trim().ToUpperInvariant() ?? "";
        locationDescription = locationDescription?.Trim() ?? "";
        if (name.Length is < 2 or > 200 || !ValidCode(code) ||
            locationDescription.Length is < 3 or > 300 || !ValidDates(period, from, until))
            throw new ProgramUnitCreateFailure(400,
                "Birim adı, kodu, konumu veya dönem tarihleri geçersiz.");

        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        if (academicDepartmentId.HasValue && !await db.Departments.AnyAsync(d =>
            d.Id == academicDepartmentId && d.Faculty == Faculty && d.Active,
            cancellationToken))
            throw new ProgramUnitCreateFailure(400, "Akademik bölüm bulunamadı.");
        if (!await accounts.Staff.AnyAsync(s => s.Id == responsibleStaffId && s.IsActive &&
            s.Role == ProgramRoles.UnitResponsible && s.Faculty == Faculty,
            cancellationToken))
            throw new ProgramUnitCreateFailure(400, "Aktif birim sorumlusu hesabı seçiniz.");
        if (await db.Units.AnyAsync(u => u.Code == code ||
            u.Faculty == Faculty && u.Name == name, cancellationToken))
            throw new ProgramUnitCreateFailure(409, "Bu birim adı veya kodu zaten kayıtlı.");

        var unit = new ProgramWorkUnit
        {
            Faculty = Faculty, Name = name, Code = code,
            OutsideFaculty = outsideFaculty,
            LocationType = outsideFaculty ? "Outside" : "Inside",
            AttendanceMethod = outsideFaculty ? "Signature" : "QR",
            LocationDescription = locationDescription,
            AcademicDepartmentId = academicDepartmentId
        };
        db.Units.Add(unit);
        var responsibleAssignment = new ProgramUnitStaffAssignment
        {
            UnitId = unit.Id, StaffId = responsibleStaffId,
            Role = ProgramRoles.UnitResponsible, Period = period!,
            From = from, Until = until, AssignedBy = access.ActorId,
            AssignedAt = clock.GetUtcNow().UtcDateTime
        };
        db.UnitStaffAssignments.Add(responsibleAssignment);
        var initialStudentCount = 0;
        if (academicDepartmentId.HasValue)
        {
            // Department matching establishes initial responsibility, never an actual workplace.
            var eligible = await db.Participations.Include(p => p.Student)
                .Where(p => p.Student.Faculty == Faculty &&
                    p.Student.DepartmentId == academicDepartmentId && p.Student.Active &&
                    p.Start <= from && (p.End == null || p.End >= from) &&
                    !db.StudentUnitAssignments.Any(a => a.ParticipationId == p.Id &&
                        a.Kind == "Initial" && a.From <= from &&
                        (a.Until == null || a.Until >= from)))
                .ToListAsync(cancellationToken);
            initialStudentCount = eligible.Count;
            foreach (var participant in eligible)
                db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment
                {
                    ParticipationId = participant.Id, UnitId = unit.Id,
                    Kind = "Initial", From = from, Until = until, AssignedBy = access.ActorId
                });
        }
        AddAudit("Üst birim oluşturuldu", unit.Id,
            $"{name}; {code}; {period}; {responsibleStaffId}", requestId);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new ProgramUnitCreateFailure(409,
                "Birim kodu, adı veya tarihli atama eşzamanlı başka bir işlemle çakıştı.");
        }
        return new(unit.Id, null, unit.Name, unit.Code, period!, from, until,
            unit.OutsideFaculty, unit.AttendanceMethod, responsibleStaffId,
            responsibleAssignment.Id, initialStudentCount);
    }

    public async Task<ProgramUnitCreateResult> CreateChildWithStaffAsync(
        Guid parentUnitId, string? name, string? staffFullName, string? personnelNumber,
        string? period, string requestId, CancellationToken cancellationToken = default,
        Guid? responsibleStaffId = null)
    {
        if (access.Role != ProgramRoles.UnitResponsible || access.Faculty != Faculty)
            throw new ProgramUnitCreateFailure(403,
                "Alt birimi yalnız bağlı Birim Sorumlusu oluşturabilir.");

        var today = Today;
        if (!ValidDates(period, today, null))
            throw new ProgramUnitCreateFailure(400, "Alt birim güncel dönem için oluşturulabilir.");

        name = name?.Trim() ?? "";
        if (name.Length is < 2 or > 200 || name.Any(char.IsControl))
            throw new ProgramUnitCreateFailure(400, "Alt birim adı 2–200 karakter olmalıdır.");

        var authority = await CurrentManagerAssignments(parentUnitId, period, today)
            .Where(a => a.Unit.Active && a.Unit.ParentUnitId == null && a.Unit.Faculty == Faculty)
            .OrderByDescending(a => a.Until == null).ThenByDescending(a => a.Until)
            .Select(a => new { a.Until }).FirstOrDefaultAsync(cancellationToken);
        if (authority is null)
            throw new ProgramUnitCreateFailure(403, "Üst birim yetki alanınızda değil.");

        var staffId = responsibleStaffId ?? await ResolveStaffByPersonnelNumberAsync(
            staffFullName, personnelNumber, cancellationToken);
        var periodEnd = new DateOnly(int.Parse(period![5..]), 8, 31);
        var until = authority.Until is { } authorityEnd && authorityEnd < periodEnd ? authorityEnd : periodEnd;
        var code = "ALT-" + Guid.NewGuid().ToString("N").ToUpperInvariant();
        return await CreateChildAsync(parentUnitId, name, code, null, period,
            requestId, cancellationToken, responsibleStaffId: staffId, from: today, until: until);
    }

    private async Task<Guid> ResolveStaffByPersonnelNumberAsync(string? staffFullName,
        string? personnelNumber, CancellationToken cancellationToken)
    {
        staffFullName = staffFullName?.Trim() ?? "";
        personnelNumber = personnelNumber?.Trim() ?? "";
        if (staffFullName.Length is < 2 or > 200 || staffFullName.Any(char.IsControl) ||
            personnelNumber.Length is < 1 or > 30 || personnelNumber.Any(char.IsControl))
            throw new ProgramUnitCreateFailure(400, "Kayıtlı personel seçiniz veya ad soyad ve sicil numarasını giriniz.");
        var staff = await accounts.Staff.AsNoTracking().Where(s =>
                s.PersonnelNumber == personnelNumber && s.IsActive &&
                s.Role == ProgramRoles.ResponsibleStaff && s.Faculty == Faculty)
            .Select(s => new { s.Id, s.FullName, s.PersonnelNumber })
            .SingleOrDefaultAsync(cancellationToken);
        if (staff is null || !string.Equals(staff.PersonnelNumber, personnelNumber, StringComparison.OrdinalIgnoreCase) ||
            !SameStaffName(staff.FullName, staffFullName))
            throw new ProgramUnitCreateFailure(400,
                "Ad soyad ve sicil numarası kayıtlı, aktif bir Sorumlu Personel ile eşleşmedi. Personel kaydını fakülte sekreterliğinden kontrol ediniz.");
        return staff.Id;
    }

    public async Task<ProgramUnitCreateResult> CreateChildAsync(
        Guid parentUnitId, string? name, string? code,
        string? locationDescription, string? period,
        string requestId, CancellationToken cancellationToken = default,
        bool? outsideFaculty = null, Guid? responsibleStaffId = null,
        DateOnly? from = null, DateOnly? until = null)
    {
        if (access.Role != ProgramRoles.UnitResponsible || access.Faculty != Faculty)
            throw new ProgramUnitCreateFailure(403,
                "Alt birimi yalnız bağlı Birim Sorumlusu oluşturabilir.");
        name = name?.Trim() ?? "";
        code = code?.Trim().ToUpperInvariant() ?? "";
        locationDescription = locationDescription?.Trim() ?? "";
        if (!ValidPeriod(period) || name.Length is < 2 or > 200 ||
            !ValidCode(code) || locationDescription.Length > 300 ||
            (outsideFaculty.HasValue && locationDescription.Length < 3) ||
            (responsibleStaffId.HasValue != from.HasValue) ||
            (!responsibleStaffId.HasValue && until.HasValue) ||
            (from.HasValue && (!ValidDates(period, from.Value, until) || from.Value < Today)))
            throw new ProgramUnitCreateFailure(400, "Alt birim bilgileri geçersiz.");

        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var parent = await db.Units.SingleOrDefaultAsync(u =>
            u.Id == parentUnitId && u.Faculty == Faculty &&
            u.ParentUnitId == null && u.Active, cancellationToken);
        if (parent is null) throw new ProgramUnitCreateFailure(404, "Üst birim bulunamadı.");
        if (!await CurrentManagerAssignments(parent.Id, period, Today).AnyAsync(cancellationToken))
            throw new ProgramUnitCreateFailure(403, "Üst birim yetki alanınızda değil.");
        if (responsibleStaffId.HasValue)
        {
            if (!await accounts.Staff.AnyAsync(s => s.Id == responsibleStaffId.Value &&
                s.IsActive && s.Role == ProgramRoles.ResponsibleStaff && s.Faculty == Faculty,
                cancellationToken))
                throw new ProgramUnitCreateFailure(400, "Aktif Sorumlu Personel hesabı seçiniz.");
            if (!await db.UnitStaffAssignments.AnyAsync(a =>
                a.UnitId == parent.Id && a.StaffId == access.ActorId &&
                a.Role == ProgramRoles.UnitResponsible && a.Period == period &&
                a.From <= from!.Value &&
                (until.HasValue ? a.Until == null || a.Until >= until.Value : a.Until == null),
                cancellationToken))
                throw new ProgramUnitCreateFailure(403,
                    "İlk personel ataması üst birim yetki sürenizin dışında.");
        }
        if (await db.Units.AnyAsync(u => u.Code == code ||
            u.Faculty == Faculty && u.Name == name, cancellationToken))
            throw new ProgramUnitCreateFailure(409, "Bu birim adı veya kodu zaten kayıtlı.");

        var childOutsideFaculty = outsideFaculty ?? parent.OutsideFaculty;
        var unit = new ProgramWorkUnit
        {
            Faculty = Faculty, ParentUnitId = parent.Id,
            Name = name, Code = code, LocationDescription = locationDescription,
            OutsideFaculty = childOutsideFaculty,
            LocationType = childOutsideFaculty ? "Outside" : "Inside",
            AttendanceMethod = childOutsideFaculty ? "Signature" : "QR"
        };
        db.Units.Add(unit);
        ProgramUnitStaffAssignment? responsibleAssignment = null;
        if (responsibleStaffId.HasValue)
        {
            responsibleAssignment = new ProgramUnitStaffAssignment
            {
                UnitId = unit.Id, StaffId = responsibleStaffId.Value,
                Role = ProgramRoles.ResponsibleStaff, Period = period!,
                From = from!.Value, Until = until,
                AssignedBy = access.ActorId, AssignedAt = clock.GetUtcNow().UtcDateTime
            };
            db.UnitStaffAssignments.Add(responsibleAssignment);
        }
        AddAudit("Alt birim oluşturuldu", unit.Id,
            $"{parent.Id}; {name}; {code}; {responsibleStaffId}; {from:yyyy-MM-dd}", requestId);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new ProgramUnitCreateFailure(409,
                "Birim kodu veya adı eşzamanlı başka bir işlemle çakıştı.");
        }
        return new(unit.Id, parent.Id, unit.Name, unit.Code, period!, from, until,
            unit.OutsideFaculty, unit.AttendanceMethod, responsibleStaffId,
            responsibleAssignment?.Id, 0);
    }

    private IQueryable<ProgramUnitStaffAssignment> CurrentManagerAssignments(
        Guid parentUnitId, string? period, DateOnly today) => db.UnitStaffAssignments.Where(a =>
            a.UnitId == parentUnitId && a.StaffId == access.ActorId &&
            a.Role == ProgramRoles.UnitResponsible && a.Period == period &&
            a.From <= today && (a.Until == null || a.Until >= today));

    private static bool SameStaffName(string storedName, string enteredName)
    {
        static string NormalizeName(string value) => string.Join(' ',
            value.Normalize().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        var stored = NormalizeName(storedName);
        var entered = NormalizeName(enteredName);
        return string.Equals(stored, entered, StringComparison.OrdinalIgnoreCase) ||
            CultureInfo.GetCultureInfo("tr-TR").CompareInfo.Compare(stored, entered, CompareOptions.IgnoreCase) == 0;
    }

    private void AddAudit(string action, Guid unitId, string detail, string requestId) =>
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime, Actor = access.ActorId.ToString(),
            Faculty = Faculty, RequestId = requestId,
            Action = action, Record = unitId.ToString(), Detail = detail
        });

    private static bool ValidCode(string value) =>
        Regex.IsMatch(value, "^[A-Z0-9-]{2,50}$");

    private static bool ValidPeriod(string? period) => period is not null &&
        Regex.IsMatch(period, @"^(20[0-9]{2})-(20[0-9]{2})$") &&
        int.Parse(period[5..]) == int.Parse(period[..4]) + 1;

    private static bool ValidDates(string? period, DateOnly from, DateOnly? until) =>
        ValidPeriod(period) && (until == null || until >= from) &&
        from >= new DateOnly(int.Parse(period![..4]), 9, 1) &&
        (until ?? from) <= new DateOnly(int.Parse(period[5..]), 8, 31);
}

public sealed record ProgramUnitCreateResult(Guid UnitId, Guid? ParentUnitId,
    string Name, string Code, string Period, DateOnly? From, DateOnly? Until,
    bool OutsideFaculty, string AttendanceMethod, Guid? ResponsibleStaffId,
    Guid? ResponsibleAssignmentId, int DepartmentStudentCount);

public sealed class ProgramUnitCreateFailure(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
