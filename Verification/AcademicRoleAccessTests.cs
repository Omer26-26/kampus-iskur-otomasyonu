using System.Security.Cryptography;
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
using Microsoft.Extensions.Logging.Abstractions;

internal static class AcademicRoleAccessTests
{
    internal static async Task Run(Action<bool, string> check)
    {
        await using var programConnection = new SqliteConnection("Data Source=:memory:");
        await using var accountConnection = new SqliteConnection("Data Source=:memory:");
        await programConnection.OpenAsync();
        await accountConnection.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlite(programConnection).Options);
        await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(accountConnection).Options);
        await db.Database.EnsureCreatedAsync();
        await accounts.Database.EnsureCreatedAsync();

        var department = new ProgramDepartment
        {
            Faculty = ProgramRoles.ProgramFaculty,
            Name = "Bilgisayar Mühendisliği"
        };
        var otherDepartment = new ProgramDepartment
        {
            Faculty = ProgramRoles.ProgramFaculty,
            Name = "Makine Mühendisliği"
        };
        const string password = "abcdef";
        var salt = RandomNumberGenerator.GetBytes(16);
        var passwordHash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
        SqlStaffEntity Staff(string alias, string role, string faculty = ProgramRoles.ProgramFaculty) => new()
        {
            Id = Guid.NewGuid(),
            Username = alias + "@selcuk.edu.tr",
            FullName = alias,
            Role = role,
            Faculty = faculty,
            Department = department.Name,
            PasswordSalt = Convert.ToBase64String(salt),
            PasswordHash = Convert.ToBase64String(passwordHash)
        };
        var lecturer = Staff("academic-head-test", ProgramRoles.AcademicStaff);
        var deputy = Staff("academic-deputy-test", ProgramRoles.AcademicStaff);
        var unassigned = Staff("academic-plain-test", ProgramRoles.AcademicStaff);
        var foreign = Staff("academic-other-test", ProgramRoles.AcademicStaff, "Fen Fakültesi");
        var legacyHead = Staff("academic-legacy-test", "HEAD");
        accounts.Staff.AddRange(lecturer, deputy, unassigned, foreign, legacyHead);
        await accounts.SaveChangesAsync();
        db.Departments.AddRange(department, otherDepartment);
        var headGrant = new ProgramDepartmentLeadership
        {
            DepartmentId = department.Id,
            StaffId = lecturer.Id,
            Role = ProgramRoles.DepartmentHead
        };
        db.DepartmentLeadership.AddRange(headGrant,
            new ProgramDepartmentLeadership
            {
                DepartmentId = department.Id,
                StaffId = deputy.Id,
                Role = ProgramRoles.DepartmentDeputy
            },
            new ProgramDepartmentLeadership
            {
                DepartmentId = otherDepartment.Id,
                StaffId = lecturer.Id,
                Role = ProgramRoles.DepartmentDeputy
            });
        await db.SaveChangesAsync();

        static MemorySession SessionFor(SqlStaffEntity staff)
        {
            var session = new MemorySession();
            session.SetString(LoginController.AdminSessionKey, "true");
            session.SetString("StaffId", staff.Id.ToString());
            return session;
        }

        async Task<(int? Status, bool Executed)> PassFilterAsync(ISession session, string controller)
        {
            var route = new RouteData();
            route.Values["controller"] = controller;
            route.Values["action"] = "Index";
            var http = new DefaultHttpContext { Session = session };
            http.Request.Method = HttpMethods.Get;
            var request = new ActionContext(http, route, new ActionDescriptor());
            var context = new ActionExecutingContext(request, [], new Dictionary<string, object?>(), new object());
            var executed = false;
            await new LegacyRoleFilter(accounts, db).OnActionExecutionAsync(context, () =>
            {
                executed = true;
                return Task.FromResult(new ActionExecutedContext(request, [], new object()));
            });
            return ((context.Result as StatusCodeResult)?.StatusCode, executed);
        }

        var staffService = new StaffService(accounts, NullLogger<StaffService>.Instance);
        var session = new MemorySession();
        var access = new ProgramAccess(accounts, db);
        var login = new LoginController(staffService, null!, accounts, db, access, null!, null!,
            NullLogger<LoginController>.Instance)
        {
            ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = session } }
        };
        check(await login.Index(lecturer.Username, password, "/Program") is RedirectToActionResult
                { ControllerName: "Academic", ActionName: "Index" } &&
            await access.Load(session) && access.ActorId == lecturer.Id &&
            access.AcademicDepartmentId == department.Id && access.Role == ProgramRoles.AcademicStaff,
            "Öğretim elemanı kendi hesabıyla akademik alana giriş yapar");
        check(access.AvailableAcademicRoles.SequenceEqual([ProgramRoles.AcademicStaff, ProgramRoles.DepartmentHead]) &&
            !await access.SwitchAcademicRoleAsync(session, ProgramRoles.DepartmentDeputy) &&
            !await access.SwitchAcademicRoleAsync(session, ProgramRoles.TechnicalAdmin),
            "Rol listesi yalnızca kendi bölümündeki yetkiyi içerir ve sahte geçişleri reddeder");
        check(await access.SwitchAcademicRoleAsync(session, ProgramRoles.DepartmentHead) &&
            access.ActorId == lecturer.Id && access.Role == ProgramRoles.DepartmentHead &&
            await accounts.Staff.AnyAsync(s => s.Id == lecturer.Id && s.Role == ProgramRoles.AcademicStaff),
            "Bölüm başkanı yetkisine aynı kalıcı personel hesabıyla geçilir");

        session.SetString(LoginController.AdminRoleKey, ProgramRoles.TechnicalAdmin);
        check(await PassFilterAsync(session, "Admin") is (403, false) &&
            LoginController.GetAdminRole(session) == ProgramRoles.DepartmentHead &&
            await PassFilterAsync(session, "Program") is (403, false) &&
            await PassFilterAsync(session, "ProgramAccounting") is (403, false) &&
            await PassFilterAsync(session, "Academic") is (null, true),
            "İstek filtresi gerçek rolü yeniden hesaplar ve akademik oturumu kendi alanıyla sınırlar");
        var home = new HomeController(NullLogger<HomeController>.Instance)
        {
            ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = session } }
        };
        check(home.Index() is RedirectToActionResult { ControllerName: "Academic", ActionName: "Index" },
            "Akademik oturumun ana sayfa bağlantısı akademik alana yönlendirir");

        check(await access.SwitchAcademicRoleAsync(session, ProgramRoles.AcademicStaff) &&
            await access.Load(session) && access.Role == ProgramRoles.AcademicStaff &&
            access.ActorId == lecturer.Id,
            "Bölüm başkanı, oturumu kapatmadan öğretim elemanı rolüne döner");
        check(await access.SwitchAcademicRoleAsync(session, ProgramRoles.DepartmentHead) &&
            await login.Index(lecturer.Username, password) is RedirectToActionResult
                { ControllerName: "Academic" } &&
            await access.Load(session) && access.Role == ProgramRoles.AcademicStaff,
            "Yeni giriş önceki oturumun seçili bölüm yetkisini temizler");

        var deputySession = SessionFor(deputy);
        check(await access.SwitchAcademicRoleAsync(deputySession, ProgramRoles.DepartmentDeputy) &&
            access.ActorId == deputy.Id && access.Role == ProgramRoles.DepartmentDeputy &&
            !await access.SwitchAcademicRoleAsync(deputySession, ProgramRoles.DepartmentHead) &&
            !await access.SwitchAcademicRoleAsync(SessionFor(unassigned), ProgramRoles.DepartmentHead),
            "Başkan yardımcısı sadece kendi ikinci rolüne geçebilir");

        check(await access.SwitchAcademicRoleAsync(session, ProgramRoles.DepartmentHead),
            "Aktif bölüm başkanı yetkisi kullanılabilir");
        db.DepartmentLeadership.Remove(headGrant);
        await db.SaveChangesAsync();
        check(await PassFilterAsync(session, "Academic") is (null, true) &&
            LoginController.GetAdminRole(session) == ProgramRoles.AcademicStaff &&
            !await access.SwitchAcademicRoleAsync(session, ProgramRoles.DepartmentHead) &&
            access.ActorId == lecturer.Id,
            "Kaldırılan bölüm başkanlığı bir sonraki istekte öğretim elemanına düşer");

        deputy.IsActive = false;
        await accounts.SaveChangesAsync();
        check(await PassFilterAsync(deputySession, "Academic") is (401, false) &&
            !LoginController.IsAdminLoggedIn(deputySession) &&
            await staffService.AuthenticateAsync(legacyHead.Username, password) is null &&
            await staffService.AuthenticateAsync(foreign.Username, password) is null,
            "Pasif hesap, eski bölüm başkanı ve kapsam dışı fakülte yeni akademik oturuma erişemez");
    }
}
