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

internal static class ProgramTasksApiTests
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
        await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(accountConnection).Options);
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync(
            "CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var today = new DateOnly(2026, 11, 23);
        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 23, 10, 0, 0,
            TimeSpan.FromHours(3)));
        var upper = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Görev üst", Code = "TASK-UP" };
        var unit = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Görev birimi", Code = "TASK-A", ParentUnit = upper };
        var otherUpper = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Diğer üst", Code = "TASK-OTHER" };
        var otherUnit = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Diğer birim", Code = "TASK-B", ParentUnit = otherUpper };
        db.Units.AddRange(upper, unit, otherUpper, otherUnit);
        Participation Period(int suffix, ProgramWorkUnit workUnit) => new()
        {
            Student = new ProgramStudent { TcNo = $"{10000000000L + suffix}",
                StudentNo = $"23330{suffix:0000}", Name = $"Görev Test {suffix}",
                Faculty = ProgramRoles.ProgramFaculty, Department = "Test",
                Email = $"task-{suffix}@example.invalid", Phone = "05000000000",
                Iban = "TR000000000000000000000000" },
            Start = new(2026, 10, 1), UnitId = workUnit.Id, Unit = workUnit.Name
        };
        var main = Period(601, unit);
        var other = Period(602, otherUnit);
        db.Participations.AddRange(main, other);
        db.StudentUnitAssignments.AddRange(
            new ProgramStudentUnitAssignment { Participation = main, UnitId = unit.Id,
                Kind = "Actual", From = new(2026, 10, 1) },
            new ProgramStudentUnitAssignment { Participation = other, UnitId = otherUnit.Id,
                Kind = "Actual", From = new(2026, 10, 1) });
        var oldTask = new ProgramTask { Participation = main, Description = "Eski tarihli iş",
            Due = today.AddDays(-4) };
        var editableTask = new ProgramTask { Participation = main,
            Description = "Yarınki iş", Due = today.AddDays(1) };
        var otherTask = new ProgramTask { Participation = other,
            Description = "Başka öğrencinin işi", Due = today.AddDays(1) };
        db.Tasks.AddRange(oldTask, editableTask, otherTask);
        await db.SaveChangesAsync();

        SqlStaffEntity Staff(string name, string role) => new()
        { Id = Guid.NewGuid(), Username = name + "@selcuk.edu.tr", FullName = name,
            Role = role, Faculty = ProgramRoles.ProgramFaculty, IsActive = true };
        var secretary = Staff("task-secretary", ProgramRoles.Secretary);
        var manager = Staff("task-manager", ProgramRoles.UnitResponsible);
        var wrongManager = Staff("task-wrong", ProgramRoles.UnitResponsible);
        var worker = Staff("task-worker", ProgramRoles.ResponsibleStaff);
        var lateWorker = Staff("task-late", ProgramRoles.ResponsibleStaff);
        accounts.Staff.AddRange(secretary, manager, wrongManager, worker, lateWorker);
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
            new ProgramUnitStaffAssignment { UnitId = otherUpper.Id, StaffId = wrongManager.Id,
                Role = ProgramRoles.UnitResponsible, Period = "2026-2027", From = new(2026, 10, 1) },
            new ProgramUnitStaffAssignment { UnitId = unit.Id, StaffId = worker.Id,
                Role = ProgramRoles.ResponsibleStaff, Period = "2026-2027", From = new(2026, 10, 1) },
            new ProgramUnitStaffAssignment { UnitId = unit.Id, StaffId = lateWorker.Id,
                Role = ProgramRoles.ResponsibleStaff, Period = "2026-2027", From = today });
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
        async Task<(ProgramController mvc, ProgramTasksApiController api)> Controllers(
            Guid? staffId = null, bool student = false)
        {
            var session = Session(staffId, student);
            var access = new ProgramAccess(accounts, db, clock);
            Check(await access.Load(session), "Test aktörünün oturumu açıldı");
            var context = new DefaultHttpContext { Session = session };
            var mvc = new ProgramController(db, accounts, access, clock)
            { ControllerContext = new ControllerContext { HttpContext = context } };
            mvc.TempData = new TempDataDictionary(context, new MemoryTempData());
            var api = new ProgramTasksApiController(db, access, clock)
            { ControllerContext = new ControllerContext { HttpContext = context } };
            return (mvc, api);
        }
        var managerControllers = await Controllers(manager.Id);
        var workerControllers = await Controllers(worker.Id);
        var lateWorkerControllers = await Controllers(lateWorker.Id);
        var wrongControllers = await Controllers(wrongManager.Id);
        var studentControllers = await Controllers(student: true);
        var secretaryControllers = await Controllers(secretary.Id);

        var ownTasks = await studentControllers.api.List(main.Id) as OkObjectResult;
        Check(ownTasks?.Value is List<ProgramTaskResponse> own && own.Count == 2 &&
              await studentControllers.api.List(other.Id) is ObjectResult { StatusCode: 403 },
            "Öğrenci kendi görevlerini görür, diğer öğrencinin görevüne erişemez");
        var lateRead = await lateWorkerControllers.api.List(main.Id) as OkObjectResult;
        Check(lateRead?.Value is List<ProgramTaskResponse> visible &&
              visible.Count == 1 && visible[0].GorevKimligi == editableTask.Id &&
              await lateWorkerControllers.mvc.Evaluate(oldTask.Id, "Eski iş", false)
                  is StatusCodeResult { StatusCode: 403 },
            "Sonradan yetkilendirilen personel eski görev tarihini göremez veya değerlendiremez");
        Check(await wrongControllers.api.List(main.Id) is ObjectResult { StatusCode: 403 } &&
              await wrongControllers.api.Create(main.Id, new ProgramTaskCreateRequest
              { Aciklama = "Yetkisiz", SonTarih = today.AddDays(1) })
                  is ObjectResult { StatusCode: 403 },
            "Başka birim sorumlusunun okuma/yazma IDOR denemesi reddedilir");
        Check(await studentControllers.api.Create(main.Id, new ProgramTaskCreateRequest
              { Aciklama = "Öğrenci görevi", SonTarih = today.AddDays(1) })
                  is ObjectResult { StatusCode: 403 },
            "Öğrenci kendine görev atayamaz");
        Check(await managerControllers.api.Create(main.Id, new ProgramTaskCreateRequest
              { Aciklama = " ", SonTarih = today.AddDays(1) })
                  is ObjectResult { StatusCode: 400 } &&
              await managerControllers.mvc.Task(main.Id, "Geçmiş görev", today.AddDays(-1))
                  is BadRequestObjectResult,
            "MVC ve REST boş açıklama/geçmiş tarihi reddeder");
        Check(await managerControllers.mvc.Task(main.Id, "MVC görevi", today.AddDays(2))
                  is RedirectToActionResult &&
              await db.Tasks.AnyAsync(t => t.ParticipationId == main.Id &&
                  t.Description == "MVC görevi" && t.AssignedBy == manager.Id),
            "MVC görev ataması ortak serviste kalıcı kayıt oluşturur");
        var created = await workerControllers.api.Create(main.Id,
            new ProgramTaskCreateRequest { Aciklama = "REST görevi", SonTarih = today.AddDays(3) });
        Check(created is ObjectResult { StatusCode: 201, Value: ProgramTaskResponse
                { Aciklama: "REST görevi", Tamamlandi: false } } &&
              await db.Tasks.AnyAsync(t => t.ParticipationId == main.Id &&
                  t.Description == "REST görevi" && t.AssignedBy == worker.Id),
            "REST görev ataması MVC ile aynı yetki ve kayıt kuralını kullanır");
        Check(await managerControllers.api.Update(editableTask.Id,
              new ProgramTaskUpdateRequest { Aciklama = "Yeni açıklama" })
                  is ObjectResult { StatusCode: 400 } &&
              await wrongControllers.api.Update(editableTask.Id,
              new ProgramTaskUpdateRequest { Aciklama = "Yetkisiz", Gerekce = "Başka birim" })
                  is ObjectResult { StatusCode: 403 },
            "PATCH gerekçesiz değişikliği ve başka birim düzenlemesini reddeder");
        var updated = await managerControllers.api.Update(editableTask.Id,
            new ProgramTaskUpdateRequest { Aciklama = "Güncellenmiş iş",
                SonTarih = today.AddDays(2), Gerekce = "Plan değişikliği" });
        var updateAudit = await db.Audits.SingleAsync(a =>
            a.Action == "Görev düzenleme" && a.Record == editableTask.Id.ToString());
        using var updateAuditJson = JsonDocument.Parse(updateAudit.Detail);
        Check(updated is OkObjectResult { Value: ProgramTaskResponse
                { Aciklama: "Güncellenmiş iş", SonTarih: var changedDue } } &&
              changedDue == today.AddDays(2) &&
              updateAuditJson.RootElement.GetProperty("Reason").GetString() == "Plan değişikliği",
            "PATCH açıklama/tarihi gerekçeyle ve eski/yeni değer audit'iyle günceller");
        Check(await managerControllers.api.Update(editableTask.Id,
              new ProgramTaskUpdateRequest { Aciklama = "Güncellenmiş iş",
                  Gerekce = "Tekrar" }) is ObjectResult { StatusCode: 409 },
            "PATCH değişmeyen görev için yeni işlem yazmaz");
        Check(await workerControllers.api.Evaluate(editableTask.Id,
              new ProgramTaskEvaluationRequest { Not = " ", Tamamlandi = true })
                  is ObjectResult { StatusCode: 400 } &&
              await secretaryControllers.api.Evaluate(editableTask.Id,
              new ProgramTaskEvaluationRequest { Not = "Sekreter", Tamamlandi = true })
                  is ObjectResult { StatusCode: 403 },
            "Değerlendirme notu zorunlu, sekreter doğrudan sonuç veremez");
        Check(await workerControllers.mvc.Evaluate(editableTask.Id,
              "İlk kontrol", false) is RedirectToActionResult &&
              await workerControllers.api.Evaluate(editableTask.Id,
              new ProgramTaskEvaluationRequest { Not = "Tamamlandı", Tamamlandi = true })
                  is ObjectResult { StatusCode: 201 } &&
              await db.Evaluations.CountAsync(e => e.TaskId == editableTask.Id) == 2 &&
              editableTask.Completed && editableTask.CompletedAt != null,
            "MVC ve REST değerlendirmeleri geçmişi korur ve tamamlanma durumunu günceller");
        Check(await workerControllers.api.Update(editableTask.Id,
              new ProgramTaskUpdateRequest { Aciklama = "Karışık istek",
                  Tamamlandi = false, Not = "Durum notu", Gerekce = "Gerekçe" })
                  is BadRequestObjectResult &&
              await workerControllers.api.Update(editableTask.Id,
              new ProgramTaskUpdateRequest { Tamamlandi = false })
                  is ObjectResult { StatusCode: 400 } &&
              await db.Evaluations.CountAsync(e => e.TaskId == editableTask.Id) == 2,
            "PATCH açıklama/tarih ile durumu karıştırmaz, durum için not ister");
        var originalCompletedAt = editableTask.CompletedAt;
        var noteOnly = await workerControllers.api.Update(editableTask.Id,
            new ProgramTaskUpdateRequest { Not = "Ek denetim notu" });
        Check(noteOnly is OkObjectResult { Value: ProgramTaskResponse
                { Tamamlandi: true, Degerlendirmeler.Count: 3 } } &&
              editableTask.CompletedAt == originalCompletedAt,
            "PATCH yalnız not ekleyince tamamlanma durumunu ve zamanını korur");
        var reopened = await workerControllers.api.Update(editableTask.Id,
            new ProgramTaskUpdateRequest { Tamamlandi = false,
                Not = "Eksik görüldü, yeniden açıldı" });
        Check(reopened is OkObjectResult { Value: ProgramTaskResponse
                { Tamamlandi: false, Degerlendirmeler.Count: 4 } } &&
              !editableTask.Completed && editableTask.CompletedAt is null,
            "PATCH durum ve not ile yeni değerlendirme yazar, geçmişi korur");
        Check(await managerControllers.api.Update(editableTask.Id,
              new ProgramTaskUpdateRequest { Aciklama = "Geçmişi boz", Gerekce = "Yasak" })
                  is ObjectResult { StatusCode: 409 },
            "Değerlendirilmiş görevin tarih/açıklama geçmişi PATCH ile değiştirilemez");
        Check(typeof(ProgramTasksApiController).GetMethod(nameof(ProgramTasksApiController.Create))!
                  .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null &&
              typeof(ProgramTasksApiController).GetMethod(nameof(ProgramTasksApiController.Update))!
                  .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null &&
              typeof(ProgramTasksApiController).GetMethod(nameof(ProgramTasksApiController.Evaluate))!
                  .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null,
            "Üç REST yazma eylemi antiforgery doğrulaması taşır");

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramTasksApiController).Assembly);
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
                { "manager" => manager.Id, "worker" => worker.Id,
                  "wrong" => wrongManager.Id, _ => secretary.Id }).ToString());
            }
            return Results.Ok();
        });
        app.MapGet("/_test/csrf", (HttpContext context, [FromServices] IAntiforgery anti) =>
            anti.GetAndStoreTokens(context).RequestToken!);
        app.MapControllers();
        await app.StartAsync();
        var baseUri = new Uri(app.Urls.Single());
        var listPath = $"/api/v1/katilimlar/{main.Id}/gorevler";
        async Task<HttpResponseMessage> Send(HttpClient client, HttpMethod method,
            string path, string? token, object body)
        {
            using var message = new HttpRequestMessage(method, path)
            { Content = JsonContent.Create(body) };
            if (token is not null)
                message.Headers.TryAddWithoutValidation("RequestVerificationToken", token);
            return await client.SendAsync(message);
        }
        using var workerClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await workerClient.GetAsync("/_test/login/worker");
        using var csrfDenied = await Send(workerClient, HttpMethod.Post, listPath, null,
            new ProgramTaskCreateRequest { Aciklama = "Token yok", SonTarih = today.AddDays(4) });
        Check(csrfDenied.StatusCode == HttpStatusCode.BadRequest &&
              !await db.Tasks.AnyAsync(t => t.Description == "Token yok"),
            "HTTP görev ataması CSRF token olmadan 400 verir ve kayıt yazmaz");
        var token = await workerClient.GetStringAsync("/_test/csrf");
        using var httpCreate = await Send(workerClient, HttpMethod.Post, listPath, token,
            new ProgramTaskCreateRequest { Aciklama = "HTTP görevi", SonTarih = today.AddDays(4) });
        using var createJson = JsonDocument.Parse(await httpCreate.Content.ReadAsStringAsync());
        var httpTaskId = createJson.RootElement.GetProperty("gorevKimligi").GetGuid();
        Check(httpCreate.StatusCode == HttpStatusCode.Created && httpTaskId != Guid.Empty &&
              await db.Tasks.AnyAsync(t => t.Id == httpTaskId && t.AssignedBy == worker.Id),
            "Tokenlı HTTP POST görev oluşturur ve kimliğini döner");
        var taskPath = $"/api/v1/gorevler/{httpTaskId}";
        using var patchNoToken = await Send(workerClient, HttpMethod.Patch, taskPath, null,
            new ProgramTaskUpdateRequest { Aciklama = "Token yok", Gerekce = "Düzenleme" });
        Check(patchNoToken.StatusCode == HttpStatusCode.BadRequest,
            "HTTP PATCH CSRF token olmadan 400 verir");
        using var httpPatch = await Send(workerClient, HttpMethod.Patch, taskPath, token,
            new ProgramTaskUpdateRequest { Aciklama = "HTTP güncellendi", Gerekce = "Yeni görev" });
        Check(httpPatch.StatusCode == HttpStatusCode.OK &&
              await db.Tasks.AnyAsync(t => t.Id == httpTaskId &&
                  t.Description == "HTTP güncellendi"),
            "Tokenlı HTTP PATCH görevi günceller");
        var evaluationPath = taskPath + "/degerlendirmeler";
        using var evaluationNoToken = await Send(workerClient, HttpMethod.Post,
            evaluationPath, null, new ProgramTaskEvaluationRequest
            { Not = "Token yok", Tamamlandi = true });
        Check(evaluationNoToken.StatusCode == HttpStatusCode.BadRequest &&
              !await db.Evaluations.AnyAsync(e => e.TaskId == httpTaskId),
            "HTTP değerlendirme CSRF token olmadan yazılmaz");
        using var httpEvaluation = await Send(workerClient, HttpMethod.Post,
            evaluationPath, token, new ProgramTaskEvaluationRequest
            { Not = "İş tamamlandı", Tamamlandi = true });
        Check(httpEvaluation.StatusCode == HttpStatusCode.Created &&
              await db.Tasks.AnyAsync(t => t.Id == httpTaskId && t.Completed) &&
              await db.Evaluations.CountAsync(e => e.TaskId == httpTaskId) == 1,
            "HTTP değerlendirme tamamlanma durumunu ve geçmişini kaydeder");
        using var noteOnlyPost = await Send(workerClient, HttpMethod.Post,
            evaluationPath, token, new ProgramTaskEvaluationRequest
            { Not = "Ek kontrol notu" });
        Check(noteOnlyPost.StatusCode == HttpStatusCode.Created &&
              await db.Tasks.AnyAsync(t => t.Id == httpTaskId && t.Completed) &&
              await db.Evaluations.CountAsync(e => e.TaskId == httpTaskId) == 2,
            "POST yalnız not eklediğinde tamamlanma durumunu korur");
        using var mixedPatch = await Send(workerClient, HttpMethod.Patch, taskPath, token,
            new ProgramTaskUpdateRequest { Aciklama = "Karışık",
                Tamamlandi = false, Not = "Çakışık durum" });
        Check(mixedPatch.StatusCode == HttpStatusCode.BadRequest &&
              await db.Evaluations.CountAsync(e => e.TaskId == httpTaskId) == 2,
            "HTTP PATCH açıklama ve durumun tek istekte karıştırılmasını reddeder");
        using var statusPatch = await Send(workerClient, HttpMethod.Patch, taskPath, token,
            new ProgramTaskUpdateRequest { Tamamlandi = false,
                Not = "İş yeniden açıldı" });
        using var statusJson = JsonDocument.Parse(await statusPatch.Content.ReadAsStringAsync());
        Check(statusPatch.StatusCode == HttpStatusCode.OK &&
              !statusJson.RootElement.GetProperty("tamamlandi").GetBoolean() &&
              statusJson.RootElement.GetProperty("degerlendirmeler").GetArrayLength() == 3 &&
              await db.Tasks.AnyAsync(t => t.Id == httpTaskId && !t.Completed),
            "HTTP PATCH durum/not değerlendirme geçmişini kullanarak görevi yeniden açar");
        using var studentClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await studentClient.GetAsync("/_test/login/student");
        using var ownGet = await studentClient.GetAsync(listPath);
        using var otherGet = await studentClient.GetAsync(
            $"/api/v1/katilimlar/{other.Id}/gorevler");
        Check(ownGet.StatusCode == HttpStatusCode.OK &&
              otherGet.StatusCode == HttpStatusCode.Forbidden,
            "Öğrenci HTTP GET ile yalnız kendi görevlerini okuyabilir");
        var studentToken = await studentClient.GetStringAsync("/_test/csrf");
        using var studentPost = await Send(studentClient, HttpMethod.Post, listPath,
            studentToken, new ProgramTaskCreateRequest
            { Aciklama = "Öğrenci görevi", SonTarih = today.AddDays(4) });
        Check(studentPost.StatusCode == HttpStatusCode.Forbidden,
            "Öğrenci HTTP POST ile görev atayamaz");
        using var wrongClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await wrongClient.GetAsync("/_test/login/wrong");
        var wrongToken = await wrongClient.GetStringAsync("/_test/csrf");
        using var wrongGet = await wrongClient.GetAsync(listPath);
        using var wrongPatch = await Send(wrongClient, HttpMethod.Patch, taskPath,
            wrongToken, new ProgramTaskUpdateRequest
            { Aciklama = "Yetkisiz", Gerekce = "Başka birim" });
        using var wrongEvaluation = await Send(wrongClient, HttpMethod.Post,
            evaluationPath, wrongToken, new ProgramTaskEvaluationRequest
            { Not = "Yetkisiz", Tamamlandi = false });
        Check(wrongGet.StatusCode == HttpStatusCode.Forbidden &&
              wrongPatch.StatusCode == HttpStatusCode.Forbidden &&
              wrongEvaluation.StatusCode == HttpStatusCode.Forbidden,
            "Başka birim HTTP GET/PATCH/değerlendirme IDOR denemeleri 403 alır");
        using var anonymousClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        var anonymousToken = await anonymousClient.GetStringAsync("/_test/csrf");
        using var anonymousGet = await anonymousClient.GetAsync(listPath);
        using var anonymousPost = await Send(anonymousClient, HttpMethod.Post,
            listPath, anonymousToken, new ProgramTaskCreateRequest
            { Aciklama = "Oturum yok", SonTarih = today.AddDays(4) });
        Check(anonymousGet.StatusCode == HttpStatusCode.Unauthorized &&
              anonymousPost.StatusCode == HttpStatusCode.Unauthorized,
            "Oturumsuz HTTP okuma/yazma 401 alır");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} task API checks passed.");
    }
}
