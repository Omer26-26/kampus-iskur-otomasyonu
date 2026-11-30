using System.Net;
using System.Net.Http.Json;
using System.Reflection;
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
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

internal static class QrScanApiTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("FAIL: " + name);
            checks++;
        }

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
        await accounts.Database.ExecuteSqlRawAsync(
            "CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var today = new DateOnly(2026, 11, 23);
        var clock = new MutableQrClock(new DateTimeOffset(2026, 11, 23, 8, 45, 0,
            TimeSpan.FromHours(3)));
        var unit = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Fakülte içi test birimi", Code = "QR-TEST", Active = true,
            AttendanceMethod = "QR", OutsideFaculty = false };
        var student = new ProgramStudent { TcNo = "10000009801", StudentNo = "233301981",
            Name = "QR Öğrencisi", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Test", Email = "qr-student@example.invalid" };
        var otherStudent = new ProgramStudent { TcNo = "10000009802", StudentNo = "233301982",
            Name = "Başka Öğrenci", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Test", Email = "qr-other@example.invalid" };
        var ownDay = new PlannedDay { Date = today, Hours = 3.75m,
            Slot = "Öğleden sonra", StartTime = new TimeOnly(13, 0),
            EndTime = new TimeOnly(16, 45) };
        var foreignDay = new PlannedDay { Date = today, Hours = 7.5m };
        var ownParticipation = new Participation { Student = student, WorkUnit = unit,
            Start = today.AddDays(-10) };
        var foreignParticipation = new Participation { Student = otherStudent, WorkUnit = unit,
            Start = today.AddDays(-10) };
        db.Plans.AddRange(
            new MonthlyPlan { Participation = ownParticipation, Year = today.Year,
                Month = today.Month, State = "Onaylandı", Days = [ownDay] },
            new MonthlyPlan { Participation = foreignParticipation, Year = today.Year,
                Month = today.Month, State = "Onaylandı", Days = [foreignDay] });
        var groupId = Guid.NewGuid();
        var entryWindow = new QrWindow { Faculty = ProgramRoles.ProgramFaculty,
            UnitId = unit.Id, GroupId = groupId, Operation = "Entry",
            Start = clock.GetUtcNow().AddMinutes(-15),
            End = clock.GetUtcNow().AddMinutes(15), Secret = new string('A', 64) };
        var exitWindow = new QrWindow { Faculty = ProgramRoles.ProgramFaculty,
            UnitId = unit.Id, GroupId = groupId, Operation = "Exit",
            Start = clock.GetUtcNow().AddHours(7).AddMinutes(45),
            End = clock.GetUtcNow().AddHours(8).AddMinutes(15), Secret = new string('B', 64) };
        db.Windows.AddRange(entryWindow, exitWindow);
        await db.SaveChangesAsync();
        var account = new SqlStudentEntity { Id = Guid.NewGuid(),
            StudentNo = student.StudentNo, TcNo = student.TcNo,
            StudentEmail = student.Email, Faculty = student.Faculty };
        var secretary = new SqlStaffEntity { Id = Guid.NewGuid(),
            Username = "qr-secretary@selcuk.edu.tr", FullName = "Sekreter",
            Role = ProgramRoles.Secretary, Faculty = ProgramRoles.ProgramFaculty,
            IsActive = true };
        accounts.Students.Add(account);
        accounts.Staff.Add(secretary);
        accounts.AccountLinks.Add(new StudentAccountLink { AccountId = account.Id,
            ProgramStudentId = student.Id, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();

        Check(typeof(ProgramQrScanApiController).GetMethod(nameof(ProgramQrScanApiController.Scan))!
            .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null,
            "QR write route requires antiforgery validation");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramQrScanApiController).Assembly);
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
                account.Id.ToString());
            else
            {
                context.Session.SetString(LoginController.AdminSessionKey, "true");
                context.Session.SetString("StaffId", secretary.Id.ToString());
            }
            return Results.Ok();
        });
        app.MapGet("/_test/csrf", (HttpContext context, [Microsoft.AspNetCore.Mvc.FromServices]
            IAntiforgery antiforgery) => antiforgery.GetAndStoreTokens(context).RequestToken!);
        app.MapControllers();
        await app.StartAsync();
        var origin = new Uri(app.Urls.Single());
        var path = $"/api/v1/plan-gunleri/{ownDay.Id}/karekod-okutmalari";
        var entryToken = ProgramRules.Token(entryWindow, clock.GetUtcNow());
        using var anonymous = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = origin };
        using var anonymousResult = await anonymous.PostAsJsonAsync(path,
            new ProgramQrScanRequest(entryToken));
        Check(anonymousResult.StatusCode == HttpStatusCode.BadRequest ||
              anonymousResult.StatusCode == HttpStatusCode.Unauthorized,
            "Anonymous scan is rejected before writing");
        using var client = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = origin };
        await client.GetAsync("/_test/login/student");
        using var noCsrf = await client.PostAsJsonAsync(path,
            new ProgramQrScanRequest(entryToken));
        Check(noCsrf.StatusCode == HttpStatusCode.BadRequest &&
              await db.Attendance.CountAsync() == 0,
            "Scan without CSRF token cannot write attendance");
        var csrf = await client.GetStringAsync("/_test/csrf");
        async Task<HttpResponseMessage> Post(HttpClient caller, string target, string token,
            string requestToken)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, target)
            { Content = JsonContent.Create(new ProgramQrScanRequest(token)) };
            message.Headers.TryAddWithoutValidation("RequestVerificationToken", requestToken);
            return await caller.SendAsync(message);
        }
        using var foreign = await Post(client,
            $"/api/v1/plan-gunleri/{foreignDay.Id}/karekod-okutmalari", entryToken, csrf);
        Check(foreign.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Forbidden &&
              await db.Attendance.CountAsync() == 0,
            "Another student's planned day cannot be scanned");
        using var malformed = await Post(client, path, "broken", csrf);
        Check(malformed.StatusCode == HttpStatusCode.BadRequest,
            "Malformed QR token is rejected");
        clock.Now = clock.GetUtcNow().AddSeconds(20);
        using var staleWithinWindow = await Post(client, path, entryToken, csrf);
        Check(staleWithinWindow.StatusCode == HttpStatusCode.BadRequest &&
              await db.Attendance.CountAsync() == 0,
            "A 20-second-old QR token is rejected inside an otherwise open window");
        entryToken = ProgramRules.Token(entryWindow, clock.GetUtcNow());
        using var created = await Post(client, path, entryToken, csrf);
        Check(created.StatusCode == HttpStatusCode.Created && created.Headers.Location is not null &&
              await db.Attendance.CountAsync() == 1,
            "Valid QR entry creates one evidence record and Location");
        var attendance = await db.Attendance.AsNoTracking().SingleAsync();
        Check(attendance.State == "Open" && attendance.Hours == 0 &&
              attendance.PlannedDayId == ownDay.Id,
            "Half-day morning QR proves presence without crediting hours");
        using var read = await client.GetAsync(created.Headers.Location);
        Check(read.StatusCode == HttpStatusCode.OK,
            "Location reads only the student's own evidence");
        using var duplicate = await Post(client, path, entryToken, csrf);
        Check(duplicate.StatusCode == HttpStatusCode.Conflict &&
              await db.Attendance.CountAsync() == 1,
            "Repeated entry cannot create a second record");
        clock.Now = new DateTimeOffset(2026, 11, 23, 16, 45, 0,
            TimeSpan.FromHours(3));
        using var expired = await Post(client, path, entryToken, csrf);
        Check(expired.StatusCode == HttpStatusCode.BadRequest,
            "Expired 20-second QR token is rejected");
        using var exited = await Post(client, path,
            ProgramRules.Token(exitWindow, clock.GetUtcNow()), csrf);
        Check(exited.StatusCode == HttpStatusCode.Created &&
              await db.Attendance.CountAsync() == 1 &&
              (await db.Attendance.AsNoTracking().SingleAsync()).State == "Evidence" &&
              (await db.Attendance.AsNoTracking().SingleAsync()).Hours == 0,
            "Exit adds evidence without final worked-day or pay decision");
        using var otherRead = await client.GetAsync(
            $"/api/v1/plan-gunleri/{foreignDay.Id}/karekod-okutmalari/{attendance.Id}");
        Check(otherRead.StatusCode == HttpStatusCode.NotFound,
            "Read route cannot cross planned-day scope");
        using var staffClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = origin };
        await staffClient.GetAsync("/_test/login/secretary");
        var staffCsrf = await staffClient.GetStringAsync("/_test/csrf");
        using var staffScan = await Post(staffClient, path,
            ProgramRules.Token(exitWindow, clock.GetUtcNow()), staffCsrf);
        Check(staffScan.StatusCode == HttpStatusCode.Forbidden,
            "Staff cannot scan in the student's name");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} QR scan API checks passed.");
    }

    private sealed class MutableQrClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
