using System.Net;
using System.Net.Http.Json;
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

internal static class ProgramCourseSectionsApiTests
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
        await using var accounts = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(accountConnection).Options);
        await db.Database.EnsureCreatedAsync();
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync(
            "CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        const string term = "2026-2027 Güz";
        var computer = new ProgramDepartment { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Bilgisayar Mühendisliği" };
        var electrical = new ProgramDepartment { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Elektrik Mühendisliği" };
        db.Departments.AddRange(computer, electrical);
        ProgramCourse Course(ProgramDepartment department, string code) => new()
        {
            Faculty = ProgramRoles.ProgramFaculty, Department = department, Term = term,
            Code = code, Name = code + " Ders", StartsOn = new(2026, 10, 1),
            EndsOn = new(2027, 1, 31)
        };
        var computerCourse = Course(computer, "BMU401");
        var electricalCourse = Course(electrical, "ELK401");
        var foreignCourse = new ProgramCourse
        {
            Faculty = "Fen Fakültesi", Term = term, Code = "FEN401", Name = "Fen Dersi",
            StartsOn = new(2026, 10, 1), EndsOn = new(2027, 1, 31)
        };
        db.Courses.AddRange(computerCourse, electricalCourse, foreignCourse);
        var existingSection = new ProgramCourseSection
        { Course = computerCourse, Code = "A", EducationCode = "01" };
        var eveningSection = new ProgramCourseSection
        { Course = computerCourse, Code = "I", EducationCode = "11" };
        var otherSection = new ProgramCourseSection
        { Course = electricalCourse, Code = "A", EducationCode = "01" };
        db.CourseSections.AddRange(existingSection, eveningSection, otherSection);
        db.CourseSessions.AddRange(
            new ProgramCourseSession { Section = existingSection, Weekday = 1,
                StartTime = new(9, 0), EndTime = new(10, 0), Place = "A101" },
            new ProgramCourseSession { Section = eveningSection, Weekday = 1,
                StartTime = new(18, 0), EndTime = new(20, 0), Place = "A201" });
        var student = new ProgramStudent
        {
            TcNo = "10000004901", StudentNo = "233301901", Name = "Şube Öğrencisi",
            Faculty = ProgramRoles.ProgramFaculty, Department = computer.Name,
            DepartmentId = computer.Id, Email = "course-section@example.invalid"
        };
        db.Participations.Add(new Participation
        { Student = student, Start = new(2026, 10, 1) });
        await db.SaveChangesAsync();
        SqlStaffEntity Staff(string name, string role) => new()
        {
            Id = Guid.NewGuid(), Username = name + "@selcuk.edu.tr", FullName = name,
            Role = role, Faculty = ProgramRoles.ProgramFaculty, IsActive = true
        };
        var secretary = Staff("section-secretary", ProgramRoles.Secretary);
        var manager = Staff("section-manager", ProgramRoles.UnitResponsible);
        accounts.Staff.AddRange(secretary, manager);
        var studentAccount = new SqlStudentEntity
        {
            Id = Guid.NewGuid(), TcNo = student.TcNo, StudentNo = student.StudentNo,
            StudentEmail = student.Email, Faculty = student.Faculty
        };
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink
        {
            AccountId = studentAccount.Id, ProgramStudentId = student.Id,
            MemberId = Guid.NewGuid()
        });
        await accounts.SaveChangesAsync();

        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 23, 10, 0, 0,
            TimeSpan.FromHours(3)));
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options =>
                options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramCourseSectionsApiController).Assembly);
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
            if (role == "student")
                context.Session.SetString(IskurController.StudentIdKey,
                    studentAccount.Id.ToString());
            else
            {
                context.Session.SetString(LoginController.AdminSessionKey, "true");
                context.Session.SetString("StaffId", (role == "manager" ? manager.Id :
                    secretary.Id).ToString());
            }
            return Results.Ok();
        });
        app.MapGet("/_test/csrf", (HttpContext context, IAntiforgery anti) =>
            anti.GetAndStoreTokens(context).RequestToken!);
        app.MapControllers();
        await app.StartAsync();
        var baseUri = new Uri(app.Urls.Single());
        using var secretaryClient = Client(baseUri);
        using var studentClient = Client(baseUri);
        using var managerClient = Client(baseUri);
        using var anonymousClient = Client(baseUri);
        await secretaryClient.GetAsync("/_test/login/secretary");
        await studentClient.GetAsync("/_test/login/student");
        await managerClient.GetAsync("/_test/login/manager");
        var query = "/api/v1/ders-subeleri?donem=" + Uri.EscapeDataString(term);
        using var getAll = await secretaryClient.GetAsync(query);
        using var getAllJson = JsonDocument.Parse(await getAll.Content.ReadAsStringAsync());
        Check(getAll.StatusCode == HttpStatusCode.OK &&
              getAllJson.RootElement.GetProperty("subeler").GetArrayLength() == 3,
            "Sekreter dönem şubelerini ve oturumlarını okur");
        using var getDepartment = await secretaryClient.GetAsync(query +
            "&bolumKimligi=" + computer.Id);
        using var departmentJson = JsonDocument.Parse(
            await getDepartment.Content.ReadAsStringAsync());
        Check(getDepartment.StatusCode == HttpStatusCode.OK &&
              departmentJson.RootElement.GetProperty("subeler").GetArrayLength() == 2,
            "Bölüm filtresi yalnız seçilen bölüm şubelerini döndürür");
        using var studentGet = await studentClient.GetAsync(query);
        using var studentJson = JsonDocument.Parse(await studentGet.Content.ReadAsStringAsync());
        Check(studentGet.StatusCode == HttpStatusCode.OK &&
              studentJson.RootElement.GetProperty("subeler").GetArrayLength() == 1 &&
              studentJson.RootElement.GetProperty("subeler")[0]
                  .GetProperty("id").GetGuid() == existingSection.Id,
            "Öğrenci kendi bölümünün yalnız uygun öğretim türü şubesini görür");
        using var studentWrongDepartment = await studentClient.GetAsync(query +
            "&bolumKimligi=" + electrical.Id);
        using var wrongDepartment = await secretaryClient.GetAsync(query +
            "&bolumKimligi=" + Guid.NewGuid());
        Check(studentWrongDepartment.StatusCode == HttpStatusCode.NotFound &&
              wrongDepartment.StatusCode == HttpStatusCode.NotFound,
            "Başka veya bilinmeyen bölüm filtresi kapsamı aşmaz");
        using var managerGet = await managerClient.GetAsync(query);
        using var anonymousGet = await anonymousClient.GetAsync(query);
        Check(managerGet.StatusCode == HttpStatusCode.Forbidden &&
              anonymousGet.StatusCode == HttpStatusCode.Unauthorized,
            "Katalog okuması yalnız ilgili oturumlara açıktır");

        var request = new ProgramCourseSectionCreateRequest(computerCourse.Id, term,
            " b ", "01",
            [new(2, new(9, 0), new(10, 0), " B201 "),
             new(2, new(10, 0), new(11, 0), " B201 ")]);
        using var csrfDenied = await Post(secretaryClient, request);
        Check(csrfDenied.StatusCode == HttpStatusCode.BadRequest &&
              !await db.CourseSections.AnyAsync(s => s.Code == "B"),
            "Şube POST isteği CSRF token olmadan kayıt açmaz");
        var token = await secretaryClient.GetStringAsync("/_test/csrf");
        using var created = await Post(secretaryClient, request, token);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var sectionId = createdJson.RootElement.GetProperty("subeKimligi").GetGuid();
        Check(created.StatusCode == HttpStatusCode.Created &&
              created.Headers.Location?.ToString() == query &&
              sectionId != Guid.Empty &&
              createdJson.RootElement.GetProperty("oturumlar").GetArrayLength() == 2 &&
              await db.CourseSections.AnyAsync(s => s.Id == sectionId && s.Code == "B") &&
              await db.CourseSessions.CountAsync(s => s.SectionId == sectionId) == 2 &&
              await db.CourseSessions.Where(s => s.SectionId == sectionId)
                  .AllAsync(s => s.Place == "B201"),
            "Tokenlı POST şube ve çakışmayan iki oturumu tek işlemde oluşturur");
        var auditCount = await db.Audits.CountAsync(a => a.Action == "Ders şubesi kaydı");
        Check(auditCount == 1 && await db.Audits.AnyAsync(a =>
                  a.Record == sectionId.ToString() && a.Actor == secretary.Id.ToString()),
            "Şube ve oturum işlemi aktörle audit'e yazılır");
        using var duplicate = await Post(secretaryClient, request, token);
        Check(duplicate.StatusCode == HttpStatusCode.Conflict &&
              await db.CourseSections.CountAsync(s => s.CourseId == computerCourse.Id &&
                  s.Code == "B") == 1 &&
              await db.Audits.CountAsync(a => a.Action == "Ders şubesi kaydı") == auditCount,
            "Tekrar POST şube, oturum veya audit çoğaltmaz");
        var overlapRequest = request with
        {
            SubeKodu = "C", Oturumlar =
            [new(3, new(9, 0), new(10, 0), "A101"),
             new(3, new(9, 30), new(11, 0), "A101")]
        };
        using var overlap = await Post(secretaryClient, overlapRequest, token);
        using var invalidTime = await Post(secretaryClient, request with
        { SubeKodu = "D", Oturumlar = [new(3, new(10, 0), new(9, 0), "A101")] }, token);
        Check(overlap.StatusCode == HttpStatusCode.Conflict &&
              invalidTime.StatusCode == HttpStatusCode.BadRequest &&
              !await db.CourseSections.AnyAsync(s => s.Code == "C" || s.Code == "D"),
            "Çakışan veya ters saatli oturum bütün şube yazımını reddeder");
        using var mismatch = await Post(secretaryClient,
            request with { SubeKodu = "E", Donem = "2026-2027 Bahar" }, token);
        using var foreign = await Post(secretaryClient,
            request with { DersKimligi = foreignCourse.Id, SubeKodu = "F" }, token);
        using var missing = await Post(secretaryClient,
            request with { Oturumlar = [] }, token);
        Check(mismatch.StatusCode == HttpStatusCode.Conflict &&
              foreign.StatusCode == HttpStatusCode.NotFound &&
              missing.StatusCode == HttpStatusCode.BadRequest &&
              !await db.CourseSections.AnyAsync(s => s.Code == "E" || s.Code == "F"),
            "Dönem eşleşmezliği, yabancı ders ve eksik oturum reddedilir");
        var studentToken = await studentClient.GetStringAsync("/_test/csrf");
        var managerToken = await managerClient.GetStringAsync("/_test/csrf");
        var anonymousToken = await anonymousClient.GetStringAsync("/_test/csrf");
        using var studentPost = await Post(studentClient,
            request with { SubeKodu = "S" }, studentToken);
        using var managerPost = await Post(managerClient,
            request with { SubeKodu = "M" }, managerToken);
        using var anonymousPost = await Post(anonymousClient,
            request with { SubeKodu = "N" }, anonymousToken);
        Check(studentPost.StatusCode == HttpStatusCode.Forbidden &&
              managerPost.StatusCode == HttpStatusCode.Forbidden &&
              anonymousPost.StatusCode == HttpStatusCode.Unauthorized &&
              await db.Audits.CountAsync(a => a.Action == "Ders şubesi kaydı") == auditCount,
            "Öğrenci, başka personel ve oturumsuz POST yazamaz");
        using var getAfter = await studentClient.GetAsync(query);
        using var afterJson = JsonDocument.Parse(await getAfter.Content.ReadAsStringAsync());
        Check(afterJson.RootElement.GetProperty("subeler").GetArrayLength() == 2 &&
              afterJson.RootElement.GetProperty("subeler").EnumerateArray().Any(x =>
                  x.GetProperty("id").GetGuid() == sectionId &&
                  x.GetProperty("oturumlar").GetArrayLength() == 2),
            "Yeni şube uygun öğrencinin GET kataloğunda saatleriyle görünür");

        var mvcSession = new MemorySession();
        mvcSession.SetString(LoginController.AdminSessionKey, "true");
        mvcSession.SetString("StaffId", secretary.Id.ToString());
        var mvcAccess = new ProgramAccess(accounts, db, clock);
        Check(await mvcAccess.Load(mvcSession), "MVC sekreter oturumu açıldı");
        var mvcContext = new DefaultHttpContext { Session = mvcSession };
        var mvc = new ProgramCoursesController(db, mvcAccess, clock)
        { ControllerContext = new ControllerContext { HttpContext = mvcContext } };
        mvc.TempData = new TempDataDictionary(mvcContext, new EmptyTempDataProvider());
        Check(await mvc.CreateSection(computerCourse.Id, " g ", "11")
                  is RedirectToActionResult &&
              await db.CourseSections.AnyAsync(s => s.CourseId == computerCourse.Id &&
                  s.Code == "G" && s.EducationCode == "11") &&
              await db.Audits.CountAsync(a => a.Action == "Ders şubesi kaydı") ==
                  auditCount + 1,
            "MVC şube formu REST ile aynı servis ve audit kuralını kullanır");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} course section API checks passed.");
    }

    private static HttpClient Client(Uri baseUri) =>
        new(new HttpClientHandler { UseCookies = true }) { BaseAddress = baseUri };

    private static async Task<HttpResponseMessage> Post(HttpClient client,
        ProgramCourseSectionCreateRequest body, string? token = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/ders-subeleri")
        { Content = JsonContent.Create(body) };
        if (token is not null)
            request.Headers.TryAddWithoutValidation("RequestVerificationToken", token);
        return await client.SendAsync(request);
    }

    private sealed class FrozenClock(DateTimeOffset now) : TimeProvider
    { public override DateTimeOffset GetUtcNow() => now; }

    private sealed class EmptyTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) =>
            new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
