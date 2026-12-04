using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using System.Security.Cryptography;
using System.Text.Json;

internal static class UnitHierarchyTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("FAIL: " + name);
            Console.WriteLine("PASS: " + name);
            checks++;
        }
        var instant = new DateTimeOffset(2026, 11, 22, 9, 0, 0, TimeSpan.Zero);
        var clock = new FrozenClock(instant);
        var today = ProgramRules.Today(instant);
        await using var programConnection = new SqliteConnection("Data Source=:memory:");
        await programConnection.OpenAsync();
        await using var accountConnection = new SqliteConnection("Data Source=:memory:");
        await accountConnection.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlite(programConnection).Options);
        await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(accountConnection).Options);
        await db.Database.EnsureCreatedAsync();
        await accounts.Database.EnsureCreatedAsync();

        SqlStaffEntity Staff(string name, string role, string faculty = ProgramRoles.ProgramFaculty) => new()
        {
            Id = Guid.NewGuid(), Username = name + "_test@selcuk.edu.tr", FullName = name,
            Role = role, Faculty = faculty,
            PasswordSalt = Convert.ToBase64String(new byte[16]),
            PasswordHash = Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(
                "abcdef", new byte[16], 100_000, HashAlgorithmName.SHA256, 32)), IsActive = true
        };
        var secretary = Staff("secretary", ProgramRoles.Secretary);
        var managerA = Staff("managera", ProgramRoles.UnitResponsible);
        var managerB = Staff("managerb", ProgramRoles.UnitResponsible);
        var workerA = Staff("workera", ProgramRoles.ResponsibleStaff);
        var workerB = Staff("workerb", ProgramRoles.ResponsibleStaff);
        var oldHead = Staff("oldhead", "HEAD");
        var oldDean = Staff("olddean", "FACULTY");
        var foreignSecretary = Staff("foreign", ProgramRoles.Secretary, "Edebiyat Fakültesi");
        var numberedAdmin = Staff("numberedadmin", ProgramRoles.TechnicalAdmin);
        numberedAdmin.Username = "233301066";
        var numberedAdminPassword = AccountConventions.NewTechnicalAdminPassword();
        numberedAdmin.PasswordHash = Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(
            numberedAdminPassword, new byte[16], 100_000, HashAlgorithmName.SHA256, 32));
        var numberedWorker = Staff("numberedworker", ProgramRoles.ResponsibleStaff);
        numberedWorker.Username = "233301067";
        numberedWorker.PasswordHash = numberedAdmin.PasswordHash;
        var sameNumberStudent = new SqlStudentEntity
        {
            StudentNo = "233301066", StudentEmail = "233301066@ogr.selcuk.edu.tr",
            Password = "123456", FirstName = "Sentetik", LastName = "Öğrenci",
            TcNo = "10000000146", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Bilgisayar Mühendisliği", Phone = "05000000000"
        };
        accounts.Staff.AddRange(secretary, managerA, managerB, workerA, workerB, oldHead, oldDean, foreignSecretary,
            numberedAdmin, numberedWorker);
        accounts.Students.Add(sameNumberStudent);
        await accounts.SaveChangesAsync();

        var upperA = new ProgramWorkUnit { Name = "Teknoloji Birimi A", Code = "A", Faculty = ProgramRoles.ProgramFaculty, Capacity = 2 };
        var childA = new ProgramWorkUnit { Name = "Teknoloji Alt A", Code = "A-1", Faculty = ProgramRoles.ProgramFaculty, ParentUnitId = upperA.Id };
        var upperB = new ProgramWorkUnit { Name = "Teknoloji Birimi B", Code = "B", Faculty = ProgramRoles.ProgramFaculty };
        var childB = new ProgramWorkUnit { Name = "Teknoloji Alt B", Code = "B-1", Faculty = ProgramRoles.ProgramFaculty, ParentUnitId = upperB.Id };
        db.Units.AddRange(upperA, childA, upperB, childB);
        ProgramStudent Student(string name, string faculty) => new()
        {
            Id = Guid.NewGuid(), Name = name, TcNo = Guid.NewGuid().ToString("N")[..11],
            StudentNo = "260101001", Faculty = faculty, Department = "Bilgisayar Mühendisliği",
            Email = name + "@ogr.selcuk.edu.tr", Phone = "05000000000",
            Iban = "TR000000000000000000000000"
        };
        var studentA = Student("StudentA", ProgramRoles.ProgramFaculty);
        var studentB = Student("StudentB", ProgramRoles.ProgramFaculty);
        var studentC = Student("StudentC", ProgramRoles.ProgramFaculty);
        var foreign = Student("ForeignStudent", "Edebiyat Fakültesi");
        studentB.StudentNo = "260101002";
        studentC.StudentNo = "260101004";
        foreign.StudentNo = "260101003";
        db.Students.AddRange(studentA, studentB, studentC, foreign);
        var participationA = new Participation { StudentId = studentA.Id, Start = new(2026, 10, 1), UnitId = childA.Id, Unit = childA.Name };
        var participationB = new Participation { StudentId = studentB.Id, Start = new(2026, 10, 1), UnitId = childB.Id, Unit = childB.Name };
        var participationC = new Participation { StudentId = studentC.Id, Start = new(2026, 10, 1), UnitId = childB.Id, Unit = childB.Name };
        var foreignParticipation = new Participation { StudentId = foreign.Id, Start = new(2026, 10, 1), UnitId = childA.Id, Unit = childA.Name };
        db.Participations.AddRange(participationA, participationB, participationC, foreignParticipation);
        db.UnitStaffAssignments.AddRange(
            new ProgramUnitStaffAssignment { UnitId = upperA.Id, StaffId = managerA.Id, Role = ProgramRoles.UnitResponsible, Period = "2026-2027", From = new(2026, 10, 1) },
            new ProgramUnitStaffAssignment { UnitId = upperB.Id, StaffId = managerB.Id, Role = ProgramRoles.UnitResponsible, Period = "2026-2027", From = new(2026, 10, 1) },
            new ProgramUnitStaffAssignment { UnitId = childA.Id, StaffId = workerA.Id, Role = ProgramRoles.ResponsibleStaff, Period = "2026-2027", From = new(2026, 10, 1), Until = new(2026, 11, 30) });
        db.StudentUnitAssignments.AddRange(
            new ProgramStudentUnitAssignment { ParticipationId = participationA.Id, UnitId = childA.Id, Kind = "Actual", From = new(2026, 10, 1) },
            new ProgramStudentUnitAssignment { ParticipationId = participationB.Id, UnitId = childB.Id, Kind = "Actual", From = new(2026, 10, 1) },
            new ProgramStudentUnitAssignment { ParticipationId = participationC.Id, UnitId = childB.Id, Kind = "Actual", From = new(2026, 10, 1) },
            new ProgramStudentUnitAssignment { ParticipationId = foreignParticipation.Id, UnitId = childA.Id, Kind = "Actual", From = new(2026, 10, 1) });
        await db.SaveChangesAsync();

        MemorySession Session(Guid id)
        {
            var s = new MemorySession();
            s.SetString(LoginController.AdminSessionKey, "true");
            s.SetString("StaffId", id.ToString());
            return s;
        }
        async Task<ProgramAccess> Access(Guid id)
        {
            var a = new ProgramAccess(accounts, db, clock);
            Check(await a.Load(Session(id)), "Rol oturumu açıldı: " + id);
            return a;
        }
        var secretaryAccess = await Access(secretary.Id);
        Check(secretaryAccess.Manager && !secretaryAccess.CanReviewLeave, "Sekreter kapsam ve doğrudan izin kuralı");
        Check(await secretaryAccess.Scope(db.Participations).CountAsync() == 3,
            "Sekreter yalnız Teknoloji Fakültesi öğrencilerini görür");
        var managerAccess = await Access(managerA.Id);
        var managerVisible = await managerAccess.Scope(db.Participations, today).Select(p => p.Id).ToListAsync();
        Check(managerVisible.SequenceEqual([participationA.Id]), "Birim Sorumlusu başka birim ve fakülteyi göremez");
        var workerAccess = await Access(workerA.Id);
        Check(await workerAccess.Scope(db.Participations, today).Select(p => p.Id).SingleAsync() == participationA.Id,
            "Sorumlu Personel yalnız atandığı öğrenciyi görür");
        Check(!await workerAccess.Scope(db.Participations, new DateOnly(2026, 12, 1)).AnyAsync(),
            "Personel ataması bitince kapsam kapanır");
        Check(!await new ProgramAccess(accounts, db, clock).Load(Session(oldHead.Id)) &&
            !await new ProgramAccess(accounts, db, clock).Load(Session(oldDean.Id)) &&
            !await new ProgramAccess(accounts, db, clock).Load(Session(foreignSecretary.Id)),
            "Eski ve fakülte dışı roller programa giremez");
        var staffService = new StaffService(accounts, NullLogger<StaffService>.Instance);
        Check(await staffService.AuthenticateAsync(secretary.Username, "abcdef") != null &&
            await staffService.AuthenticateAsync(oldHead.Username, "abcdef") == null &&
            await staffService.AuthenticateAsync(foreignSecretary.Username, "abcdef") == null,
            "Yerel giriş yalnız güncel ve Teknoloji Fakültesi personel rolünü kabul eder");
        Check((await staffService.AuthenticateAsync("233301066", numberedAdminPassword))?.Id == numberedAdmin.Id &&
            await staffService.AuthenticateAsync("233301066", "123456") == null &&
            await staffService.AuthenticateAsync("233301066", "abcdef") == null &&
            await staffService.AuthenticateAsync("233301067", numberedAdminPassword) == null,
            "Numaralı teknik yönetici yalnız kendi güçlü parolasıyla personel girişine erişir");
        Check((await accounts.Students.SingleAsync(s => s.StudentNo == "233301066")).Id == sameNumberStudent.Id &&
            (await accounts.Staff.SingleAsync(s => s.Username == "233301066")).Id == numberedAdmin.Id,
            "Aynı numaralı öğrenci ve teknik yönetici ayrı kimlik kayıtlarında kalır");
        var numberedAccess = await Access(numberedAdmin.Id);
        Check(numberedAccess.Role == ProgramRoles.TechnicalAdmin && numberedAccess.Manager &&
            !await new ProgramAccess(accounts, db, clock).Load(Session(numberedWorker.Id)),
            "Numaralı personel hesabı yalnız teknik yönetici rolündeyse yönetim kapsamı açar");
        var accountingHttp = new DefaultHttpContext { Session = Session(secretary.Id) };
        accountingHttp.Request.Method = HttpMethods.Get;
        var accountingRoute = new RouteData();
        accountingRoute.Values["controller"] = "ProgramAccounting";
        var accountingAction = new ActionContext(accountingHttp, accountingRoute, new ActionDescriptor());
        var accountingFilters = new List<IFilterMetadata>();
        var accountingContext = new ActionExecutingContext(accountingAction, accountingFilters,
            new Dictionary<string, object?>(), new object());
        var auditCountBeforeGet = await db.Audits.CountAsync();
        var accountingNextCalled = false;
        await new LegacyRoleFilter(accounts, db).OnActionExecutionAsync(accountingContext, () =>
        {
            accountingNextCalled = true;
            return Task.FromResult(new ActionExecutedContext(accountingAction, accountingFilters, new object()));
        });
        Check(accountingNextCalled && accountingContext.Result == null &&
            await db.Audits.CountAsync() == auditCountBeforeGet,
            "Sekreter muhasebe GET yoluna erişir; okuma audit yazmaz");

        UnitHierarchyController Controller(ProgramAccess a, Guid id)
        {
            var context = new DefaultHttpContext { Session = Session(id) };
            var c = new UnitHierarchyController(db, accounts, a, clock,
                NullLogger<UnitHierarchyController>.Instance)
            { ControllerContext = new ControllerContext { HttpContext = context } };
            c.TempData = new TempDataDictionary(context, new MemoryTempData());
            return c;
        }
        var managerController = Controller(managerAccess, managerA.Id);
        Check(await managerController.CreateChildUnit(upperB.Id, "Yetkisiz", "X-1", "Adres", "2026-2027") is StatusCodeResult { StatusCode: 403 },
            "Birim Sorumlusu başka üst birimde alt birim açamaz");
        Check(await managerController.AssignStudent(participationB.Id, childB.Id, "2026-2027", today) is StatusCodeResult { StatusCode: 403 },
            "Birim Sorumlusu başka birimin öğrencisini atayamaz");
        Check(await managerController.CreateChildUnit(upperA.Id, "Yeni Alt Birim", "A-2", "Fakülte 2. kat", "2026-2027")
            is RedirectToActionResult, "Birim Sorumlusu kendi üst biriminde alt birim açar");
        var newChild = await db.Units.SingleAsync(u => u.Code == "A-2");
        Check(await managerController.AssignUnitStaff(newChild.Id, workerA.Id, "2026-2027", today, null)
            is RedirectToActionResult && await db.UnitStaffAssignments.AnyAsync(a => a.UnitId == newChild.Id && a.StaffId == workerA.Id),
            "Birim Sorumlusu alt birime personel atar");
        Check(await managerController.AssignStudent(participationA.Id, newChild.Id, "2026-2027", today)
            is RedirectToActionResult && await db.StudentUnitAssignments.AnyAsync(a =>
                a.ParticipationId == participationA.Id && a.UnitId == newChild.Id && a.From == today),
            "Birim Sorumlusu kendi kapsamındaki öğrenciyi alt birime atar");
        Check(await db.StudentUnitAssignments.AnyAsync(a => a.ParticipationId == participationA.Id &&
            a.UnitId == childA.Id && a.Until == today.AddDays(-1)),
            "Önceki fiilî birim atamasının bitiş tarihi korunur");
        Check(await managerController.AssignStudentStaff(participationA.Id, workerA.Id, "2026-2027", today)
            is RedirectToActionResult && await db.StudentStaffAssignments.AnyAsync(a =>
                a.ParticipationId == participationA.Id && a.StaffId == workerA.Id),
            "Öğrencinin bireysel Sorumlu Personeli yalnız kendi fiilî biriminden seçilir");
        Check(await managerController.AssignStudent(participationB.Id, newChild.Id, "2026-2027", today)
            is StatusCodeResult { StatusCode: 403 }, "Başka birimin öğrencisi kendi alt birimine çekilemez");
        Check(await managerController.PreviewBulk([participationB.Id, participationC.Id], newChild.Id,
            "2026-2027", today) is StatusCodeResult { StatusCode: 403 },
            "Çoklu önizleme başka birimin öğrencisini açığa çıkarmaz");
        var secretaryController = Controller(secretaryAccess, secretary.Id);
        upperA.Capacity = 1;
        await db.SaveChangesAsync();
        var beforeSingle = await db.StudentUnitAssignments.CountAsync();
        Check(await secretaryController.AssignStudent(participationB.Id, upperA.Id, "2026-2027", today)
            is RedirectToActionResult &&
            secretaryController.TempData["UnitError"]?.ToString()?.Contains("kapasite") == true &&
            await db.StudentUnitAssignments.CountAsync() == beforeSingle,
            "Tekli atama da kapasiteyi aşınca kayıt yazmaz");
        upperA.Capacity = 2;
        await db.SaveChangesAsync();
        var selected = new[] { participationB.Id, participationC.Id };
        var beforeBulk = await db.StudentUnitAssignments.CountAsync();
        var preview = await secretaryController.PreviewBulk(selected, upperA.Id, "2026-2027", today);
        Check(preview is ViewResult view &&
            view.Model is UnitHierarchyBulkPreview { Participants.Count: 2, Errors.Count: > 0, ProjectedOccupancy: 3 } &&
            await db.StudentUnitAssignments.CountAsync() == beforeBulk,
            "Kapasite aşıldığında önizleme yalnız okunur ve iki öğrenciyi doğrular");
        Check(await secretaryController.AssignBulk(selected, upperA.Id, "2026-2027", today)
            is ConflictObjectResult && await db.StudentUnitAssignments.CountAsync() == beforeBulk,
            "Kapasite hatasında toplu atama hiçbir öğrenciye yazılmaz");
        upperA.Capacity = 3;
        await db.SaveChangesAsync();
        Check(await secretaryController.AssignBulk(selected, upperA.Id, "2026-2027", today)
            is RedirectToActionResult &&
            await db.StudentUnitAssignments.CountAsync(a => a.UnitId == upperA.Id &&
                selected.Contains(a.ParticipationId) && a.From == today) == 2,
            "Kapasite uygunsa iki öğrenci tek işlemde atanır");
        Check(await db.StudentUnitAssignments.CountAsync(a => a.UnitId == childB.Id &&
            selected.Contains(a.ParticipationId) && a.Until == today.AddDays(-1)) == 2,
            "Çoklu atama önceki iki fiilî birim tarihçesini kapatır");
        var oldPlan = new MonthlyPlan
        {
            ParticipationId = participationB.Id, Year = 2026, Month = 10,
            State = "Onaylandı", ProfileSnapshot = "{}",
            Days = [new PlannedDay { Date = new(2026, 10, 20), Slot = "Tam", Hours = 7.5m }]
        };
        var newPlan = new MonthlyPlan
        {
            ParticipationId = participationB.Id, Year = 2026, Month = 11,
            State = "Onaylandı", ProfileSnapshot = "{}",
            Days = [new PlannedDay { Date = today, Slot = "Tam", Hours = 7.5m }]
        };
        var beforeTransfer = today.AddDays(-2);
        var mixedPlan = new MonthlyPlan
        {
            ParticipationId = participationC.Id, Year = 2026, Month = 11,
            State = "Onaylandı", ProfileSnapshot = "{}",
            Days =
            [
                new PlannedDay { Date = beforeTransfer, Slot = "Tam", Hours = 7.5m },
                new PlannedDay { Date = today, Slot = "Tam", Hours = 7.5m }
            ]
        };
        db.Plans.AddRange(oldPlan, newPlan, mixedPlan);
        db.AcademicEvents.AddRange(
            new AcademicEvent { ParticipationId = participationC.Id, Date = beforeTransfer,
                Kind = "Class", Title = "Eski birim dersi", StartTime = new(17, 30), EndTime = new(18, 30) },
            new AcademicEvent { ParticipationId = participationC.Id, Date = today,
                Kind = "Class", Title = "Yeni birim dersi", StartTime = new(17, 30), EndTime = new(18, 30) });
        db.Attendance.AddRange(
            new ProgramAttendance { PlannedDayId = mixedPlan.Days[0].Id, State = "Legacy",
                At = new DateTimeOffset(2026, 11, 20, 8, 30, 0, TimeSpan.FromHours(3)), Hours = 7.5m },
            new ProgramAttendance { PlannedDayId = mixedPlan.Days[1].Id, State = "Legacy",
                At = new DateTimeOffset(2026, 11, 22, 8, 30, 0, TimeSpan.FromHours(3)), Hours = 7.5m });
        await db.SaveChangesAsync();
        var previousManagerAccess = await Access(managerB.Id);
        ProgramController ReportController(ProgramAccess a, Guid id)
        {
            var context = new DefaultHttpContext { Session = Session(id) };
            var c = new ProgramController(db, accounts, a, clock)
            { ControllerContext = new ControllerContext { HttpContext = context } };
            c.TempData = new TempDataDictionary(context, new MemoryTempData());
            return c;
        }
        var previousReports = ReportController(previousManagerAccess, managerB.Id);
        var currentReports = ReportController(managerAccess, managerA.Id);
        Check(await previousReports.PrintDocument(participationB.Id, 2026, 10, "plan") is ViewResult &&
            await previousReports.PrintDocument(participationB.Id, 2026, 11, "plan") is StatusCodeResult { StatusCode: 403 } &&
            await currentReports.PrintDocument(participationB.Id, 2026, 10, "plan") is StatusCodeResult { StatusCode: 403 } &&
            await currentReports.PrintDocument(participationB.Id, 2026, 11, "plan") is ViewResult,
            "Birim değişiminden önceki ve sonraki belge çıktıları tarihsel yetkiyi uygular");
        var oldReport = await previousReports.Report(2026, 10, null, null, null, null) as ViewResult;
        var oldReportCount = (oldReport?.Model as List<string[]>)?.Count;
        var deniedReport = await previousReports.Report(2026, 11, null, null, null, null) as ViewResult;
        var deniedReportCount = (deniedReport?.Model as List<string[]>)?.Count;
        var currentReport = await currentReports.Report(2026, 11, null, null, null, null) as ViewResult;
        Check(oldReportCount == 1 && deniedReportCount == 0 &&
            currentReport?.Model is List<string[]> { Count: 1 },
            "Rapor satırı birim değişim tarihine göre görünür ve diğer birime sızmaz");
        var previousIndex = (ViewResult)await previousReports.Index(2026, 11, studentC.Id,
            null, null, null, null, null, null, null, null);
        var previousDashboard = (ProgramDashboard)previousIndex.Model!;
        var previousDates = previousDashboard.Plans.Single(p => p.Id == mixedPlan.Id)
            .Days.Select(d => d.Date).ToArray();
        var previousClassDates = previousDashboard.AcademicEvents.Select(e => e.Date).ToArray();
        var previousAttendanceDates = previousDashboard.Attendance
            .Select(a => a.PlannedDay.Date).ToArray();
        var currentIndex = (ViewResult)await currentReports.Index(2026, 11, studentC.Id,
            null, null, null, null, null, null, null, null);
        var currentDashboard = (ProgramDashboard)currentIndex.Model!;
        Check(previousDates.SequenceEqual([beforeTransfer]) &&
            previousClassDates.SequenceEqual([beforeTransfer]) &&
            previousAttendanceDates.SequenceEqual([beforeTransfer]) &&
            currentDashboard.Plans.Single(p => p.Id == mixedPlan.Id).Days.Select(d => d.Date).SequenceEqual([today]) &&
            currentDashboard.AcademicEvents.Select(e => e.Date).SequenceEqual([today]) &&
            currentDashboard.Attendance.Select(a => a.PlannedDay.Date).SequenceEqual([today]),
            "Aynı ay birim değişiminde eski ve yeni personel yalnız kendi tarihli plan, ders ve devamını görür");

        var testStudent = Student("Sentetik plan öğrencisi", ProgramRoles.ProgramFaculty);
        testStudent.StudentNo = "990101905";
        var pendingParticipation = new Participation
        {
            Student = testStudent, Start = today.AddMonths(-1), UnitId = newChild.Id, Unit = newChild.Name
        };
        var nextMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(1);
        var firstWorkDate = nextMonth.AddDays(6);
        var movedWorkDate = firstWorkDate.AddDays(1);
        db.Participations.Add(pendingParticipation);
        db.StudentUnitAssignments.AddRange(
            new ProgramStudentUnitAssignment { ParticipationId = pendingParticipation.Id,
                UnitId = newChild.Id, Kind = "Actual", From = pendingParticipation.Start,
                Until = movedWorkDate.AddDays(-1) },
            new ProgramStudentUnitAssignment { ParticipationId = pendingParticipation.Id,
                UnitId = childB.Id, Kind = "Actual", From = movedWorkDate });
        var pendingPlan = new MonthlyPlan
        {
            ParticipationId = pendingParticipation.Id, Year = nextMonth.Year, Month = nextMonth.Month,
            State = "Bekliyor",
            Days =
            [
                new PlannedDay { Date = firstWorkDate, Slot = "Tam", Hours = 7.5m,
                    StartTime = new(8, 30), EndTime = new(17, 0) },
                new PlannedDay { Date = movedWorkDate, Slot = "Tam", Hours = 7.5m,
                    StartTime = new(8, 30), EndTime = new(17, 0) }
            ]
        };
        var rejectedPlan = new MonthlyPlan
        {
            ParticipationId = participationB.Id, Year = nextMonth.Year, Month = nextMonth.Month,
            State = "Reddedildi", Days = [new PlannedDay { Date = firstWorkDate, Hours = 7.5m }]
        };
        var unsentDraft = new ProgramPlanDraft
        {
            ParticipationId = participationC.Id, Year = nextMonth.Year, Month = nextMonth.Month,
            ChangedBy = studentC.Id,
            SnapshotJson = JsonSerializer.Serialize(new ProgramPlanDraftSnapshot(
                [new ProgramPlanDraftDay(firstWorkDate, "Tam", new(8, 30), new(17, 0))], [], true, ""))
        };
        var correctionDate = today.AddDays(1);
        var pendingCorrection = new ProgramPlanChangeRequest
        {
            PlanId = newPlan.Id, BaseVersion = newPlan.Version, SubmittedBy = studentB.Id,
            SnapshotJson = JsonSerializer.Serialize(new ProgramPlanChangeSnapshot(
                [new ProgramPlanChangeDay(correctionDate, "Tam", false, 7.5m, new(8, 30), new(17, 0))], [], ""))
        };
        db.Plans.AddRange(pendingPlan, rejectedPlan);
        db.PlanDrafts.Add(unsentDraft);
        db.PlanChangeRequests.Add(pendingCorrection);
        await db.SaveChangesAsync();

        async Task<ProgramDashboard> Overview(ProgramController controller, int? year = null, int? month = null)
        {
            var result = (ViewResult)await controller.Index(year, month,
                null, null, null, null, null, null, null, null, null);
            return (ProgramDashboard)result.Model!;
        }
        var workerReports = ReportController(workerAccess, workerA.Id);
        var upperQueue = (await Overview(currentReports)).UnitPendingPlans;
        var workerQueue = (await Overview(workerReports)).UnitPendingPlans;
        Check(upperQueue.Any(row => row.PlanId == pendingPlan.Id &&
                row.StudentNo == testStudent.StudentNo && !row.IsChangeRequest &&
                row.Days.Select(d => d.Date).SequenceEqual([firstWorkDate])) &&
            workerQueue.Single().PlanId == pendingPlan.Id &&
            workerQueue.Single().Days.Select(d => d.Date).SequenceEqual([firstWorkDate]),
            "Üst ve alt birim, sonraki ayın sentetik öğrenci planını yalnız yetkili olduğu tarihle görür");
        var branchQueue = (await Overview(previousReports)).UnitPendingPlans;
        var unassignedWorker = ReportController(await Access(workerB.Id), workerB.Id);
        Check(branchQueue.Single().PlanId == pendingPlan.Id &&
            branchQueue.Single().Days.Select(d => d.Date).SequenceEqual([movedWorkDate]) &&
            (await Overview(unassignedWorker)).UnitPendingPlans.Count == 0,
            "Başka birim önceki çalışma gününü göremez ve atamasız personel bekleyen plan okuyamaz");
        Check(upperQueue.Count == 2 &&
            upperQueue.Any(row => row.PlanId == newPlan.Id && row.IsChangeRequest &&
                row.Days.Select(d => d.Date).SequenceEqual([today])),
            "Bekleyen düzeltme yürürlükteki günle görünür; taslak, reddedilmiş ve düzeltmesiz planlar listelenmez");
        Check((await Overview(currentReports, today.Year, today.Month)).UnitPendingPlans
                .Select(row => row.PlanId).SequenceEqual([newPlan.Id]) &&
            (await Overview(currentReports, nextMonth.Year, nextMonth.Month)).UnitPendingPlans
                .Select(row => row.PlanId).SequenceEqual([pendingPlan.Id]),
            "Yıl ve ay filtreleri bekleyen çalışma planlarına uygulanır");
        Check(await currentReports.ApprovePlan(pendingPlan.Id, true, null) is StatusCodeResult { StatusCode: 403 } &&
            await workerReports.ApprovePlan(pendingPlan.Id, true, null) is StatusCodeResult { StatusCode: 403 } &&
            !ProgramWorkspace.Allows(ProgramRoles.UnitResponsible, "plan") &&
            !ProgramWorkspace.Allows(ProgramRoles.ResponsibleStaff, "plan"),
            "Bekleyen plan görünürlüğü birim rollerine plan düzenleme ya da karar yetkisi açmaz");

        var workerController = Controller(workerAccess, workerA.Id);
        Check(await workerController.CreateChildUnit(upperA.Id, "Yetkisiz", "X-2", "Adres", "2026-2027") is StatusCodeResult { StatusCode: 403 },
            "Sorumlu Personel birim açamaz");
        var managerAssignment = await db.UnitStaffAssignments.SingleAsync(a => a.UnitId == upperA.Id &&
            a.StaffId == managerA.Id && a.Role == ProgramRoles.UnitResponsible);
        var managerUntil = today.AddDays(7);
        managerAssignment.Until = managerUntil;
        await db.SaveChangesAsync();
        var workerBAssignments = await db.UnitStaffAssignments.CountAsync(a => a.UnitId == newChild.Id && a.StaffId == workerB.Id);
        Check(await managerController.AssignUnitStaff(newChild.Id, workerB.Id, "2026-2027",
                today.AddDays(-1), today.AddDays(1)) is StatusCodeResult { StatusCode: 403 } &&
            await db.UnitStaffAssignments.CountAsync(a => a.UnitId == newChild.Id && a.StaffId == workerB.Id) == workerBAssignments,
            "Birim Sorumlusu geçmişe personel atayamaz");
        Check(await managerController.AssignUnitStaff(newChild.Id, workerB.Id, "2026-2027",
                today.AddDays(1), managerUntil.AddDays(1)) is StatusCodeResult { StatusCode: 403 } &&
            await db.UnitStaffAssignments.CountAsync(a => a.UnitId == newChild.Id && a.StaffId == workerB.Id) == workerBAssignments,
            "Personel ataması Birim Sorumlusunun yetki bitişini aşamaz");
        Check(await managerController.AssignUnitStaff(newChild.Id, workerB.Id, "2026-2027",
                today.AddDays(1), null) is StatusCodeResult { StatusCode: 403 } &&
            await db.UnitStaffAssignments.CountAsync(a => a.UnitId == newChild.Id && a.StaffId == workerB.Id) == workerBAssignments,
            "Süreli Birim Sorumlusu açık uçlu personel ataması yapamaz");
        Check(await managerController.AssignUnitStaff(newChild.Id, workerB.Id, "2026-2027",
                managerUntil.AddDays(1), managerUntil.AddDays(1)) is StatusCodeResult { StatusCode: 403 } &&
            await db.UnitStaffAssignments.CountAsync(a => a.UnitId == newChild.Id && a.StaffId == workerB.Id) == workerBAssignments,
            "Personel ataması yetki bittikten sonra başlayamaz");
        Check(await managerController.AssignUnitStaff(newChild.Id, workerB.Id, "2026-2027",
                today.AddDays(1), managerUntil) is RedirectToActionResult &&
            await db.UnitStaffAssignments.AnyAsync(a => a.UnitId == newChild.Id && a.StaffId == workerB.Id &&
                a.From == today.AddDays(1) && a.Until == managerUntil),
            "Personel ataması Birim Sorumlusunun yetki aralığı içinde yapılabilir");
        var historicalUpper = new ProgramWorkUnit { Name = "Tarihsel Düzeltme Birimi", Code = "HIST-1",
            Faculty = ProgramRoles.ProgramFaculty };
        db.Units.Add(historicalUpper);
        await db.SaveChangesAsync();
        Check(await secretaryController.AssignUnitStaff(historicalUpper.Id, managerB.Id, "2026-2027",
                today.AddDays(-1), today.AddDays(-1)) is RedirectToActionResult &&
            await db.UnitStaffAssignments.AnyAsync(a => a.UnitId == historicalUpper.Id &&
                a.StaffId == managerB.Id && a.From == today.AddDays(-1)),
            "Sekreterin tarihsel personel düzeltme yetkisi korunur");
        Check(!ProgramWorkspace.Allows("HEAD", "tasks") && !ProgramWorkspace.Allows("ADVISOR", "plan") &&
            !ProgramWorkspace.Allows(ProgramRoles.Secretary, "assignment"),
            "Eski rol ve atama ekranları kapalı");
        Check(!ProgramWorkspace.Allows(ProgramRoles.Secretary, "calendar") &&
            ProgramWorkspace.Allows(ProgramRoles.UnitResponsible, "calendar") &&
            ProgramWorkspace.Allows(ProgramRoles.Student, "calendar"),
            "Sekreter birim takvimine erişemez; sorumlu ve öğrenci takvimleri açık kalır");

        workerB.FullName = "İpek Çelik";
        workerB.PersonnelNumber = "S-2194";
        managerA.PersonnelNumber = "S-2196";
        await accounts.SaveChangesAsync();
        const string period = "2026-2027";
        var unitsBefore = await db.Units.CountAsync();
        var assignmentsBefore = await db.UnitStaffAssignments.CountAsync();
        Check(await managerController.CreateChildUnitWithStaff(upperB.Id, "Yetkisiz alt birim",
                workerB.FullName, workerB.PersonnelNumber, period) is StatusCodeResult { StatusCode: 403 },
            "Sicille alt birim açma yöntemi üst birim yetkisini doğrular");
        await managerController.CreateChildUnitWithStaff(upperA.Id, "Yanlış adla alt birim",
            "Farklı Kişi", workerB.PersonnelNumber, period);
        await managerController.CreateChildUnitWithStaff(upperA.Id, "Bilinmeyen sicille alt birim",
            workerB.FullName, "S-2195", period);
        await managerController.CreateChildUnitWithStaff(upperA.Id, "Yanlış rolle alt birim",
            managerA.FullName, managerA.PersonnelNumber, period);
        Check(await db.Units.CountAsync() == unitsBefore &&
            await db.UnitStaffAssignments.CountAsync() == assignmentsBefore,
            "Sicil, ad veya rol eşleşmediğinde birim veya atama oluşmaz");

        const string childName = "Sicille açılan alt birim";
        Check(await managerController.CreateChildUnitWithStaff(upperA.Id, childName,
                "  İPEK  ÇELİK  ", " S-2194 ", period) is RedirectToActionResult &&
            await db.Units.AnyAsync(u => u.Name == childName && u.ParentUnitId == upperA.Id &&
                u.Code != "" && u.AttendanceMethod == upperA.AttendanceMethod),
            "Kayıtlı personelin sicili ve adı eşleşince sistem koduyla alt birim açılır");
        var childWithStaff = await db.Units.SingleAsync(u => u.Name == childName);
        Check(await db.UnitStaffAssignments.AnyAsync(a => a.UnitId == childWithStaff.Id &&
            a.StaffId == workerB.Id && a.Role == ProgramRoles.ResponsibleStaff &&
            a.From == today && a.Until == managerUntil && a.Period == period),
            "Sorumlu Personel alt birim açılırken yönetici yetkisi süresince atanır");

        const string selectedChildName = "Personel seçilerek açılan alt birim";
        Check(workerA.PersonnelNumber is null &&
            await managerController.CreateChildUnitWithStaff(upperA.Id, selectedChildName,
                null, null, period, workerA.Id) is RedirectToActionResult,
            "Sicili olmayan kayıtlı personel hesabı seçilerek alt birim açılır");
        var selectedChild = await db.Units.SingleAsync(u => u.Name == selectedChildName);
        var firstChildStaff = await db.UnitStaffAssignments.AsNoTracking()
            .SingleAsync(a => a.UnitId == selectedChild.Id);
        Check(firstChildStaff.StaffId == workerA.Id && firstChildStaff.Until == managerUntil,
            "Alt birim oluşturma işlemi ilk görevlendirmeyi tek kayıt olarak yapar");
        Check(await secretaryController.SetChildUnitResponsible(selectedChild.Id, workerB.Id, period, firstChildStaff.Id)
                is StatusCodeResult { StatusCode: 403 } &&
            await managerController.SetChildUnitResponsible(childB.Id, workerB.Id, period)
                is StatusCodeResult { StatusCode: 403 },
            "Alt birim personelini yalnız kendi üst biriminin yöneticisi değiştirebilir");
        await managerController.SetChildUnitResponsible(selectedChild.Id, workerB.Id, period);
        Check(await db.UnitStaffAssignments.CountAsync(a => a.UnitId == selectedChild.Id) == 1 &&
            await db.UnitStaffAssignments.AnyAsync(a => a.Id == firstChildStaff.Id),
            "Personeli olan alt birimde ikinci ilk atama engellenir");
        Check(await managerController.SetChildUnitResponsible(selectedChild.Id, workerB.Id, period,
                firstChildStaff.Id) is RedirectToActionResult,
            "Yönetici tarih girmeden alt birimdeki personeli değiştirir");
        var changedChildStaff = await db.UnitStaffAssignments.AsNoTracking()
            .SingleAsync(a => a.UnitId == selectedChild.Id);
        Check(changedChildStaff.StaffId == workerB.Id && changedChildStaff.Id != firstChildStaff.Id &&
            changedChildStaff.From == today && changedChildStaff.Until == managerUntil,
            "Değiştirme mükerrer atama bırakmaz ve yetki bitişi sunucuda belirlenir");
        await managerController.SetChildUnitResponsible(selectedChild.Id, workerA.Id, period, firstChildStaff.Id);
        Check(await db.UnitStaffAssignments.AnyAsync(a => a.Id == changedChildStaff.Id && a.StaffId == workerB.Id),
            "Güncel olmayan alt birim değiştirme formu reddedilir");

        var formerChildStaff = await db.UnitStaffAssignments.SingleAsync(a => a.UnitId == childWithStaff.Id);
        formerChildStaff.From = today.AddDays(-2);
        var linkedStudent = new Participation { StudentId = studentA.Id, UnitId = childWithStaff.Id,
            Unit = childWithStaff.Name, Start = today.AddDays(-2) };
        db.Participations.Add(linkedStudent);
        var personalLink = new ProgramStudentStaffAssignment { ParticipationId = linkedStudent.Id,
            StaffId = workerB.Id, From = today.AddDays(-1) };
        db.StudentStaffAssignments.Add(personalLink);
        await db.SaveChangesAsync();
        Check(await managerController.SetChildUnitResponsible(childWithStaff.Id, workerA.Id, period, formerChildStaff.Id)
                is RedirectToActionResult &&
            (await db.UnitStaffAssignments.SingleAsync(a => a.Id == formerChildStaff.Id)).Until == today.AddDays(-1) &&
            (await db.StudentStaffAssignments.SingleAsync(a => a.Id == personalLink.Id)).Until == today.AddDays(-1),
            "Eski birim personelinin kayıtları korunur ve o birimdeki bireysel öğrenci yetkisi kapanır");

        const string upperName = "İlk sorumlusu seçilen üst birim";
        Check(await secretaryController.CreateUpperUnitSimple(upperName, managerA.Id, period)
            is RedirectToActionResult, "Üst birim ilk sorumlusu ile oluşturulur");
        var upperWithResponsible = await db.Units.SingleAsync(u => u.Name == upperName);
        var firstResponsible = await db.UnitStaffAssignments.AsNoTracking()
            .SingleAsync(a => a.UnitId == upperWithResponsible.Id);
        Check(firstResponsible.StaffId == managerA.Id && firstResponsible.From == today &&
            firstResponsible.Until is null && firstResponsible.Period == period,
            "İlk sorumlu aynı gün etkinleşir ve ikinci atama gerekmez");

        Check(await managerController.ChangeUpperUnitResponsible(upperWithResponsible.Id,
            managerB.Id, period, firstResponsible.Id) is StatusCodeResult { StatusCode: 403 },
            "Birim Sorumlusu üst birimdeki sorumluyu değiştiremez");
        await secretaryController.ChangeUpperUnitResponsible(upperWithResponsible.Id,
            managerB.Id, period, Guid.Empty);
        await secretaryController.ChangeUpperUnitResponsible(upperWithResponsible.Id,
            workerB.Id, period, firstResponsible.Id);
        Check(await db.UnitStaffAssignments.CountAsync(a => a.UnitId == upperWithResponsible.Id) == 1 &&
            await db.UnitStaffAssignments.AnyAsync(a => a.Id == firstResponsible.Id && a.StaffId == managerA.Id),
            "Mevcut atama bilgisi veya uygun personel rolü yoksa sorumlu değişmez");

        var beforeChangeAudits = await db.Audits.CountAsync(a => a.Record == upperWithResponsible.Id.ToString());
        Check(await secretaryController.ChangeUpperUnitResponsible(upperWithResponsible.Id,
            managerB.Id, period, firstResponsible.Id) is RedirectToActionResult,
            "Sekreter sorumluyu tarih seçmeden aynı gün değiştirebilir");
        var sameDayReplacement = await db.UnitStaffAssignments.AsNoTracking()
            .SingleAsync(a => a.UnitId == upperWithResponsible.Id);
        Check(sameDayReplacement.Id != firstResponsible.Id &&
            sameDayReplacement.StaffId == managerB.Id && sameDayReplacement.From == today &&
            sameDayReplacement.Until is null && sameDayReplacement.AssignedBy == secretary.Id &&
            await db.Audits.CountAsync(a => a.Record == upperWithResponsible.Id.ToString()) == beforeChangeAudits + 1 &&
            await db.Audits.AnyAsync(a => a.Record == upperWithResponsible.Id.ToString() &&
                a.Action == "Üst birim sorumlusu değiştirildi"),
            "Aynı gün değişiklik tek etkin atama bırakır ve işlem günlüğüne yazılır");
        await secretaryController.ChangeUpperUnitResponsible(upperWithResponsible.Id,
            managerA.Id, period, firstResponsible.Id);
        Check(await db.UnitStaffAssignments.CountAsync(a => a.UnitId == upperWithResponsible.Id) == 1 &&
            await db.UnitStaffAssignments.AnyAsync(a => a.Id == sameDayReplacement.Id && a.StaffId == managerB.Id) &&
            await db.Audits.CountAsync(a => a.Record == upperWithResponsible.Id.ToString()) == beforeChangeAudits + 1,
            "Eski form yeniden gönderilirse yeni sorumlu ve işlem günlüğü değişmez");

        Check(await secretaryController.ChangeUpperUnitResponsible(upperA.Id, managerB.Id,
            period, managerAssignment.Id) is RedirectToActionResult &&
            await db.UnitStaffAssignments.AnyAsync(a => a.Id == managerAssignment.Id &&
                a.StaffId == managerA.Id && a.Until == today.AddDays(-1)) &&
            await db.UnitStaffAssignments.CountAsync(a => a.UnitId == upperA.Id && a.From <= today &&
                (a.Until == null || a.Until >= today)) == 1 &&
            await db.UnitStaffAssignments.AnyAsync(a => a.UnitId == upperA.Id &&
                a.StaffId == managerB.Id && a.From == today && a.Until == managerUntil),
            "Önceki tarihte başlayan sorumluluk dün kapanır ve yeni sorumlu bugün başlar");

        Console.WriteLine($"RESULT: {checks} unit hierarchy checks passed.");
    }
}
