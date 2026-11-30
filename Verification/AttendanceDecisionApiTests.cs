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

internal static class AttendanceDecisionApiTests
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
        await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(accountConnection).Options);
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync(
            "CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var clock = new FrozenClock(new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.FromHours(3)));
        var yesterday = new DateOnly(2026, 12, 1);
        var today = new DateOnly(2026, 12, 2);
        var tomorrow = today.AddDays(1);
        var upper = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Kütüphane üst birim", Code = "DEC-UP" };
        var qrUnit = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Kütüphane QR", Code = "DEC-QR", ParentUnit = upper };
        var signatureUnit = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Kütüphane imza", Code = "DEC-SIG", ParentUnit = upper,
            AttendanceMethod = "Signature", OutsideFaculty = true };
        var otherUpper = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Başka üst birim", Code = "DEC-OTHER" };
        db.Units.AddRange(upper, qrUnit, signatureUnit, otherUpper);
        Participation Period(int suffix, ProgramWorkUnit unit, string faculty = ProgramRoles.ProgramFaculty)
            => new()
            {
                Student = new ProgramStudent { TcNo = $"{10000000000L + suffix}",
                    StudentNo = $"23330{suffix:0000}", Name = $"Karar Test {suffix}",
                    Faculty = faculty, Department = "Test", Email = $"decision-{suffix}@example.invalid",
                    Phone = "05000000000", Iban = "TR000000000000000000000000" },
                Start = new(2026, 10, 1), UnitId = unit.Id, Unit = unit.Name
            };
        var main = Period(401, qrUnit);
        var httpPeriod = Period(402, qrUnit);
        var signature = Period(403, signatureUnit);
        var onLeave = Period(404, qrUnit);
        var foreign = Period(405, qrUnit, "Fen Fakültesi");
        db.Participations.AddRange(main, httpPeriod, signature, onLeave, foreign);
        PlannedDay Day(Participation period, DateOnly date, decimal hours = 7.5m)
        {
            var plan = new MonthlyPlan { Participation = period, Year = date.Year,
                Month = date.Month, State = "Onaylandı" };
            var day = new PlannedDay { Date = date, Slot = "Tam", Hours = hours };
            plan.Days.Add(day);
            db.Plans.Add(plan);
            return day;
        }
        // One plan per participation/month, with several dated days for the main student.
        var qrDay = Day(main, yesterday);
        var noEvidenceDay = new PlannedDay { Date = today, Slot = "Tam", Hours = 7.5m };
        var futureDay = new PlannedDay { Date = tomorrow, Slot = "Tam", Hours = 7.5m };
        var mainPlan = db.Plans.Local.Single(p => p.Participation == main);
        mainPlan.Days.Add(noEvidenceDay);
        mainPlan.Days.Add(futureDay);
        var httpDay = Day(httpPeriod, today);
        var signatureDay = Day(signature, today);
        var leaveDay = Day(onLeave, today);
        var foreignDay = Day(foreign, today);
        foreach (var period in new[] { main, httpPeriod, signature, onLeave, foreign })
            db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment
            { Participation = period, UnitId = period == signature ? signatureUnit.Id : qrUnit.Id,
                Kind = "Actual", From = new DateOnly(2026, 10, 1) });
        db.Leaves.Add(new ProgramLeave { Participation = onLeave, Start = today, End = today,
            Type = "İzin", State = "Onaylandı", Days = 1 });
        await db.SaveChangesAsync();

        SqlStaffEntity Staff(string name, string role) => new()
        { Id = Guid.NewGuid(), Username = name + "@selcuk.edu.tr", FullName = name,
            Role = role, Faculty = ProgramRoles.ProgramFaculty, IsActive = true };
        var secretary = Staff("decision-secretary", ProgramRoles.Secretary);
        var manager = Staff("decision-manager", ProgramRoles.UnitResponsible);
        var lateManager = Staff("decision-late-manager", ProgramRoles.UnitResponsible);
        var otherManager = Staff("decision-other", ProgramRoles.UnitResponsible);
        var worker = Staff("decision-worker", ProgramRoles.ResponsibleStaff);
        accounts.Staff.AddRange(secretary, manager, lateManager, otherManager, worker);
        var studentAccount = new SqlStudentEntity { Id = Guid.NewGuid(),
            StudentNo = main.Student.StudentNo, TcNo = main.Student.TcNo,
            StudentEmail = main.Student.Email, Faculty = main.Student.Faculty };
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink { AccountId = studentAccount.Id,
            ProgramStudentId = main.StudentId, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();
        db.UnitStaffAssignments.AddRange(
            new ProgramUnitStaffAssignment { UnitId = upper.Id, StaffId = manager.Id,
                Role = ProgramRoles.UnitResponsible, Period = "2026-2027", From = new(2026, 10, 1) },
            new ProgramUnitStaffAssignment { UnitId = upper.Id, StaffId = lateManager.Id,
                Role = ProgramRoles.UnitResponsible, Period = "2026-2027", From = today },
            new ProgramUnitStaffAssignment { UnitId = otherUpper.Id, StaffId = otherManager.Id,
                Role = ProgramRoles.UnitResponsible, Period = "2026-2027", From = new(2026, 10, 1) },
            new ProgramUnitStaffAssignment { UnitId = signatureUnit.Id, StaffId = worker.Id,
                Role = ProgramRoles.ResponsibleStaff, Period = "2026-2027", From = new(2026, 10, 1) });
        var entryWindow = new QrWindow { UnitId = qrUnit.Id, CreatedBy = manager.Id,
            Faculty = ProgramRoles.ProgramFaculty, Start = clock.GetUtcNow().AddHours(-8),
            End = clock.GetUtcNow().AddHours(-7), Secret = "synthetic-entry", Operation = "Entry" };
        var exitWindow = new QrWindow { UnitId = qrUnit.Id, CreatedBy = manager.Id,
            Faculty = ProgramRoles.ProgramFaculty, Start = clock.GetUtcNow().AddHours(-2),
            End = clock.GetUtcNow().AddHours(-1), Secret = "synthetic-exit", Operation = "Exit" };
        db.Windows.AddRange(entryWindow, exitWindow);
        db.Attendance.AddRange(
            new ProgramAttendance { PlannedDayId = qrDay.Id, WindowId = entryWindow.Id,
                CheckoutWindowId = exitWindow.Id, At = entryWindow.Start,
                CheckoutAt = exitWindow.Start, State = "Evidence", Hours = 0 },
            new ProgramAttendance { PlannedDayId = httpDay.Id, WindowId = entryWindow.Id,
                CheckoutWindowId = exitWindow.Id, At = entryWindow.Start,
                CheckoutAt = exitWindow.Start, State = "Evidence", Hours = 0 });
        db.SignatureEvents.Add(new ProgramSignatureEvent { PlannedDayId = signatureDay.Id,
            UnitId = signatureUnit.Id, Kind = "Entry", SignedAt = clock.GetUtcNow().AddHours(-6),
            RecordedBy = worker.Id, SheetReference = "TEST-SHEET" });
        await db.SaveChangesAsync();

        MemorySession Session(Guid? staffId = null, bool student = false)
        {
            var session = new MemorySession();
            if (staffId is { } id)
            {
                session.SetString(LoginController.AdminSessionKey, "true");
                session.SetString("StaffId", id.ToString());
            }
            if (student)
                session.SetString(IskurController.StudentIdKey, studentAccount.Id.ToString());
            return session;
        }
        async Task<(ProgramController mvc, ProgramAttendanceDecisionApiController api)> Controllers(
            Guid? staffId = null, bool student = false)
        {
            var session = Session(staffId, student);
            var access = new ProgramAccess(accounts, db, clock);
            Check(await access.Load(session), "Aktörün oturumu yüklenir");
            var context = new DefaultHttpContext { Session = session };
            var mvc = new ProgramController(db, accounts, access, clock)
            { ControllerContext = new ControllerContext { HttpContext = context } };
            mvc.TempData = new TempDataDictionary(context, new MemoryTempData());
            var api = new ProgramAttendanceDecisionApiController(db, access, clock)
            { ControllerContext = new ControllerContext { HttpContext = context } };
            return (mvc, api);
        }
        ProgramAttendanceDecisionRequest Request(string result, decimal? hours = null,
            string reason = "Günlük devam kaydı incelendi") => new()
            { Sonuc = result, GerceklesenDakika = hours is null ? null :
                (int)(hours.Value * 60m), Gerekce = reason };
        var managerControllers = await Controllers(manager.Id);
        var lateManagerControllers = await Controllers(lateManager.Id);
        var workerControllers = await Controllers(worker.Id);
        var secretaryControllers = await Controllers(secretary.Id);
        var otherControllers = await Controllers(otherManager.Id);
        var studentControllers = await Controllers(student: true);

        Check(await db.Attendance.Where(a => a.PlannedDayId == qrDay.Id || a.PlannedDayId == httpDay.Id)
                .AllAsync(a => a.Hours == 0), "QR giriş/çıkış kanıtı tek başına çalışılan saat yazmaz");
        Check(await managerControllers.api.Update(qrDay.Id, Request("VAR", reason: "Eksik gerçek saat"))
                is ObjectResult { StatusCode: 400 } &&
              await managerControllers.mvc.MarkAttendance(qrDay.Id, true, "Fazla saat", 8m)
                is BadRequestObjectResult, "API ve MVC gerçek saati zorunlu ve planla sınırlı tutar");
        Check(await managerControllers.api.Update(qrDay.Id, Request("VAR", 3.75m, " "))
                is ObjectResult { StatusCode: 400 } &&
              await managerControllers.mvc.MarkAttendance(qrDay.Id, true, " ", 3.75m)
                is BadRequestObjectResult, "API ve MVC gerekçe olmadan karar yazmaz");
        Check(await managerControllers.api.Update(qrDay.Id,
                new ProgramAttendanceDecisionRequest
                { Sonuc = "YOK", GerceklesenDakika = 10, Gerekce = "Tutarsız süre" })
                is BadRequestObjectResult,
            "Gelmedi kararında pozitif dakika kabul edilmez");
        Check(await otherControllers.api.Update(qrDay.Id, Request("YOK"))
                is ObjectResult { StatusCode: 403 } &&
              await otherControllers.mvc.MarkAttendance(qrDay.Id, false, "Başka birim")
                is StatusCodeResult { StatusCode: 403 },
            "Başka birimin yöneticisi tarihli öğrencinin gününü değiştiremez");
        Check(await lateManagerControllers.api.Update(qrDay.Id, Request("YOK"))
                is ObjectResult { StatusCode: 403 },
            "Bugünkü birim yetkisi dünkü plan gününe geriye dönük yetki vermez");
        var studentApiResult = await studentControllers.api.Update(qrDay.Id, Request("YOK"));
        var studentMvcResult = await studentControllers.mvc.MarkAttendance(qrDay.Id, false, "Öğrenci");
        Check(studentApiResult is StatusCodeResult { StatusCode: 403 } &&
              studentMvcResult is StatusCodeResult { StatusCode: 403 },
            "Öğrenci nihai devam kararını veremez");
        Check(await managerControllers.api.Update(foreignDay.Id, Request("YOK"))
                is ObjectResult { StatusCode: 403 } &&
              await secretaryControllers.mvc.MarkAttendance(foreignDay.Id, false, "Başka fakülte")
                is StatusCodeResult { StatusCode: 403 },
            "Teknoloji Fakültesi dışındaki gün hem REST hem MVC kapsamı dışındadır");
        Check(await managerControllers.api.Update(futureDay.Id, Request("YOK"))
                is ObjectResult { StatusCode: 400 }, "Gelecek çalışma gününe karar verilemez");
        Check(await managerControllers.api.Update(leaveDay.Id, Request("VAR", 7.5m))
                is ObjectResult { StatusCode: 409 }, "Onaylı izin gününe var yazılamaz");
        Check(await managerControllers.api.Update(noEvidenceDay.Id, Request("VAR", 7.5m))
                is ObjectResult { StatusCode: 409 } &&
              await managerControllers.mvc.MarkAttendance(noEvidenceDay.Id, true,
                  "Kanıt bulunmadı", 7.5m) is ConflictObjectResult,
            "Birim yöneticisi QR kanıtı olmadan var yazamaz");
        Check(await secretaryControllers.api.Update(noEvidenceDay.Id,
                Request("VAR", 7.5m, "Kısa")) is ObjectResult { StatusCode: 400 },
            "Kanıtsız sekreter düzeltmesi en az on karakter gerekçe ister");
        var secretaryDecision = await secretaryControllers.api.Update(noEvidenceDay.Id,
            Request("VAR", 7.5m, "  Cihaz arızası nedeniyle imzalı kayıt incelendi  "));
        Check(secretaryDecision is OkObjectResult { Value: ProgramAttendanceDecisionResponse
                { SekreterIstisnasi: true, KanitTamam: false, GerceklesenDakika: 450 } } &&
              await db.Attendance.AnyAsync(a => a.PlannedDayId == noEvidenceDay.Id &&
                  a.CorrectedBy == secretary.Id && a.Hours == 7.5m),
            "Sekreter gerekçeli kanıt istisnası ve gerçek saati kaydeder");
        Check(await workerControllers.api.Update(signatureDay.Id, Request("VAR", 3.75m))
                is ObjectResult { StatusCode: 409 },
            "Tek giriş imzası nihai var kararı için yeterli değildir");
        db.SignatureEvents.Add(new ProgramSignatureEvent { PlannedDayId = signatureDay.Id,
            UnitId = signatureUnit.Id, Kind = "Exit", SignedAt = clock.GetUtcNow().AddHours(-1),
            RecordedBy = worker.Id, SheetReference = "TEST-SHEET" });
        await db.SaveChangesAsync();
        Check(await workerControllers.mvc.MarkAttendance(signatureDay.Id, true,
                "İki imza incelendi", 3.75m) is RedirectToActionResult &&
              await db.Attendance.AnyAsync(a => a.PlannedDayId == signatureDay.Id &&
                  a.Hours == 3.75m && a.CorrectedBy == worker.Id),
            "MVC iki imzalı günü ortak servisle karara bağlar");
        var qrDecision = await managerControllers.api.Update(qrDay.Id,
            Request("VAR", 3.75m, "  QR giriş ve çıkış incelendi  "));
        Check(qrDecision is OkObjectResult { Value: ProgramAttendanceDecisionResponse
                { KanitTamam: true, SekreterIstisnasi: false, GerceklesenDakika: 225,
                  Gerekce: "QR giriş ve çıkış incelendi" } } &&
              await db.Attendance.AnyAsync(a => a.PlannedDayId == qrDay.Id &&
                  a.Hours == 3.75m && a.CorrectedBy == manager.Id),
            "REST QR kanıtı üzerine yalnız yetkili kararla saat yazar");
        Check(await db.Audits.CountAsync(a => a.Action == "Devam var/yok düzeltmesi") == 3,
            "Başarılı üç kararın her birine tek audit kaydı yazılır");
        Check(typeof(ProgramAttendanceDecisionApiController)
                .GetMethod(nameof(ProgramAttendanceDecisionApiController.Update))!
                .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null,
            "REST yazma eylemi antiforgery doğrulaması taşır");

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramAttendanceDecisionApiController).Assembly);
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
                context.Session.SetString("StaffId", (role switch
                { "manager" => manager.Id, "other" => otherManager.Id, _ => secretary.Id }).ToString());
            }
            return Results.Ok();
        });
        app.MapGet("/_test/csrf", (HttpContext context, [FromServices] IAntiforgery anti) =>
            anti.GetAndStoreTokens(context).RequestToken!);
        app.MapControllers();
        await app.StartAsync();
        var baseUri = new Uri(app.Urls.Single());
        var path = $"/api/v1/plan-gunleri/{httpDay.Id}/devam";
        async Task<HttpResponseMessage> Patch(HttpClient caller, string? token, string route,
            ProgramAttendanceDecisionRequest request)
        {
            using var message = new HttpRequestMessage(HttpMethod.Patch, route)
            { Content = JsonContent.Create(request) };
            if (token is not null)
                message.Headers.TryAddWithoutValidation("RequestVerificationToken", token);
            return await caller.SendAsync(message);
        }
        using var managerClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await managerClient.GetAsync("/_test/login/manager");
        using var csrfDenied = await Patch(managerClient, null, path,
            Request("VAR", 3.75m));
        Check(csrfDenied.StatusCode == HttpStatusCode.BadRequest &&
              await db.Attendance.Where(a => a.PlannedDayId == httpDay.Id).AllAsync(a => a.Hours == 0),
            "HTTP PATCH token olmadan 400 verir ve QR kanıtı sıfır saat kalır");
        var token = await managerClient.GetStringAsync("/_test/csrf");
        using var invalid = await Patch(managerClient, token, path, Request("BELİRSİZ"));
        Check(invalid.StatusCode == HttpStatusCode.BadRequest,
            "HTTP geçersiz VAR/YOK kararını reddeder");
        using var accepted = await Patch(managerClient, token, path,
            Request("VAR", 3.75m, "QR saatleri incelendi"));
        using var acceptedJson = JsonDocument.Parse(await accepted.Content.ReadAsStringAsync());
        Check(accepted.StatusCode == HttpStatusCode.OK &&
              acceptedJson.RootElement.GetProperty("sonuc").GetString() == "VAR" &&
              acceptedJson.RootElement.GetProperty("gerceklesenDakika").GetInt32() == 225 &&
              acceptedJson.RootElement.GetProperty("kanitTamam").GetBoolean() &&
              await db.Attendance.AnyAsync(a => a.PlannedDayId == httpDay.Id &&
                  a.Hours == 3.75m && a.CorrectedBy == manager.Id),
            "Yetkili HTTP PATCH kanıtı onaylayıp gerçek saati kaydeder");
        using var crossDay = await Patch(managerClient, token,
            $"/api/v1/plan-gunleri/{foreignDay.Id}/devam", Request("YOK"));
        Check(crossDay.StatusCode == HttpStatusCode.Forbidden,
            "Başka fakülte plan gününe HTTP üzerinden erişim 403 olur");
        using var otherClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await otherClient.GetAsync("/_test/login/other");
        var otherToken = await otherClient.GetStringAsync("/_test/csrf");
        using var idorDenied = await Patch(otherClient, otherToken, path, Request("YOK"));
        Check(idorDenied.StatusCode == HttpStatusCode.Forbidden,
            "Başka birim yöneticisinin HTTP IDOR denemesi 403 olur");
        using var studentClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await studentClient.GetAsync("/_test/login/student");
        var studentToken = await studentClient.GetStringAsync("/_test/csrf");
        using var studentDenied = await Patch(studentClient, studentToken, path, Request("YOK"));
        Check(studentDenied.StatusCode == HttpStatusCode.Forbidden,
            "Öğrenci kendi gününe HTTP üzerinden nihai karar veremez");
        using var anonymousClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        var anonymousToken = await anonymousClient.GetStringAsync("/_test/csrf");
        using var anonymousDenied = await Patch(anonymousClient, anonymousToken, path,
            Request("YOK"));
        Check(anonymousDenied.StatusCode == HttpStatusCode.Unauthorized,
            "Oturumsuz ama CSRF tokenlı HTTP istek 401 olur");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} attendance decision API checks passed.");
    }
}
