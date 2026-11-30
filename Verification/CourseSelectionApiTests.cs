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
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

internal static class CourseSelectionApiTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool value, string name)
        {
            if (!value) throw new Exception("FAIL " + name);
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

        const string term = "2026-2027 Güz";
        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 23, 9, 0, 0,
            TimeSpan.FromHours(3)));
        var department = new ProgramDepartment
        { Faculty = ProgramRoles.ProgramFaculty, Name = "Sentetik mühendislik" };
        var student = new ProgramStudent
        {
            Name = "Sentetik öğrenci", StudentNo = "233301981", TcNo = "10000009811",
            Email = "selection-student@example.invalid", Faculty = department.Faculty,
            Department = department.Name, DepartmentId = department.Id
        };
        var peer = new ProgramStudent
        {
            Name = "Sentetik diğer öğrenci", StudentNo = "233301982", TcNo = "10000009812",
            Email = "selection-peer@example.invalid", Faculty = department.Faculty,
            Department = department.Name, DepartmentId = department.Id
        };
        var participation = new Participation { Student = student, Start = new(2026, 11, 1) };
        var otherParticipation = new Participation { Student = peer, Start = participation.Start };
        var course = new ProgramCourse
        {
            Faculty = department.Faculty, DepartmentId = department.Id, Term = term,
            Code = "SYN401", Name = "Sentetik ders", StartsOn = new(2026, 11, 24),
            EndsOn = new(2026, 12, 31)
        };
        var morning = new ProgramCourseSection { Course = course, Code = "A", EducationCode = "01" };
        var alternate = new ProgramCourseSection { Course = course, Code = "B", EducationCode = "01" };
        var evening = new ProgramCourseSection { Course = course, Code = "I", EducationCode = "11" };
        var secondCourse = new ProgramCourse
        {
            Faculty = department.Faculty, DepartmentId = department.Id, Term = term,
            Code = "SYN402", Name = "Sentetik ikinci ders", StartsOn = course.StartsOn,
            EndsOn = course.EndsOn
        };
        var secondSection = new ProgramCourseSection
        { Course = secondCourse, Code = "A", EducationCode = "01" };
        var conflictingCourse = new ProgramCourse
        {
            Faculty = department.Faculty, DepartmentId = department.Id, Term = term,
            Code = "SYN403", Name = "Çakışan ders", StartsOn = course.StartsOn,
            EndsOn = course.EndsOn
        };
        var conflictingSection = new ProgramCourseSection
        { Course = conflictingCourse, Code = "A", EducationCode = "01" };
        db.Departments.Add(department);
        db.Participations.AddRange(participation, otherParticipation);
        db.CourseSections.AddRange(morning, alternate, evening, secondSection, conflictingSection);
        db.CourseSessions.AddRange(
            new ProgramCourseSession { Section = morning, Weekday = 2, StartTime = new(9, 0), EndTime = new(10, 0) },
            new ProgramCourseSession { Section = alternate, Weekday = 3, StartTime = new(11, 0), EndTime = new(12, 0) },
            new ProgramCourseSession { Section = evening, Weekday = 2, StartTime = new(18, 0), EndTime = new(19, 0) },
            new ProgramCourseSession { Section = secondSection, Weekday = 4, StartTime = new(13, 0), EndTime = new(14, 0) },
            new ProgramCourseSession { Section = conflictingSection, Weekday = 2, StartTime = new(9, 0), EndTime = new(10, 0) });
        await db.SaveChangesAsync();

        var account = new SqlStudentEntity { Id = Guid.NewGuid(), StudentNo = student.StudentNo,
            TcNo = student.TcNo, StudentEmail = student.Email, Faculty = student.Faculty };
        var peerAccount = new SqlStudentEntity { Id = Guid.NewGuid(), StudentNo = peer.StudentNo,
            TcNo = peer.TcNo, StudentEmail = peer.Email, Faculty = peer.Faculty };
        var secretary = new SqlStaffEntity { Id = Guid.NewGuid(),
            Username = "selection-secretary@selcuk.edu.tr", Role = ProgramRoles.Secretary,
            Faculty = department.Faculty, IsActive = true };
        var manager = new SqlStaffEntity { Id = Guid.NewGuid(),
            Username = "selection-manager@selcuk.edu.tr", Role = ProgramRoles.UnitResponsible,
            Faculty = department.Faculty, IsActive = true };
        accounts.Students.AddRange(account, peerAccount);
        accounts.Staff.AddRange(secretary, manager);
        accounts.AccountLinks.AddRange(
            new StudentAccountLink { AccountId = account.Id, ProgramStudentId = student.Id,
                MemberId = Guid.NewGuid() },
            new StudentAccountLink { AccountId = peerAccount.Id, ProgramStudentId = peer.Id,
                MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();

        async Task<ProgramCourseSelectionApiController> Api(Guid accountId, bool staff)
        {
            var session = new MemorySession();
            if (staff)
            {
                session.SetString(LoginController.AdminSessionKey, "true");
                session.SetString("StaffId", accountId.ToString());
            }
            else session.SetString(IskurController.StudentIdKey, accountId.ToString());
            var access = new ProgramAccess(accounts, db, clock);
            Check(await access.Load(session), "Sentetik aktör oturumu yüklendi");
            return new ProgramCourseSelectionApiController(db, access, clock)
            { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = session } } };
        }

        var own = await Api(account.Id, false);
        var foreign = await Api(peerAccount.Id, false);
        var staffApi = await Api(secretary.Id, true);
        var managerApi = await Api(manager.Id, true);
        var ownList = (await own.Sections(term, default) as OkObjectResult)?.Value;
        var ownJson = JsonSerializer.Serialize(ownList);
        Check(ownList is not null && ownJson.Contains(morning.Id.ToString()) &&
            !ownJson.Contains(evening.Id.ToString()),
            "Öğrenci yalnız kendi öğretim türünün şubelerini listeler");
        var staffJson = JsonSerializer.Serialize((await staffApi.Sections(term, default)
            as OkObjectResult)?.Value);
        Check(staffJson.Contains(evening.Id.ToString()),
            "Sekreter normal ve ikinci öğretim şubelerini listeler");
        Check(await managerApi.Sections(term, default) is ObjectResult { StatusCode: 403 },
            "Yetkisiz personel katalog yetkisi alamaz");
        Check(await foreign.Replace(participation.Id, term,
            new CourseSelectionPutRequest([morning.Id]), default)
            is ObjectResult { StatusCode: 404 },
            "Öğrenci başka katılımı değiştiremez");
        Check(await staffApi.Replace(participation.Id, term,
            new CourseSelectionPutRequest([morning.Id]), default)
            is ObjectResult { StatusCode: 403 }, "Sekreter öğrenci ders seçimini yazamaz");
        Check(await own.Replace(participation.Id, term,
            new CourseSelectionPutRequest([evening.Id]), default)
            is ObjectResult { StatusCode: 403 }, "Yanlış öğretim türü reddedilir");
        Check(await own.Replace(participation.Id, term,
            new CourseSelectionPutRequest([morning.Id, morning.Id]), default)
            is ObjectResult { StatusCode: 400 }, "Tekrarlı şube kimliği reddedilir");

        Check(await own.Replace(participation.Id, term,
            new CourseSelectionPutRequest([morning.Id]), default) is OkObjectResult,
            "Öğrenci şubeyi toplu seçimle beyan eder");
        var firstEvents = await db.AcademicEvents.CountAsync(e => e.ParticipationId == participation.Id &&
            e.Source == "Catalog");
        var firstAudit = await db.Audits.CountAsync(a => a.Action == "Ders seçimleri yenilendi");
        Check(firstEvents > 0 && firstAudit == 1, "Ders saatleri ve audit oluşturulur");
        var same = (await own.Replace(participation.Id, term,
            new CourseSelectionPutRequest([morning.Id]), default) as OkObjectResult)?.Value;
        Check(JsonSerializer.Serialize(same).Contains("\"Degisti\":false") &&
            await db.Audits.CountAsync(a => a.Action == "Ders seçimleri yenilendi") == firstAudit &&
            await db.AcademicEvents.CountAsync(e => e.ParticipationId == participation.Id &&
                e.Source == "Catalog") == firstEvents,
            "Aynı PUT idempotenttir; kayıt ve audit çoğalmaz");
        Check(await own.Replace(participation.Id, term,
            new CourseSelectionPutRequest([alternate.Id]), default) is OkObjectResult &&
            await db.CourseDeclarations.CountAsync(d => d.ParticipationId == participation.Id &&
                d.WithdrawnAt == null) == 1 &&
            await db.CourseDeclarations.CountAsync(d => d.ParticipationId == participation.Id &&
                d.WithdrawnAt != null) == 1,
            "Şube değişiminde geçmiş beyan korunur ve aktif şube atomik yenilenir");
        Check(await own.Replace(participation.Id, term,
            new CourseSelectionPutRequest([]), default) is OkObjectResult &&
            !await db.CourseDeclarations.AnyAsync(d => d.ParticipationId == participation.Id &&
                d.WithdrawnAt == null) &&
            !await db.AcademicEvents.AnyAsync(e => e.ParticipationId == participation.Id &&
                e.Source == "Catalog"),
            "Boş liste yalnız gelecek takvim derslerini kaldırır");
        Check(await own.Replace(participation.Id, term,
            new CourseSelectionPutRequest([morning.Id, secondSection.Id]), default)
            is OkObjectResult &&
            await db.CourseDeclarations.CountAsync(d => d.ParticipationId == participation.Id &&
                d.WithdrawnAt == null) == 2,
            "Birden fazla ders tek PUT ile atomik beyan edilir");
        var stableEvents = await db.AcademicEvents.CountAsync(e => e.ParticipationId == participation.Id &&
            e.Source == "Catalog");
        Check(await own.Replace(participation.Id, term,
            new CourseSelectionPutRequest([morning.Id, conflictingSection.Id]), default)
            is ObjectResult { StatusCode: 409 } &&
            await db.CourseDeclarations.CountAsync(d => d.ParticipationId == participation.Id &&
                d.WithdrawnAt == null) == 2 &&
            await db.AcademicEvents.CountAsync(e => e.ParticipationId == participation.Id &&
                e.Source == "Catalog") == stableEvents,
            "Çakışan toplu seçim hiçbir kısmi değişiklik yapmaz");
        Check(await own.Replace(participation.Id, term,
            new CourseSelectionPutRequest([]), default) is OkObjectResult,
            "Toplu seçilen dersler birlikte geri çekilir");
        Check(typeof(ProgramCourseSelectionApiController).GetMethod(nameof(ProgramCourseSelectionApiController.Replace))!
            .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null,
            "PUT CSRF doğrulaması ister");

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramCourseSelectionApiController).Assembly);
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
        app.MapGet("/_test/student", (HttpContext context) =>
        {
            context.Session.SetString(IskurController.StudentIdKey, account.Id.ToString());
            return Results.Ok();
        });
        app.MapGet("/_test/secretary", (HttpContext context) =>
        {
            context.Session.Clear();
            context.Session.SetString(LoginController.AdminSessionKey, "true");
            context.Session.SetString("StaffId", secretary.Id.ToString());
            return Results.Ok();
        });
        app.MapGet("/_test/csrf", (HttpContext context, [FromServices] IAntiforgery antiforgery) =>
            antiforgery.GetAndStoreTokens(context).RequestToken!);
        app.MapControllers();
        await app.StartAsync();
        using var client = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = new Uri(app.Urls.Single()) };
        var url = $"/api/v1/katilimlar/{participation.Id}/ders-secimleri/{Uri.EscapeDataString(term)}";
        Check((await client.GetAsync($"/api/v1/ders-subeleri?donem={Uri.EscapeDataString(term)}"))
            .StatusCode == HttpStatusCode.Unauthorized, "Anonim katalog HTTP erişimi kapalıdır");
        await client.GetAsync("/_test/student");
        var get = await client.GetAsync($"/api/v1/ders-subeleri?donem={Uri.EscapeDataString(term)}");
        Check(get.StatusCode == HttpStatusCode.OK &&
            (await get.Content.ReadAsStringAsync()).Contains(morning.Id.ToString()),
            "Öğrenci katalog REST GET yanıtını alır");
        Check((await client.PutAsJsonAsync(url, new CourseSelectionPutRequest([morning.Id])))
            .StatusCode == HttpStatusCode.BadRequest &&
            !await db.CourseDeclarations.AnyAsync(d => d.ParticipationId == participation.Id &&
                d.WithdrawnAt == null), "CSRF'siz PUT veriyi değiştirmeden reddedilir");
        var token = await client.GetStringAsync("/_test/csrf");
        async Task<HttpResponseMessage> Put(Guid id, IReadOnlyList<Guid> selected)
        {
            using var message = new HttpRequestMessage(HttpMethod.Put,
                $"/api/v1/katilimlar/{id}/ders-secimleri/{Uri.EscapeDataString(term)}")
            { Content = JsonContent.Create(new CourseSelectionPutRequest(selected)) };
            message.Headers.TryAddWithoutValidation("RequestVerificationToken", token);
            return await client.SendAsync(message);
        }
        Check((await Put(participation.Id, [morning.Id])).StatusCode == HttpStatusCode.OK &&
            await db.CourseDeclarations.AnyAsync(d => d.ParticipationId == participation.Id &&
                d.SectionId == morning.Id && d.WithdrawnAt == null),
            "Tokenli PUT gerçek HTTP üzerinden ders seçimini kaydeder");
        var repeat = await Put(participation.Id, [morning.Id]);
        Check(repeat.StatusCode == HttpStatusCode.OK &&
            (await repeat.Content.ReadAsStringAsync()).Contains("\"degisti\":false"),
            "Tekrarlanan HTTP PUT değişiklik yapmaz");
        Check((await Put(otherParticipation.Id, [morning.Id])).StatusCode == HttpStatusCode.NotFound,
            "HTTP PUT yabancı katılıma erişemez");
        await client.GetAsync("/_test/secretary");
        var staffGet = await client.GetAsync($"/api/v1/ders-subeleri?donem={Uri.EscapeDataString(term)}");
        Check(staffGet.StatusCode == HttpStatusCode.OK &&
            (await staffGet.Content.ReadAsStringAsync()).Contains(evening.Id.ToString()),
            "Sekreter HTTP GET tüm öğretim şubelerini okur");
        Check((await Put(participation.Id, [])).StatusCode == HttpStatusCode.Forbidden,
            "Sekreter HTTP PUT ile öğrenci seçimini değiştiremez");
        await app.StopAsync();
        Console.WriteLine($"PASS course-selection-api: {checks} checks");
    }

    private sealed class FrozenClock(DateTimeOffset now) : TimeProvider
    { public override DateTimeOffset GetUtcNow() => now; }
}
