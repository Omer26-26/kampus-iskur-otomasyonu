using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

internal static class ProgramReadApiTests
{
    public static async Task Run(Action<bool, string> check)
    {
        await using var programConnection = new SqliteConnection("Data Source=:memory:");
        await programConnection.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlite(programConnection).Options);
        await db.Database.EnsureCreatedAsync();

        await using var accountConnection = new SqliteConnection("Data Source=:memory:");
        await accountConnection.OpenAsync();
        await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(accountConnection).Options);
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync("CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var owner = new ProgramStudent { TcNo = "10000001001", StudentNo = "233301101", Name = "Api Owner",
            Faculty = "Teknoloji Fakültesi", Department = "Bilgisayar", Email = "api-owner@example.invalid" };
        var peer = new ProgramStudent { TcNo = "10000001002", StudentNo = "233301102", Name = "Api Peer",
            Faculty = owner.Faculty, Department = owner.Department, Email = "api-peer@example.invalid" };
        var outsider = new ProgramStudent { TcNo = "10000001003", StudentNo = "233301103", Name = "Api Outsider",
            Faculty = "Fen Fakültesi", Department = "Fizik", Email = "api-outsider@example.invalid" };
        var ownerPeriod = new Participation { Student = owner, Start = new(2026, 11, 1) };
        db.Participations.AddRange(ownerPeriod,
            new Participation { Student = peer, Start = ownerPeriod.Start },
            new Participation { Student = outsider, Start = ownerPeriod.Start });
        var ownerPlan = new MonthlyPlan { Participation = ownerPeriod, Year = 2026, Month = 11,
            State = "Onaylandı", Days = [new PlannedDay { Date = new(2026, 11, 24), Slot = "Öğleden önce",
                Hours = 3.75m, StartTime = new(8, 30), EndTime = new(12, 15) }] };
        db.Plans.Add(ownerPlan);
        db.Leaves.Add(new ProgramLeave { Participation = ownerPeriod, Start = new(2026, 11, 25),
            End = new(2026, 11, 25), State = "Onaylandı", Days = 1, Reason = "Sentetik izin" });
        db.AcademicEvents.Add(new AcademicEvent { Participation = ownerPeriod, Date = new(2026, 11, 24),
            Kind = "Class", Title = "Yazılım Mimarisi", StartTime = new(13, 0), EndTime = new(15, 0) });
        var training = new ProgramTraining { Faculty = owner.Faculty, Date = new(2026, 11, 24),
            Title = "Ortak iş güvenliği eğitimi", Announcement = "Sentetik duyuru" };
        db.Trainings.Add(training);
        var assignedUnit = new ProgramWorkUnit { Faculty = owner.Faculty, Name = "API birimi", Code = "API-UNIT" };
        db.Units.Add(assignedUnit);
        await db.SaveChangesAsync();
        db.Attendance.Add(new ProgramAttendance { PlannedDayId = ownerPlan.Days[0].Id,
            State = "Complete", Hours = 3.75m, At = new(2026, 11, 24, 8, 30, 0, TimeSpan.FromHours(3)),
            CheckoutAt = new(2026, 11, 24, 12, 15, 0, TimeSpan.FromHours(3)) });
        db.TrainingAttendance.Add(new TrainingAttendance { TrainingId = training.Id,
            ParticipationId = ownerPeriod.Id, VerifiedBy = Guid.NewGuid() });
        await db.SaveChangesAsync();

        var studentAccount = new SqlStudentEntity { Id = Guid.NewGuid(), StudentNo = owner.StudentNo,
            TcNo = owner.TcNo, StudentEmail = owner.Email, Faculty = owner.Faculty };
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink { AccountId = studentAccount.Id,
            ProgramStudentId = owner.Id, MemberId = Guid.NewGuid() });
        var superAccount = new SqlStaffEntity { Id = Guid.NewGuid(), Role = "SUPER", IsActive = true,
            Username = "api-super@example.invalid", Faculty = owner.Faculty };
        var secretaryAccount = new SqlStaffEntity { Id = Guid.NewGuid(), Role = ProgramRoles.Secretary,
            IsActive = true, Username = "api-secretary@example.invalid", Faculty = owner.Faculty };
        var unitAccount = new SqlStaffEntity { Id = Guid.NewGuid(), Role = ProgramRoles.UnitResponsible,
            IsActive = true, Username = "api-unit@example.invalid", Faculty = owner.Faculty };
        var responsibleAccount = new SqlStaffEntity { Id = Guid.NewGuid(), Role = ProgramRoles.ResponsibleStaff,
            IsActive = true, Username = "api-responsible@example.invalid", Faculty = owner.Faculty };
        accounts.Staff.AddRange(superAccount, secretaryAccount, unitAccount, responsibleAccount);
        await accounts.SaveChangesAsync();
        var clock = new FixedClock(new DateTimeOffset(2026, 11, 22, 10, 0, 0, TimeSpan.FromHours(3)));
        var assignmentStart = new DateOnly(2026, 11, 12);
        db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment { ParticipationId = ownerPeriod.Id,
            UnitId = assignedUnit.Id, Kind = "Actual", From = assignmentStart, AssignedBy = secretaryAccount.Id });
        db.UnitStaffAssignments.Add(new ProgramUnitStaffAssignment { UnitId = assignedUnit.Id,
            StaffId = unitAccount.Id, Role = ProgramRoles.UnitResponsible, Period = "2026-2027",
            From = assignmentStart, AssignedBy = secretaryAccount.Id });
        db.StudentStaffAssignments.Add(new ProgramStudentStaffAssignment { ParticipationId = ownerPeriod.Id,
            StaffId = responsibleAccount.Id, From = assignmentStart, AssignedBy = secretaryAccount.Id });
        await db.SaveChangesAsync();

        async Task<ProgramReadApiController> Api(bool super)
        {
            var session = new MemorySession();
            if (super)
            {
                session.SetString(LoginController.AdminSessionKey, "true");
                session.SetString("StaffId", superAccount.Id.ToString());
            }
            else session.SetString(IskurController.StudentIdKey, studentAccount.Id.ToString());
            var access = new ProgramAccess(accounts);
            check(await access.Load(session), super ? "API yönetici oturumu doğrulandı" : "API öğrenci oturumu doğrulandı");
            return new ProgramReadApiController(db, access)
                { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = session } } };
        }

        var own = await Api(false);
        check((own.Identity() as OkObjectResult)?.Value is ProgramApiIdentity identity &&
            identity.StudentId == owner.Id && identity.Role == "STUDENT",
            "Kimlik API oturumdaki öğrenciyi döndürür");
        var ownList = (await own.Students()) as OkObjectResult;
        check(ownList?.Value is List<ProgramApiStudent> ownerRows && ownerRows.Count == 1 && ownerRows[0].Id == owner.Id,
            "Öğrenci API listesi yalnız kendi kaydını döndürür");
        check(await own.Student(peer.Id) is NotFoundResult && await own.Student(outsider.Id) is NotFoundResult,
            "Doğrudan yabancı öğrenci kimliği API kapsamını genişletmez");
        var plans = (await own.Plans(owner.Id, 2026, 11) as OkObjectResult)?.Value as ProgramApiMonthPlans;
        check(plans?.Plans.Count == 1 && plans.Plans[0].Days.Single().Hours == 3.75m,
            "Aylık plan API saatli yarım günü döndürür");
        check(await own.Plans(peer.Id, 2026, 11) is NotFoundResult,
            "Yabancı öğrencinin planı API yolundan okunamaz");
        var leaves = (await own.Leaves(owner.Id) as OkObjectResult)?.Value as List<ProgramApiLeave>;
        check(leaves?.Single().Reason == "Sentetik izin", "İzin API kaydı DTO ile döndürür");
        var attendance = (await own.Attendance(owner.Id, 2026, 11) as OkObjectResult)?.Value as ProgramApiMonthAttendance;
        check(attendance?.Days.Single().Evidence?.Hours == 3.75m,
            "Devam API onaylı planın gerçekleşen süresini döndürür");
        var events = (await own.AcademicEvents(owner.Id, 2026, 11) as OkObjectResult)?.Value as List<ProgramApiAcademicEvent>;
        check(events?.Single().Title == "Yazılım Mimarisi", "Ders API saatli başlığı döndürür");
        var trainings = (await own.Trainings(owner.Id, 2026, 11) as OkObjectResult)?.Value as ProgramApiTraining[];
        check(trainings?.Single().Verified == true && trainings[0].Title == "Ortak iş güvenliği eğitimi",
            "Eğitim API katılım doğrulamasını ve duyuruyu döndürür");
        check(await own.Trainings(peer.Id, 2026, 11) is NotFoundResult,
            "Yabancı öğrencinin eğitim durumu okunamaz");
        check((await own.Student(owner.Id) as OkObjectResult)?.Value is ProgramApiStudent student &&
            student.GetType().GetProperties().All(p => p.Name is not ("TcNo" or "Iban")),
            "Öğrenci API DTO'su T.C. ve IBAN içermez");
        check(await own.Plans(owner.Id, 2026, 13) is BadRequestObjectResult &&
            await own.Leaves(owner.Id, take: 101) is BadRequestObjectResult,
            "Geçersiz ay ve sınırsız listeleme reddedilir");

        var manager = await Api(true);
        var managerList = (await manager.Students() as OkObjectResult)?.Value as List<ProgramApiStudent>;
        check(managerList?.Count == 2 && managerList.All(s => s.Id != outsider.Id),
            "Sistem yöneticisi API'de yalnız Teknoloji Fakültesi programını görür");
        check(await manager.Student(outsider.Id) is NotFoundResult,
            "Sistem yöneticisi için de fakülte dışı doğrudan erişim kapalıdır");

        async Task<ProgramReadApiController> StaffApi(SqlStaffEntity staff)
        {
            var session = new MemorySession();
            session.SetString(LoginController.AdminSessionKey, "true");
            session.SetString("StaffId", staff.Id.ToString());
            var staffAccess = new ProgramAccess(accounts, db, clock);
            check(await staffAccess.Load(session), $"API {staff.Role} oturumu doğrulandı");
            return new ProgramReadApiController(db, staffAccess)
                { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = session } } };
        }
        var secretary = await StaffApi(secretaryAccount);
        var secretaryList = (await secretary.Students() as OkObjectResult)?.Value as List<ProgramApiStudent>;
        check(secretaryList?.Count == 2, "Sekreter yalnız Teknoloji Fakültesi programındaki öğrencileri görür");
        var unitResponsible = await StaffApi(unitAccount);
        var unitList = (await unitResponsible.Students() as OkObjectResult)?.Value as List<ProgramApiStudent>;
        check(unitList?.Count == 1 && unitList[0].Id == owner.Id &&
            await unitResponsible.Student(peer.Id) is NotFoundResult,
            "Birim sorumlusu yalnız tarihli birim atamasındaki öğrenciyi görür");
        var responsible = await StaffApi(responsibleAccount);
        var responsibleList = (await responsible.Students() as OkObjectResult)?.Value as List<ProgramApiStudent>;
        check(responsibleList?.Count == 1 && responsibleList[0].Id == owner.Id &&
            await responsible.Attendance(peer.Id, 2026, 11) is NotFoundResult,
            "Sorumlu personel yalnız kendine atanmış öğrencinin devamını görür");

        var anonymous = new ProgramReadApiController(db, new ProgramAccess(accounts));
        var anonymousContext = new DefaultHttpContext { Session = new MemorySession() };
        anonymous.ControllerContext = new() { HttpContext = anonymousContext };
        var action = new ActionExecutingContext(
            new ActionContext(anonymousContext, new RouteData(), new ActionDescriptor()),
            new List<IFilterMetadata>(), new Dictionary<string, object?>(), anonymous);
        await anonymous.OnActionExecutionAsync(action, () => throw new Exception("Anonymous API action ran"));
        check(action.Result is UnauthorizedResult,
            "API anonim isteğe yönlendirme yerine 401 döndürür");
        await ProgramContractReadTests.Run(check);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
