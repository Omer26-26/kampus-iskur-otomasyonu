using System.Net;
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
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

internal static class ProgramSessionApiTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool okay, string name)
        {
            if (!okay) throw new Exception("FAIL: " + name);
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

        var today = ProgramRules.Today(DateTimeOffset.UtcNow);
        var periodStart = today.Month >= 9 ? today.Year : today.Year - 1;
        var period = $"{periodStart}-{periodStart + 1}";
        var unit = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Oturum API birimi", Code = "SESSION-UNIT", Active = true,
            AttendanceMethod = "QR", OutsideFaculty = false };
        var student = new ProgramStudent { TcNo = "10000009901", StudentNo = "233301991",
            Name = "Oturum Öğrencisi", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Test", Email = "session-student@example.invalid" };
        var participation = new Participation { Student = student, WorkUnit = unit,
            Start = today.AddDays(-10) };
        var staff = new SqlStaffEntity { Id = Guid.NewGuid(),
            Username = "session-manager@selcuk.edu.tr", FullName = "Birim Sorumlusu",
            Role = ProgramRoles.UnitResponsible, Faculty = ProgramRoles.ProgramFaculty,
            IsActive = true };
        var account = new SqlStudentEntity { Id = Guid.NewGuid(),
            StudentNo = student.StudentNo, TcNo = student.TcNo,
            StudentEmail = student.Email, Faculty = student.Faculty };
        db.Participations.Add(participation);
        db.UnitStaffAssignments.Add(new ProgramUnitStaffAssignment
        {
            Unit = unit, StaffId = staff.Id, Role = ProgramRoles.UnitResponsible,
            Period = period, From = today.AddDays(-10), AssignedBy = staff.Id
        });
        db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment
        {
            Participation = participation, Unit = unit, Kind = "Actual",
            From = today.AddDays(-10), AssignedBy = staff.Id
        });
        await db.SaveChangesAsync();
        accounts.Staff.Add(staff);
        accounts.Students.Add(account);
        accounts.AccountLinks.Add(new StudentAccountLink { AccountId = account.Id,
            ProgramStudentId = student.Id, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();

        Check(typeof(ProgramReadApiController)
            .GetMethod(nameof(ProgramReadApiController.CloseSession))!
            .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null,
            "Oturum kapatma CSRF doğrulaması taşır");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramReadApiController).Assembly);
        builder.Services.AddSingleton(db);
        builder.Services.AddSingleton(accounts);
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
                context.Session.SetString("StaffId", staff.Id.ToString());
            }
            return Results.Ok();
        });
        app.MapGet("/_test/csrf", (HttpContext context, [FromServices] IAntiforgery anti) =>
            anti.GetAndStoreTokens(context).RequestToken!);
        app.MapControllers();
        await app.StartAsync();
        var origin = new Uri(app.Urls.Single());
        using var anonymous = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = origin };
        Check((await anonymous.GetAsync("/api/v1/oturum/ben")).StatusCode ==
            HttpStatusCode.Unauthorized, "Anonim oturum bilgisi 401 döner");
        using var manager = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = origin };
        await manager.GetAsync("/_test/login/manager");
        using var staffResponse = await manager.GetAsync("/api/v1/oturum/ben");
        using var staffJson = JsonDocument.Parse(await staffResponse.Content.ReadAsStringAsync());
        Check(staffResponse.StatusCode == HttpStatusCode.OK &&
              staffJson.RootElement.GetProperty("kullaniciKimligi").GetGuid() == staff.Id &&
              staffJson.RootElement.GetProperty("roller")[0].GetString() == ProgramRoles.UnitResponsible &&
              staffJson.RootElement.GetProperty("birimKimlikleri")[0].GetGuid() == unit.Id &&
              staffJson.RootElement.GetProperty("etkinMi").GetBoolean(),
            "Yetkili personel yalnız güncel birim ve rolünü görür");
        using var studentClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = origin };
        await studentClient.GetAsync("/_test/login/student");
        using var studentResponse = await studentClient.GetAsync("/api/v1/oturum/ben");
        using var studentJson = JsonDocument.Parse(await studentResponse.Content.ReadAsStringAsync());
        Check(studentResponse.StatusCode == HttpStatusCode.OK &&
              studentJson.RootElement.GetProperty("kullaniciKimligi").GetGuid() == account.Id &&
              studentJson.RootElement.GetProperty("roller")[0].GetString() == ProgramRoles.Student &&
              studentJson.RootElement.GetProperty("birimKimlikleri")[0].GetGuid() == unit.Id &&
              studentJson.RootElement.GetProperty("etkinMi").GetBoolean(),
            "Öğrenci yalnız kendi etkin katılım ve birimini görür");
        student.Active = false;
        await db.SaveChangesAsync();
        using var passive = await studentClient.GetAsync("/api/v1/oturum/ben");
        using var passiveJson = JsonDocument.Parse(await passive.Content.ReadAsStringAsync());
        Check(passive.StatusCode == HttpStatusCode.OK &&
              !passiveJson.RootElement.GetProperty("etkinMi").GetBoolean(),
            "Pasif öğrenci geçmiş oturumunda etkin görünmez");
        Check((await studentClient.PostAsync("/api/v1/oturum/kapat", null)).StatusCode ==
              HttpStatusCode.BadRequest,
            "CSRF olmadan oturum kapatılamaz");
        var csrf = await studentClient.GetStringAsync("/_test/csrf");
        using var logout = new HttpRequestMessage(HttpMethod.Post, "/api/v1/oturum/kapat");
        logout.Headers.TryAddWithoutValidation("RequestVerificationToken", csrf);
        using var loggedOut = await studentClient.SendAsync(logout);
        Check(loggedOut.StatusCode == HttpStatusCode.NoContent &&
              (await studentClient.GetAsync("/api/v1/oturum/ben")).StatusCode ==
              HttpStatusCode.Unauthorized,
            "Başarılı çıkış yalnız o tarayıcının oturumunu kapatır");
        Check((await manager.GetAsync("/api/v1/oturum/ben")).StatusCode ==
            HttpStatusCode.OK, "Başka kullanıcının oturumu etkilenmez");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} session API checks passed.");
    }
}
