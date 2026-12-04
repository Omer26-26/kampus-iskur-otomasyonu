using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using DocumentFormat.OpenXml.Packaging;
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

internal static class SignatureEvidenceApiTests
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
            new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(accountConnection).Options);
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync(
            "CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var dayDate = new DateOnly(2026, 11, 22);
        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 22, 18, 0, 0, TimeSpan.Zero));
        var upper = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Dış üst", Code = "SE-UP", OutsideFaculty = true,
            AttendanceMethod = "Signature" };
        var unit = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Dış çalışma", Code = "SE-OUT", ParentUnit = upper,
            OutsideFaculty = true, AttendanceMethod = "Signature" };
        var unrelatedUpper = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Diğer üst", Code = "SE-OTHER", OutsideFaculty = true,
            AttendanceMethod = "Signature" };
        var unrelatedUnit = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Diğer çalışma", Code = "SE-OTHER-1", ParentUnit = unrelatedUpper,
            OutsideFaculty = true, AttendanceMethod = "Signature" };
        db.Units.AddRange(upper, unit, unrelatedUpper, unrelatedUnit);
        Participation Period(int suffix, ProgramWorkUnit workUnit,
            string faculty = ProgramRoles.ProgramFaculty) => new()
        {
            Student = new ProgramStudent { TcNo = $"{10000000000L + suffix}",
                StudentNo = $"23330{suffix:0000}", Name = $"İmza Test {suffix}",
                Faculty = faculty, Department = "Test",
                Email = $"signature-{suffix}@example.invalid", Phone = "05000000000",
                Iban = "TR000000000000000000000000" },
            Start = new(2026, 10, 1), UnitId = workUnit.Id, Unit = workUnit.Name
        };
        var main = Period(501, unit);
        var httpPeriod = Period(502, unit);
        var other = Period(503, unrelatedUnit);
        var leave = Period(504, unit);
        var foreign = Period(505, unit, "Fen Fakültesi");
        db.Participations.AddRange(main, httpPeriod, other, leave, foreign);
        PlannedDay PlanDay(Participation participation, DateOnly date)
        {
            var plan = new MonthlyPlan { Participation = participation, Year = date.Year,
                Month = date.Month, State = "Onaylandı" };
            var planned = new PlannedDay { Date = date, Slot = "Tam", Hours = 7.5m,
                StartTime = new(8, 30), EndTime = new(17, 0) };
            plan.Days.Add(planned);
            db.Plans.Add(plan);
            return planned;
        }
        var mainDay = PlanDay(main, dayDate);
        var futureDay = new PlannedDay { Date = dayDate.AddDays(1), Slot = "Tam",
            Hours = 7.5m, StartTime = new(8, 30), EndTime = new(17, 0) };
        db.Plans.Local.Single(p => p.Participation == main).Days.Add(futureDay);
        var httpDay = PlanDay(httpPeriod, dayDate);
        var otherDay = PlanDay(other, dayDate);
        var leaveDay = PlanDay(leave, dayDate);
        var foreignDay = PlanDay(foreign, dayDate);
        foreach (var participation in new[] { main, httpPeriod, other, leave, foreign })
            db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment
            { Participation = participation,
                UnitId = participation == other ? unrelatedUnit.Id : unit.Id,
                Kind = "Actual", From = new(2026, 10, 1) });
        db.Leaves.Add(new ProgramLeave { Participation = leave, Start = dayDate,
            End = dayDate, State = "Onaylandı", Type = "İzin", Days = 1 });
        await db.SaveChangesAsync();

        SqlStaffEntity Staff(string name, string role) => new()
        { Id = Guid.NewGuid(), Username = name + "@selcuk.edu.tr", FullName = name,
            Role = role, Faculty = ProgramRoles.ProgramFaculty, IsActive = true };
        var manager = Staff("signature-api-manager", ProgramRoles.UnitResponsible);
        var lateManager = Staff("signature-api-late", ProgramRoles.UnitResponsible);
        var worker = Staff("signature-api-worker", ProgramRoles.ResponsibleStaff);
        var otherManager = Staff("signature-api-other", ProgramRoles.UnitResponsible);
        accounts.Staff.AddRange(manager, lateManager, worker, otherManager);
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
                Role = ProgramRoles.UnitResponsible, Period = "2026-2027", From = dayDate.AddDays(1) },
            new ProgramUnitStaffAssignment { UnitId = unit.Id, StaffId = worker.Id,
                Role = ProgramRoles.ResponsibleStaff, Period = "2026-2027", From = new(2026, 10, 1) },
            new ProgramUnitStaffAssignment { UnitId = unrelatedUpper.Id, StaffId = otherManager.Id,
                Role = ProgramRoles.UnitResponsible, Period = "2026-2027", From = new(2026, 10, 1) });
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
        async Task<(ProgramSignatureController mvc, ProgramSignatureEvidenceApiController api)>
            Controllers(Guid? staffId = null, bool student = false)
        {
            var session = Session(staffId, student);
            var access = new ProgramAccess(accounts, db, clock);
            Check(await access.Load(session), "Test aktörünün oturumu açıldı");
            var context = new DefaultHttpContext { Session = session };
            var mvc = new ProgramSignatureController(db, accounts, access, clock,
                NullLogger<ProgramSignatureController>.Instance)
            { ControllerContext = new ControllerContext { HttpContext = context } };
            mvc.TempData = new TempDataDictionary(context, new MemoryTempData());
            var api = new ProgramSignatureEvidenceApiController(db, access, clock,
                NullLogger<ProgramSignatureEvidenceApiController>.Instance)
            { ControllerContext = new ControllerContext { HttpContext = context } };
            return (mvc, api);
        }
        var managerControllers = await Controllers(manager.Id);
        var lateManagerControllers = await Controllers(lateManager.Id);
        var workerControllers = await Controllers(worker.Id);
        var otherControllers = await Controllers(otherManager.Id);
        var studentControllers = await Controllers(student: true);
        ProgramSignatureEvidenceRequest Event(Guid unitId, string kind, TimeOnly time,
            string? note = null) => new()
            { BirimKimligi = unitId, Tur = kind, ImzaSaati = time, Not = note };

        Check(await managerControllers.mvc.Print(unit.Id, dayDate) is FileContentResult &&
              await managerControllers.api.Print(unit.Id, dayDate) is FileContentResult,
            "MVC ve REST aynı Word imza föyünü verir");
        var apiDocument = (FileContentResult)await managerControllers.api.Print(unit.Id, dayDate);
        Check(apiDocument.ContentType == SignatureSheetDocument.ContentType &&
              apiDocument.FileDownloadName.EndsWith(".docx", StringComparison.Ordinal),
            "REST föyü DOCX türü ve indirilebilir dosya adı taşır");
        using (var stream = new MemoryStream(apiDocument.FileContents))
        using (var word = WordprocessingDocument.Open(stream, false))
        {
            var text = word.MainDocumentPart!.Document!.Body!.InnerText ?? "";
            Check(text.Contains(main.Student.Name) && text.Contains(httpPeriod.Student.Name) &&
                  !text.Contains(other.Student.Name) && !text.Contains(foreign.Student.Name) &&
                  !text.Contains(leave.Student.Name),
                "Föy yalnız tarihli kapsamda izinli olmayan Teknoloji öğrencilerini içerir");
        }
        Check(await workerControllers.api.Print(unit.Id, dayDate) is ObjectResult { StatusCode: 403 } &&
              await workerControllers.mvc.Print(unit.Id, dayDate) is StatusCodeResult { StatusCode: 403 },
            "Sorumlu Personel föy indiremez");
        Check(await otherControllers.api.Print(unit.Id, dayDate) is ObjectResult { StatusCode: 403 } &&
              await otherControllers.mvc.Print(unit.Id, dayDate) is StatusCodeResult { StatusCode: 403 },
            "Diğer birim sorumlusu föy indiremez");
        Check(await lateManagerControllers.api.Print(unit.Id, dayDate) is ObjectResult { StatusCode: 403 } &&
              await lateManagerControllers.api.Record(mainDay.Id,
                  Event(unit.Id, "Entry", new(8, 30))) is ObjectResult { StatusCode: 403 },
            "Sonraki gün başlayan yetki eski tarihli föyü veya imzayı açmaz");
        Check(await managerControllers.api.Print(unit.Id, null) is BadRequestObjectResult,
            "REST föyü açık tarih gerektirir");
        Check(await workerControllers.api.Record(mainDay.Id,
                Event(unit.Id, "Wrong", new(8, 30))) is ObjectResult { StatusCode: 400 } &&
              await managerControllers.mvc.Record(mainDay.Id, unit.Id,
                  "Wrong", new(8, 30)) is BadRequestObjectResult,
            "MVC ve REST geçersiz imza türünü reddeder");
        Check(await workerControllers.api.Record(futureDay.Id,
                Event(unit.Id, "Entry", new(8, 30))) is ObjectResult { StatusCode: 400 },
            "Gelecek günün imzası kaydedilemez");
        Check(await workerControllers.api.Record(foreignDay.Id,
                Event(unit.Id, "Entry", new(8, 30))) is ObjectResult { StatusCode: 400 },
            "Başka fakültenin plan gününe imza kaydedilemez");
        Check(await workerControllers.api.Record(otherDay.Id,
                Event(unrelatedUnit.Id, "Entry", new(8, 30))) is ObjectResult { StatusCode: 403 } &&
              await otherControllers.api.Record(mainDay.Id,
                  Event(unit.Id, "Entry", new(8, 30))) is ObjectResult { StatusCode: 403 },
            "Tarihli birim kapsamı dışındaki imza yazılamaz");
        Check(await workerControllers.api.Record(leaveDay.Id,
                Event(unit.Id, "Entry", new(8, 30))) is ObjectResult { StatusCode: 409 },
            "Onaylı izin gününe imza yazılamaz");
        Check(await studentControllers.api.Record(mainDay.Id,
                Event(unit.Id, "Entry", new(8, 30))) is ObjectResult { StatusCode: 403 },
            "Öğrenci kendi imza olayını doğrulayamaz");
        Check(await workerControllers.api.Record(mainDay.Id,
                Event(unit.Id, "Exit", new(17, 0))) is ObjectResult { StatusCode: 409 },
            "Giriş olmadan çıkış imzası kaydedilemez");
        Check(await managerControllers.mvc.Record(mainDay.Id, unit.Id,
                "Entry", new(8, 30), "  Fiziksel föy incelendi  ") is RedirectToActionResult,
            "MVC giriş imzasını ortak servis üzerinden kaydeder");
        Check(await workerControllers.api.Record(mainDay.Id,
                Event(unit.Id, "Entry", new(8, 30))) is ObjectResult { StatusCode: 409 },
            "MVC girişinden sonra REST mükerrer girişe 409 döner");
        Check(await workerControllers.api.Record(mainDay.Id,
                Event(unit.Id, "Exit", new(8, 0))) is ObjectResult { StatusCode: 400 },
            "Çıkış imzası giriş saatinden önce olamaz");
        var completed = await workerControllers.api.Record(mainDay.Id,
            Event(unit.Id, "Exit", new(17, 0), "İkinci imza görüldü"));
        Check(completed is ObjectResult { StatusCode: 201, Value: ProgramSignatureEvidenceResponse
                { ImzaDurumu: "Kanıt tamamlandı", NihaiDevamKarari: false } } &&
              await db.SignatureEvents.CountAsync(e => e.PlannedDayId == mainDay.Id) == 2 &&
              !await db.Attendance.AnyAsync(a => a.PlannedDayId == mainDay.Id),
            "REST ikinci imza sonrası kanıtı tamamlar, nihai devam oluşturmaz");
        Check(await db.Audits.CountAsync(a => a.Action.StartsWith("Fiziksel")) == 2 &&
              await db.SignatureEvents.AnyAsync(e => e.Kind == "Entry" && e.RecordedBy == manager.Id) &&
              await db.SignatureEvents.AnyAsync(e => e.Kind == "Exit" && e.RecordedBy == worker.Id),
            "İki imza olayı aktörlü audit ile kaydolur");
        Check(typeof(ProgramSignatureEvidenceApiController)
                .GetMethod(nameof(ProgramSignatureEvidenceApiController.Record))!
                .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null,
            "REST imza yazma eylemi antiforgery doğrulaması taşır");

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramSignatureEvidenceApiController).Assembly);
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
                { "manager" => manager.Id, "worker" => worker.Id, _ => otherManager.Id }).ToString());
            }
            return Results.Ok();
        });
        app.MapGet("/_test/csrf", (HttpContext context, [FromServices] IAntiforgery anti) =>
            anti.GetAndStoreTokens(context).RequestToken!);
        app.MapControllers();
        await app.StartAsync();
        var baseUri = new Uri(app.Urls.Single());
        var postPath = $"/api/v1/plan-gunleri/{httpDay.Id}/imza-olaylari";
        var getPath = $"/api/v1/birimler/{unit.Id}/imza-foyu?tarih={dayDate:yyyy-MM-dd}";
        async Task<HttpResponseMessage> Post(HttpClient caller, string? token, string route,
            ProgramSignatureEvidenceRequest request)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, route)
            { Content = JsonContent.Create(request) };
            if (token is not null)
                message.Headers.TryAddWithoutValidation("RequestVerificationToken", token);
            return await caller.SendAsync(message);
        }
        using var managerClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await managerClient.GetAsync("/_test/login/manager");
        using var fetched = await managerClient.GetAsync(getPath);
        Check(fetched.StatusCode == HttpStatusCode.OK &&
              fetched.Content.Headers.ContentType?.MediaType == SignatureSheetDocument.ContentType &&
              (await fetched.Content.ReadAsByteArrayAsync()).Length > 100,
            "HTTP GET yetkili Word föyünü DOCX olarak indirir");
        using var csrfDenied = await Post(managerClient, null, postPath,
            Event(unit.Id, "Entry", new(8, 30)));
        Check(csrfDenied.StatusCode == HttpStatusCode.BadRequest &&
              !await db.SignatureEvents.AnyAsync(e => e.PlannedDayId == httpDay.Id),
            "HTTP POST CSRF token olmadan imza yazmaz");
        var managerToken = await managerClient.GetStringAsync("/_test/csrf");
        using var entry = await Post(managerClient, managerToken, postPath,
            Event(unit.Id, "Entry", new(8, 30)));
        using var entryJson = JsonDocument.Parse(await entry.Content.ReadAsStringAsync());
        Check(entry.StatusCode == HttpStatusCode.Created &&
              entryJson.RootElement.GetProperty("imzaDurumu").GetString() == "Çıkış imzası bekleniyor" &&
              !entryJson.RootElement.GetProperty("nihaiDevamKarari").GetBoolean() &&
              !await db.Attendance.AnyAsync(a => a.PlannedDayId == httpDay.Id),
            "HTTP giriş imzası yalnız kanıt üretir");
        using var duplicate = await Post(managerClient, managerToken, postPath,
            Event(unit.Id, "Entry", new(8, 30)));
        Check(duplicate.StatusCode == HttpStatusCode.Conflict,
            "HTTP mükerrer giriş imzasına 409 döner");
        using var exit = await Post(managerClient, managerToken, postPath,
            Event(unit.Id, "Exit", new(17, 0)));
        using var exitJson = JsonDocument.Parse(await exit.Content.ReadAsStringAsync());
        Check(exit.StatusCode == HttpStatusCode.Created &&
              exitJson.RootElement.GetProperty("imzaDurumu").GetString() == "Kanıt tamamlandı" &&
              !exitJson.RootElement.GetProperty("nihaiDevamKarari").GetBoolean() &&
              await db.SignatureEvents.CountAsync(e => e.PlannedDayId == httpDay.Id) == 2 &&
              !await db.Attendance.AnyAsync(a => a.PlannedDayId == httpDay.Id),
            "HTTP ikinci imza kanıtı tamamlar ama çalışılan saat yazmaz");
        db.Attendance.Add(new ProgramAttendance { PlannedDayId = httpDay.Id,
            State = "Corrected", Hours = 3.75m, CorrectedBy = manager.Id,
            Reason = "Nihai karar", At = clock.GetUtcNow() });
        await db.SaveChangesAsync();
        using var afterDecision = await Post(managerClient, managerToken, postPath,
            Event(unit.Id, "Entry", new(8, 30)));
        Check(afterDecision.StatusCode == HttpStatusCode.Conflict &&
              (await afterDecision.Content.ReadAsStringAsync()).Contains("nihai devam kararı"),
            "Nihai devam kararı sonrasında yeni imza kanıtı eklenemez");
        using var otherClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await otherClient.GetAsync("/_test/login/other");
        var otherToken = await otherClient.GetStringAsync("/_test/csrf");
        using var otherGet = await otherClient.GetAsync(getPath);
        using var otherPost = await Post(otherClient, otherToken, postPath,
            Event(unit.Id, "Entry", new(8, 30)));
        Check(otherGet.StatusCode == HttpStatusCode.Forbidden &&
              otherPost.StatusCode == HttpStatusCode.Forbidden,
            "Başka birim sorumlusu HTTP föy/olay IDOR erişiminde 403 alır");
        using var workerClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await workerClient.GetAsync("/_test/login/worker");
        using var workerGet = await workerClient.GetAsync(getPath);
        Check(workerGet.StatusCode == HttpStatusCode.Forbidden,
            "Sorumlu Personel HTTP föyünü indiremez");
        using var studentClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await studentClient.GetAsync("/_test/login/student");
        var studentToken = await studentClient.GetStringAsync("/_test/csrf");
        using var studentPost = await Post(studentClient, studentToken, postPath,
            Event(unit.Id, "Entry", new(8, 30)));
        Check(studentPost.StatusCode == HttpStatusCode.Forbidden,
            "Öğrenci HTTP üzerinden imza olayı yazamaz");
        using var anonymousClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        var anonymousToken = await anonymousClient.GetStringAsync("/_test/csrf");
        using var anonymousGet = await anonymousClient.GetAsync(getPath);
        using var anonymousPost = await Post(anonymousClient, anonymousToken, postPath,
            Event(unit.Id, "Entry", new(8, 30)));
        Check(anonymousGet.StatusCode == HttpStatusCode.Unauthorized &&
              anonymousPost.StatusCode == HttpStatusCode.Unauthorized,
            "Oturumsuz HTTP GET/POST istekleri 401 alır");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} signature evidence API checks passed.");
    }
}
