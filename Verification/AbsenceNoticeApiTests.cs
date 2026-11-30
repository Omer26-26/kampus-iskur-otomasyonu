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
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

internal static class AbsenceNoticeApiTests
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

        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 23, 10, 0, 0,
            TimeSpan.FromHours(3)));
        var today = ProgramRules.Today(clock.GetUtcNow());
        var student = new ProgramStudent { TcNo = "10000009911", StudentNo = "233301991",
            Name = "Bildirim Öğrencisi", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Test", Email = "absence-student@example.invalid" };
        var otherStudent = new ProgramStudent { TcNo = "10000009912", StudentNo = "233301992",
            Name = "Diğer Öğrenci", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Test", Email = "absence-other@example.invalid" };
        var own = new Participation { Student = student, Start = today.AddMonths(-2) };
        var foreign = new Participation { Student = otherStudent, Start = own.Start };
        var eligibleDay = new PlannedDay { Date = today, Hours = 7.5m };
        var leaveDay = new PlannedDay { Date = today.AddDays(-3), Hours = 7.5m };
        var pendingDay = new PlannedDay { Date = new DateOnly(2026, 10, 20), Hours = 7.5m };
        var foreignDay = new PlannedDay { Date = today, Hours = 7.5m };
        db.Plans.AddRange(
            new MonthlyPlan { Participation = own, Year = 2026, Month = 11,
                State = "Onaylandı", Days = [eligibleDay, leaveDay] },
            new MonthlyPlan { Participation = own, Year = 2026, Month = 10,
                State = "Bekliyor", Days = [pendingDay] },
            new MonthlyPlan { Participation = foreign, Year = 2026, Month = 11,
                State = "Onaylandı", Days = [foreignDay] });
        db.Leaves.Add(new ProgramLeave { Participation = own, Start = leaveDay.Date,
            End = leaveDay.Date, Type = "İzin", State = "Onaylandı", Days = 1 });
        var worker = new SqlStaffEntity { Id = Guid.NewGuid(),
            Username = "absence-worker@selcuk.edu.tr", FullName = "Sorumlu Personel",
            Role = ProgramRoles.ResponsibleStaff, Faculty = ProgramRoles.ProgramFaculty,
            IsActive = true };
        var otherWorker = new SqlStaffEntity { Id = Guid.NewGuid(),
            Username = "absence-other-worker@selcuk.edu.tr", FullName = "Başka Personel",
            Role = ProgramRoles.ResponsibleStaff, Faculty = ProgramRoles.ProgramFaculty,
            IsActive = true };
        var manager = new SqlStaffEntity { Id = Guid.NewGuid(),
            Username = "absence-manager@selcuk.edu.tr", FullName = "Birim Sorumlusu",
            Role = ProgramRoles.UnitResponsible, Faculty = ProgramRoles.ProgramFaculty,
            IsActive = true };
        db.StudentStaffAssignments.Add(new ProgramStudentStaffAssignment
        { Participation = own, StaffId = worker.Id, From = own.Start.AddDays(1),
            AssignedBy = manager.Id });
        await db.SaveChangesAsync();
        accounts.Staff.AddRange(worker, otherWorker, manager);
        var studentAccount = new SqlStudentEntity { Id = Guid.NewGuid(),
            StudentNo = student.StudentNo, TcNo = student.TcNo,
            StudentEmail = student.Email, Faculty = student.Faculty };
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink { AccountId = studentAccount.Id,
            ProgramStudentId = student.Id, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();

        MemorySession Session(string role)
        {
            var session = new MemorySession();
            if (role == "student") session.SetString(IskurController.StudentIdKey,
                studentAccount.Id.ToString());
            else
            {
                session.SetString(LoginController.AdminSessionKey, "true");
                session.SetString("StaffId", (role switch
                { "worker" => worker.Id, "other" => otherWorker.Id, _ => manager.Id }).ToString());
            }
            return session;
        }
        async Task<(ProgramController Mvc, ProgramAbsenceNoticeApiController Api)> Controllers(string role)
        {
            var session = Session(role);
            var access = new ProgramAccess(accounts, db, clock);
            Check(await access.Load(session), $"{role} oturumu yüklendi");
            var context = new DefaultHttpContext { Session = session };
            var mvc = new ProgramController(db, accounts, access, clock)
            { ControllerContext = new ControllerContext { HttpContext = context } };
            mvc.TempData = new TempDataDictionary(context, new MemoryTempData());
            var api = new ProgramAbsenceNoticeApiController(db, access, clock)
            { ControllerContext = new ControllerContext { HttpContext = context } };
            return (mvc, api);
        }
        var ownControllers = await Controllers("worker");
        var otherControllers = await Controllers("other");
        var managerControllers = await Controllers("manager");
        var studentControllers = await Controllers("student");
        var request = new ProgramAbsenceNoticeRequest(eligibleDay.Id,
            "Planlı günde öğrenci gelmedi");

        Check(await ownControllers.Api.Create(own.Id,
                new ProgramAbsenceNoticeRequest(leaveDay.Id, "İzinli gündeki bildirim"))
                is ObjectResult { StatusCode: 409 } && await db.Notices.CountAsync() == 0,
            "Kişisel izinli günde devamsızlık bildirimi açılmaz");
        Check(await ownControllers.Api.Create(own.Id,
                new ProgramAbsenceNoticeRequest(pendingDay.Id, "Onaysız plan günü"))
                is ObjectResult { StatusCode: 409 },
            "Onaysız plan günü için bildirim açılmaz");
        Check(await ownControllers.Api.Create(own.Id,
                new ProgramAbsenceNoticeRequest(foreignDay.Id, "Başkasının günü"))
                is NotFoundResult,
            "Başkasının plan günü kendi katılımına bağlanamaz");
        Check(await ownControllers.Api.Create(foreign.Id,
                new ProgramAbsenceNoticeRequest(foreignDay.Id, "Başkasının günü"))
                is ObjectResult { StatusCode: 403 } && await db.Notices.CountAsync() == 0,
            "Başkasının katılımına IDOR isteği reddedilir");
        Check(await otherControllers.Api.Create(own.Id, request)
                is ObjectResult { StatusCode: 403 } &&
              await otherControllers.Mvc.Notify(own.Id, today, request.Not!)
                is StatusCodeResult { StatusCode: 403 },
            "Tarihli ataması olmayan personel bildirim yazamaz");
        Check(await managerControllers.Api.Create(own.Id, request)
                is StatusCodeResult { StatusCode: 403 } &&
              await studentControllers.Api.Create(own.Id, request)
                is StatusCodeResult { StatusCode: 403 },
            "Birim sorumlusu veya öğrenci sorumlu personel adına bildirim yazamaz");
        Check(await ownControllers.Api.Create(own.Id,
                new ProgramAbsenceNoticeRequest(eligibleDay.Id, " "))
                is ObjectResult { StatusCode: 400 },
            "Açıklamasız bildirim reddedilir");
        var mvcResult = await ownControllers.Mvc.Notify(own.Id, today,
            "MVC üzerinden devamsızlık bildirimi");
        Check(mvcResult is RedirectToActionResult && await db.Notices.CountAsync() == 1,
            "MVC bildirimi ortak servisle kaydeder");
        var created = await ownControllers.Api.Create(own.Id, request);
        Check(created is CreatedAtActionResult { Value: ProgramAbsenceNoticeResponse
                { PlanGunuKimligi: var dayId, Durum: "Birimde" } } &&
              dayId == eligibleDay.Id && await db.Notices.CountAsync() == 2,
            "API bildirimi ve okunabilir Location oluşturur");
        Check(await db.Audits.CountAsync(a =>
                  a.Action == "Birime devamsızlık bildirimi") == 2 &&
              await db.Notices.AllAsync(n => n.By == worker.Id && n.Date == today),
            "MVC/API aynı aktör, tarih ve tek işlem izi kuralını kullanır");
        var noticeId = ((ProgramAbsenceNoticeResponse)((CreatedAtActionResult)created).Value!).BildirimKimligi;
        Check(await ownControllers.Api.Get(own.Id, noticeId) is OkObjectResult &&
              await otherControllers.Api.Get(own.Id, noticeId) is NotFoundResult,
            "Bildirim okuması tarihli yetki kapsamıyla sınırlıdır");
        Check(typeof(ProgramAbsenceNoticeApiController)
                .GetMethod(nameof(ProgramAbsenceNoticeApiController.Create))!
                .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null,
            "POST eylemi ASP.NET CSRF filtresi taşır");

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramAbsenceNoticeApiController).Assembly);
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
            var session = context.Session;
            if (role == "student") session.SetString(IskurController.StudentIdKey,
                studentAccount.Id.ToString());
            else
            {
                session.SetString(LoginController.AdminSessionKey, "true");
                session.SetString("StaffId", (role switch
                { "worker" => worker.Id, "other" => otherWorker.Id, _ => manager.Id }).ToString());
            }
            return Results.Ok();
        });
        app.MapGet("/_test/csrf", (HttpContext context,
            [Microsoft.AspNetCore.Mvc.FromServices] IAntiforgery antiforgery) =>
            antiforgery.GetAndStoreTokens(context).RequestToken!);
        app.MapControllers();
        await app.StartAsync();
        var origin = new Uri(app.Urls.Single());
        var path = $"/api/v1/katilimlar/{own.Id}/devamsizlik-bildirimleri";
        async Task<HttpResponseMessage> Post(HttpClient client, string route,
            string? token, ProgramAbsenceNoticeRequest body)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, route)
            { Content = JsonContent.Create(body) };
            if (token is not null)
                message.Headers.TryAddWithoutValidation("RequestVerificationToken", token);
            return await client.SendAsync(message);
        }
        using var workerClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = origin };
        await workerClient.GetAsync("/_test/login/worker");
        using var noToken = await Post(workerClient, path, null, request);
        Check(noToken.StatusCode == HttpStatusCode.BadRequest &&
              await db.Notices.CountAsync() == 2,
            "CSRF belirteci olmayan HTTP POST kayıt yazamaz");
        var csrf = await workerClient.GetStringAsync("/_test/csrf");
        using var httpCreated = await Post(workerClient, path, csrf, request);
        Check(httpCreated.StatusCode == HttpStatusCode.Created &&
              httpCreated.Headers.Location is not null &&
              await db.Notices.CountAsync() == 3,
            "Yetkili HTTP POST 201 ve Location döndürür");
        using var location = await workerClient.GetAsync(httpCreated.Headers.Location);
        Check(location.StatusCode == HttpStatusCode.OK,
            "201 Location bildirim kaynağını açar");
        using var crossStudent = await Post(workerClient,
            $"/api/v1/katilimlar/{foreign.Id}/devamsizlik-bildirimleri",
            csrf, new ProgramAbsenceNoticeRequest(foreignDay.Id, "Başkasının bildirimi"));
        Check(crossStudent.StatusCode == HttpStatusCode.Forbidden &&
              await db.Notices.CountAsync() == 3,
            "HTTP üzerinden başka öğrenci katılımı reddedilir");
        using var studentClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = origin };
        await studentClient.GetAsync("/_test/login/student");
        var studentCsrf = await studentClient.GetStringAsync("/_test/csrf");
        using var studentDenied = await Post(studentClient, path, studentCsrf, request);
        Check(studentDenied.StatusCode == HttpStatusCode.Forbidden,
            "Öğrenci HTTP üzerinden bildirim yazamaz");
        using var anonymous = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = origin };
        var anonymousCsrf = await anonymous.GetStringAsync("/_test/csrf");
        using var anonymousDenied = await Post(anonymous, path, anonymousCsrf, request);
        Check(anonymousDenied.StatusCode == HttpStatusCode.Unauthorized,
            "Oturumsuz ancak CSRF belirteçli POST 401 döndürür");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} absence notice API checks passed.");
    }
}
