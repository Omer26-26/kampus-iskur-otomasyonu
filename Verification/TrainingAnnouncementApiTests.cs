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

internal static class TrainingAnnouncementApiTests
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

        var secretary = new SqlStaffEntity { Id = Guid.NewGuid(),
            Username = "announcement-secretary@selcuk.edu.tr", FullName = "Sekreter",
            Role = ProgramRoles.Secretary, Faculty = TrainingRules.ProgramFaculty, IsActive = true };
        var manager = new SqlStaffEntity { Id = Guid.NewGuid(),
            Username = "announcement-manager@selcuk.edu.tr", FullName = "Birim Sorumlusu",
            Role = ProgramRoles.UnitResponsible, Faculty = TrainingRules.ProgramFaculty, IsActive = true };
        var student = new ProgramStudent { TcNo = "10000009701", StudentNo = "233301971",
            Name = "Eğitim Öğrencisi", Faculty = TrainingRules.ProgramFaculty,
            Department = "Test", Email = "announcement-student@example.invalid" };
        db.Students.Add(student);
        await db.SaveChangesAsync();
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
        Check(await access.Load(secretarySession), "Secretary announcement actor loads");
        var http = new DefaultHttpContext { Session = secretarySession };
        var mvc = new TrainingController(db, access, clock)
        { ControllerContext = new ControllerContext { HttpContext = http } };
        mvc.TempData = new TempDataDictionary(http, new MemoryTempData());
        var api = new ProgramTrainingAnnouncementApiController(db, access, clock)
        { ControllerContext = new ControllerContext { HttpContext = http } };
        var firstDate = new DateOnly(2026, 12, 7);
        Check(await mvc.Create(firstDate, "  İş sağlığı eğitimi  ", "  Tüm öğrenciler  ")
              is RedirectToActionResult,
            "MVC announces training through shared service");
        var first = await db.Trainings.SingleAsync();
        Check(first.Title == "İş sağlığı eğitimi" && first.Announcement == "Tüm öğrenciler" &&
              first.Faculty == TrainingRules.ProgramFaculty && first.CreatedBy == secretary.Id,
            "MVC announcement normalization and scope are preserved");
        Check(await db.Audits.SingleAsync(a => a.Action == "Ortak eğitim ilanı")
                is { Record: var record } && record == first.Id.ToString(),
            "MVC announcement and audit are committed together");

        var secondDate = firstDate.AddDays(1);
        var secondRequest = new ProgramTrainingAnnouncementRequest
        { Tarih = secondDate, Baslik = "  Bilgilendirme oturumu  ", Duyuru = "  Salon bilgisi  " };
        var apiResult = await api.Create(secondRequest) as CreatedAtActionResult;
        Check(apiResult is { ActionName: nameof(ProgramTrainingAnnouncementApiController.Get),
            Value: ProgramTrainingAnnouncementResponse
            { Tarih: var resultDate, Baslik: "Bilgilendirme oturumu", Duyuru: "Salon bilgisi" } }
              && resultDate == secondDate,
            "API creates same normalized training and a read-resource Location");
        Check(await db.Trainings.CountAsync() == 2 &&
              await db.Audits.CountAsync(a => a.Action == "Ortak eğitim ilanı") == 2,
            "MVC and API each create one training and one audit");
        Check(await api.Create(secondRequest) is ObjectResult { StatusCode: 409 } &&
              await mvc.Create(secondDate, "Mükerrer", null) is ConflictObjectResult &&
              await db.Trainings.CountAsync() == 2,
            "Both write paths reject a duplicate faculty date");
        Check(await api.Create(new ProgramTrainingAnnouncementRequest
        { Tarih = default, Baslik = "Başlık" }) is ObjectResult { StatusCode: 400 } &&
              await mvc.Create(default, "Başlık", null) is BadRequestObjectResult,
            "Both write paths reject missing dates");
        Check(await api.Create(new ProgramTrainingAnnouncementRequest
        { Tarih = firstDate.AddDays(2), Baslik = "x" }) is ObjectResult { StatusCode: 400 } &&
              await mvc.Create(firstDate.AddDays(2), "x", null) is BadRequestObjectResult,
            "Both write paths reject short titles");
        Check(await api.Create(new ProgramTrainingAnnouncementRequest
        { Tarih = firstDate.AddDays(2), Baslik = "Geçerli başlık",
          Duyuru = new string('x', 2001) }) is ObjectResult { StatusCode: 400 },
            "Long announcement is rejected");
        Check(await db.Audits.CountAsync(a => a.Action == "Ortak eğitim ilanı") == 2,
            "Rejected announcements do not write audit records");
        Check(typeof(ProgramTrainingAnnouncementApiController)
                .GetMethod(nameof(ProgramTrainingAnnouncementApiController.Create))!
                .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null,
            "POST route has ASP.NET antiforgery validation");

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramTrainingAnnouncementApiController).Assembly);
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
        var path = "/api/v1/egitim-gunleri";
        var httpRequest = new ProgramTrainingAnnouncementRequest
        { Tarih = firstDate.AddDays(2), Baslik = "Güvenlik eğitimi", Duyuru = "Katılım zorunlu" };
        using var client = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await client.GetAsync("/_test/login/secretary");
        using var noToken = await client.PostAsJsonAsync(path, httpRequest);
        Check(noToken.StatusCode == HttpStatusCode.BadRequest &&
              await db.Trainings.CountAsync() == 2,
            "HTTP POST without CSRF token is rejected before writing");
        var token = await client.GetStringAsync("/_test/csrf");
        async Task<HttpResponseMessage> Post(HttpClient caller, string requestToken,
            ProgramTrainingAnnouncementRequest request)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, path)
            { Content = JsonContent.Create(request) };
            message.Headers.TryAddWithoutValidation("RequestVerificationToken", requestToken);
            return await caller.SendAsync(message);
        }
        using var created = await Post(client, token, httpRequest);
        if (created.StatusCode != HttpStatusCode.Created || created.Headers.Location is null ||
            !created.Headers.Location.OriginalString.Contains("/api/v1/egitim-gunleri/", StringComparison.Ordinal))
            throw new Exception($"Unexpected create status {(int)created.StatusCode}, Location={created.Headers.Location}; {await created.Content.ReadAsStringAsync()}");
        Check(created.StatusCode == HttpStatusCode.Created &&
              created.Headers.Location is { } location &&
              location.OriginalString.Contains("/api/v1/egitim-gunleri/", StringComparison.Ordinal),
            "Secretary HTTP POST returns 201 and the new resource Location");
        var resource = await client.GetAsync(created.Headers.Location);
        Check(resource.StatusCode == HttpStatusCode.OK &&
              await db.Trainings.CountAsync() == 3 &&
              await db.Audits.CountAsync(a => a.Action == "Ortak eğitim ilanı") == 3,
            "Location resolves to the committed training and its audit");
        using var responseJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Check(responseJson.RootElement.GetProperty("baslik").GetString() == "Güvenlik eğitimi" &&
              responseJson.RootElement.GetProperty("tarih").GetString() ==
                httpRequest.Tarih?.ToString("yyyy-MM-dd") &&
              responseJson.RootElement.GetProperty("egitimKimligi").GetGuid() != Guid.Empty,
            "HTTP 201 JSON includes title, date and created identifier");
        using var duplicate = await Post(client, token, httpRequest);
        Check(duplicate.StatusCode == HttpStatusCode.Conflict &&
              await db.Trainings.CountAsync() == 3,
            "Duplicate HTTP announcement returns 409 without a second insert");
        using var invalid = await Post(client, token, new ProgramTrainingAnnouncementRequest
        { Tarih = firstDate.AddDays(3), Baslik = "x" });
        Check(invalid.StatusCode == HttpStatusCode.BadRequest &&
              await db.Trainings.CountAsync() == 3,
            "Invalid HTTP announcement returns 400 without writing");

        using var managerClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await managerClient.GetAsync("/_test/login/manager");
        var managerToken = await managerClient.GetStringAsync("/_test/csrf");
        using var deniedManager = await Post(managerClient, managerToken, new()
        { Tarih = firstDate.AddDays(4), Baslik = "Yönetici denemesi" });
        Check(deniedManager.StatusCode == HttpStatusCode.Forbidden,
            "Unit manager cannot announce training over HTTP");
        using var studentClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await studentClient.GetAsync("/_test/login/student");
        var studentToken = await studentClient.GetStringAsync("/_test/csrf");
        using var deniedStudent = await Post(studentClient, studentToken, new()
        { Tarih = firstDate.AddDays(4), Baslik = "Öğrenci denemesi" });
        Check(deniedStudent.StatusCode == HttpStatusCode.Forbidden,
            "Student cannot announce training over HTTP");
        using var anonymousClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        var anonymousToken = await anonymousClient.GetStringAsync("/_test/csrf");
        using var deniedAnonymous = await Post(anonymousClient, anonymousToken, new()
        { Tarih = firstDate.AddDays(4), Baslik = "Anonim denemesi" });
        Check(deniedAnonymous.StatusCode == HttpStatusCode.Unauthorized,
            "Anonymous token-bearing POST receives HTTP 401");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} training announcement API checks passed.");
    }
}
