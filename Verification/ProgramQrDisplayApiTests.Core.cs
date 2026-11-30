using System.Net;
using System.Text.Json;
using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

internal static partial class ProgramQrDisplayApiTests
{
    private static async Task RunCore()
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

        var clock = new MutableClock(new DateTimeOffset(2026, 11, 23, 8, 45, 0,
            TimeSpan.FromHours(3)));
        var today = new DateOnly(2026, 11, 23);
        var qrUnit = new ProgramWorkUnit
        { Faculty = ProgramRoles.ProgramFaculty, Name = "QR birimi", Code = "DISPLAY-QR" };
        var signatureUnit = new ProgramWorkUnit
        { Faculty = ProgramRoles.ProgramFaculty, Name = "İmza birimi", Code = "DISPLAY-SIGN",
          OutsideFaculty = true, LocationType = "Outside", AttendanceMethod = "Signature" };
        var otherFacultyUnit = new ProgramWorkUnit
        { Faculty = "Edebiyat Fakültesi", Name = "Diğer fakülte QR", Code = "DISPLAY-OTHER" };
        var student = new ProgramStudent
        { TcNo = "10000009804", StudentNo = "233301984", Name = "QR Öğrencisi",
          Faculty = ProgramRoles.ProgramFaculty, Department = "Bilgisayar Mühendisliği",
          Email = "display-student@example.invalid" };
        var participation = new Participation
        { Student = student, WorkUnit = qrUnit, Start = today.AddDays(-3) };
        db.Units.AddRange(qrUnit, signatureUnit, otherFacultyUnit);
        db.Participations.Add(participation);
        db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment
        { ParticipationId = participation.Id, UnitId = qrUnit.Id, Kind = "Actual", From = today.AddDays(-3) });
        QrWindow Window(ProgramWorkUnit unit, DateTimeOffset start, DateTimeOffset end) => new()
        {
            Faculty = unit.Faculty, UnitId = unit.Id, Operation = "Entry",
            Start = start, End = end, Secret = new string('A', 64)
        };
        var open = Window(qrUnit, clock.GetUtcNow().AddMinutes(-15),
            clock.GetUtcNow().AddMinutes(15));
        var closed = Window(qrUnit, clock.GetUtcNow().AddHours(7).AddMinutes(45),
            clock.GetUtcNow().AddHours(8).AddMinutes(15));
        var signature = Window(signatureUnit, open.Start, open.End);
        var foreign = Window(otherFacultyUnit, open.Start, open.End);
        db.Windows.AddRange(open, closed, signature, foreign);
        await db.SaveChangesAsync();

        SqlStaffEntity Staff(string name, string role) => new()
        { Id = Guid.NewGuid(), Username = name + "@selcuk.edu.tr", FullName = name,
          Role = role, Faculty = ProgramRoles.ProgramFaculty, IsActive = true };
        var secretary = Staff("display-secretary", ProgramRoles.Secretary);
        var manager = Staff("display-manager", ProgramRoles.UnitResponsible);
        var otherManager = Staff("display-other-manager", ProgramRoles.UnitResponsible);
        var worker = Staff("display-worker", ProgramRoles.ResponsibleStaff);
        var studentAccount = new SqlStudentEntity
        { Id = Guid.NewGuid(), StudentNo = student.StudentNo, TcNo = student.TcNo,
          StudentEmail = student.Email, Faculty = student.Faculty };
        accounts.Staff.AddRange(secretary, manager, otherManager, worker);
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink
        { AccountId = studentAccount.Id, ProgramStudentId = student.Id,
          MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();
        db.UnitStaffAssignments.AddRange(
            new ProgramUnitStaffAssignment
            { UnitId = qrUnit.Id, StaffId = manager.Id, Role = ProgramRoles.UnitResponsible,
              Period = "2026-2027", From = today.AddDays(-3) },
            new ProgramUnitStaffAssignment
            { UnitId = qrUnit.Id, StaffId = worker.Id, Role = ProgramRoles.ResponsibleStaff,
              Period = "2026-2027", From = today.AddDays(-3) });
        await db.SaveChangesAsync();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramQrDisplayApiController).Assembly);
        builder.Services.AddSingleton(db);
        builder.Services.AddSingleton(accounts);
        builder.Services.AddSingleton<TimeProvider>(clock);
        // The shared layout activates these student-only notice services for staff pages too.
        builder.Services.AddSingleton(new MemberService(null!));
        builder.Services.AddSingleton(new AttendanceService(null!));
        builder.Services.AddScoped<ProgramAccess>();
        builder.Services.AddDistributedMemoryCache();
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
                {
                    "secretary" => secretary.Id,
                    "manager" => manager.Id,
                    "worker" => worker.Id,
                    _ => otherManager.Id
                };
                context.Session.SetString("StaffId", id.ToString());
            }
            return Results.Ok();
        });
        app.MapControllers();
        app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
        await app.StartAsync();
        var origin = new Uri(app.Urls.Single());
        var currentPath = $"/api/v1/karekod-ekranlari/{open.Id}/guncel-kod";
        static HttpClient Client(Uri origin) => new(new HttpClientHandler
        { UseCookies = true, AllowAutoRedirect = false })
        { BaseAddress = origin };
        async Task<HttpClient> Login(string role)
        {
            var client = Client(origin);
            using var response = await client.GetAsync("/_test/login/" + role);
            return client;
        }

        using var anonymousClient = Client(origin);
        using var anonymous = await anonymousClient.GetAsync(currentPath);
        Check(anonymous.StatusCode == HttpStatusCode.Unauthorized &&
              !(await anonymous.Content.ReadAsStringAsync()).Contains("token"),
            "Anonymous current-code request returns 401 without a token");
        using var studentClient = await Login("student");
        using var studentDenied = await studentClient.GetAsync(currentPath);
        Check(studentDenied.StatusCode == HttpStatusCode.Forbidden &&
              !(await studentDenied.Content.ReadAsStringAsync()).Contains("token"),
            "Student session cannot read the staff display token");
        using var otherManagerClient = await Login("other-manager");
        using var outOfScope = await otherManagerClient.GetAsync(currentPath);
        Check(outOfScope.StatusCode == HttpStatusCode.Forbidden,
            "Staff without a dated scoped student cannot read another unit's QR");
        using var managerClient = await Login("manager");
        using var beforeWindow = await managerClient.GetAsync(
            $"/api/v1/karekod-ekranlari/{closed.Id}/guncel-kod");
        Check(beforeWindow.StatusCode == HttpStatusCode.BadRequest &&
              (await beforeWindow.Content.ReadAsStringAsync()).Contains("QR zaman aralığı kapalı"),
            "Closed future window returns the existing closed-window error");
        using var missingWindow = await managerClient.GetAsync(
            $"/api/v1/karekod-ekranlari/{Guid.NewGuid()}/guncel-kod");
        Check(missingWindow.StatusCode == HttpStatusCode.Forbidden,
            "Unknown window does not reveal its existence");
        using var signatureDenied = await managerClient.GetAsync(
            $"/api/v1/karekod-ekranlari/{signature.Id}/guncel-kod");
        using var foreignDenied = await managerClient.GetAsync(
            $"/api/v1/karekod-ekranlari/{foreign.Id}/guncel-kod");
        Check(signatureDenied.StatusCode == HttpStatusCode.Forbidden &&
              foreignDenied.StatusCode == HttpStatusCode.Forbidden,
            "Signature and other-faculty windows never expose a QR token");

        using var managerCurrent = await managerClient.GetAsync(currentPath);
        Check(managerCurrent.StatusCode == HttpStatusCode.OK &&
              managerCurrent.Headers.CacheControl?.NoStore == true &&
              managerCurrent.Headers.CacheControl?.Private == true &&
              managerCurrent.Headers.TryGetValues("Referrer-Policy", out var policies) &&
              policies.Contains("no-referrer"),
            "Authorized current code is private and cannot be cached or referred");
        using var currentJson = JsonDocument.Parse(await managerCurrent.Content.ReadAsStringAsync());
        var firstToken = currentJson.RootElement.GetProperty("token").GetString()!;
        var firstUrl = currentJson.RootElement.GetProperty("url").GetString()!;
        var firstExpiry = currentJson.RootElement.GetProperty("expires").GetInt64();
        var bucketEnd = (clock.GetUtcNow().ToUnixTimeSeconds() /
            ProgramRules.QrTokenLifetimeSeconds + 1) * ProgramRules.QrTokenLifetimeSeconds;
        Check(firstToken == ProgramRules.Token(open, clock.GetUtcNow()) &&
              firstExpiry == Math.Min(open.End.ToUnixTimeSeconds(), bucketEnd) &&
              firstUrl.Contains(firstToken) &&
              currentJson.RootElement.GetProperty("svg").GetString()!.Contains("<svg") &&
              !currentJson.RootElement.TryGetProperty("secret", out _),
            "Open display returns current 20-second code, URL, SVG and expiry without secret");
        using var displayPage = await managerClient.GetAsync($"/Program/Qr?id={open.Id}");
        var displayHtml = await displayPage.Content.ReadAsStringAsync();
        Check(displayPage.StatusCode == HttpStatusCode.OK &&
              displayHtml.Contains("data-token-url="),
            "Existing staff QR page still points to its current-token endpoint");
        using var mvcCurrent = await managerClient.GetAsync($"/Program/Token?id={open.Id}");
        Check(mvcCurrent.StatusCode == HttpStatusCode.OK &&
              mvcCurrent.Headers.CacheControl?.NoStore == true,
            "Existing MVC QR token endpoint remains available to scoped staff");
        using var mvcJson = JsonDocument.Parse(await mvcCurrent.Content.ReadAsStringAsync());
        Check(mvcJson.RootElement.GetProperty("token").GetString() == firstToken &&
              mvcJson.RootElement.GetProperty("expires").GetInt64() == firstExpiry &&
              mvcJson.RootElement.GetProperty("url").GetString() == firstUrl &&
              mvcJson.RootElement.GetProperty("svg").GetString() ==
                  currentJson.RootElement.GetProperty("svg").GetString(),
            "MVC QR display and REST current-code endpoint share one result");
        using var studentMvcDenied = await studentClient.GetAsync($"/Program/Token?id={open.Id}");
        Check(studentMvcDenied.StatusCode == HttpStatusCode.Forbidden,
            "Existing MVC token endpoint also denies students");
        using var workerClient = await Login("worker");
        using var workerCurrent = await workerClient.GetAsync(currentPath);
        Check(workerCurrent.StatusCode == HttpStatusCode.OK,
            "Dated responsible staff with scoped active student can display QR");
        using var secretaryClient = await Login("secretary");
        using var secretaryCurrent = await secretaryClient.GetAsync(currentPath);
        Check(secretaryCurrent.StatusCode == HttpStatusCode.OK,
            "Faculty secretary can display QR for an active internal unit");

        clock.Now = clock.GetUtcNow().AddSeconds(20);
        using var rotated = await managerClient.GetAsync(currentPath);
        using var rotatedJson = JsonDocument.Parse(await rotated.Content.ReadAsStringAsync());
        var secondToken = rotatedJson.RootElement.GetProperty("token").GetString()!;
        Check(rotated.StatusCode == HttpStatusCode.OK && secondToken != firstToken &&
              !ProgramRules.ValidToken(open, firstToken, clock.GetUtcNow()) &&
              ProgramRules.ValidToken(open, secondToken, clock.GetUtcNow()),
            "At the 20-second boundary a new code replaces the expired one");
        clock.Now = open.End;
        using var afterWindow = await managerClient.GetAsync(currentPath);
        Check(afterWindow.StatusCode == HttpStatusCode.BadRequest &&
              !(await afterWindow.Content.ReadAsStringAsync()).Contains(secondToken),
            "At the exclusive window end no code is disclosed");
        Check(await db.Audits.CountAsync() == 0,
            "Current-code and MVC display reads do not write an audit record");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} QR-display API checks passed.");
    }

    private sealed class MutableClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
