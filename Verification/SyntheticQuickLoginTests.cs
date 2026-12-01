using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

internal static class SyntheticQuickLoginTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool condition, string label)
        {
            if (!condition) throw new Exception("FAIL: " + label);
            Console.WriteLine("PASS: " + label);
            checks++;
        }

        await using var accountConnection = new SqliteConnection("Data Source=:memory:");
        await accountConnection.OpenAsync();
        await using var programConnection = new SqliteConnection("Data Source=:memory:");
        await programConnection.OpenAsync();
        await using var accounts = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(accountConnection).Options);
        await using var program = new ProgramDbContext(
            new DbContextOptionsBuilder<ProgramDbContext>().UseSqlite(programConnection).Options);
        await accounts.Database.EnsureCreatedAsync();
        await program.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var manager = new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = "233301066", FullName = "Yetkili yönetici",
            Role = ProgramRoles.TechnicalAdmin, Faculty = "ALL", IsActive = true
        };
        var secretary = new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = "another.secretary@selcuk.edu.tr",
            FullName = "Başka sekreter", Role = ProgramRoles.Secretary,
            Faculty = ProgramRoles.ProgramFaculty, IsActive = true
        };
        var target = SyntheticAccountCatalog.Find("atakan")!;
        var identity = SyntheticAccountCatalog.StudentIdentity(target.Id)!.Value;
        var student = new SqlStudentEntity
        {
            Id = target.Id, StudentNo = "990101905", TcNo = "99999999995",
            StudentEmail = "demo.atakan@ogr.selcuk.edu.tr", FirstName = "Atakan",
            LastName = "Arslan", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Bilgisayar Mühendisliği", Phone = "00000000000",
            Password = "irrelevant"
        };
        accounts.Staff.AddRange(manager, secretary);
        accounts.Students.Add(student);
        await accounts.SaveChangesAsync();
        var link = new StudentAccountLink
        {
            AccountId = student.Id, ProgramStudentId = identity.ProgramStudentId,
            MemberId = identity.MemberId
        };
        accounts.AccountLinks.Add(link);
        await accounts.SaveChangesAsync();
        program.Students.Add(new ProgramStudent
        {
            Id = identity.ProgramStudentId, StudentNo = target.Login,
            TcNo = student.TcNo, Name = "Atakan Arslan", Faculty = ProgramRoles.ProgramFaculty,
            Department = student.Department, Email = student.StudentEmail,
            Phone = student.Phone, Iban = "TR000000000000000000000000", Active = true
        });
        program.Participations.Add(new Participation
        {
            Id = identity.ParticipationId, StudentId = identity.ProgramStudentId,
            Start = ProgramRules.Today(TimeProvider.System.GetUtcNow())
        });
        await program.SaveChangesAsync();

        LoginController Controller(MemorySession session) => new(
            new StaffService(accounts, NullLogger<StaffService>.Instance),
            new DemoLoginService(accounts, new ProgramIdentityService(program)),
            accounts, program, new ProgramAccess(accounts),
            new StoreEnvironment(Path.GetTempPath()), new ConfigurationBuilder().Build(),
            NullLogger<LoginController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { Session = session }
            }
        };

        var anonymous = new MemorySession();
        Check(await Controller(anonymous).PreviewSyntheticAccount("atakan") is StatusCodeResult
            { StatusCode: 403 }, "Anonim hızlı giriş reddedilir");

        var secretarySession = new MemorySession();
        secretarySession.SetString(LoginController.AdminSessionKey, "true");
        secretarySession.SetString(LoginController.AdminRoleKey, ProgramRoles.TechnicalAdmin);
        secretarySession.SetString("StaffId", secretary.Id.ToString());
        Check(await Controller(secretarySession).PreviewSyntheticAccount("atakan") is StatusCodeResult
            { StatusCode: 403 }, "Oturum rolü sahte SUPER olsa da gerçek sekreter reddedilir");

        var managerSession = new MemorySession();
        managerSession.SetString(LoginController.AdminSessionKey, "true");
        managerSession.SetString("StaffId", manager.Id.ToString());
        Check(await Controller(managerSession).PreviewSyntheticAccount("atakan") is ConflictObjectResult &&
            LoginController.IsAdminLoggedIn(managerSession) &&
            !await program.Audits.AnyAsync(),
            "Kimlik numarası katalogla çakışırsa oturum değişmez");

        student.StudentNo = target.Login;
        await accounts.SaveChangesAsync();
        link.ProgramStudentId = Guid.NewGuid();
        await accounts.SaveChangesAsync();
        Check(await Controller(managerSession).PreviewSyntheticAccount("atakan") is ConflictObjectResult &&
            LoginController.IsAdminLoggedIn(managerSession) &&
            !await program.Audits.AnyAsync(),
            "Başka program öğrencisine bağlı sabit hesap kimliği reddedilir");
        link.ProgramStudentId = identity.ProgramStudentId;
        link.MemberId = Guid.NewGuid();
        await accounts.SaveChangesAsync();
        Check(await Controller(managerSession).PreviewSyntheticAccount("atakan") is ConflictObjectResult &&
            LoginController.IsAdminLoggedIn(managerSession) &&
            !await program.Audits.AnyAsync(),
            "Başka arşiv üyeye bağlı sabit hesap kimliği reddedilir");
        link.MemberId = identity.MemberId;
        await accounts.SaveChangesAsync();
        Check(await Controller(managerSession).PreviewSyntheticAccount("atakan") is RedirectToActionResult &&
            managerSession.GetString(IskurController.StudentIdKey) == target.Id.ToString() &&
            !LoginController.IsAdminLoggedIn(managerSession) &&
            await program.Audits.AnyAsync(a => a.Actor == manager.Id.ToString() &&
                a.Record == target.Id.ToString() && a.Faculty == ProgramRoles.ProgramFaculty),
            "Gerçek SUPER yalnız katalogdaki öğrenciye geçer ve işlem denetlenir");

        var previewSecretary = SyntheticAccountCatalog.Find("secretary")!;
        accounts.Staff.Add(new SqlStaffEntity
        {
            Id = previewSecretary.Id, Username = previewSecretary.Login,
            FullName = "Fakülte Sekreteri", Role = ProgramRoles.Secretary,
            Faculty = ProgramRoles.ProgramFaculty, IsActive = true
        });
        await accounts.SaveChangesAsync();
        var nextManagerSession = new MemorySession();
        nextManagerSession.SetString(LoginController.AdminSessionKey, "true");
        nextManagerSession.SetString("StaffId", manager.Id.ToString());
        Check(await Controller(nextManagerSession).PreviewSyntheticAccount("secretary") is
                RedirectToActionResult &&
            nextManagerSession.GetString("StaffId") == previewSecretary.Id.ToString() &&
            LoginController.GetAdminRole(nextManagerSession) == ProgramRoles.Secretary &&
            await program.Audits.AnyAsync(a => a.Actor == manager.Id.ToString() &&
                a.Record == previewSecretary.Id.ToString()),
            "Gerçek SUPER katalogdaki sekreter rolünü de açabilir");

        Console.WriteLine($"RESULT: {checks} synthetic quick-login checks passed.");
    }
}
