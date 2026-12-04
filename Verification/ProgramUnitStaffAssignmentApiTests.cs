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
using Microsoft.Extensions.Logging.Abstractions;

internal static class ProgramUnitStaffAssignmentApiTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool okay, string name)
        {
            if (!okay) throw new Exception("FAIL: " + name);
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

        var today = new DateOnly(2026, 11, 23);
        var managerUntil = new DateOnly(2026, 11, 30);
        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 23, 10, 0, 0,
            TimeSpan.FromHours(3)));
        var upper = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Personel üst", Code = "STAFF-UP" };
        var child = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Personel alt", Code = "STAFF-CH", ParentUnit = upper };
        var mvcChild = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "MVC alt", Code = "STAFF-MVC", ParentUnit = upper };
        var httpChild = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "HTTP alt", Code = "STAFF-HTTP", ParentUnit = upper };
        var upperB = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Diğer üst", Code = "STAFF-UP-B" };
        var historicalUpper = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Tarihi üst", Code = "STAFF-HIST" };
        var foreign = new ProgramWorkUnit { Faculty = "Fen Fakültesi",
            Name = "Başka fakülte", Code = "STAFF-FOREIGN" };
        db.Units.AddRange(upper, child, mvcChild, httpChild, upperB,
            historicalUpper, foreign);
        await db.SaveChangesAsync();

        SqlStaffEntity Staff(string name, string role, string faculty = ProgramRoles.ProgramFaculty,
            bool active = true) => new()
            { Id = Guid.NewGuid(), Username = name + "@selcuk.edu.tr", FullName = name,
              Role = role, Faculty = faculty, IsActive = active };
        var secretary = Staff("staff-api-secretary", ProgramRoles.Secretary);
        var manager = Staff("staff-api-manager", ProgramRoles.UnitResponsible);
        var managerB = Staff("staff-api-manager-b", ProgramRoles.UnitResponsible);
        var worker = Staff("staff-api-worker", ProgramRoles.ResponsibleStaff);
        var workerB = Staff("staff-api-worker-b", ProgramRoles.ResponsibleStaff);
        var inactiveWorker = Staff("staff-api-inactive", ProgramRoles.ResponsibleStaff,
            active: false);
        var foreignWorker = Staff("staff-api-foreign", ProgramRoles.ResponsibleStaff,
            faculty: "Fen Fakültesi");
        accounts.Staff.AddRange(secretary, manager, managerB, worker, workerB,
            inactiveWorker, foreignWorker);
        var student = new ProgramStudent { TcNo = "10000007001", StudentNo = "233301701",
            Name = "Görev öğrenci", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Test", Email = "staff-assignment-student@example.invalid",
            Phone = "05000000000", Iban = "TR000000000000000000000000" };
        db.Students.Add(student);
        var participation = new Participation { Student = student, UnitId = child.Id,
            Unit = child.Name, Start = today };
        db.Participations.Add(participation);
        db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment
        {
            ParticipationId = participation.Id, UnitId = child.Id, Kind = "Actual", From = today
        });
        var studentAccount = new SqlStudentEntity { Id = Guid.NewGuid(),
            StudentNo = student.StudentNo, TcNo = student.TcNo,
            StudentEmail = student.Email, Faculty = student.Faculty };
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink { AccountId = studentAccount.Id,
            ProgramStudentId = student.Id, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();
        db.UnitStaffAssignments.AddRange(
            new ProgramUnitStaffAssignment { UnitId = upper.Id, StaffId = manager.Id,
                Role = ProgramRoles.UnitResponsible, Period = "2026-2027",
                From = new(2026, 10, 1), Until = managerUntil },
            new ProgramUnitStaffAssignment { UnitId = upperB.Id, StaffId = managerB.Id,
                Role = ProgramRoles.UnitResponsible, Period = "2026-2027",
                From = new(2026, 10, 1) },
            new ProgramUnitStaffAssignment { UnitId = child.Id, StaffId = worker.Id,
                Role = ProgramRoles.ResponsibleStaff, Period = "2026-2027",
                From = new(2026, 10, 1), Until = managerUntil });
        await db.SaveChangesAsync();

        MemorySession Session(Guid? staffId = null, bool isStudent = false)
        {
            var session = new MemorySession();
            if (staffId is { } id)
            {
                session.SetString(LoginController.AdminSessionKey, "true");
                session.SetString("StaffId", id.ToString());
            }
            if (isStudent)
                session.SetString(IskurController.StudentIdKey, studentAccount.Id.ToString());
            return session;
        }
        async Task<(UnitHierarchyController mvc, ProgramUnitStaffAssignmentApiController api)>
            Controllers(Guid? staffId = null, bool isStudent = false)
        {
            var session = Session(staffId, isStudent);
            var access = new ProgramAccess(accounts, db, clock);
            Check(await access.Load(session), "Test aktörünün oturumu açıldı");
            var context = new DefaultHttpContext { Session = session };
            var mvc = new UnitHierarchyController(db, accounts, access, clock,
                NullLogger<UnitHierarchyController>.Instance)
            { ControllerContext = new ControllerContext { HttpContext = context } };
            mvc.TempData = new TempDataDictionary(context, new MemoryTempData());
            var api = new ProgramUnitStaffAssignmentApiController(db, accounts, access, clock)
            { ControllerContext = new ControllerContext { HttpContext = context } };
            return (mvc, api);
        }
        var managerControllers = await Controllers(manager.Id);
        var otherControllers = await Controllers(managerB.Id);
        var secretaryControllers = await Controllers(secretary.Id);
        var studentControllers = await Controllers(isStudent: true);
        ProgramUnitStaffAssignmentRequest Request(Guid staffId, DateOnly from,
            DateOnly? until, string period = "2026-2027") => new()
            { PersonelKimligi = staffId, Baslangic = from, Bitis = until,
                Donem = period };

        Check(await managerControllers.api.Create(child.Id,
              Request(workerB.Id, today.AddDays(-1), today.AddDays(1)))
                  is ObjectResult { StatusCode: 403 } &&
              await managerControllers.mvc.AssignUnitStaff(child.Id, workerB.Id,
                  "2026-2027", today.AddDays(-1), today.AddDays(1))
                  is StatusCodeResult { StatusCode: 403 },
            "Birim sorumlusu geçmiş başlangıç tarihine personel atayamaz");
        Check(await managerControllers.api.Create(child.Id,
              Request(workerB.Id, today.AddDays(1), managerUntil.AddDays(1)))
                  is ObjectResult { StatusCode: 403 } &&
              await managerControllers.api.Create(child.Id,
              Request(workerB.Id, today.AddDays(1), null))
                  is ObjectResult { StatusCode: 403 },
            "Alt birim ataması üst birim yetki bitişini aşamaz");
        Check(await otherControllers.api.Create(child.Id,
              Request(workerB.Id, today.AddDays(1), managerUntil))
                  is ObjectResult { StatusCode: 403 },
            "Başka üst birim sorumlusu alt birime atama yapamaz");
        Check(await secretaryControllers.api.Create(child.Id,
              Request(workerB.Id, today.AddDays(1), managerUntil))
                  is ObjectResult { StatusCode: 403 } &&
              await managerControllers.api.Create(upper.Id,
              Request(managerB.Id, today.AddDays(1), managerUntil))
                  is ObjectResult { StatusCode: 403 },
            "Sekreter alt birime, birim sorumlusu üst birime personel atayamaz");
        Check(await studentControllers.api.Create(child.Id,
              Request(workerB.Id, today.AddDays(1), managerUntil))
                  is ObjectResult { StatusCode: 403 },
            "Öğrenci personel ataması yapamaz");
        Check(await managerControllers.api.Create(child.Id,
              Request(managerB.Id, today.AddDays(1), managerUntil))
                  is ObjectResult { StatusCode: 400 } &&
              await managerControllers.api.Create(child.Id,
              Request(inactiveWorker.Id, today.AddDays(1), managerUntil))
                  is ObjectResult { StatusCode: 400 } &&
              await managerControllers.api.Create(child.Id,
              Request(foreignWorker.Id, today.AddDays(1), managerUntil))
                  is ObjectResult { StatusCode: 400 },
            "Rolü, aktifliği veya fakültesi uymayan mevcut hesap atanamaz");
        Check(await managerControllers.api.Create(child.Id,
              Request(workerB.Id, new(2027, 9, 1), null))
                  is ObjectResult { StatusCode: 400 } &&
              await managerControllers.api.Create(child.Id,
              Request(workerB.Id, today, managerUntil, "2026-2028"))
                  is ObjectResult { StatusCode: 400 },
            "Dönem dışı tarih ve hatalı dönem reddedilir");
        Check(await secretaryControllers.api.Create(foreign.Id,
              Request(managerB.Id, today, managerUntil))
                  is ObjectResult { StatusCode: 404 },
            "Başka fakülte birimi atama kaynağı değildir");
        Check(await managerControllers.mvc.AssignUnitStaff(mvcChild.Id, worker.Id,
              "2026-2027", today, managerUntil) is RedirectToActionResult &&
              await db.UnitStaffAssignments.AnyAsync(a => a.UnitId == mvcChild.Id &&
                  a.StaffId == worker.Id && a.Role == ProgramRoles.ResponsibleStaff),
            "MVC alt birim ataması ortak servisi kullanır");
        var apiResult = await managerControllers.api.Create(child.Id,
            Request(workerB.Id, today.AddDays(1), managerUntil));
        Check(apiResult is ObjectResult { StatusCode: 201,
            Value: ProgramUnitStaffAssignmentResponse
            { Rol: ProgramRoles.ResponsibleStaff, PersonelKimligi: var personId } } &&
              personId == workerB.Id &&
              await db.UnitStaffAssignments.AnyAsync(a => a.UnitId == child.Id &&
                  a.StaffId == workerB.Id && a.From == today.AddDays(1)),
            "REST alt birime ikinci sorumlu personeli tarihli atar");
        Check(await managerControllers.api.Create(child.Id,
              Request(workerB.Id, today.AddDays(2), managerUntil))
                  is ObjectResult { StatusCode: 409 } &&
              await db.UnitStaffAssignments.CountAsync(a => a.UnitId == child.Id &&
                  a.StaffId == workerB.Id) == 1,
            "Çakışan aynı personel ataması 409 ve tek kayıt üretir");
        Check(await secretaryControllers.mvc.AssignUnitStaff(historicalUpper.Id,
              managerB.Id, "2026-2027", today.AddDays(-1), today.AddDays(-1))
                  is RedirectToActionResult &&
              await db.UnitStaffAssignments.AnyAsync(a => a.UnitId == historicalUpper.Id &&
                  a.StaffId == managerB.Id && a.From == today.AddDays(-1)),
            "Sekreter geçmiş tarihli üst birim düzeltmesini MVC'de korur");
        Check(typeof(ProgramUnitStaffAssignmentApiController)
              .GetMethod(nameof(ProgramUnitStaffAssignmentApiController.Create))!
              .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null,
            "REST yazma eylemi antiforgery doğrulaması taşır");

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramUnitStaffAssignmentApiController).Assembly);
        builder.Services.AddSingleton(db);
        builder.Services.AddSingleton(accounts);
        builder.Services.AddSingleton<TimeProvider>(clock);
        builder.Services.AddDbContextFactory<LegacyDbContext>(options => options.UseSqlite("Data Source=:memory:"));
        builder.Services.AddSingleton<RelationalAttendanceStore>();
        builder.Services.AddSingleton<AttendanceService>();
        builder.Services.AddSingleton<MemberService>();
        builder.Services.AddScoped<ProgramAccess>();
        builder.Services.AddDistributedMemoryCache();
        builder.Services.AddAntiforgery();
        builder.Services.AddSession();
        await using var app = builder.Build();
        app.UseDeveloperExceptionPage();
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
                { "manager" => manager.Id, "other" => managerB.Id,
                  _ => secretary.Id }).ToString());
            }
            return Results.Ok();
        });
        app.MapGet("/_test/csrf", (HttpContext context, [FromServices] IAntiforgery anti) =>
            anti.GetAndStoreTokens(context).RequestToken!);
        app.MapControllerRoute("unit-forms", "{controller}/{action}/{id?}");
        app.MapControllers();
        await app.StartAsync();
        var baseUri = new Uri(app.Urls.Single());
        var path = $"/api/v1/birimler/{httpChild.Id}/personel-atamalari";
        async Task<HttpResponseMessage> Post(HttpClient client, string? token,
            string route, ProgramUnitStaffAssignmentRequest request)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, route)
            { Content = JsonContent.Create(request) };
            if (token is not null)
                message.Headers.TryAddWithoutValidation("RequestVerificationToken", token);
            return await client.SendAsync(message);
        }
        using var managerClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await managerClient.GetAsync("/_test/login/manager");
        var body = Request(workerB.Id, today, managerUntil);
        using var noToken = await Post(managerClient, null, path, body);
        Check(noToken.StatusCode == HttpStatusCode.BadRequest &&
              !await db.UnitStaffAssignments.AnyAsync(a => a.UnitId == httpChild.Id),
            "HTTP POST CSRF token olmadan atama yazmaz");
        var token = await managerClient.GetStringAsync("/_test/csrf");
        using var created = await Post(managerClient, token, path, body);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Check(created.StatusCode == HttpStatusCode.Created &&
              createdJson.RootElement.GetProperty("rol").GetString() ==
                  ProgramRoles.ResponsibleStaff &&
              createdJson.RootElement.GetProperty("personelKimligi").GetGuid() == workerB.Id &&
              await db.UnitStaffAssignments.AnyAsync(a => a.UnitId == httpChild.Id &&
                  a.StaffId == workerB.Id && a.From == today),
            "Tokenlı HTTP POST tarihli personel ataması oluşturur");
        using var duplicate = await Post(managerClient, token, path, body);
        Check(duplicate.StatusCode == HttpStatusCode.Conflict &&
              await db.UnitStaffAssignments.CountAsync(a => a.UnitId == httpChild.Id) == 1,
            "Mükerrer HTTP atama 409 ve ikinci kayıt yazmaz");
        using var otherClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await otherClient.GetAsync("/_test/login/other");
        var otherToken = await otherClient.GetStringAsync("/_test/csrf");
        using var otherDenied = await Post(otherClient, otherToken, path,
            Request(worker.Id, today.AddDays(1), managerUntil));
        Check(otherDenied.StatusCode == HttpStatusCode.Forbidden,
            "Başka üst birim sorumlusunun HTTP IDOR ataması 403 olur");
        using var secretaryClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await secretaryClient.GetAsync("/_test/login/secretary");
        var secretaryToken = await secretaryClient.GetStringAsync("/_test/csrf");
        using var secretaryDenied = await Post(secretaryClient, secretaryToken, path,
            Request(worker.Id, today.AddDays(1), managerUntil));
        Check(secretaryDenied.StatusCode == HttpStatusCode.Forbidden,
            "Sekreter HTTP üzerinden alt birime personel atayamaz");
        using var studentClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await studentClient.GetAsync("/_test/login/student");
        var studentToken = await studentClient.GetStringAsync("/_test/csrf");
        using var studentDenied = await Post(studentClient, studentToken, path,
            Request(worker.Id, today.AddDays(1), managerUntil));
        Check(studentDenied.StatusCode == HttpStatusCode.Forbidden,
            "Öğrenci HTTP personel ataması yapamaz");
        using var anonymousClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        var anonymousToken = await anonymousClient.GetStringAsync("/_test/csrf");
        using var anonymousDenied = await Post(anonymousClient, anonymousToken, path,
            Request(worker.Id, today.AddDays(1), managerUntil));
        Check(anonymousDenied.StatusCode == HttpStatusCode.Unauthorized,
            "Oturumsuz HTTP POST, token bulunsa bile 401 olur");

        var currentChildStaff = await db.UnitStaffAssignments.AsNoTracking().SingleAsync(a => a.UnitId == httpChild.Id);
        using var staffPage = await managerClient.GetAsync("/UnitHierarchy/Index");
        var page = await staffPage.Content.ReadAsStringAsync();
        if (!staffPage.IsSuccessStatusCode)
            throw new InvalidOperationException($"Alt birim ekranı HTTP {(int)staffPage.StatusCode}: {page.Split('\n')[0]}");
        Check(page.Contains("/UnitHierarchy/SetChildUnitResponsible") &&
              page.Contains($"name=\"currentAssignmentId\" value=\"{currentChildStaff.Id}\"") &&
              !page.Contains("/UnitHierarchy/AssignUnitStaff") && !page.Contains("name=\"until\""),
            "Alt birim kartı mevcut personel için yalnızca tarih alanı olmayan değiştirme formunu açar");
        var decodedPage = WebUtility.HtmlDecode(page);
        Check(decodedPage.Contains($"<summary class=\"student-name-link\">{student.Name}</summary>") &&
              page.Contains("<details class=\"unit-student-details flex-grow-1\">") &&
              !decodedPage.Contains("Aktif öğrenciler ve fiilî birim") &&
              !page.Contains("action=\"/UnitHierarchy/AssignStudent\""),
            "Öğrenci adı tek bir kapalı ayrıntı açar ve tekli birim atama formu görünmez");
        var personalFormPosition = page.IndexOf("action=\"/UnitHierarchy/AssignStudentStaff\"", StringComparison.Ordinal);
        Check(page.Contains($"name=\"participationIds\" value=\"{participation.Id}\"") &&
              page.Contains("form=\"unit-bulk-assignment\"") &&
              personalFormPosition > 0 &&
              personalFormPosition < page.IndexOf("<form id=\"unit-bulk-assignment\"", StringComparison.Ordinal),
            "Seçim kutusu toplu forma bağlıdır ve bireysel sorumlu formu ayrıntıda kalır");
        FormUrlEncodedContent BulkForm() => new(new Dictionary<string, string>
        {
            ["participationIds"] = participation.Id.ToString(), ["unitId"] = httpChild.Id.ToString(),
            ["period"] = "2026-2027", ["from"] = today.ToString("yyyy-MM-dd"),
            ["__RequestVerificationToken"] = token
        });
        using var previewContent = BulkForm();
        using var bulkPreview = await managerClient.PostAsync("/UnitHierarchy/PreviewBulk", previewContent);
        var previewPage = await bulkPreview.Content.ReadAsStringAsync();
        Check(bulkPreview.StatusCode == HttpStatusCode.OK &&
              previewPage.Contains("action=\"/UnitHierarchy/AssignBulk\"") &&
              WebUtility.HtmlDecode(previewPage).Contains(student.Name),
            "Öğrencinin aynı gün toplu nakli seçimin ardından onaya gönderilir");
        using var assignContent = BulkForm();
        using var bulkAssign = await managerClient.PostAsync("/UnitHierarchy/AssignBulk", assignContent);
        Check(bulkAssign.StatusCode == HttpStatusCode.OK &&
              await db.Participations.AsNoTracking().AnyAsync(p => p.Id == participation.Id && p.UnitId == httpChild.Id) &&
              await db.StudentUnitAssignments.CountAsync(a => a.ParticipationId == participation.Id && a.From == today) == 1,
            "Aynı gün toplu nakil tek güncel atama bırakır");
        FormUrlEncodedContent ChildForm(string? csrf)
        {
            var values = new Dictionary<string, string>
            {
                ["unitId"] = httpChild.Id.ToString(), ["staffId"] = worker.Id.ToString(),
                ["period"] = "2026-2027", ["currentAssignmentId"] = currentChildStaff.Id.ToString()
            };
            if (csrf is not null) values["__RequestVerificationToken"] = csrf;
            return new FormUrlEncodedContent(values);
        }
        const string childUpdatePath = "/UnitHierarchy/SetChildUnitResponsible";
        using var missingChildToken = await managerClient.PostAsync(childUpdatePath, ChildForm(null));
        Check(missingChildToken.StatusCode == HttpStatusCode.BadRequest,
            "Alt birim değiştirme formu oturumla birlikte form doğrulaması da ister");
        using var wrongManager = await otherClient.PostAsync(childUpdatePath, ChildForm(otherToken));
        Check(wrongManager.StatusCode == HttpStatusCode.Forbidden,
            "Başka üst birim yöneticisi değiştirme formunu gönderemez");
        using var childUpdate = await managerClient.PostAsync(childUpdatePath, ChildForm(token));
        Check(childUpdate.StatusCode == HttpStatusCode.OK &&
            await db.UnitStaffAssignments.CountAsync(a => a.UnitId == httpChild.Id && a.From <= today &&
                (a.Until == null || a.Until >= today)) == 1 &&
            await db.UnitStaffAssignments.AnyAsync(a => a.UnitId == httpChild.Id && a.StaffId == worker.Id &&
                a.From == today && a.Until == managerUntil),
            "Alt birim formu doğru yöneticiyle yeni personeli tek etkin kayıt olarak kaydeder");
        await app.StopAsync();

        var upperResult = await secretaryControllers.api.Create(upper.Id,
            Request(managerB.Id, today.AddDays(1), managerUntil));
        var previous = await db.UnitStaffAssignments.SingleAsync(a =>
            a.UnitId == upper.Id && a.StaffId == manager.Id);
        Check(upperResult is ObjectResult { StatusCode: 201,
                  Value: ProgramUnitStaffAssignmentResponse
                  { Rol: ProgramRoles.UnitResponsible } } &&
              previous.Until == today &&
              await db.UnitStaffAssignments.AnyAsync(a => a.UnitId == upper.Id &&
                  a.StaffId == managerB.Id && a.From == today.AddDays(1)),
            "Sekreter üst birim sorumlusunu devraldırırken önceki tarih aralığını kapatır");
        Check(await db.Audits.CountAsync(a => a.Action == "Birim personeli atandı") == 5,
            "Başarılı atamaların her birinde tek denetim izi bulunur");
        Console.WriteLine($"RESULT: {checks} unit staff assignment API checks passed.");
    }
}
