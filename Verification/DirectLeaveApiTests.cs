using System.Reflection;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

internal static class DirectLeaveApiTests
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

        var student = new ProgramStudent { TcNo = "10000009001", StudentNo = "233301901",
            Name = "API İzin Öğrencisi", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Test", Email = "api-leave@example.invalid" };
        var otherStudent = new ProgramStudent { TcNo = "10000009002", StudentNo = "233301902",
            Name = "Başka Öğrenci", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Test", Email = "api-leave-other@example.invalid" };
        var ownPeriod = new Participation { Student = student, Start = new(2026, 11, 1),
            End = new(2027, 3, 31) };
        var otherPeriod = new Participation { Student = otherStudent, Start = ownPeriod.Start,
            End = ownPeriod.End };
        var firstDay = new PlannedDay { Date = new(2026, 12, 7), Hours = 7.5m };
        var secondDay = new PlannedDay { Date = new(2026, 12, 8), Hours = 3.75m, Slot = "Öğleden önce" };
        var thirdDay = new PlannedDay { Date = new(2026, 12, 9), Hours = 7.5m };
        var otherDay = new PlannedDay { Date = firstDay.Date, Hours = 7.5m };
        db.Plans.AddRange(
            new MonthlyPlan { Participation = ownPeriod, Year = 2026, Month = 12,
                State = "Onaylandı", Days = [firstDay, secondDay, thirdDay] },
            new MonthlyPlan { Participation = otherPeriod, Year = 2026, Month = 12,
                State = "Onaylandı", Days = [otherDay] });
        await db.SaveChangesAsync();

        var account = new SqlStudentEntity { Id = Guid.NewGuid(), StudentNo = student.StudentNo,
            TcNo = student.TcNo, StudentEmail = student.Email, Faculty = student.Faculty };
        var secretary = new SqlStaffEntity { Id = Guid.NewGuid(), Username = "api-secretary@selcuk.edu.tr",
            FullName = "Sekreter", Role = ProgramRoles.Secretary,
            Faculty = ProgramRoles.ProgramFaculty, IsActive = true };
        accounts.Students.Add(account);
        accounts.Staff.Add(secretary);
        accounts.AccountLinks.Add(new StudentAccountLink { AccountId = account.Id,
            ProgramStudentId = student.Id, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();

        var clock = new FrozenClock(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(3)));
        var session = new MemorySession();
        session.SetString(IskurController.StudentIdKey, account.Id.ToString());
        var access = new ProgramAccess(accounts, db, clock);
        Check(await access.Load(session), "Student API scope loads");
        var http = new DefaultHttpContext { Session = session };
        var api = new ProgramDirectLeaveApiController(db, accounts, access, clock)
        { ControllerContext = new ControllerContext { HttpContext = http } };
        var request = new ProgramDirectLeaveRequest { Tur = "KISISEL",
            Gerekce = "Ders dışı kişisel izin" };

        Check(await api.Take(otherDay.Id, request) is StatusCodeResult { StatusCode: 403 },
            "Cross-student planned day is forbidden");
        Check(await api.Take(Guid.NewGuid(), request) is StatusCodeResult { StatusCode: 403 },
            "Unknown planned day does not reveal existence");
        Check(await api.Take(firstDay.Id, new ProgramDirectLeaveRequest { Tur = "HASTALIK",
                Gerekce = request.Gerekce }) is BadRequestObjectResult,
            "Unsupported leave type is rejected");
        Check(await api.Take(firstDay.Id, new ProgramDirectLeaveRequest { Tur = "KISISEL",
                Gerekce = "kısa" }) is ObjectResult { StatusCode: 400 },
            "Short reason is rejected by shared rules");
        var created = await api.Take(firstDay.Id, request);
        Check(created is ObjectResult { StatusCode: 201,
                Value: ProgramDirectLeaveResponse { Durum: "ISLENDI", KullanilanIzinGunu: 1m,
                    KalanIzinGunu: 9m } }, "JSON API creates an approved one-day leave");
        var firstLeave = await db.Leaves.SingleAsync();
        Check(firstLeave.Id == ((ProgramDirectLeaveResponse)((ObjectResult)created).Value!).IzinKimligi &&
              firstLeave.State == "Onaylandı" && firstLeave.Days == 1m &&
              await db.LeaveMovements.CountAsync() == 1 &&
              await db.Messages.AnyAsync(m => m.RelatedRecordId == firstLeave.Id &&
                    m.RecipientId == secretary.Id) &&
              await db.Audits.AnyAsync(a => a.Action == "Doğrudan izin" &&
                    a.Record == firstLeave.Id.ToString()),
            "API writes the same leave, quota ledger, notification and audit transaction");
        Check(await api.Take(firstDay.Id, request) is ObjectResult { StatusCode: 409 } &&
              await db.Leaves.CountAsync() == 1,
            "Duplicate API request is a conflict without a second write");

        var mvc = new ProgramController(db, accounts, access, clock)
        { ControllerContext = new ControllerContext { HttpContext = http } };
        mvc.TempData = new TempDataDictionary(http, new MemoryTempData());
        Check(await mvc.Leave(ownPeriod.Id, secondDay.Date, secondDay.Date, "İzin",
                "İkinci gün için kişisel izin") is RedirectToActionResult,
            "MVC accepts another day through the shared service");
        Check(await db.Leaves.CountAsync() == 2 &&
              await db.LeaveMovements.CountAsync() == 2 &&
              await db.Messages.CountAsync() == 2 &&
              await db.Audits.CountAsync(a => a.Action == "Doğrudan izin") == 2,
            "MVC and API leave side effects match");

        var endpoint = typeof(ProgramDirectLeaveApiController)
            .GetMethod(nameof(ProgramDirectLeaveApiController.Take))!;
        Check(endpoint.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null &&
              endpoint.GetCustomAttribute<HttpPostAttribute>()?.Template ==
                "plan-gunleri/{id:guid}/izinler",
            "Write route requires ASP.NET antiforgery validation");

        var noSession = new DefaultHttpContext { Session = new MemorySession() };
        var anonymousAccess = new ProgramAccess(accounts, db, clock);
        var anonymousApi = new ProgramDirectLeaveApiController(db, accounts, anonymousAccess, clock)
        { ControllerContext = new ControllerContext { HttpContext = noSession } };
        var actionContext = new ActionContext(noSession, new RouteData(), new(), new ModelStateDictionary());
        var filterContext = new ActionExecutingContext(actionContext, [],
            new Dictionary<string, object?>(), anonymousApi);
        var proceeded = false;
        await anonymousApi.OnActionExecutionAsync(filterContext, () =>
        {
            proceeded = true;
            return Task.FromResult(new ActionExecutedContext(actionContext, [], anonymousApi));
        });
        Check(!proceeded && filterContext.Result is UnauthorizedResult,
            "Unauthenticated REST write is rejected before action");

        // Exercise the real ASP.NET Core routing, session and antiforgery filters over HTTP.
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramDirectLeaveApiController).Assembly);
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
        app.MapGet("/_test/login", (HttpContext context) =>
        {
            context.Session.SetString(IskurController.StudentIdKey, account.Id.ToString());
            return Results.Ok();
        });
        app.MapGet("/_test/csrf", (HttpContext context, [FromServices] IAntiforgery antiforgery) =>
            antiforgery.GetAndStoreTokens(context).RequestToken!);
        app.MapControllers();
        await app.StartAsync();
        using var client = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = new Uri(app.Urls.Single()) };
        var login = await client.GetAsync("/_test/login");
        Check(login.StatusCode == HttpStatusCode.OK, "HTTP test student session opened");
        var path = $"/api/v1/plan-gunleri/{thirdDay.Id}/izinler";
        var withoutToken = await client.PostAsJsonAsync(path, request);
        if (withoutToken.StatusCode != HttpStatusCode.BadRequest)
            throw new Exception($"Unexpected no-CSRF status: {(int)withoutToken.StatusCode}; {await withoutToken.Content.ReadAsStringAsync()}");
        Check(withoutToken.StatusCode == HttpStatusCode.BadRequest &&
              await db.Leaves.CountAsync() == 2,
            "HTTP POST without antiforgery token is blocked before any write");
        var token = await client.GetStringAsync("/_test/csrf");
        async Task<HttpResponseMessage> PostWithToken(Guid dayId)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post,
                $"/api/v1/plan-gunleri/{dayId}/izinler")
            { Content = JsonContent.Create(request) };
            message.Headers.TryAddWithoutValidation("RequestVerificationToken", token);
            return await client.SendAsync(message);
        }
        var httpCreated = await PostWithToken(thirdDay.Id);
        Check(httpCreated.StatusCode == HttpStatusCode.Created &&
              await db.Leaves.CountAsync() == 3 &&
              await db.LeaveMovements.CountAsync() == 3 &&
              await db.Messages.CountAsync() == 3,
            "Token-bearing HTTP POST commits leave, quota and notification");
        using var createdJson = JsonDocument.Parse(await httpCreated.Content.ReadAsStringAsync());
        var createdBody = createdJson.RootElement;
        Check(createdBody.GetProperty("izinKimligi").GetGuid() != Guid.Empty &&
              createdBody.GetProperty("durum").GetString() == "ISLENDI" &&
              createdBody.GetProperty("kullanilanIzinGunu").GetDecimal() == 1m &&
              createdBody.GetProperty("kalanIzinGunu").GetDecimal() == 7m,
            "HTTP 201 JSON exposes leave id, processed state, used and remaining quota");
        var httpDuplicate = await PostWithToken(thirdDay.Id);
        Check(httpDuplicate.StatusCode == HttpStatusCode.Conflict &&
              await db.Leaves.CountAsync() == 3,
            "Duplicate HTTP POST returns 409 without another leave");
        var crossStudent = await PostWithToken(otherDay.Id);
        Check(crossStudent.StatusCode == HttpStatusCode.Forbidden &&
              await db.Leaves.CountAsync() == 3,
            "Other student's day returns 403 over HTTP");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} direct leave API checks passed.");
    }
}
