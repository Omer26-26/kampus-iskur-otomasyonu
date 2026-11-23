using System.Data;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

// Program work units are distinct from academic departments and from the legacy application units.
public sealed class UnitHierarchyController(
    ProgramDbContext db, ApplicationDbContext accounts, ProgramAccess access,
    TimeProvider clock, ILogger<UnitHierarchyController> logger) : Controller
{
    private DateOnly Today => ProgramRules.Today(clock.GetUtcNow());
    private string CurrentPeriod => Today.Month >= 9
        ? $"{Today.Year}-{Today.Year + 1}"
        : $"{Today.Year - 1}-{Today.Year}";

    [HttpGet]
    public async Task<IActionResult> Index(string? period = null, Guid? departmentId = null,
        string status = "active", Guid? currentUnitId = null)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (!access.CanManageChildUnits) return StatusCode(403);
        period ??= CurrentPeriod;
        if (!ValidPeriod(period)) return BadRequest("Geçersiz dönem.");
        if (status is not ("active" or "inactive" or "all")) return BadRequest("Geçersiz durum filtresi.");
        var today = Today;
        var periodStart = new DateOnly(int.Parse(period[..4]), 9, 1);
        var periodEnd = new DateOnly(int.Parse(period[5..]), 8, 31);
        var visibleUnits = db.Units.AsNoTracking().Where(u => u.Faculty == ProgramRoles.ProgramFaculty);
        if (access.Role == ProgramRoles.UnitResponsible)
            visibleUnits = visibleUnits.Where(u => db.UnitStaffAssignments.Any(a =>
                a.StaffId == access.ActorId && a.Role == ProgramRoles.UnitResponsible &&
                a.Period == period && a.From <= today && (a.Until == null || a.Until >= today) &&
                (u.Id == a.UnitId || u.ParentUnitId == a.UnitId)));
        var units = await visibleUnits.OrderBy(u => u.ParentUnitId).ThenBy(u => u.Name).ToListAsync();
        var unitIds = units.Select(u => u.Id).ToList();
        var candidateQuery = access.Scope(db.Participations.AsNoTracking()
            .Include(p => p.Student).Where(p => p.Start <= periodEnd &&
                (p.End == null || p.End >= periodStart)), today);
        if (status == "active") candidateQuery = candidateQuery.Where(p => p.Student.Active &&
            p.Start <= today && (p.End == null || p.End >= today));
        if (status == "inactive") candidateQuery = candidateQuery.Where(p => !p.Student.Active ||
            p.Start > today || p.End != null && p.End < today);
        if (departmentId.HasValue)
        {
            var department = await db.Departments.AsNoTracking().SingleOrDefaultAsync(d =>
                d.Id == departmentId && d.Faculty == ProgramRoles.ProgramFaculty);
            if (department == null) return BadRequest("Bölüm filtresi geçersiz.");
            candidateQuery = candidateQuery.Where(p => p.Student.DepartmentId == departmentId ||
                p.Student.Department == department.Name);
        }
        var students = await candidateQuery.OrderBy(p => p.Student.Name).ToListAsync();
        if (currentUnitId.HasValue)
        {
            if (currentUnitId != Guid.Empty && !unitIds.Contains(currentUnitId.Value))
                return BadRequest("Birim filtresi yetki alanı dışında.");
            var ids = students.Select(p => p.Id).ToList();
            var currentActual = await db.StudentUnitAssignments.AsNoTracking()
                .Where(a => ids.Contains(a.ParticipationId) && a.Kind == "Actual" &&
                    a.From <= today && (a.Until == null || a.Until >= today))
                .ToDictionaryAsync(a => a.ParticipationId, a => a.UnitId);
            students = students.Where(p =>
                (currentActual.GetValueOrDefault(p.Id, p.UnitId ?? Guid.Empty)) == currentUnitId.Value)
                .ToList();
        }
        var participationIds = students.Select(p => p.Id).ToList();
        var model = new UnitHierarchyPage
        {
            Role = access.Role, Period = period, Today = today,
            FilterDepartmentId = departmentId, FilterStatus = status,
            FilterCurrentUnitId = currentUnitId, Units = units,
            Departments = await db.Departments.AsNoTracking()
                .Where(d => d.Faculty == ProgramRoles.ProgramFaculty && d.Active)
                .OrderBy(d => d.Name).ToListAsync(),
            Staff = await accounts.Staff.AsNoTracking()
                .Where(s => s.IsActive && s.Faculty == ProgramRoles.ProgramFaculty &&
                    (s.Role == ProgramRoles.UnitResponsible || s.Role == ProgramRoles.ResponsibleStaff))
                .OrderBy(s => s.FullName)
                .Select(s => new StaffOption(s.Id, s.FullName, s.Role, s.Department, s.Faculty)).ToListAsync(),
            StaffAssignments = await db.UnitStaffAssignments.AsNoTracking()
                .Where(a => a.Period == period && unitIds.Contains(a.UnitId))
                .OrderBy(a => a.From).ToListAsync(),
            StudentAssignments = await db.StudentUnitAssignments.AsNoTracking()
                .Where(a => participationIds.Contains(a.ParticipationId))
                .OrderBy(a => a.From).ToListAsync(),
            PersonalAssignments = await db.StudentStaffAssignments.AsNoTracking()
                .Where(a => participationIds.Contains(a.ParticipationId))
                .OrderBy(a => a.From).ToListAsync(),
            Participations = students
        };
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateStaff(string email, string fullName, string role,
        string? personnelNumber, string? period)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (access.Role != ProgramRoles.Secretary) return StatusCode(403);
        if (role is not (ProgramRoles.UnitResponsible or ProgramRoles.ResponsibleStaff))
            return Error("Geçersiz personel rolü.", period);
        var username = AccountConventions.NormalizeStaffUsername(email);
        fullName = fullName?.Trim() ?? "";
        personnelNumber = string.IsNullOrWhiteSpace(personnelNumber) ? null : personnelNumber.Trim();
        if (username == null || fullName.Length is < 3 or > 200 || personnelNumber?.Length > 30)
            return Error("Kurumsal e-posta, ad veya sicil numarası geçersiz.", period);
        if (await accounts.Staff.AnyAsync(s => s.Username == username ||
            (personnelNumber != null && s.PersonnelNumber == personnelNumber)))
            return Error("Bu e-posta veya sicil numarası başka bir personelde kayıtlı.", period);
        var password = new string(Enumerable.Range(0, 6)
            .Select(_ => (char)('a' + RandomNumberGenerator.GetInt32(26))).ToArray());
        var salt = RandomNumberGenerator.GetBytes(16);
        var staff = new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = username, FullName = fullName,
            Role = role, Faculty = ProgramRoles.ProgramFaculty,
            Title = role == ProgramRoles.UnitResponsible ? "Birim sorumlusu" : "Sorumlu personel",
            PersonnelNumber = personnelNumber,
            PasswordSalt = Convert.ToBase64String(salt),
            PasswordHash = Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(
                password, salt, 100_000, HashAlgorithmName.SHA256, 32))
        };
        // Both tables live in the same application database. Insert the credential and
        // its audit record through one connection so a failed audit never leaves an
        // active account whose one-time password was not shown to the secretary.
        await using var tx = await accounts.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        accounts.Staff.Add(staff);
        try
        {
            await accounts.SaveChangesAsync();
            await accounts.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO ProgramProgramAudit ([At], [Actor], [Action], [Record], [Detail], [Faculty], [RequestId])
                VALUES ({clock.GetUtcNow().UtcDateTime}, {access.ActorId.ToString()}, {"Personel oluşturuldu"},
                    {staff.Id.ToString()}, {$"{staff.Username}; {role}"}, {ProgramRoles.ProgramFaculty},
                    {HttpContext.TraceIdentifier});
                """);
            await tx.CommitAsync();
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Personel hesabı eşsiz alan çakışması");
            return Error("E-posta veya sicil numarası zaten kayıtlı.", period);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Personel hesabı ve audit kaydı birlikte oluşturulamadı");
            return Error("Personel hesabı oluşturulamadı; işlem geri alındı.", period);
        }
        TempData["UnitCredential"] = $"{staff.Username} · İlk giriş parolası: {password}";
        return RedirectToAction(nameof(Index), new { period });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUpperUnit(string name, string code, string locationDescription,
        bool outsideFaculty, Guid? academicDepartmentId, Guid responsibleStaffId,
        string period, DateOnly from, DateOnly? until)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (access.Role != ProgramRoles.Secretary) return StatusCode(403);
        name = name?.Trim() ?? "";
        code = code?.Trim().ToUpperInvariant() ?? "";
        locationDescription = locationDescription?.Trim() ?? "";
        if (name.Length is < 2 or > 200 || !Regex.IsMatch(code, "^[A-Z0-9-]{2,50}$") ||
            locationDescription.Length is < 3 or > 300 || !ValidDates(period, from, until))
            return Error("Birim adı, kodu, konumu veya dönem tarihleri geçersiz.", period);
        if (academicDepartmentId.HasValue && !await db.Departments.AnyAsync(d =>
            d.Id == academicDepartmentId && d.Faculty == ProgramRoles.ProgramFaculty && d.Active))
            return Error("Akademik bölüm bulunamadı.", period);
        if (!await accounts.Staff.AnyAsync(s => s.Id == responsibleStaffId && s.IsActive &&
            s.Role == ProgramRoles.UnitResponsible && s.Faculty == ProgramRoles.ProgramFaculty))
            return Error("Aktif birim sorumlusu hesabı seçiniz.", period);
        if (await db.Units.AnyAsync(u => u.Code == code ||
            (u.Faculty == ProgramRoles.ProgramFaculty && u.Name == name)))
            return Error("Bu birim adı veya kodu zaten kayıtlı.", period);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var unit = new ProgramWorkUnit
        {
            Faculty = ProgramRoles.ProgramFaculty, Name = name, Code = code,
            OutsideFaculty = outsideFaculty,
            LocationType = outsideFaculty ? "Outside" : "Inside",
            AttendanceMethod = outsideFaculty ? "Signature" : "QR",
            LocationDescription = locationDescription,
            AcademicDepartmentId = academicDepartmentId
        };
        db.Units.Add(unit);
        db.UnitStaffAssignments.Add(new ProgramUnitStaffAssignment
        {
            UnitId = unit.Id, StaffId = responsibleStaffId,
            Role = ProgramRoles.UnitResponsible, Period = period,
            From = from, Until = until, AssignedBy = access.ActorId
        });
        // A matching academic department establishes initial responsibility only.
        // It never changes an already assigned actual workplace.
        if (academicDepartmentId.HasValue)
        {
            var eligible = await db.Participations.Include(p => p.Student)
                .Where(p => p.Student.Faculty == ProgramRoles.ProgramFaculty &&
                    p.Student.DepartmentId == academicDepartmentId && p.Student.Active &&
                    p.Start <= from && (p.End == null || p.End >= from) &&
                    !db.StudentUnitAssignments.Any(a => a.ParticipationId == p.Id &&
                        a.Kind == "Initial" && a.From <= from && (a.Until == null || a.Until >= from)))
                .ToListAsync();
            foreach (var participant in eligible)
                db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment
                {
                    ParticipationId = participant.Id, UnitId = unit.Id,
                    Kind = "Initial", From = from, Until = until, AssignedBy = access.ActorId
                });
        }
        Audit("Üst birim oluşturuldu", unit.Id.ToString(), $"{name}; {code}; {period}; {responsibleStaffId}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["UnitMessage"] = "Üst birim ve dönem sorumlusu kaydedildi.";
        return RedirectToAction(nameof(Index), new { period });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateChildUnit(Guid parentUnitId, string name, string code,
        string locationDescription, string period)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (access.Role != ProgramRoles.UnitResponsible) return StatusCode(403);
        name = name?.Trim() ?? "";
        code = code?.Trim().ToUpperInvariant() ?? "";
        locationDescription = locationDescription?.Trim() ?? "";
        var parent = await db.Units.SingleOrDefaultAsync(u => u.Id == parentUnitId &&
            u.Faculty == ProgramRoles.ProgramFaculty && u.ParentUnitId == null && u.Active);
        if (parent == null) return NotFound();
        if (!await IsCurrentUnitManager(parent.Id, period))
            return StatusCode(403);
        if (!ValidPeriod(period) || name.Length is < 2 or > 200 ||
            !Regex.IsMatch(code, "^[A-Z0-9-]{2,50}$") || locationDescription.Length > 300)
            return Error("Alt birim bilgileri geçersiz.", period);
        if (await db.Units.AnyAsync(u => u.Code == code ||
            (u.Faculty == ProgramRoles.ProgramFaculty && u.Name == name)))
            return Error("Bu birim adı veya kodu zaten kayıtlı.", period);
        var unit = new ProgramWorkUnit
        {
            Faculty = ProgramRoles.ProgramFaculty, ParentUnitId = parent.Id,
            Name = name, Code = code, LocationDescription = locationDescription,
            OutsideFaculty = parent.OutsideFaculty, LocationType = parent.LocationType,
            AttendanceMethod = parent.AttendanceMethod
        };
        db.Units.Add(unit);
        Audit("Alt birim oluşturuldu", unit.Id.ToString(), $"{parent.Id}; {name}; {code}");
        await db.SaveChangesAsync();
        TempData["UnitMessage"] = "Alt birim oluşturuldu.";
        return RedirectToAction(nameof(Index), new { period });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignUnitStaff(Guid unitId, Guid staffId, string period,
        DateOnly from, DateOnly? until)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (!access.CanManageChildUnits) return StatusCode(403);
        if (!ValidDates(period, from, until)) return Error("Dönem veya tarihler geçersiz.", period);
        var unit = await db.Units.SingleOrDefaultAsync(u => u.Id == unitId &&
            u.Faculty == ProgramRoles.ProgramFaculty && u.Active);
        if (unit == null) return NotFound();
        var role = unit.ParentUnitId == null ? ProgramRoles.UnitResponsible : ProgramRoles.ResponsibleStaff;
        if (role == ProgramRoles.UnitResponsible && access.Role != ProgramRoles.Secretary)
            return StatusCode(403);
        if (role == ProgramRoles.ResponsibleStaff && access.Role != ProgramRoles.UnitResponsible)
            return StatusCode(403);
        if (!await accounts.Staff.AnyAsync(s => s.Id == staffId && s.IsActive &&
            s.Role == role && s.Faculty == ProgramRoles.ProgramFaculty))
            return Error("Bu role uygun aktif personel bulunamadı.", period);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (access.Role == ProgramRoles.UnitResponsible &&
            (unit.ParentUnitId == null || from < Today ||
             !await db.UnitStaffAssignments.AnyAsync(a =>
                 a.UnitId == unit.ParentUnitId.Value && a.StaffId == access.ActorId &&
                 a.Role == ProgramRoles.UnitResponsible && a.Period == period &&
                 a.From <= Today && (a.Until == null || a.Until >= Today) &&
                 a.From <= from &&
                 (until.HasValue ? a.Until == null || a.Until >= until.Value : a.Until == null))))
            return StatusCode(403);
        var assignmentUntil = until ?? DateOnly.MaxValue;
        var overlaps = await db.UnitStaffAssignments.Where(a => a.UnitId == unitId &&
            a.Period == period && a.Role == role && a.From <= assignmentUntil &&
            (a.Until == null || a.Until >= from)).ToListAsync();
        if (role == ProgramRoles.ResponsibleStaff)
            overlaps = overlaps.Where(a => a.StaffId == staffId).ToList();
        if (overlaps.Any(a => a.From >= from || a.StaffId == staffId))
            return Error("Çakışan personel ataması var.", period);
        foreach (var old in overlaps) old.Until = from.AddDays(-1);
        db.UnitStaffAssignments.Add(new ProgramUnitStaffAssignment
        {
            UnitId = unitId, StaffId = staffId, Role = role, Period = period,
            From = from, Until = until, AssignedBy = access.ActorId
        });
        Audit("Birim personeli atandı", unitId.ToString(), $"{staffId}; {role}; {from:yyyy-MM-dd}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["UnitMessage"] = "Tarihli personel ataması kaydedildi.";
        return RedirectToAction(nameof(Index), new { period });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignStudent(Guid participationId, Guid unitId, string period, DateOnly from)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (!access.CanManageChildUnits) return StatusCode(403);
        if (!ValidDates(period, from, null) || from < Today)
            return Error("Atama tarihi bugün veya sonraki bir tarih olmalıdır.", period);
        var participant = await db.Participations.Include(p => p.Student)
            .SingleOrDefaultAsync(p => p.Id == participationId &&
                p.Student.Faculty == ProgramRoles.ProgramFaculty && p.Student.Active &&
                p.Start <= from && (p.End == null || p.End >= from));
        var unit = await db.Units.SingleOrDefaultAsync(u => u.Id == unitId &&
            u.Faculty == ProgramRoles.ProgramFaculty && u.Active);
        if (participant == null || unit == null) return NotFound();
        if (access.Role == ProgramRoles.Secretary && unit.ParentUnitId != null && !unit.OutsideFaculty)
            return StatusCode(403);
        if (access.Role == ProgramRoles.UnitResponsible)
        {
            if (unit.ParentUnitId == null || !await IsCurrentUnitManager(unit.ParentUnitId.Value, period))
                return StatusCode(403);
            var actualSource = await db.StudentUnitAssignments
                .Where(a => a.ParticipationId == participationId && a.Kind == "Actual" &&
                    a.From <= from && (a.Until == null || a.Until >= from))
                .Select(a => (Guid?)a.UnitId).FirstOrDefaultAsync();
            var sourceUnitId = actualSource ?? participant.UnitId;
            var sameUpper = sourceUnitId.HasValue && await db.Units.AnyAsync(u =>
                u.Id == sourceUnitId && (u.Id == unit.ParentUnitId || u.ParentUnitId == unit.ParentUnitId));
            var initialScope = !sourceUnitId.HasValue && await db.StudentUnitAssignments.AnyAsync(a =>
                a.ParticipationId == participationId && a.Kind == "Initial" &&
                a.UnitId == unit.ParentUnitId && a.From <= from &&
                (a.Until == null || a.Until >= from));
            if (!sameUpper && !initialScope)
                return StatusCode(403);
        }
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var validation = await ValidateBulk([participationId], unitId, period, from);
        if (validation.Forbidden) return StatusCode(403);
        if (validation.Page.Errors.Count > 0)
            return Error(string.Join(" ", validation.Page.Errors), period);
        var overlaps = await db.StudentUnitAssignments.Where(a => a.ParticipationId == participationId &&
            a.Kind == "Actual" && (a.Until == null || a.Until >= from)).ToListAsync();
        if (overlaps.Any(a => a.From >= from))
            return Error("Bu öğrenci için aynı veya sonraki tarihte fiilî birim ataması var.", period);
        foreach (var old in overlaps) old.Until = from.AddDays(-1);
        if (overlaps.Any(a => a.UnitId != unitId))
        {
            var previousPersonnel = await db.StudentStaffAssignments
                .Where(a => a.ParticipationId == participationId && a.From < from &&
                    (a.Until == null || a.Until >= from)).ToListAsync();
            foreach (var old in previousPersonnel) old.Until = from.AddDays(-1);
        }
        db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment
        {
            ParticipationId = participationId, UnitId = unitId, Kind = "Actual",
            From = from, AssignedBy = access.ActorId
        });
        if (from == Today)
        {
            participant.UnitId = unit.Id;
            participant.Unit = unit.Name;
        }
        Audit("Öğrenci fiilî birime atandı", participationId.ToString(), $"{unitId}; {from:yyyy-MM-dd}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["UnitMessage"] = "Öğrencinin fiilî birim ataması kaydedildi.";
        return RedirectToAction(nameof(Index), new { period });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignStudentStaff(Guid participationId, Guid staffId,
        string period, DateOnly from)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (!access.CanManageChildUnits) return StatusCode(403);
        if (!ValidDates(period, from, null) || from < Today)
            return Error("Atama tarihi bugün veya sonraki bir tarih olmalıdır.", period);
        var participation = await access.Scope(db.Participations.Include(p => p.Student), from)
            .SingleOrDefaultAsync(p => p.Id == participationId && p.Student.Active &&
                p.Start <= from && (p.End == null || p.End >= from));
        if (participation == null) return StatusCode(403);
        var unitId = await db.StudentUnitAssignments.Where(a => a.ParticipationId == participationId &&
            a.Kind == "Actual" && a.From <= from && (a.Until == null || a.Until >= from))
            .Select(a => (Guid?)a.UnitId).SingleOrDefaultAsync() ?? participation.UnitId;
        if (unitId == null) return Error("Öğrencinin fiilî birimi atanmadı.", period);
        if (access.Role == ProgramRoles.UnitResponsible)
        {
            var parentId = await db.Units.Where(u => u.Id == unitId).Select(u => u.ParentUnitId).SingleOrDefaultAsync();
            if (!parentId.HasValue || !await IsCurrentUnitManager(parentId.Value, period)) return StatusCode(403);
        }
        if (!await accounts.Staff.AnyAsync(s => s.Id == staffId && s.IsActive &&
            s.Role == ProgramRoles.ResponsibleStaff && s.Faculty == ProgramRoles.ProgramFaculty))
            return Error("Aktif Sorumlu Personel hesabı bulunamadı.", period);
        if (!await db.UnitStaffAssignments.AnyAsync(a => a.StaffId == staffId &&
            a.UnitId == unitId && a.Role == ProgramRoles.ResponsibleStaff &&
            a.Period == period && a.From <= from && (a.Until == null || a.Until >= from)))
            return Error("Sorumlu Personel öğrencinin fiilî biriminde görevli değil.", period);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var overlaps = await db.StudentStaffAssignments.Where(a => a.ParticipationId == participationId &&
            (a.Until == null || a.Until >= from)).ToListAsync();
        if (overlaps.Any(a => a.From >= from))
            return Error("Çakışan bireysel personel ataması var.", period);
        foreach (var old in overlaps) old.Until = from.AddDays(-1);
        db.StudentStaffAssignments.Add(new ProgramStudentStaffAssignment
        {
            ParticipationId = participationId, StaffId = staffId,
            From = from, AssignedBy = access.ActorId
        });
        Audit("Öğrenci sorumlu personeli atandı", participationId.ToString(),
            $"{staffId}; {from:yyyy-MM-dd}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["UnitMessage"] = "Bireysel sorumlu personel ataması kaydedildi.";
        return RedirectToAction(nameof(Index), new { period });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> PreviewBulk(Guid[] participationIds, Guid unitId,
        string period, DateOnly from)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (access.Role is not (ProgramRoles.Secretary or ProgramRoles.UnitResponsible)) return StatusCode(403);
        var result = await ValidateBulk(participationIds, unitId, period, from);
        if (result.Forbidden) return StatusCode(403);
        return View("BulkPreview", result.Page);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignBulk(Guid[] participationIds, Guid unitId,
        string period, DateOnly from)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (access.Role is not (ProgramRoles.Secretary or ProgramRoles.UnitResponsible)) return StatusCode(403);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        // Recompute the entire preview under the write transaction. No row is changed on a failed batch.
        var validation = await ValidateBulk(participationIds, unitId, period, from);
        if (validation.Forbidden) return StatusCode(403);
        if (validation.Page.Errors.Count > 0) return Conflict(string.Join(" ", validation.Page.Errors));
        var target = validation.Page.TargetUnit!;
        var ids = validation.Page.Participants.Select(p => p.Id).ToList();
        var existing = await db.StudentUnitAssignments.Where(a => ids.Contains(a.ParticipationId) &&
            a.Kind == "Actual" && a.From < from && (a.Until == null || a.Until >= from)).ToListAsync();
        foreach (var old in existing) old.Until = from.AddDays(-1);
        if (existing.Any(a => a.UnitId != unitId))
        {
            var oldPersonnel = await db.StudentStaffAssignments.Where(a =>
                ids.Contains(a.ParticipationId) && a.From < from &&
                (a.Until == null || a.Until >= from)).ToListAsync();
            foreach (var old in oldPersonnel) old.Until = from.AddDays(-1);
        }
        foreach (var participant in validation.Page.Participants)
        {
            db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment
            {
                ParticipationId = participant.Id, UnitId = target.Id,
                Kind = "Actual", From = from, AssignedBy = access.ActorId
            });
            if (from == Today)
            {
                var tracked = await db.Participations.SingleAsync(p => p.Id == participant.Id);
                tracked.UnitId = target.Id;
                tracked.Unit = target.Name;
            }
        }
        Audit("Toplu fiilî birim ataması", target.Id.ToString(),
            $"Period={period}; From={from:yyyy-MM-dd}; Count={ids.Count}; ParticipationIds={string.Join(',', ids)}");
        try { await db.SaveChangesAsync(); await tx.CommitAsync(); }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Toplu birim ataması eşzamanlı çakışması: {UnitId}", unitId);
            return Conflict("Öğrenci veya kapasite durumu değişti; önizlemeyi yenileyiniz.");
        }
        TempData["UnitMessage"] = $"{ids.Count} öğrenci {target.Name} birimine tarihli olarak atandı.";
        return RedirectToAction(nameof(Index), new { period });
    }

    private sealed record BulkValidation(UnitHierarchyBulkPreview Page, bool Forbidden);

    private async Task<BulkValidation> ValidateBulk(Guid[] participationIds, Guid unitId,
        string period, DateOnly from)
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
            return new BulkValidation(WithErrors(errors), false);
        var target = await db.Units.AsNoTracking().SingleOrDefaultAsync(u =>
            u.Id == unitId && u.Active && u.Faculty == ProgramRoles.ProgramFaculty);
        if (target == null) return new BulkValidation(WithErrors(["Hedef birim bulunamadı."]), true);
        if (access.Role == ProgramRoles.Secretary)
        {
            if (target.ParentUnitId != null && !target.OutsideFaculty)
                return new BulkValidation(WithErrors(["Fakülte içi alt birimi yalnız Birim Sorumlusu atayabilir."]), true);
        }
        else if (target.ParentUnitId == null ||
            !await IsCurrentUnitManager(target.ParentUnitId.Value, period))
            return new BulkValidation(WithErrors(["Hedef alt birim yetki alanı dışında."]), true);

        var selected = await db.Participations.AsNoTracking().Include(p => p.Student)
            .Where(p => participationIds.Contains(p.Id) &&
                p.Student.Faculty == ProgramRoles.ProgramFaculty).ToListAsync();
        if (selected.Count != participationIds.Length)
            return new BulkValidation(WithErrors(["Seçili öğrenci yetki alanı dışında."]), true);
        var scopedIds = await access.Scope(db.Participations.AsNoTracking(), from)
            .Where(p => participationIds.Contains(p.Id)).Select(p => p.Id).ToListAsync();
        if (scopedIds.Count != selected.Count)
            return new BulkValidation(WithErrors(["Seçili öğrenci yetki alanı dışında."]), true);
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
            if (upcoming.Any(a => a.ParticipationId == participant.Id))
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
                    return new BulkValidation(WithErrors(["Öğrenci başka fiilî birimden taşınamaz."]), true);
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
                    a.Participation.Student.Active && a.Participation.Start <= periodEnd &&
                    (a.Participation.End == null || a.Participation.End >= from))
                .ToListAsync();
            var legacy = await db.Participations.AsNoTracking().Include(p => p.Student).Where(p =>
                p.UnitId != null && relevantUnitIds.Contains(p.UnitId.Value) &&
                p.Student.Faculty == ProgramRoles.ProgramFaculty &&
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
                var arriving = selected.Count(p => p.End == null || p.End >= checkpoint);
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
        return new BulkValidation(new UnitHierarchyBulkPreview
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

    private IActionResult Error(string message, string? period)
    {
        TempData["UnitError"] = message;
        return RedirectToAction(nameof(Index), new { period });
    }

    private void Audit(string action, string record, string detail) => db.Audits.Add(new ProgramAudit
    {
        Actor = access.ActorId.ToString(), Faculty = ProgramRoles.ProgramFaculty,
        RequestId = HttpContext.TraceIdentifier, Action = action,
        Record = record, Detail = detail
    });
}
