using System.Data;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.ComponentModel.DataAnnotations;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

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
        var visibleUnits = db.Units.AsNoTracking().Where(u => u.Faculty == ProgramRoles.ProgramFaculty &&
            u.Name != HostedDemoAccountCatalog.StudentOneDemoUnitName);
        if (access.Role == ProgramRoles.UnitResponsible)
            visibleUnits = visibleUnits.Where(u => db.UnitStaffAssignments.Any(a =>
                a.StaffId == access.ActorId && a.Role == ProgramRoles.UnitResponsible &&
                a.Period == period && a.From <= today && (a.Until == null || a.Until >= today) &&
                (u.Id == a.UnitId || u.ParentUnitId == a.UnitId)));
        var units = await visibleUnits.OrderBy(u => u.ParentUnitId).ThenBy(u => u.Name).ToListAsync();
        var unitIds = units.Select(u => u.Id).ToList();
        var candidateQuery = access.Scope(db.Participations.AsNoTracking()
            .Include(p => p.Student).Where(p => p.Student.StudentNo != HostedDemoAccountCatalog.StudentOneNumber &&
                p.Start <= periodEnd &&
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
            Role = access.Role, CanProvisionAccounts = !HostedDemoAccountCatalog.IsHostedStaff(access.ActorId),
            Period = period, Today = today,
            FilterDepartmentId = departmentId, FilterStatus = status,
            FilterCurrentUnitId = currentUnitId, Units = units,
            Departments = await db.Departments.AsNoTracking()
                .Where(d => d.Faculty == ProgramRoles.ProgramFaculty && d.Active)
                .OrderBy(d => d.Name).ToListAsync(),
            Staff = await accounts.Staff.AsNoTracking()
                .Where(s => s.IsActive && s.Faculty == ProgramRoles.ProgramFaculty &&
                    (s.Role == ProgramRoles.UnitResponsible || s.Role == ProgramRoles.ResponsibleStaff))
                .OrderBy(s => s.FullName)
                .Select(s => new UnitHierarchyStaffOption(s.Id, s.FullName, s.Role, s.Username)).ToListAsync(),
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
        string? personnelNumber, string? period, Guid? departmentId = null)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (HostedDemoAccountCatalog.IsHostedStaff(access.ActorId)) return StatusCode(403);
        if (!AccountProvisioningPolicy.CanCreateStaff(access.Role, role)) return StatusCode(403);
        var academic = role == ProgramRoles.AcademicStaff;
        var department = academic && departmentId.HasValue
            ? await db.Departments.AsNoTracking().SingleOrDefaultAsync(d => d.Id == departmentId &&
                d.Faculty == ProgramRoles.ProgramFaculty && d.Active)
            : null;
        IActionResult ProvisionError(string message)
        {
            if (!academic) return Error(message, period);
            TempData["AcademicError"] = message;
            return RedirectToAction(nameof(AcademicController.Manage), "Academic", new { departmentId = department?.Id });
        }
        if (academic && (department is null || !ModelState.IsValid))
            return ProvisionError("Öğretim elemanı için aktif bir bölüm seçin.");

        var username = AccountConventions.NormalizeStaffUsername(email);
        fullName = fullName?.Trim() ?? "";
        personnelNumber = string.IsNullOrWhiteSpace(personnelNumber) ? null : personnelNumber.Trim();
        if (username == null)
            return ProvisionError("Kurumsal kullanıcı adını veya @selcuk.edu.tr uzantılı e-posta adresini giriniz.");
        if (fullName.Length is < 2 or > 200 || fullName.Any(char.IsControl))
            return ProvisionError("Ad soyad 2–200 karakter olmalıdır.");
        if (personnelNumber?.Length > 30)
            return ProvisionError("Sicil numarası en fazla 30 karakter olabilir.");
        if (await accounts.Staff.AnyAsync(s => s.Username == username))
            return ProvisionError("Bu kurumsal hesap zaten kayıtlı.");
        if (personnelNumber != null && await accounts.Staff.AnyAsync(s => s.PersonnelNumber == personnelNumber))
            return ProvisionError("Bu sicil numarası başka bir personelde kayıtlı.");
        var password = role == ProgramRoles.TechnicalAdmin
            ? AccountConventions.NewTechnicalAdminPassword()
            : new string(Enumerable.Range(0, 6)
                .Select(_ => (char)('a' + RandomNumberGenerator.GetInt32(26))).ToArray());
        var salt = RandomNumberGenerator.GetBytes(16);
        var staff = new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = username, FullName = fullName,
            Role = role, Faculty = ProgramRoles.ProgramFaculty, Department = department?.Name ?? "",
            Title = role switch
            {
                ProgramRoles.TechnicalAdmin => "Teknik yönetici",
                ProgramRoles.Secretary => "Fakülte sekreteri",
                ProgramRoles.UnitResponsible => "Birim sorumlusu",
                ProgramRoles.AcademicStaff => "Öğretim elemanı",
                _ => "Sorumlu personel"
            },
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
                INSERT INTO ProgramIslemKayitlari ([Zaman], [IslemiYapan], [Islem], [Kayit], [Ayrinti], [Fakulte], [TalepId])
                VALUES ({clock.GetUtcNow().UtcDateTime}, {access.ActorId.ToString()}, {"Personel oluşturuldu"},
                    {staff.Id.ToString()}, {$"{staff.Username}; {role}"}, {ProgramRoles.ProgramFaculty},
                    {HttpContext.TraceIdentifier});
                """);
            await tx.CommitAsync();
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Personel hesabı eşsiz alan çakışması");
            return ProvisionError("E-posta veya sicil numarası zaten kayıtlı.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Personel hesabı ve audit kaydı birlikte oluşturulamadı");
            return ProvisionError("Personel hesabı oluşturulamadı. İşlem geri alındı.");
        }
        TempData[academic ? "AcademicCredential" : "UnitCredential"] =
            $"{staff.Username} · İlk giriş parolası: {password}";
        TempData["NewStaffQuickLoginUsername"] = staff.Username;
        TempData["NewStaffQuickLoginLabel"] = staff.FullName;
        if (academic)
            return RedirectToAction(nameof(AcademicController.Manage), "Academic", new { departmentId });
        return RedirectToAction(nameof(Index), new { period });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateStudentAccount(Guid participationId, string? period)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (HostedDemoAccountCatalog.IsHostedStaff(access.ActorId)) return StatusCode(403);
        if (access.Role != ProgramRoles.Secretary) return StatusCode(403);
        var participant = await access.Scope(db.Participations.AsNoTracking().Include(p => p.Student))
            .SingleOrDefaultAsync(p => p.Id == participationId);
        if (participant is null || participant.Student.Faculty != ProgramRoles.ProgramFaculty)
            return StatusCode(403);
        var person = participant.Student;
        if (PilotCohortProvisioningService.IsPilotLogin(person.StudentNo))
            return Error("Geçici pilot numarası için standart öğrenci hesabı oluşturulamaz.", period);
        var member = await db.LegacyMembers.AsNoTracking().SingleOrDefaultAsync(m =>
            m.TcNo == person.TcNo && m.StudentNo == person.StudentNo);
        if (member is null || !AccountProvisioningPolicy.MatchesStudentRecord(person, member))
            return Error("Öğrencinin doğrulanmış kayıt bilgileri bulunamadı veya profille uyuşmuyor.", period);
        if (!person.Active || participant.End is not null && participant.End < Today)
            return Error("Pasif katılım için yeni giriş hesabı açılamaz.", period);
        var email = person.Email.Trim().ToLowerInvariant();
        if (!AccountConventions.TryParseStudentNumber(person.StudentNo, out _) ||
            !Regex.IsMatch(person.TcNo, @"^[1-9][0-9]{10}$") ||
            !new EmailAddressAttribute().IsValid(email) ||
            !email.EndsWith("@ogr.selcuk.edu.tr", StringComparison.Ordinal))
            return Error("Öğrenci numarası, kimlik veya okul e-postası geçersiz.", period);
        if (await db.AccountLinks.AnyAsync(l => l.ProgramStudentId == person.Id || l.MemberId == member.Id) ||
            await accounts.Students.AnyAsync(s => s.TcNo == person.TcNo ||
                s.StudentNo == person.StudentNo || s.StudentEmail == email))
            return Error("Bu öğrencinin giriş hesabı veya hesap bağlantısı zaten var.", period);

        var password = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var account = new SqlStudentEntity
        {
            Id = Guid.NewGuid(), StudentNo = person.StudentNo, TcNo = person.TcNo,
            StudentEmail = email, FirstName = member.FirstName, LastName = member.LastName,
            Faculty = person.Faculty, Department = person.Department,
            Phone = person.Phone, Password = StudentPassword.Hash(password),
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };
        await using var tx = await accounts.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            // The program profile and legacy member already exist; creating an account
            // only attaches login credentials and never starts a participation.
            accounts.Students.Add(account);
            accounts.AccountLinks.Add(new StudentAccountLink
            {
                AccountId = account.Id, ProgramStudentId = person.Id, MemberId = member.Id
            });
            await accounts.SaveChangesAsync();

            // Share the same SQL transaction for the audit so a failed audit cannot
            // leave an active account with an undisclosed one-time password.
            var auditOptions = new DbContextOptionsBuilder<ProgramDbContext>()
                .UseSqlServer(accounts.Database.GetDbConnection()).Options;
            await using var auditDb = new ProgramDbContext(auditOptions);
            await auditDb.Database.UseTransactionAsync(tx.GetDbTransaction());
            auditDb.Audits.Add(new ProgramAudit
            {
                At = clock.GetUtcNow().UtcDateTime, Actor = access.ActorId.ToString(),
                Faculty = ProgramRoles.ProgramFaculty, RequestId = HttpContext.TraceIdentifier,
                Action = "Öğrenci giriş hesabı oluşturuldu", Record = person.Id.ToString(),
                Detail = $"HesapId={account.Id}; OgrenciNo={person.StudentNo}"
            });
            await auditDb.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Öğrenci hesabı veya bağlantısı çakıştı: {ProgramStudentId}", person.Id);
            return Error("Öğrenci hesabı zaten var veya kayıt bilgileri çakışıyor.", period);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Öğrenci hesabı ve işlem izi birlikte kaydedilemedi: {ProgramStudentId}", person.Id);
            return Error("Öğrenci hesabı oluşturulamadı; işlem geri alındı.", period);
        }
        TempData["UnitCredential"] = $"Öğrenci {person.StudentNo} · İlk giriş parolası: {password}";
        return RedirectToAction(nameof(Index), new { period });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> CreateUpperUnitSimple(string name, Guid responsibleStaffId, string period)
    {
        if (!ValidPeriod(period))
            return Task.FromResult<IActionResult>(Error("Geçersiz dönem.", period));

        var periodStart = new DateOnly(int.Parse(period[..4]), 9, 1);
        var periodEnd = new DateOnly(int.Parse(period[5..]), 8, 31);
        var effectiveDate = Today < periodStart ? periodStart : Today > periodEnd ? periodEnd : Today;
        var code = "BIRIM-" + Guid.NewGuid().ToString("N")[..20].ToUpperInvariant();
        return CreateUpperUnit(name, code, "Teknoloji Fakültesi", false,
            null, responsibleStaffId, period, effectiveDate, null);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUpperUnit(string name, string code, string locationDescription,
        bool outsideFaculty, Guid? academicDepartmentId, Guid responsibleStaffId,
        string period, DateOnly from, DateOnly? until)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        try
        {
            await new ProgramUnitCreateService(db, accounts, access, clock)
                .CreateUpperAsync(name, code, locationDescription, outsideFaculty,
                    academicDepartmentId, responsibleStaffId, period, from, until,
                    HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            TempData["UnitMessage"] = "Üst birim ve dönem sorumlusu kaydedildi.";
            return RedirectToAction(nameof(Index), new { period });
        }
        catch (ProgramUnitCreateFailure error)
        {
            return error.StatusCode is 403 or 404
                ? StatusCode(error.StatusCode)
                : Error(error.Message, period);
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateChildUnit(Guid parentUnitId, string name, string code,
        string locationDescription, string period)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        try
        {
            await new ProgramUnitCreateService(db, accounts, access, clock)
                .CreateChildAsync(parentUnitId, name, code, locationDescription,
                    period, HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            TempData["UnitMessage"] = "Alt birim oluşturuldu.";
            return RedirectToAction(nameof(Index), new { period });
        }
        catch (ProgramUnitCreateFailure error)
        {
            return error.StatusCode switch
            {
                403 => StatusCode(403),
                404 => NotFound(),
                _ => Error(error.Message, period)
            };
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateChildUnitWithStaff(Guid parentUnitId, string? name,
        string? staffFullName, string? personnelNumber, string? period, Guid? responsibleStaffId = null)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        try
        {
            await new ProgramUnitCreateService(db, accounts, access, clock)
                .CreateChildWithStaffAsync(parentUnitId, name, staffFullName, personnelNumber,
                    period, HttpContext.TraceIdentifier, HttpContext.RequestAborted, responsibleStaffId);
            TempData["UnitMessage"] = "Alt birim oluşturuldu ve Sorumlu Personel atandı.";
            return RedirectToAction(nameof(Index), new { period });
        }
        catch (ProgramUnitCreateFailure error)
        {
            return error.StatusCode is 403 or 404
                ? StatusCode(error.StatusCode)
                : Error(error.Message, period);
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeUpperUnitResponsible(Guid unitId, Guid staffId, string period,
        Guid currentAssignmentId)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        try
        {
            await new ProgramUnitStaffAssignmentService(db, accounts, access, clock)
                .ChangeUpperResponsibleAsync(unitId, staffId, period, currentAssignmentId,
                    HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            TempData["UnitMessage"] = "Üst birim sorumlusu değiştirildi.";
            return RedirectToAction(nameof(Index), new { period });
        }
        catch (ProgramUnitStaffAssignmentFailure error)
        {
            return error.StatusCode is 403 or 404
                ? StatusCode(error.StatusCode)
                : Error(error.Message, period);
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetChildUnitResponsible(Guid unitId, Guid staffId, string period,
        Guid? currentAssignmentId = null)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        try
        {
            await new ProgramUnitStaffAssignmentService(db, accounts, access, clock)
                .SetChildResponsibleAsync(unitId, staffId, period, currentAssignmentId,
                    HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            TempData["UnitMessage"] = currentAssignmentId.HasValue
                ? "Alt birim personeli değiştirildi." : "Alt birim personeli atandı.";
            return RedirectToAction(nameof(Index), new { period });
        }
        catch (ProgramUnitStaffAssignmentFailure error)
        {
            return error.StatusCode is 403 or 404
                ? StatusCode(error.StatusCode) : Error(error.Message, period);
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignUnitStaff(Guid unitId, Guid staffId, string period,
        DateOnly from, DateOnly? until)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        try
        {
            await new ProgramUnitStaffAssignmentService(db, accounts, access, clock)
                .AssignAsync(unitId, staffId, period, from, until,
                    HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            TempData["UnitMessage"] = "Tarihli personel ataması kaydedildi.";
            return RedirectToAction(nameof(Index), new { period });
        }
        catch (ProgramUnitStaffAssignmentFailure error)
        {
            return error.StatusCode switch
            {
                403 => StatusCode(403),
                404 => NotFound(),
                _ => Error(error.Message, period)
            };
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignStudent(Guid participationId, Guid unitId, string period, DateOnly from)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        try
        {
            await new ProgramStudentUnitAssignmentService(db, access, clock)
                .AssignAsync(participationId, unitId, period, from,
                    HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            TempData["UnitMessage"] = "Öğrencinin fiilî birim ataması kaydedildi.";
            return RedirectToAction(nameof(Index), new { period });
        }
        catch (ProgramStudentUnitAssignmentFailure error)
        {
            return error.StatusCode switch
            {
                403 => StatusCode(403),
                404 => NotFound(),
                _ => Error(error.Message, period)
            };
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignStudentStaff(Guid participationId, Guid staffId,
        string period, DateOnly from)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (!access.CanManageChildUnits) return StatusCode(403);
        if (!ValidDates(period, from, null) || from < Today)
            return Error("Atama tarihi bugün veya sonraki bir tarih olmalıdır.", period);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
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
        var unitStaff = await db.UnitStaffAssignments.Where(a => a.StaffId == staffId &&
            a.UnitId == unitId && a.Role == ProgramRoles.ResponsibleStaff &&
            a.Period == period && a.From <= from && (a.Until == null || a.Until >= from))
            .OrderByDescending(a => a.Until == null).ThenByDescending(a => a.Until).FirstOrDefaultAsync();
        if (unitStaff is null)
            return Error("Sorumlu Personel öğrencinin fiilî biriminde görevli değil.", period);
        var overlaps = await db.StudentStaffAssignments.Where(a => a.ParticipationId == participationId &&
            (a.Until == null || a.Until >= from)).ToListAsync();
        if (overlaps.Any(a => a.From > from))
            return Error("Çakışan bireysel personel ataması var.", period);
        foreach (var old in overlaps)
        {
            if (old.From == from) db.StudentStaffAssignments.Remove(old);
            else old.Until = from.AddDays(-1);
        }
        db.StudentStaffAssignments.Add(new ProgramStudentStaffAssignment
        {
            ParticipationId = participationId, StaffId = staffId,
            From = from, Until = unitStaff.Until, AssignedBy = access.ActorId
        });
        Audit("Öğrenci sorumlu personeli atandı", participationId.ToString(),
            $"{staffId}; {from:yyyy-MM-dd}");
        try { await db.SaveChangesAsync(); await tx.CommitAsync(); }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Bireysel personel ataması eşzamanlı çakıştı: {ParticipationId}", participationId);
            return Error("Öğrenci veya personel ataması değişti. Sayfayı yenileyiniz.", period);
        }
        TempData["UnitMessage"] = "Bireysel sorumlu personel ataması kaydedildi.";
        return RedirectToAction(nameof(Index), new { period });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> PreviewBulk(Guid[] participationIds, Guid unitId,
        string period, DateOnly from)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (access.Role is not (ProgramRoles.Secretary or ProgramRoles.UnitResponsible)) return StatusCode(403);
        var result = await new ProgramStudentUnitAssignmentService(db, access, clock)
            .PreviewBulkAsync(participationIds, unitId, period, from, HttpContext.RequestAborted);
        if (result.Forbidden) return StatusCode(403);
        return View("BulkPreview", result.Page);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignBulk(Guid[] participationIds, Guid unitId,
        string period, DateOnly from)
    {
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (access.Role is not (ProgramRoles.Secretary or ProgramRoles.UnitResponsible)) return StatusCode(403);
        try
        {
            var result = await new ProgramStudentUnitAssignmentService(db, access, clock)
                .AssignBulkAsync(participationIds, unitId, period, from,
                    HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            TempData["UnitMessage"] = $"{result.Count} öğrenci {result.UnitName} birimine tarihli olarak atandı.";
            return RedirectToAction(nameof(Index), new { period });
        }
        catch (ProgramStudentUnitAssignmentFailure error)
        {
            return error.StatusCode switch
            {
                403 => StatusCode(403),
                404 => NotFound(),
                _ => Conflict(error.Message)
            };
        }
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
