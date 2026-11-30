using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

internal static class ProgramStaffMonitorTests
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

        await using var programConnection = new SqliteConnection("Data Source=:memory:");
        await programConnection.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlite(programConnection).Options);
        await db.Database.EnsureCreatedAsync();
        await using var accountConnection = new SqliteConnection("Data Source=:memory:");
        await accountConnection.OpenAsync();
        await using var accounts = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(accountConnection).Options);
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync(
            "CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        const string period = "2026-2027";
        var oldDate = new DateOnly(2026, 11, 8);
        var currentDate = new DateOnly(2026, 11, 23);
        var clock = new MonitorClock(new DateTimeOffset(2026, 11, 23, 10, 0, 0,
            TimeSpan.FromHours(3)));
        var unitA = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Code = "MON-A", Name = "Birim A" };
        var unitB = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Code = "MON-B", Name = "Birim B" };
        db.Units.AddRange(unitA, unitB);

        ProgramStudent Student(string number, string name) => new()
        {
            TcNo = "1000000" + number[^4..], StudentNo = number, Name = name,
            Faculty = ProgramRoles.ProgramFaculty, Department = "Sentetik bölüm",
            Email = number + "@example.invalid", Phone = "05000000000",
            Iban = "TR000000000000000000000000"
        };
        var alpha = new Participation { Student = Student("233301801", "Alpha"),
            Start = new(2026, 10, 1) };
        var beta = new Participation { Student = Student("233301802", "Beta"),
            Start = new(2026, 10, 1) };
        beta.Student.Department = "Diğer bölüm";
        var gamma = new Participation { Student = Student("233301803", "Gamma"),
            Start = new(2026, 10, 1), End = new(2026, 11, 10) };
        db.Participations.AddRange(alpha, beta, gamma);
        await db.SaveChangesAsync();

        SqlStaffEntity Staff(string name, string role) => new()
        {
            Id = Guid.NewGuid(), Username = name.Replace(' ', '.') + "@example.invalid",
            FullName = name, Faculty = ProgramRoles.ProgramFaculty,
            Role = role, IsActive = true
        };
        var secretary = Staff("Secretary", ProgramRoles.Secretary);
        var managerA = Staff("Manager A", ProgramRoles.UnitResponsible);
        var managerB = Staff("Manager B", ProgramRoles.UnitResponsible);
        var workerA = Staff("Worker A", ProgramRoles.ResponsibleStaff);
        var workerB = Staff("Worker B", ProgramRoles.ResponsibleStaff);
        var workerC = Staff("Worker C", ProgramRoles.ResponsibleStaff);
        accounts.Staff.AddRange(secretary, managerA, managerB, workerA, workerB, workerC);
        var studentAccount = new SqlStudentEntity
        {
            Id = Guid.NewGuid(), StudentNo = alpha.Student.StudentNo, TcNo = alpha.Student.TcNo,
            StudentEmail = alpha.Student.Email, Faculty = alpha.Student.Faculty
        };
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink
        {
            AccountId = studentAccount.Id, ProgramStudentId = alpha.StudentId,
            MemberId = Guid.NewGuid()
        });
        await accounts.SaveChangesAsync();

        db.StudentUnitAssignments.AddRange(
            new ProgramStudentUnitAssignment { ParticipationId = alpha.Id, UnitId = unitA.Id,
                Kind = "Actual", From = new(2026, 10, 1), Until = new(2026, 11, 10),
                AssignedBy = secretary.Id },
            new ProgramStudentUnitAssignment { ParticipationId = alpha.Id, UnitId = unitB.Id,
                Kind = "Actual", From = new(2026, 11, 11), AssignedBy = secretary.Id },
            new ProgramStudentUnitAssignment { ParticipationId = beta.Id, UnitId = unitA.Id,
                Kind = "Actual", From = new(2026, 10, 1), AssignedBy = secretary.Id });
        db.StudentStaffAssignments.Add(new ProgramStudentStaffAssignment
        {
            ParticipationId = beta.Id, StaffId = workerB.Id,
            From = new(2026, 11, 15), AssignedBy = secretary.Id
        });
        db.StudentStaffAssignments.Add(new ProgramStudentStaffAssignment
        {
            ParticipationId = alpha.Id, StaffId = workerB.Id,
            From = new(2026, 11, 9), Until = new(2026, 11, 20),
            AssignedBy = secretary.Id
        });
        db.UnitStaffAssignments.AddRange(
            new ProgramUnitStaffAssignment { UnitId = unitA.Id, StaffId = managerA.Id,
                Role = ProgramRoles.UnitResponsible, Period = period,
                From = new(2026, 10, 1), AssignedBy = secretary.Id },
            new ProgramUnitStaffAssignment { UnitId = unitB.Id, StaffId = managerB.Id,
                Role = ProgramRoles.UnitResponsible, Period = period,
                From = new(2026, 10, 1), AssignedBy = secretary.Id },
            new ProgramUnitStaffAssignment { UnitId = unitA.Id, StaffId = workerA.Id,
                Role = ProgramRoles.ResponsibleStaff, Period = period,
                From = new(2026, 10, 1), Until = new(2026, 11, 10),
                AssignedBy = managerA.Id },
            new ProgramUnitStaffAssignment { UnitId = unitA.Id, StaffId = workerC.Id,
                Role = ProgramRoles.ResponsibleStaff, Period = period,
                From = new(2026, 11, 15), AssignedBy = managerA.Id },
            new ProgramUnitStaffAssignment { UnitId = unitB.Id, StaffId = workerB.Id,
                Role = ProgramRoles.ResponsibleStaff, Period = period,
                From = new(2026, 10, 1), AssignedBy = managerB.Id });
        await db.SaveChangesAsync();

        async Task<IActionResult> Index(Guid? actorId = null, bool student = false,
            string? selectedPeriod = period, DateOnly? date = null, Guid? unitId = null,
            Guid? staffId = null, string status = "all", string participationStatus = "all",
            string? department = null)
        {
            var session = new MemorySession();
            if (actorId is Guid id)
            {
                session.SetString(LoginController.AdminSessionKey, "true");
                session.SetString("StaffId", id.ToString());
            }
            if (student) session.SetString(IskurController.StudentIdKey, studentAccount.Id.ToString());
            var controller = new ProgramStaffMonitorController(db, accounts,
                new ProgramAccess(accounts, db, clock), clock)
            { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = session } } };
            return await controller.Index(selectedPeriod, date, unitId, staffId, status,
                participationStatus, department);
        }
        async Task<ProgramStaffMonitorPage> Page(Guid? actorId = null, bool student = false,
            DateOnly? date = null, Guid? unitId = null, Guid? staffId = null,
            string status = "all", string participationStatus = "all", string? department = null)
        {
            var result = await Index(actorId, student, date: date, unitId: unitId,
                staffId: staffId, status: status, participationStatus: participationStatus,
                department: department);
            return result is ViewResult { Model: ProgramStaffMonitorPage page } ? page :
                throw new Exception("İzleme sayfası döndürülmedi.");
        }

        Check(await Index() is UnauthorizedResult,
            "Oturumu olmayan kişi personel izlemeyi açamaz");
        var all = await Page(secretary.Id, date: currentDate);
        Check(all.Total == 3 && all.Unassigned == 1 &&
              all.Rows.Select(r => r.StudentNo).Order().SequenceEqual(
                  new[] { alpha.Student.StudentNo, beta.Student.StudentNo,
                      gamma.Student.StudentNo }.Order()),
            "Sekreter dönem öğrencilerini ve atanmamış kaydı görür");
        Check((await Page(secretary.Id, date: currentDate, status: "unassigned"))
                .Rows.Single().StudentNo == gamma.Student.StudentNo &&
              (await Page(secretary.Id, date: currentDate,
                  participationStatus: "inactive")).Rows.Single().StudentNo == gamma.Student.StudentNo,
            "Atama ve katılım durumu filtreleri ayrı çalışır");
        Check((await Page(secretary.Id, date: currentDate,
                    department: "Diğer bölüm")).Rows.Single().StudentNo == beta.Student.StudentNo &&
              all.Departments.Order().SequenceEqual(new[] { "Diğer bölüm", "Sentetik bölüm" }.Order()),
            "Sekreter bölüm bazında süzebilir");
        Check((await Page(student: true, date: currentDate)).Rows.Single().StudentNo ==
              alpha.Student.StudentNo &&
              await Index(student: true, unitId: unitA.Id) is StatusCodeResult { StatusCode: 403 },
            "Öğrenci yalnız kendi kaydını görür ve personel filtresi kullanamaz");

        var oldManager = await Page(managerA.Id, date: oldDate);
        var managerNow = await Page(managerA.Id, date: currentDate);
        Check(oldManager.Rows.Any(r => r.ParticipationId == alpha.Id) &&
              managerNow.Rows.Count == 1 && managerNow.Rows[0].ParticipationId == beta.Id &&
              (await Page(managerB.Id, date: currentDate)).Rows.Single().ParticipationId == alpha.Id,
            "Birim sorumlusu tarihli fiilî birim kapsamını görür");
        Check(await Index(managerA.Id, date: currentDate, unitId: unitB.Id) is
                  StatusCodeResult { StatusCode: 403 } &&
              await Index(managerA.Id, date: currentDate, staffId: workerA.Id) is
                  StatusCodeResult { StatusCode: 403 },
            "Filtre parametresi başka birimin öğrenci veya personelini açamaz");
        Check((await Page(managerA.Id, date: currentDate)).Departments
                  .SequenceEqual(new[] { "Diğer bölüm" }) &&
              await Index(managerA.Id, date: currentDate,
                  department: "Sentetik bölüm") is StatusCodeResult { StatusCode: 403 },
            "Bölüm seçenekleri de tarihli yetki kapsamıyla sınırlıdır");
        Check((await Page(workerA.Id, date: oldDate)).Rows.Any(r => r.ParticipationId == alpha.Id) &&
              (await Page(workerC.Id, date: currentDate)).Rows.Count == 0 &&
              (await Page(workerB.Id, date: currentDate)).Rows.Select(r => r.ParticipationId)
                  .Order().SequenceEqual(new[] { alpha.Id, beta.Id }.Order()),
            "Sorumlu personel yalnız o tarihteki etkin atamalarını görür; bireysel atama önceliklidir");
        var alphaHistory = all.Rows.Single(r => r.ParticipationId == alpha.Id).History;
        Check(alphaHistory.Any(h => h.StaffName == workerA.FullName) &&
              alphaHistory.Any(h => h.StaffName == workerB.FullName) &&
              alphaHistory.All(h => h.StaffName != workerC.FullName),
            "Atama geçmişi öğrenci birimiyle tarihleri çakışmayan personeli içermez");
        var managerHistory = (await Page(managerB.Id, date: currentDate)).Rows.Single().History;
        Check(managerHistory.Any(h => h.StaffName == workerB.FullName) &&
              managerHistory.All(h => h.StaffName != workerA.FullName &&
                                      h.StaffName != unitA.Name),
            "Birim sorumlusu başka birimin geçmiş atamalarını görmez");
        var managerAHistory = oldManager.Rows.Single(r => r.ParticipationId == alpha.Id).History;
        Check(managerAHistory.Where(h => h.StaffName == workerB.FullName && h.Source == "Bireysel")
                  .All(h => h.From >= new DateOnly(2026, 11, 9) &&
                            h.Until <= new DateOnly(2026, 11, 10)) &&
              managerHistory.Where(h => h.StaffName == workerB.FullName && h.Source == "Bireysel")
                  .All(h => h.From >= new DateOnly(2026, 11, 11) &&
                            h.Until <= new DateOnly(2026, 11, 20)) &&
              managerAHistory.Any(h => h.StaffName == workerB.FullName && h.Source == "Bireysel") &&
              managerHistory.Any(h => h.StaffName == workerB.FullName && h.Source == "Bireysel"),
            "Bireysel atama geçmişi yöneticinin tarihli birim aralığına kırpılır");
        Check(await Index(secretary.Id, selectedPeriod: "2026-2028") is BadRequestObjectResult &&
              await Index(secretary.Id, date: new DateOnly(2027, 9, 1)) is BadRequestObjectResult &&
              await Index(secretary.Id, status: "unknown") is BadRequestObjectResult,
            "Geçersiz dönem, dönem dışı tarih ve durum reddedilir");
        Console.WriteLine($"Personel atama izleme: {checks} kontrol geçti.");
    }

    private sealed class MonitorClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
