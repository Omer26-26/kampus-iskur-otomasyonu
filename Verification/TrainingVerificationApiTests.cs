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

internal static class TrainingVerificationApiTests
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

        ProgramStudent Student(int suffix, string faculty = TrainingRules.ProgramFaculty,
            bool active = true) => new()
        {
            TcNo = $"{10000000000L + suffix}", StudentNo = $"233301{suffix:000}",
            Name = $"Eğitim Test {suffix}", Faculty = faculty, Department = "Test",
            Email = $"verification-{suffix}@example.invalid", Active = active
        };
        Participation Period(int suffix, string faculty = TrainingRules.ProgramFaculty,
            bool active = true, DateOnly? end = null) => new()
        {
            Student = Student(suffix, faculty, active), Start = new(2026, 10, 1),
            End = end ?? new DateOnly(2027, 9, 30)
        };
        var limited = Period(981);
        var overlap = Period(982);
        var mvcPeriod = Period(983);
        var httpPeriod = Period(984);
        var outside = Period(985, "Fen Fakültesi");
        var inactive = Period(986, active: false);
        var ended = Period(987, end: new DateOnly(2026, 11, 1));
        db.Participations.AddRange(limited, overlap, mvcPeriod, httpPeriod, outside,
            inactive, ended);
        var limitDate = new DateOnly(2026, 11, 18);
        var overlapDate = limitDate.AddDays(-1);
        var mvcDate = limitDate.AddDays(1);
        var httpDate = limitDate.AddDays(2);
        var futureDate = new DateOnly(2026, 12, 18);
        ProgramTraining Training(DateOnly date, string faculty = TrainingRules.ProgramFaculty)
            => new() { Date = date, Faculty = faculty, Title = $"{date:yyyy-MM-dd} eğitimi" };
        var limitTraining = Training(limitDate);
        var overlapTraining = Training(overlapDate);
        var mvcTraining = Training(mvcDate);
        var httpTraining = Training(httpDate);
        var futureTraining = Training(futureDate);
        var foreignTraining = Training(limitDate, "Fen Fakültesi");
        db.Trainings.AddRange(limitTraining, overlapTraining, mvcTraining,
            httpTraining, futureTraining, foreignTraining);
        var limitedDates = Enumerable.Range(0, 300)
            .Select(offset => new DateOnly(2026, 10, 1).AddDays(offset))
            .Where(date => date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)
                && date != limitDate).Take(140).ToList();
        var overlapDates = Enumerable.Range(0, 300)
            .Select(offset => new DateOnly(2026, 10, 1).AddDays(offset))
            .Where(date => date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            .Take(140).ToList();
        void Plans(Participation period, List<DateOnly> dates)
        {
            foreach (var group in dates.GroupBy(d => (d.Year, d.Month)))
                db.Plans.Add(new MonthlyPlan { Participation = period,
                    Year = group.Key.Year, Month = group.Key.Month, State = "Onaylandı",
                    Days = group.Select(date => new PlannedDay
                    { Date = date, Slot = "Tam", Hours = 7.5m }).ToList() });
        }
        Plans(limited, limitedDates);
        Plans(overlap, overlapDates);
        await db.SaveChangesAsync();

        var secretary = new SqlStaffEntity { Id = Guid.NewGuid(),
            Username = "verify-secretary@selcuk.edu.tr", FullName = "Sekreter",
            Role = ProgramRoles.Secretary, Faculty = TrainingRules.ProgramFaculty, IsActive = true };
        var manager = new SqlStaffEntity { Id = Guid.NewGuid(),
            Username = "verify-manager@selcuk.edu.tr", FullName = "Birim Sorumlusu",
            Role = ProgramRoles.UnitResponsible, Faculty = TrainingRules.ProgramFaculty, IsActive = true };
        var studentAccount = new SqlStudentEntity { Id = Guid.NewGuid(),
            StudentNo = limited.Student.StudentNo, TcNo = limited.Student.TcNo,
            StudentEmail = limited.Student.Email, Faculty = limited.Student.Faculty };
        accounts.Staff.AddRange(secretary, manager);
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink { AccountId = studentAccount.Id,
            ProgramStudentId = limited.StudentId, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();

        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 23, 10, 0, 0, TimeSpan.FromHours(3)));
        var secretarySession = new MemorySession();
        secretarySession.SetString(LoginController.AdminSessionKey, "true");
        secretarySession.SetString("StaffId", secretary.Id.ToString());
        var access = new ProgramAccess(accounts, db, clock);
        Check(await access.Load(secretarySession), "Secretary training actor loads");
        var http = new DefaultHttpContext { Session = secretarySession };
        var mvc = new TrainingController(db, access, clock)
        { ControllerContext = new ControllerContext { HttpContext = http } };
        mvc.TempData = new TempDataDictionary(http, new MemoryTempData());
        var api = new ProgramTrainingVerificationApiController(db, access, clock)
        { ControllerContext = new ControllerContext { HttpContext = http } };
        ProgramTrainingVerificationRequest Request(Guid id, string? note = null)
            => new() { KatilimKimligi = id, Not = note };

        Check(await api.Create(foreignTraining.Id, Request(limited.Id))
              is ObjectResult { StatusCode: 404 } &&
              await api.Create(limitTraining.Id, Request(outside.Id))
              is ObjectResult { StatusCode: 404 },
            "Foreign faculty training and participation IDs reveal no records");
        Check(await api.Create(futureTraining.Id, Request(limited.Id))
              is ObjectResult { StatusCode: 409 },
            "Future training cannot be verified");
        Check(await api.Create(limitTraining.Id, Request(inactive.Id))
              is ObjectResult { StatusCode: 409 } &&
              await api.Create(limitTraining.Id, Request(ended.Id))
              is ObjectResult { StatusCode: 409 },
            "Inactive or ended participation cannot be verified");
        Check(await api.Create(limitTraining.Id, Request(limited.Id,
                new string('n', 501))) is ObjectResult { StatusCode: 400 } &&
              await mvc.Verify(limitTraining.Id, limited.Id, new string('n', 501))
                  is BadRequestObjectResult,
            "API and MVC share the 500-character note limit");
        Check(await api.Create(limitTraining.Id, Request(limited.Id, "140 sınırı"))
              is ObjectResult { StatusCode: 409 } &&
              await db.TrainingAttendance.CountAsync() == 0,
            "Distinct 140 work dates block a new training date");
        var leave = new ProgramLeave { Participation = limited,
            Start = limitedDates[0], End = limitedDates[0], Type = "Sağlık raporu",
            State = "Onaylandı", Days = 1m, Reason = "Sentetik rapor" };
        db.Leaves.Add(leave);
        await db.SaveChangesAsync();
        Check(await mvc.Verify(limitTraining.Id, limited.Id, "Sağlık raporu")
              is ConflictObjectResult,
            "Health report does not free a work date from the 140-day count");
        leave.Type = "İzin";
        await db.SaveChangesAsync();
        var verified = await api.Create(limitTraining.Id,
            Request(limited.Id, "  Salonda doğrulandı  ")) as CreatedAtActionResult;
        Check(verified is { Value: ProgramTrainingVerificationResponse
            { Not: "Salonda doğrulandı", Tarih: var resultDate } } &&
              resultDate == limitDate &&
              await db.TrainingAttendance.CountAsync() == 1,
            "Personal leave frees one work date; API verification fits exactly 140");
        var firstAttendance = await db.TrainingAttendance.SingleAsync();
        Check(firstAttendance.VerifiedBy == secretary.Id &&
              await db.Audits.CountAsync(a => a.Action == "Eğitim katılımı doğrulama") == 1,
            "Verification and exactly one audit are committed together");
        Check(await api.Create(limitTraining.Id, Request(limited.Id))
              is ObjectResult { StatusCode: 409 } &&
              await mvc.Verify(limitTraining.Id, limited.Id, null)
                  is ConflictObjectResult &&
              await db.TrainingAttendance.CountAsync() == 1,
            "Repeated API or MVC verification is a conflict without duplicate attendance");
        Check(await api.Create(overlapTraining.Id, Request(overlap.Id))
              is CreatedAtActionResult &&
              ProgramRules.ValidateProgramDateLimit(overlapDates, [overlapDate], []) is null,
            "Training on a planned work date is counted only once at the 140 limit");
        Check(await mvc.Verify(mvcTraining.Id, mvcPeriod.Id, "MVC doğrulaması")
              is RedirectToActionResult &&
              await db.TrainingAttendance.AnyAsync(a => a.TrainingId == mvcTraining.Id &&
                  a.ParticipationId == mvcPeriod.Id),
            "MVC uses the same verification service for its successful path");
        Check(typeof(ProgramTrainingVerificationApiController)
                .GetMethod(nameof(ProgramTrainingVerificationApiController.Create))!
                .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null,
            "REST write has ASP.NET antiforgery validation");

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramTrainingVerificationApiController).Assembly);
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
        var path = $"/api/v1/egitim-gunleri/{httpTraining.Id}/katilim-dogrulamalari";
        using var client = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await client.GetAsync("/_test/login/secretary");
        var body = Request(httpPeriod.Id, "Yüz yüze katılım doğrulandı");
        using var noToken = await client.PostAsJsonAsync(path, body);
        Check(noToken.StatusCode == HttpStatusCode.BadRequest &&
              !await db.TrainingAttendance.AnyAsync(a => a.TrainingId == httpTraining.Id),
            "HTTP write without CSRF token is rejected before insertion");
        var token = await client.GetStringAsync("/_test/csrf");
        async Task<HttpResponseMessage> Post(HttpClient caller, string requestToken,
            string route, ProgramTrainingVerificationRequest request)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, route)
            { Content = JsonContent.Create(request) };
            message.Headers.TryAddWithoutValidation("RequestVerificationToken", requestToken);
            return await caller.SendAsync(message);
        }
        using var created = await Post(client, token, path, body);
        Check(created.StatusCode == HttpStatusCode.Created &&
              created.Headers.Location is { } location &&
              location.OriginalString.Contains("/api/v1/egitim-gunleri/", StringComparison.Ordinal) &&
              await db.TrainingAttendance.AnyAsync(a => a.TrainingId == httpTraining.Id &&
                  a.ParticipationId == httpPeriod.Id),
            "Secretary HTTP POST returns 201 with a persisted verification Location");
        using var found = await client.GetAsync(created.Headers.Location);
        Check(found.StatusCode == HttpStatusCode.OK,
            "201 Location resolves to the verification read resource");
        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Check(json.RootElement.GetProperty("egitimKimligi").GetGuid() == httpTraining.Id &&
              json.RootElement.GetProperty("katilimKimligi").GetGuid() == httpPeriod.Id &&
              json.RootElement.GetProperty("dogrulamaKimligi").GetGuid() != Guid.Empty,
            "HTTP response identifies the scoped training and participation");
        using var duplicate = await Post(client, token, path, body);
        Check(duplicate.StatusCode == HttpStatusCode.Conflict &&
              await db.TrainingAttendance.CountAsync(a => a.TrainingId == httpTraining.Id) == 1,
            "Repeated HTTP POST is 409 and does not duplicate the attendance");
        using var foreign = await Post(client, token, path, Request(outside.Id));
        Check(foreign.StatusCode == HttpStatusCode.NotFound &&
              !await db.TrainingAttendance.AnyAsync(a => a.ParticipationId == outside.Id),
            "Foreign faculty participation is not addressable through HTTP write");
        using var unknown = await Post(client, token, path, Request(Guid.NewGuid()));
        Check(unknown.StatusCode == HttpStatusCode.NotFound,
            "Unknown participation returns the same non-disclosing 404");

        using var managerClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await managerClient.GetAsync("/_test/login/manager");
        var managerToken = await managerClient.GetStringAsync("/_test/csrf");
        using var managerDenied = await Post(managerClient, managerToken, path,
            Request(httpPeriod.Id));
        Check(managerDenied.StatusCode == HttpStatusCode.Forbidden,
            "Unit manager cannot verify training attendance");
        using var studentClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await studentClient.GetAsync("/_test/login/student");
        var studentToken = await studentClient.GetStringAsync("/_test/csrf");
        using var studentDenied = await Post(studentClient, studentToken, path,
            Request(limited.Id));
        Check(studentDenied.StatusCode == HttpStatusCode.Forbidden,
            "Student cannot verify own training attendance");
        using var anonymousClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        var anonymousToken = await anonymousClient.GetStringAsync("/_test/csrf");
        using var anonymousDenied = await Post(anonymousClient, anonymousToken, path,
            Request(httpPeriod.Id));
        Check(anonymousDenied.StatusCode == HttpStatusCode.Unauthorized,
            "Anonymous token-bearing request is still HTTP 401");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} training verification API checks passed.");
    }
}
