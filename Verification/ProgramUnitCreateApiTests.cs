using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

internal static class ProgramUnitCreateApiTests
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
        await using var accountConnection = new SqliteConnection("Data Source=:memory:");
        await accountConnection.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlite(programConnection).Options);
        await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(accountConnection).Options);
        await db.Database.EnsureCreatedAsync();
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync(
            "CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        SqlStaffEntity Staff(string name, string role) => new()
        {
            Id = Guid.NewGuid(), Username = name + "@selcuk.edu.tr", FullName = name,
            Role = role, Faculty = ProgramRoles.ProgramFaculty, IsActive = true
        };
        var secretary = Staff("unit-secretary", ProgramRoles.Secretary);
        var managerA = Staff("unit-manager-a", ProgramRoles.UnitResponsible);
        var managerB = Staff("unit-manager-b", ProgramRoles.UnitResponsible);
        var worker = Staff("unit-worker", ProgramRoles.ResponsibleStaff);
        var inactiveWorker = Staff("unit-worker-inactive", ProgramRoles.ResponsibleStaff);
        inactiveWorker.IsActive = false;
        var foreignWorker = Staff("unit-worker-foreign", ProgramRoles.ResponsibleStaff);
        foreignWorker.Faculty = "Edebiyat Fakültesi";
        accounts.Staff.AddRange(secretary, managerA, managerB, worker, inactiveWorker, foreignWorker);
        var student = new ProgramStudent
        {
            TcNo = "10000009803", StudentNo = "233301983", Name = "Birim Öğrencisi",
            Faculty = ProgramRoles.ProgramFaculty, Department = "Bilgisayar Mühendisliği",
            Email = "unit-student@example.invalid"
        };
        var department = new ProgramDepartment
        { Name = "Bilgisayar Mühendisliği", Faculty = ProgramRoles.ProgramFaculty };
        student.DepartmentId = department.Id;
        var originalUnit = new ProgramWorkUnit
        { Name = "Mevcut Çalışma Yeri", Code = "OLD-WORK", Faculty = ProgramRoles.ProgramFaculty };
        var participation = new Participation
        { StudentId = student.Id, Start = new(2026, 10, 1), UnitId = originalUnit.Id, Unit = originalUnit.Name };
        db.Departments.Add(department);
        db.Units.Add(originalUnit);
        db.Students.Add(student);
        db.Participations.Add(participation);
        db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment
        { ParticipationId = participation.Id, UnitId = originalUnit.Id, Kind = "Actual", From = new(2026, 10, 1) });
        await accounts.SaveChangesAsync();
        await db.SaveChangesAsync();
        var studentAccount = new SqlStudentEntity
        { Id = Guid.NewGuid(), StudentNo = student.StudentNo, TcNo = student.TcNo,
          StudentEmail = student.Email, Faculty = student.Faculty };
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink
        { AccountId = studentAccount.Id, ProgramStudentId = student.Id, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();

        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 23, 10, 0, 0, TimeSpan.FromHours(3)));
        MemorySession Session(Guid id, bool isStudent = false)
        {
            var session = new MemorySession();
            if (isStudent) session.SetString(IskurController.StudentIdKey, id.ToString());
            else
            {
                session.SetString(LoginController.AdminSessionKey, "true");
                session.SetString("StaffId", id.ToString());
            }
            return session;
        }
        async Task<ProgramAccess> Access(Guid id)
        {
            var access = new ProgramAccess(accounts, db, clock);
            Check(await access.Load(Session(id)), "Staff role loads from current account");
            return access;
        }
        UnitHierarchyController Mvc(ProgramAccess access, Guid id)
        {
            var context = new DefaultHttpContext { Session = Session(id) };
            var controller = new UnitHierarchyController(db, accounts, access, clock,
                NullLogger<UnitHierarchyController>.Instance)
            { ControllerContext = new ControllerContext { HttpContext = context } };
            controller.TempData = new TempDataDictionary(context, new MemoryTempData());
            return controller;
        }

        var secretaryMvc = Mvc(await Access(secretary.Id), secretary.Id);
        Check(await secretaryMvc.CreateUpperUnit("  Dış Birim  ", " ex-1 ",
            "  Kampüs dışı çalışma yeri  ", true, department.Id, managerA.Id,
            "2026-2027", new(2026, 10, 1), null) is RedirectToActionResult,
            "MVC creates upper unit through shared service");
        var outside = await db.Units.SingleAsync(u => u.Code == "EX-1");
        Check(outside.Name == "Dış Birim" && outside.OutsideFaculty &&
              outside.AttendanceMethod == "Signature" && outside.LocationType == "Outside" &&
              outside.AcademicDepartmentId == department.Id,
            "Upper unit normalization and signature location rule hold");
        Check(await db.UnitStaffAssignments.AnyAsync(a => a.UnitId == outside.Id &&
              a.StaffId == managerA.Id && a.Role == ProgramRoles.UnitResponsible &&
              a.Period == "2026-2027" && a.From == new DateOnly(2026, 10, 1) &&
              a.AssignedBy == secretary.Id),
            "Initial responsible person retains period and effective date");
        Check(await db.StudentUnitAssignments.AnyAsync(a => a.ParticipationId == participation.Id &&
              a.UnitId == outside.Id && a.Kind == "Initial") &&
              await db.StudentUnitAssignments.AnyAsync(a => a.ParticipationId == participation.Id &&
              a.UnitId == originalUnit.Id && a.Kind == "Actual") &&
              (await db.Participations.SingleAsync()).UnitId == originalUnit.Id,
            "Initial responsibility does not change the actual workplace");

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramUnitCreateApiController).Assembly);
        builder.Services.AddSingleton(db);
        builder.Services.AddSingleton(accounts);
        builder.Services.AddSingleton<TimeProvider>(clock);
        builder.Services.AddScoped<ProgramAccess>();
        builder.Services.AddDistributedMemoryCache();
        builder.Services.AddAntiforgery();
        builder.Services.AddSession();
        await using var app = builder.Build();
        app.UseRouting();
        app.UseSession();
        app.MapGet("/_test/login/{role}", (HttpContext context, string role) =>
        {
            if (role == "student") context.Session.SetString(IskurController.StudentIdKey,
                studentAccount.Id.ToString());
            else
            {
                context.Session.SetString(LoginController.AdminSessionKey, "true");
                var id = role switch
                { "secretary" => secretary.Id, "manager-a" => managerA.Id, _ => managerB.Id };
                context.Session.SetString("StaffId", id.ToString());
            }
            return Results.Ok();
        });
        app.MapGet("/_test/csrf", (HttpContext context, [FromServices] IAntiforgery anti) =>
            anti.GetAndStoreTokens(context).RequestToken!);
        app.MapControllers();
        await app.StartAsync();
        var baseUri = new Uri(app.Urls.Single());
        const string upperPath = "/api/v1/birimler";
        var upperRequest = new UpperUnitCreateRequest("  İç Birim  ", " in-1 ", "  Fakülte A Blok  ",
            "FAKULTE_ICI", "KAREKOD", null, managerB.Id,
            "2026-2027", new(2026, 10, 1), new(2027, 8, 31));
        async Task<(HttpClient Client, string Token)> Login(string role)
        {
            var client = new HttpClient(new HttpClientHandler { UseCookies = true })
            { BaseAddress = baseUri };
            using var login = await client.GetAsync("/_test/login/" + role);
            return (client, await client.GetStringAsync("/_test/csrf"));
        }
        static async Task<HttpResponseMessage> Post(HttpClient client, string path,
            object body, string? token = null)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, path)
            { Content = JsonContent.Create(body) };
            if (token is not null)
                message.Headers.TryAddWithoutValidation("RequestVerificationToken", token);
            return await client.SendAsync(message);
        }
        var (secretaryClient, secretaryToken) = await Login("secretary");
        using var withoutToken = await Post(secretaryClient, upperPath, upperRequest);
        Check(withoutToken.StatusCode == HttpStatusCode.BadRequest &&
              await db.Units.CountAsync() == 2,
            "Upper-unit HTTP POST without CSRF token writes nothing");
        Check(typeof(ProgramUnitCreateApiController).GetMethod("CreateUpper")!
                  .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null &&
              typeof(ProgramUnitCreateApiController).GetMethod("CreateChild")!
                  .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null,
            "Both write endpoints require ASP.NET antiforgery validation");
        using var upperCreated = await Post(secretaryClient, upperPath, upperRequest, secretaryToken);
        Check(upperCreated.StatusCode == HttpStatusCode.Created &&
              upperCreated.Headers.Location?.OriginalString.EndsWith("/agac") == true,
            "Secretary API creates a unit with a read-resource Location");
        using var upperJson = JsonDocument.Parse(await upperCreated.Content.ReadAsStringAsync());
        var insideId = upperJson.RootElement.GetProperty("birimKimligi").GetGuid();
        var inside = await db.Units.SingleAsync(u => u.Id == insideId);
        Check(inside.Code == "IN-1" && inside.Name == "İç Birim" &&
              !inside.OutsideFaculty && inside.AttendanceMethod == "QR" &&
              upperJson.RootElement.GetProperty("baslangicTarihi").GetString() == "2026-10-01" &&
              upperJson.RootElement.GetProperty("sorumluPersonelKimligi").GetGuid() == managerB.Id &&
              upperJson.RootElement.GetProperty("sorumluAtamaKimligi").GetGuid() != Guid.Empty &&
              upperJson.RootElement.GetProperty("bolumKapsamindakiOgrenciSayisi").GetInt32() == 0,
            "API stores inside QR unit and dated initial manager");
        using var tree = await secretaryClient.GetAsync(upperCreated.Headers.Location);
        Check(tree.StatusCode == HttpStatusCode.OK,
            "Created Location resolves to the authorized unit tree");
        using var duplicate = await Post(secretaryClient, upperPath,
            upperRequest with { Ad = "Başka Ad" }, secretaryToken);
        Check(duplicate.StatusCode == HttpStatusCode.Conflict &&
              await db.Units.CountAsync(u => u.Code == "IN-1") == 1,
            "Duplicate code is a conflict without a duplicate record");
        using var mismatch = await Post(secretaryClient, upperPath,
            upperRequest with { Ad = "Yanlış Yöntem", BirimKodu = "WRONG", DevamYontemi = "IMZA" },
            secretaryToken);
        Check(mismatch.StatusCode == HttpStatusCode.BadRequest &&
              !await db.Units.AnyAsync(u => u.Code == "WRONG"),
            "Inside unit cannot request the outside signature method");
        using var inactive = await Post(secretaryClient, upperPath,
            upperRequest with { Ad = "Geçersiz Sorumlu", BirimKodu = "NO-STAFF",
                SorumluPersonelKimligi = Guid.NewGuid() }, secretaryToken);
        Check(inactive.StatusCode == HttpStatusCode.BadRequest &&
              !await db.Units.AnyAsync(u => u.Code == "NO-STAFF"),
            "Unregistered responsible person cannot be assigned");
        using var badDate = await Post(secretaryClient, upperPath,
            upperRequest with { Ad = "Yanlış Tarih", BirimKodu = "BAD-DATE",
                BaslangicTarihi = new DateOnly(2026, 8, 31) }, secretaryToken);
        Check(badDate.StatusCode == HttpStatusCode.BadRequest &&
              !await db.Units.AnyAsync(u => u.Code == "BAD-DATE"),
            "Initial responsibility must fall within the stated period");

        var (managerClient, managerToken) = await Login("manager-a");
        var childRequest = new ChildUnitCreateRequest("  İç Alt Birim  ", " ex-1-a ",
            "  Arşiv odası  ", "2026-2027", "FAKULTE_ICI", "KAREKOD",
            worker.Id, new DateOnly(2026, 11, 23), null);
        var childPath = $"/api/v1/birimler/{outside.Id}/alt-birimler";
        using var childNoToken = await Post(managerClient, childPath, childRequest);
        Check(childNoToken.StatusCode == HttpStatusCode.BadRequest &&
              !await db.Units.AnyAsync(u => u.Code == "EX-1-A"),
            "Child-unit HTTP POST without CSRF token writes nothing");
        using var childCreated = await Post(managerClient, childPath, childRequest, managerToken);
        Check(childCreated.StatusCode == HttpStatusCode.Created &&
              childCreated.Headers.Location?.OriginalString.EndsWith("/agac") == true,
            "Assigned unit manager creates a child through HTTP");
        using var childJson = JsonDocument.Parse(await childCreated.Content.ReadAsStringAsync());
        var childId = childJson.RootElement.GetProperty("birimKimligi").GetGuid();
        var child = await db.Units.SingleAsync(u => u.Id == childId);
        Check(child.ParentUnitId == outside.Id && child.Code == "EX-1-A" &&
              child.AttendanceMethod == "QR" && !child.OutsideFaculty &&
              childJson.RootElement.GetProperty("baslangicTarihi").GetString() == "2026-11-23" &&
              childJson.RootElement.GetProperty("sorumluPersonelKimligi").GetGuid() == worker.Id &&
              childJson.RootElement.GetProperty("sorumluAtamaKimligi").GetGuid() != Guid.Empty &&
              await db.UnitStaffAssignments.AnyAsync(a => a.Id ==
                  childJson.RootElement.GetProperty("sorumluAtamaKimligi").GetGuid() &&
                  a.UnitId == childId && a.StaffId == worker.Id &&
                  a.Role == ProgramRoles.ResponsibleStaff && a.Period == "2026-2027" &&
                  a.From == new DateOnly(2026, 11, 23) && a.AssignedBy == managerA.Id),
            "Child uses its own QR location and atomically records dated responsible staff");
        using var wrongMethod = await Post(managerClient, childPath,
            childRequest with { Ad = "Yanlış Devam", BirimKodu = "BAD-METHOD",
                DevamYontemi = "IMZA" }, managerToken);
        Check(wrongMethod.StatusCode == HttpStatusCode.BadRequest &&
              !await db.Units.AnyAsync(u => u.Code == "BAD-METHOD"),
            "Child location and attendance method must match");
        using var wrongRole = await Post(managerClient, childPath,
            childRequest with { Ad = "Yanlış Rol", BirimKodu = "BAD-ROLE",
                SorumluPersonelKimligi = managerB.Id }, managerToken);
        Check(wrongRole.StatusCode == HttpStatusCode.BadRequest &&
              !await db.Units.AnyAsync(u => u.Code == "BAD-ROLE"),
            "Child responsible person must be an active local RESPONSIBLE_STAFF account");
        using var inactiveStaff = await Post(managerClient, childPath,
            childRequest with { Ad = "Pasif Personel", BirimKodu = "INACTIVE-STAFF",
                SorumluPersonelKimligi = inactiveWorker.Id }, managerToken);
        Check(inactiveStaff.StatusCode == HttpStatusCode.BadRequest &&
              !await db.Units.AnyAsync(u => u.Code == "INACTIVE-STAFF"),
            "Inactive responsible staff cannot be assigned to a new child");
        using var foreignStaff = await Post(managerClient, childPath,
            childRequest with { Ad = "Dış Fakülte Personeli", BirimKodu = "FOREIGN-STAFF",
                SorumluPersonelKimligi = foreignWorker.Id }, managerToken);
        Check(foreignStaff.StatusCode == HttpStatusCode.BadRequest &&
              !await db.Units.AnyAsync(u => u.Code == "FOREIGN-STAFF"),
            "Other faculty staff cannot be assigned to a new child");
        using var missingStaff = await Post(managerClient, childPath,
            childRequest with { Ad = "Eksik Personel", BirimKodu = "NO-WORKER",
                SorumluPersonelKimligi = Guid.Empty }, managerToken);
        Check(missingStaff.StatusCode == HttpStatusCode.BadRequest &&
              !await db.Units.AnyAsync(u => u.Code == "NO-WORKER"),
            "API cannot create a child without its initial responsible staff");
        using var pastAssignment = await Post(managerClient, childPath,
            childRequest with { Ad = "Geçmiş Atama", BirimKodu = "PAST-WORKER",
                BaslangicTarihi = new DateOnly(2026, 11, 22) }, managerToken);
        Check(pastAssignment.StatusCode == HttpStatusCode.BadRequest &&
              !await db.Units.AnyAsync(u => u.Code == "PAST-WORKER"),
            "Child initial responsibility cannot start before today");
        using var childTree = await managerClient.GetAsync(childCreated.Headers.Location);
        Check(childTree.StatusCode == HttpStatusCode.OK,
            "Child Location resolves within the assigned manager's read scope");
        using var duplicateChild = await Post(managerClient, childPath,
            childRequest with { Ad = "Mükerrer Alt Birim" }, managerToken);
        Check(duplicateChild.StatusCode == HttpStatusCode.Conflict &&
              await db.Units.CountAsync(u => u.Code == "EX-1-A") == 1,
            "Duplicate child code cannot create a second unit");
        using var deniedForeign = await Post(managerClient,
            $"/api/v1/birimler/{insideId}/alt-birimler",
            childRequest with { Ad = "Başka Birim", BirimKodu = "CROSS" }, managerToken);
        Check(deniedForeign.StatusCode == HttpStatusCode.Forbidden &&
              !await db.Units.AnyAsync(u => u.Code == "CROSS"),
            "Manager cannot create a child under another manager's upper unit");
        var managerAssignment = await db.UnitStaffAssignments.SingleAsync(a =>
            a.UnitId == outside.Id && a.StaffId == managerA.Id);
        managerAssignment.Until = new DateOnly(2026, 12, 31);
        await db.SaveChangesAsync();
        using var deniedAfterTerm = await Post(managerClient, childPath,
            childRequest with { Ad = "Yetki Dışı Tarih", BirimKodu = "AFTER-TERM",
                BaslangicTarihi = new DateOnly(2027, 1, 1),
                BitisTarihi = new DateOnly(2027, 1, 31) }, managerToken);
        Check(deniedAfterTerm.StatusCode == HttpStatusCode.Forbidden &&
              !await db.Units.AnyAsync(u => u.Code == "AFTER-TERM"),
            "Child responsibility cannot outlast the manager's upper-unit assignment");
        managerAssignment.Until = null;
        await db.SaveChangesAsync();
        using var noParent = await Post(managerClient,
            $"/api/v1/birimler/{Guid.NewGuid()}/alt-birimler",
            childRequest with { Ad = "Olmayan Üst", BirimKodu = "NO-PARENT" }, managerToken);
        Check(noParent.StatusCode == HttpStatusCode.NotFound &&
              !await db.Units.AnyAsync(u => u.Code == "NO-PARENT"),
            "Unknown upper unit returns 404 without creating a child");
        using var deniedUpper = await Post(managerClient, upperPath,
            upperRequest with { Ad = "Yetkisiz Üst", BirimKodu = "UNAUTHORIZED" }, managerToken);
        Check(deniedUpper.StatusCode == HttpStatusCode.Forbidden,
            "Unit manager cannot create an upper unit");
        using var deniedChild = await Post(secretaryClient, childPath,
            childRequest with { Ad = "Sekreter Alt", BirimKodu = "SECRETARY-CHILD" }, secretaryToken);
        Check(deniedChild.StatusCode == HttpStatusCode.Forbidden,
            "Secretary cannot use the manager-only child endpoint");

        var managerBMvc = Mvc(await Access(managerB.Id), managerB.Id);
        Check(await managerBMvc.CreateChildUnit(insideId, "MVC İç Alt Birim", "IN-1-A", "1. kat",
              "2026-2027") is RedirectToActionResult &&
              await db.Units.AnyAsync(u => u.Code == "IN-1-A" && u.ParentUnitId == insideId &&
                  u.AttendanceMethod == "QR"),
            "Existing MVC child action shares service and inherits QR method");
        Check(await db.Audits.CountAsync(a => a.Action == "Üst birim oluşturuldu") == 2 &&
              await db.Audits.CountAsync(a => a.Action == "Alt birim oluşturuldu") == 2,
            "Each successful MVC/API creation has exactly one audit entry");

        var (studentClient, studentToken) = await Login("student");
        using var deniedStudent = await Post(studentClient, upperPath,
            upperRequest with { Ad = "Öğrenci Birimi", BirimKodu = "STUDENT" }, studentToken);
        Check(deniedStudent.StatusCode == HttpStatusCode.Forbidden,
            "Student cannot create a unit");
        using var anonymous = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        var anonToken = await anonymous.GetStringAsync("/_test/csrf");
        using var deniedAnonymous = await Post(anonymous, upperPath,
            upperRequest with { Ad = "Anonim Birim", BirimKodu = "ANON" }, anonToken);
        Check(deniedAnonymous.StatusCode == HttpStatusCode.Unauthorized,
            "Anonymous token-bearing request cannot create a unit");
        Check(await db.Units.CountAsync() == 5 &&
              await db.Audits.CountAsync(a => a.Action.Contains("birim oluşturuldu")) == 4,
            "Rejected requests leave unit and audit counts unchanged");
        var beforeFailedInsertUnits = await db.Units.CountAsync();
        var beforeFailedInsertAssignments = await db.UnitStaffAssignments.CountAsync();
        var beforeFailedInsertAudits = await db.Audits.CountAsync();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER fail_child_staff_insert
            BEFORE INSERT ON ProgramBirimPersonelAtamalari
            WHEN NEW.Rol = 'RESPONSIBLE_STAFF'
            BEGIN SELECT RAISE(ABORT, 'simulated assignment write failure'); END;
            """);
        using var failedAtomicWrite = await Post(managerClient, childPath,
            childRequest with { Ad = "Kesilen Kayıt", BirimKodu = "ROLLBACK-CHILD" },
            managerToken);
        Check(failedAtomicWrite.StatusCode == HttpStatusCode.Conflict &&
              !await db.Units.AsNoTracking().AnyAsync(u => u.Code == "ROLLBACK-CHILD") &&
              await db.Units.CountAsync() == beforeFailedInsertUnits &&
              await db.UnitStaffAssignments.CountAsync() == beforeFailedInsertAssignments &&
              await db.Audits.CountAsync() == beforeFailedInsertAudits,
            "Failed initial staff write rolls back child unit and audit atomically");
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER fail_child_staff_insert");
        var simpleResult = await secretaryMvc.CreateUpperUnitSimple("  Yeni Birim  ", managerB.Id,
            "2026-2027");
        var simpleError = secretaryMvc.TempData["UnitError"];
        Check(simpleResult is RedirectToActionResult &&
              simpleError == null,
            "Secretary creates an upper unit from name and initial responsible person only" +
            (simpleError == null ? "" : ": " + simpleError));
        var simpleUnit = await db.Units.AsNoTracking().SingleAsync(u => u.Name == "Yeni Birim");
        Check(Regex.IsMatch(simpleUnit.Code, "^BIRIM-[A-F0-9]{20}$") &&
              simpleUnit.Faculty == ProgramRoles.ProgramFaculty &&
              !simpleUnit.OutsideFaculty && simpleUnit.AttendanceMethod == "QR" &&
              await db.UnitStaffAssignments.AnyAsync(a => a.UnitId == simpleUnit.Id &&
                  a.StaffId == managerB.Id && a.From == new DateOnly(2026, 11, 23) &&
                  a.Period == "2026-2027"),
            "Hidden unit defaults are generated and first responsible assignment is saved");
        secretaryClient.Dispose();
        managerClient.Dispose();
        studentClient.Dispose();
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} unit-create API checks passed.");
    }
}
