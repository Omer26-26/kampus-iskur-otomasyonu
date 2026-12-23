using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

internal static class AcademicLeadershipTests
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

        const string faculty = ProgramRoles.ProgramFaculty;
        var department = new ProgramDepartment { Faculty = faculty, Name = "Bilgisayar Mühendisliği" };
        var other = new ProgramDepartment { Faculty = faculty, Name = "Makine Mühendisliği" };
        SqlStaffEntity Staff(string name, string role, string section = "", bool active = true) => new()
        {
            Id = Guid.NewGuid(), Username = name + "@selcuk.edu.tr", FullName = name,
            Role = role, Faculty = faculty, Department = section, IsActive = active
        };
        var secretary = Staff("sekreter", ProgramRoles.Secretary);
        var chair = Staff("baskan", ProgramRoles.AcademicStaff, department.Name);
        var deputy = Staff("yardimci", ProgramRoles.AcademicStaff, department.Name);
        var secondDeputy = Staff("ikinci", ProgramRoles.AcademicStaff, department.Name);
        var outside = Staff("makine", ProgramRoles.AcademicStaff, other.Name);
        var inactive = Staff("pasif", ProgramRoles.AcademicStaff, department.Name, active: false);
        var unit = Staff("birim", ProgramRoles.UnitResponsible, department.Name);
        accounts.Staff.AddRange(secretary, chair, deputy, secondDeputy, outside, inactive, unit);
        await accounts.SaveChangesAsync();

        var clock = new FrozenClock(new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero));
        var today = ProgramRules.Today(clock.GetUtcNow());
        db.Departments.AddRange(department, other);
        db.Courses.AddRange(
            new ProgramCourse { DepartmentId = department.Id, Name = "Algoritmalar", Code = "B1", Term = "Güz", StartsOn = today.AddDays(-1), EndsOn = today.AddDays(1) },
            new ProgramCourse { DepartmentId = other.Id, Name = "Termodinamik", Code = "M1", Term = "Güz", StartsOn = today.AddDays(-1), EndsOn = today.AddDays(1) });
        await db.SaveChangesAsync();

        static MemorySession Session(SqlStaffEntity staff)
        {
            var session = new MemorySession();
            session.SetString(LoginController.AdminSessionKey, "true");
            session.SetString(LoginController.AdminRoleKey, staff.Role);
            session.SetString("StaffId", staff.Id.ToString());
            session.SetString("StaffFullName", staff.FullName);
            return session;
        }

        AcademicController Controller(MemorySession session)
        {
            var context = new DefaultHttpContext { Session = session };
            return new AcademicController(db, accounts, new ProgramAccess(accounts, db, clock), clock)
            {
                ControllerContext = new ControllerContext { HttpContext = context },
                TempData = new TempDataDictionary(context, new MemoryTempData())
            };
        }

        var management = Controller(Session(secretary));
        var lecturerSession = Session(chair);
        var lecturer = Controller(lecturerSession);
        var overview = (AcademicManagementPage)((ViewResult)await management.Manage(department.Id)).Model!;
        check(overview.Lecturers.Select(p => p.Id).ToHashSet().SetEquals([chair.Id, deputy.Id, secondDeputy.Id]),
            "Bölüm yönetimi başkan adaylarını yalnız aktif bölüm öğretim elemanlarından seçer");
        check(await lecturer.Manage(department.Id) is StatusCodeResult { StatusCode: 403 },
            "Öğretim elemanı bölüm yönetimi formuna erişemez");
        await management.SaveLeadership(department.Id, outside.Id, [inactive.Id, unit.Id], overview.Revision);
        check(await db.DepartmentLeadership.CountAsync() == 0, "Bölüm dışı ve uygun olmayan personel yönetici atanamaz");
        await management.SaveLeadership(department.Id, chair.Id, [chair.Id], overview.Revision);
        check(await db.DepartmentLeadership.CountAsync() == 0, "Bir kişi aynı bölümde hem başkan hem yardımcı atanamaz");
        await management.SaveLeadership(department.Id, chair.Id, [deputy.Id, secondDeputy.Id], overview.Revision);
        var saved = (AcademicManagementPage)((ViewResult)await management.Manage(department.Id)).Model!;
        check(saved.HeadId == chair.Id && saved.DeputyIds.ToHashSet().SetEquals([deputy.Id, secondDeputy.Id]) &&
            await db.Audits.AnyAsync(a => a.Action == "Bölüm yönetimi güncellendi"), "Bir başkan ve birden fazla yardımcı birlikte kaydedilir");
        var own = (AcademicRolePage)((ViewResult)await lecturer.Index()).Model!;
        check(own.Role == ProgramRoles.AcademicStaff && own.Leadership.Count == 3 &&
            own.FacultyStaff.Count == 0 && own.CourseCount == 0, "Öğretim elemanı ekranı bölüm yönetimi özetini açmaz");
        check(await lecturer.SwitchRole(ProgramRoles.DepartmentHead) is RedirectToActionResult,
            "Atanmış başkan aynı oturumda bölüm başkanı rolüne geçebilir");
        var leader = (AcademicRolePage)((ViewResult)await lecturer.Index()).Model!;
        check(leader.Role == ProgramRoles.DepartmentHead && leader.DepartmentId == department.Id &&
            leader.CourseCount == 1 && leader.FacultyStaff.Count == 3, "Başkan ekranı yalnız kendi bölümünün özetini gösterir");
        check(await lecturer.SaveLeadership(department.Id, outside.Id, [], saved.Revision)
            is StatusCodeResult { StatusCode: 403 }, "Başkan kendi veya başka bölümün yetkilerini yönetemez");

        await management.SaveLeadership(department.Id, deputy.Id, [chair.Id], overview.Revision);
        check(await db.DepartmentLeadership.AnyAsync(a => a.StaffId == chair.Id && a.Role == ProgramRoles.DepartmentHead),
            "Eski form güncel bölüm atamalarını ezemez");
        await management.SaveLeadership(department.Id, deputy.Id, [chair.Id], saved.Revision);
        var reassigned = (AcademicManagementPage)((ViewResult)await management.Manage(department.Id)).Model!;
        var after = (AcademicRolePage)((ViewResult)await lecturer.Index()).Model!;
        check(reassigned.HeadId == deputy.Id && reassigned.DeputyIds.SequenceEqual([chair.Id]) &&
            after.Role == ProgramRoles.AcademicStaff && after.AvailableRoles.Contains(ProgramRoles.DepartmentDeputy),
            "Başkan ve yardımcı yer değişince eski başkan yetkisi bir sonraki istekte kapanır");
    }
}
