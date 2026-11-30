using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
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

internal static class LeaveEntitlementApiTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("FAIL " + name);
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

        var student = new ProgramStudent { TcNo = "10000009501", StudentNo = "233301951",
            Name = "Kota Öğrencisi", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Test", Email = "quota-student@example.invalid" };
        var participation = new Participation { Student = student, Start = new(2026, 9, 1) };
        var outside = new Participation { Student = new ProgramStudent
        {
            TcNo = "10000009502", StudentNo = "233301952", Name = "Başka Fakülte",
            Faculty = "Fen Fakültesi", Department = "Test", Email = "quota-outside@example.invalid"
        }, Start = participation.Start };
        db.Participations.AddRange(participation, outside);
        await db.SaveChangesAsync();

        var secretary = new SqlStaffEntity { Id = Guid.NewGuid(),
            Username = "quota-secretary@selcuk.edu.tr", FullName = "Sekreter",
            Role = ProgramRoles.Secretary, Faculty = ProgramRoles.ProgramFaculty, IsActive = true };
        var manager = new SqlStaffEntity { Id = Guid.NewGuid(),
            Username = "quota-manager@selcuk.edu.tr", FullName = "Birim Sorumlusu",
            Role = ProgramRoles.UnitResponsible, Faculty = ProgramRoles.ProgramFaculty, IsActive = true };
        var studentAccount = new SqlStudentEntity { Id = Guid.NewGuid(),
            StudentNo = student.StudentNo, TcNo = student.TcNo,
            StudentEmail = student.Email, Faculty = student.Faculty };
        accounts.Staff.AddRange(secretary, manager);
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink { AccountId = studentAccount.Id,
            ProgramStudentId = student.Id, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();

        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 23, 10, 0, 0, TimeSpan.FromHours(3)));
        var secretarySession = new MemorySession();
        secretarySession.SetString(LoginController.AdminSessionKey, "true");
        secretarySession.SetString("StaffId", secretary.Id.ToString());
        var access = new ProgramAccess(accounts, db, clock);
        Check(await access.Load(secretarySession), "Secretary quota actor loads");
        var http = new DefaultHttpContext { Session = secretarySession };
        var mvc = new ProgramController(db, accounts, access, clock)
        { ControllerContext = new ControllerContext { HttpContext = http } };
        mvc.TempData = new TempDataDictionary(http, new MemoryTempData());
        var api = new ProgramLeaveEntitlementApiController(db, access, clock)
        { ControllerContext = new ControllerContext { HttpContext = http } };

        Check(await mvc.SetLeaveEntitlement(participation.Id, 12m,
                "Öğrenci için gerekçeli kota düzeltmesi") is RedirectToActionResult &&
              participation.LeaveEntitlement == 12m,
            "MVC updates the quota using the shared service");
        Check(await db.Audits.SingleAsync(a => a.Action == "Öğrenci izin kotası")
                is { Actor: var actor } && actor == secretary.Id.ToString(),
            "MVC quota change has a secretary audit");
        Check(await api.Update(participation.Id, new ProgramLeaveEntitlementRequest
        {
            ToplamGun = 11m, Gerekce = "Yeni dönem kota düzeltmesi"
        }) is OkObjectResult { Value: ProgramLeaveEntitlementResponse
            { OncekiToplamGun: 12m, ToplamGun: 11m, KullanilanVeBekleyenGun: 0m,
              KalanGun: 11m } },
            "JSON and MVC share the same previous, current and remaining quota rules");
        Check(await db.Audits.CountAsync(a => a.Action == "Öğrenci izin kotası") == 2,
            "API quota change adds exactly one matching audit");
        Check(await api.Update(outside.Id, new ProgramLeaveEntitlementRequest
        { ToplamGun = 12m, Gerekce = "Başka fakülte için kota" })
              is ObjectResult { StatusCode: 403 },
            "Cross-faculty participation is forbidden");
        Check(await api.Update(participation.Id, new ProgramLeaveEntitlementRequest
        { ToplamGun = 2.5m, Gerekce = "Kesirli kota denemesi" })
              is ObjectResult { StatusCode: 400 },
            "Fractional quota is rejected");
        Check(await api.Update(participation.Id, new ProgramLeaveEntitlementRequest
        { ToplamGun = 12m, Gerekce = "kısa" })
              is ObjectResult { StatusCode: 400 },
            "Short reason is rejected for API");
        Check(await mvc.SetLeaveEntitlement(participation.Id, 12m, "kısa")
              is BadRequestObjectResult,
            "Short reason is rejected for MVC too");

        db.Leaves.Add(new ProgramLeave { ParticipationId = participation.Id,
            Start = new(2026, 11, 25), End = new(2026, 11, 25),
            Type = "İzin", State = "Onaylandı", Days = 5m,
            Reason = "Sentetik kullanım" });
        await db.SaveChangesAsync();
        Check(await api.Update(participation.Id, new ProgramLeaveEntitlementRequest
        { ToplamGun = 4m, Gerekce = "Kullanım altına düşürme" })
              is ObjectResult { StatusCode: 409 } && participation.LeaveEntitlement == 11m,
            "Quota below allocated leave is a conflict without changing the value");
        Check(await mvc.SetLeaveEntitlement(participation.Id, 4m,
              "Kullanım altına düşürme") is ConflictObjectResult,
            "MVC uses the same conflict rule");
        Check(await db.Audits.CountAsync(a => a.Action == "Öğrenci izin kotası") == 2,
            "Rejected quota updates do not create audits");
        Check(typeof(ProgramLeaveEntitlementApiController)
                .GetMethod(nameof(ProgramLeaveEntitlementApiController.Update))!
                .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null,
            "PATCH endpoint requires the ASP.NET antiforgery filter");

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramLeaveEntitlementApiController).Assembly);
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
                context.Session.SetString("StaffId",
                    (role == "secretary" ? secretary.Id : manager.Id).ToString());
            }
            return Results.Ok();
        });
        app.MapGet("/_test/csrf", (HttpContext context, [FromServices] IAntiforgery anti) =>
            anti.GetAndStoreTokens(context).RequestToken!);
        app.MapControllers();
        await app.StartAsync();
        var baseUri = new Uri(app.Urls.Single());
        var path = $"/api/v1/katilimlar/{participation.Id}/izin-kotasi";
        var body = new ProgramLeaveEntitlementRequest
        { ToplamGun = 13m, Gerekce = "HTTP üzerinden kota düzeltmesi" };
        using var client = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await client.GetAsync("/_test/login/secretary");
        using var withoutToken = await client.PatchAsJsonAsync(path, body);
        Check(withoutToken.StatusCode == HttpStatusCode.BadRequest &&
              participation.LeaveEntitlement == 11m,
            "Real HTTP PATCH without CSRF token is blocked before any write");
        var token = await client.GetStringAsync("/_test/csrf");
        async Task<HttpResponseMessage> Patch(HttpClient caller, string requestToken,
            ProgramLeaveEntitlementRequest request, string? ifMatch = null)
        {
            using var message = new HttpRequestMessage(HttpMethod.Patch, path)
            { Content = JsonContent.Create(request) };
            message.Headers.TryAddWithoutValidation("RequestVerificationToken", requestToken);
            if (ifMatch is not null)
                message.Headers.TryAddWithoutValidation("If-Match", ifMatch);
            return await caller.SendAsync(message);
        }
        using var changed = await Patch(client, token, body);
        Check(changed.StatusCode == HttpStatusCode.OK &&
              participation.LeaveEntitlement == 13m &&
              await db.Audits.CountAsync(a => a.Action == "Öğrenci izin kotası") == 3,
            "Secretary with CSRF token changes quota and writes one audit over HTTP");
        using var json = JsonDocument.Parse(await changed.Content.ReadAsStringAsync());
        Check(json.RootElement.GetProperty("toplamGun").GetDecimal() == 13m &&
              json.RootElement.GetProperty("kullanilanVeBekleyenGun").GetDecimal() == 5m &&
              json.RootElement.GetProperty("kalanGun").GetDecimal() == 8m,
            "HTTP response reports total, allocated and remaining quota");
        using var stale = await Patch(client, token, body, "\"bogus\"");
        Check(stale.StatusCode == HttpStatusCode.BadRequest &&
              participation.LeaveEntitlement == 13m,
            "Unsupported If-Match is explicitly rejected without a false concurrency promise");
        using var conflict = await Patch(client, token, new()
        { ToplamGun = 4m, Gerekce = "Kullanım altına düşürme" });
        Check(conflict.StatusCode == HttpStatusCode.Conflict &&
              participation.LeaveEntitlement == 13m,
            "Real HTTP PATCH returns 409 below allocated days");

        using var managerClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await managerClient.GetAsync("/_test/login/manager");
        var managerToken = await managerClient.GetStringAsync("/_test/csrf");
        using var deniedManager = await Patch(managerClient, managerToken, body);
        Check(deniedManager.StatusCode == HttpStatusCode.Forbidden,
            "Unit manager cannot change quota over HTTP");
        using var studentClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await studentClient.GetAsync("/_test/login/student");
        var studentToken = await studentClient.GetStringAsync("/_test/csrf");
        using var deniedStudent = await Patch(studentClient, studentToken, body);
        Check(deniedStudent.StatusCode == HttpStatusCode.Forbidden,
            "Student cannot change own quota over HTTP");
        using var anonymousClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        var anonymousToken = await anonymousClient.GetStringAsync("/_test/csrf");
        using var deniedAnonymous = await Patch(anonymousClient, anonymousToken, body);
        Check(deniedAnonymous.StatusCode == HttpStatusCode.Unauthorized,
            "Anonymous token-bearing request still receives HTTP 401");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} leave entitlement API checks passed.");
    }
}
