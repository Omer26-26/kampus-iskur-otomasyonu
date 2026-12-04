using System.Net;
using System.Net.Http.Json;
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
using Microsoft.Extensions.Logging.Abstractions;

internal static class ProgramStudentUnitAssignmentApiTests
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
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlite(programConnection).Options);
        await db.Database.EnsureCreatedAsync();
        await using var accountConnection = new SqliteConnection("Data Source=:memory:");
        await accountConnection.OpenAsync();
        await using var accounts = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(accountConnection).Options);
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync(
            "CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var today = new DateOnly(2026, 11, 23);
        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 23, 10, 0, 0,
            TimeSpan.FromHours(3)));
        var upper = new ProgramWorkUnit { Name = "Atama üst", Code = "ASSIGN-UP",
            Faculty = ProgramRoles.ProgramFaculty, Capacity = 2 };
        var source = new ProgramWorkUnit { Name = "Kaynak alt", Code = "ASSIGN-SRC",
            Faculty = ProgramRoles.ProgramFaculty, ParentUnit = upper, Capacity = 2 };
        var target = new ProgramWorkUnit { Name = "Hedef alt", Code = "ASSIGN-DEST",
            Faculty = ProgramRoles.ProgramFaculty, ParentUnit = upper, Capacity = 1 };
        var sibling = new ProgramWorkUnit { Name = "Diğer alt", Code = "ASSIGN-SIBLING",
            Faculty = ProgramRoles.ProgramFaculty, ParentUnit = upper, Capacity = 2 };
        var foreign = new ProgramWorkUnit { Name = "Yabancı fakülte", Code = "ASSIGN-FOREIGN",
            Faculty = "Fen Fakültesi" };
        db.Units.AddRange(upper, source, target, sibling, foreign);
        ProgramStudent Student(string no) => new()
        {
            Name = "Atama öğrencisi " + no, StudentNo = no,
            TcNo = "1000000" + no[^4..], Email = no + "@example.invalid",
            Faculty = ProgramRoles.ProgramFaculty, Department = "Bilgisayar"
        };
        var studentA = Student("990901601");
        var studentB = Student("990901602");
        var participationA = new Participation { Student = studentA, Start = new(2026, 10, 1),
            Unit = source.Name, UnitId = source.Id };
        var participationB = new Participation { Student = studentB, Start = new(2026, 10, 1),
            Unit = source.Name, UnitId = source.Id };
        db.Participations.AddRange(participationA, participationB);
        SqlStaffEntity Staff(string name, string role) => new()
        {
            Id = Guid.NewGuid(), Username = name + "@selcuk.edu.tr", FullName = name,
            Faculty = ProgramRoles.ProgramFaculty, Role = role, IsActive = true
        };
        var secretary = Staff("assignment-secretary", ProgramRoles.Secretary);
        var manager = Staff("assignment-manager", ProgramRoles.UnitResponsible);
        var worker = Staff("assignment-worker", ProgramRoles.ResponsibleStaff);
        accounts.Staff.AddRange(secretary, manager, worker);
        var studentAccount = new SqlStudentEntity
        {
            Id = Guid.NewGuid(), StudentNo = studentA.StudentNo, TcNo = studentA.TcNo,
            StudentEmail = studentA.Email, Faculty = studentA.Faculty
        };
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink
        {
            AccountId = studentAccount.Id, ProgramStudentId = studentA.Id,
            MemberId = Guid.NewGuid()
        });
        await accounts.SaveChangesAsync();
        db.UnitStaffAssignments.Add(new ProgramUnitStaffAssignment
        {
            UnitId = upper.Id, StaffId = manager.Id, Role = ProgramRoles.UnitResponsible,
            Period = "2026-2027", From = new(2026, 10, 1), AssignedBy = secretary.Id
        });
        db.StudentUnitAssignments.AddRange(
            new ProgramStudentUnitAssignment
            {
                Participation = participationA, UnitId = source.Id, Kind = "Actual",
                From = new(2026, 10, 1), AssignedBy = secretary.Id
            },
            new ProgramStudentUnitAssignment
            {
                Participation = participationB, UnitId = source.Id, Kind = "Actual",
                From = new(2026, 10, 1), AssignedBy = secretary.Id
            });
        db.StudentStaffAssignments.Add(new ProgramStudentStaffAssignment
        {
            Participation = participationA, StaffId = manager.Id,
            From = new(2026, 10, 1), AssignedBy = secretary.Id
        });
        await db.SaveChangesAsync();

        var mvcSession = new MemorySession();
        mvcSession.SetString(LoginController.AdminSessionKey, "true");
        mvcSession.SetString("StaffId", secretary.Id.ToString());
        var mvcAccess = new ProgramAccess(accounts, db, clock);
        Check(await mvcAccess.Load(mvcSession), "Sekreter MVC oturumu açılır");
        var mvcContext = new DefaultHttpContext { Session = mvcSession };
        var mvc = new UnitHierarchyController(db, accounts, mvcAccess, clock,
            NullLogger<UnitHierarchyController>.Instance)
        { ControllerContext = new ControllerContext { HttpContext = mvcContext } };
        mvc.TempData = new TempDataDictionary(mvcContext, new MemoryTempData());
        Check(await mvc.AssignStudent(participationB.Id, upper.Id, "2026-2027", today)
                is RedirectToActionResult &&
              await db.StudentUnitAssignments.AnyAsync(a => a.ParticipationId ==
                  participationB.Id && a.UnitId == upper.Id && a.From == today) &&
              await db.StudentUnitAssignments.AnyAsync(a => a.ParticipationId ==
                  participationB.Id && a.UnitId == source.Id &&
                  a.Until == today.AddDays(-1)),
            "MVC tarihli atama ortak serviste önceki aralığı kapatır");
        Check(participationB.UnitId == upper.Id && participationB.Unit == upper.Name,
            "Bugünkü MVC ataması katılımın güncel birimini de değiştirir");

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options =>
            options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramStudentUnitAssignmentApiController).Assembly);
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
        app.MapGet("/_test/login/{kind}", (HttpContext context, string kind) =>
        {
            context.Session.Clear();
            if (kind == "student")
                context.Session.SetString(IskurController.StudentIdKey,
                    studentAccount.Id.ToString());
            else
            {
                context.Session.SetString(LoginController.AdminSessionKey, "true");
                context.Session.SetString("StaffId",
                    (kind == "manager" ? manager.Id : secretary.Id).ToString());
            }
            return Results.Ok();
        });
        app.MapGet("/_test/csrf", (HttpContext context, IAntiforgery antiforgery) =>
            antiforgery.GetAndStoreTokens(context).RequestToken!);
        app.MapControllers();
        await app.StartAsync();
        using var client = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = new Uri(app.Urls.Single()) };
        var path = $"/api/v1/katilimlar/{participationA.Id}/birim-atamalari";
        ProgramStudentUnitAssignmentRequest request = new(target.Id, "2026-2027",
            today.AddDays(1));
        Check((await client.PostAsJsonAsync(path, request)).StatusCode ==
            HttpStatusCode.BadRequest, "CSRF belirteci olmadan atama reddedilir");
        await client.GetAsync("/_test/login/manager");
        var token = await client.GetStringAsync("/_test/csrf");
        async Task<HttpResponseMessage> Post(string endpoint,
            ProgramStudentUnitAssignmentRequest body)
        {
            using var post = new HttpRequestMessage(HttpMethod.Post, endpoint)
            { Content = JsonContent.Create(body) };
            post.Headers.Add("RequestVerificationToken", token);
            return await client.SendAsync(post);
        }
        using var created = await Post(path, request);
        var createdPayload = created.StatusCode == HttpStatusCode.Created
            ? await created.Content.ReadFromJsonAsync<ProgramStudentUnitAssignmentResponse>()
            : null;
        Check(created.StatusCode == HttpStatusCode.Created &&
              createdPayload?.KatilimKimligi == participationA.Id &&
              createdPayload.BirimKimligi == target.Id &&
              await db.StudentUnitAssignments.AnyAsync(a => a.Id ==
                  createdPayload.AtamaKimligi && a.Kind == "Actual"),
            "Birim sorumlusu gerçek HTTP üzerinden kendi öğrencisini alt birime atar");
        Check(await db.StudentUnitAssignments.AnyAsync(a => a.ParticipationId ==
                  participationA.Id && a.UnitId == source.Id && a.Until == today) &&
              await db.StudentStaffAssignments.AnyAsync(a => a.ParticipationId ==
                  participationA.Id && a.Until == today) &&
              participationA.UnitId == source.Id,
            "Gelecek tarihli nakil eski birim/personeli kapatır, bugünkü birimi değiştirmez");
        var countBefore = await db.StudentUnitAssignments.CountAsync();
        using var capacity = await Post($"/api/v1/katilimlar/{participationB.Id}/birim-atamalari",
            request);
        Check(capacity.StatusCode == HttpStatusCode.Conflict &&
              await db.StudentUnitAssignments.CountAsync() == countBefore,
            "Alt birimin ileri tarihteki kapasite aşımı kayıtsız reddedilir");
        using var duplicate = await Post(path, request);
        Check(duplicate.StatusCode == HttpStatusCode.Conflict &&
              await db.StudentUnitAssignments.CountAsync() == countBefore,
            "Aynı veya sonraki tarihte ikinci atama yapılamaz");

        var sameDayPath = $"/api/v1/katilimlar/{participationB.Id}/birim-atamalari";
        using var sameDay = await Post(sameDayPath, new(source.Id, "2026-2027", today));
        var todayAssignment = await db.StudentUnitAssignments.AsNoTracking().SingleAsync(a =>
            a.ParticipationId == participationB.Id && a.From <= today && (a.Until == null || a.Until >= today));
        Check(sameDay.StatusCode == HttpStatusCode.Created && todayAssignment.UnitId == source.Id &&
              todayAssignment.From == today && participationB.UnitId == source.Id &&
              await db.StudentUnitAssignments.CountAsync() == countBefore &&
              await db.Audits.AnyAsync(a => a.Record == participationB.Id.ToString() &&
                  a.Actor == manager.Id.ToString() && a.Detail.Contains(upper.Id.ToString())),
            "Sekreterin bugün üst birime aldığı öğrenci aynı gün alt birime tek güncel kayıtla aktarılır");

        db.StudentStaffAssignments.Add(new ProgramStudentStaffAssignment
        {
            ParticipationId = participationB.Id, StaffId = worker.Id, From = today, AssignedBy = manager.Id
        });
        await db.SaveChangesAsync();
        mvcSession.SetString("StaffId", manager.Id.ToString());
        var batchPreview = await mvc.PreviewBulk([participationB.Id], sibling.Id, "2026-2027", today);
        Check(batchPreview is ViewResult { Model: UnitHierarchyBulkPreview { Errors.Count: 0 } } &&
              participationB.UnitId == source.Id &&
              await db.StudentStaffAssignments.AnyAsync(a => a.ParticipationId == participationB.Id),
            "Aynı gün alt birim değişikliği toplu önizlemede yazma yapmadan doğrulanır");
        var batchSaved = await mvc.AssignBulk([participationB.Id], sibling.Id, "2026-2027", today);
        Check(batchSaved is RedirectToActionResult && participationB.UnitId == sibling.Id &&
              await db.StudentUnitAssignments.CountAsync(a => a.ParticipationId == participationB.Id &&
                  a.From == today) == 1 && !await db.StudentStaffAssignments.AnyAsync(a =>
                  a.ParticipationId == participationB.Id && a.From == today) &&
              await db.Audits.AnyAsync(a => a.Action == "Toplu fiilî birim ataması" &&
                  a.Detail.Contains(worker.Id.ToString())),
            "Toplu aynı gün nakli eski birimin bireysel sorumlusunu kaldırır ve işlem izini tutar");

        var day = new PlannedDay { Date = today, Hours = 7.50m };
        db.Plans.Add(new MonthlyPlan { ParticipationId = participationB.Id, Year = today.Year,
            Month = today.Month, State = "Onaylandı", ProfileSnapshot = "{}", Days = [day] });
        db.Attendance.Add(new ProgramAttendance
        {
            PlannedDayId = day.Id, State = "Legacy", At = clock.GetUtcNow(), Hours = 7.50m
        });
        await db.SaveChangesAsync();
        using var attended = await Post(sameDayPath, new(source.Id, "2026-2027", today));
        Check(attended.StatusCode == HttpStatusCode.Conflict && participationB.UnitId == sibling.Id &&
              await db.StudentUnitAssignments.AsNoTracking().AnyAsync(a => a.Id == todayAssignment.Id &&
                  a.UnitId == sibling.Id),
            "Bugün devamı kaydedilmiş öğrencinin fiilî birimi aynı gün değiştirilemez");

        using var foreignResult = await Post(path,
            request with { BirimKimligi = foreign.Id });
        Check(foreignResult.StatusCode == HttpStatusCode.NotFound,
            "Başka fakülte birimi hedeflenemez");
        using var badPeriod = await Post(path,
            request with { Donem = "2026-2028" });
        Check(badPeriod.StatusCode == HttpStatusCode.BadRequest,
            "Geçersiz dönem reddedilir");
        await client.GetAsync("/_test/login/secretary");
        token = await client.GetStringAsync("/_test/csrf");
        using var secretaryChild = await Post(path,
            request with { BirimKimligi = source.Id });
        Check(secretaryChild.StatusCode == HttpStatusCode.Forbidden,
            "Sekreter fakülte içi alt birimi doğrudan atayamaz");
        await client.GetAsync("/_test/login/student");
        token = await client.GetStringAsync("/_test/csrf");
        using var studentWrite = await Post(path, request);
        Check(studentWrite.StatusCode == HttpStatusCode.Forbidden,
            "Öğrenci kendi birimini atayamaz");
        Check(await db.Audits.CountAsync(a => a.Action ==
                  "Öğrenci fiilî birime atandı") == 3 &&
              await db.Audits.CountAsync(a => a.Action == "Toplu fiilî birim ataması") == 1,
            "Yalnız başarılı MVC/API atamaları denetim izi oluşturur");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} student-unit assignment API checks passed.");
    }

    private sealed class FrozenClock(DateTimeOffset at) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => at;
    }

    private sealed class MemoryTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) =>
            new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
