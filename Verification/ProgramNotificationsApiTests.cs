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
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

internal static class ProgramNotificationsApiTests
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

        var clock = new FixedClock(new DateTimeOffset(2026, 11, 22, 12, 0, 0,
            TimeSpan.FromHours(3)));
        var unit = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Bildirim test birimi", Code = "NOTIFY-1" };
        var otherUnit = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Başka test birimi", Code = "NOTIFY-2" };
        var student = new ProgramStudent { Name = "Bildirim öğrencisi", StudentNo = "990901801",
            TcNo = "10000009801", Email = "notify1@example.invalid",
            Faculty = ProgramRoles.ProgramFaculty, Department = "Bilgisayar" };
        var otherStudent = new ProgramStudent { Name = "Diğer öğrenci", StudentNo = "990901802",
            TcNo = "10000009802", Email = "notify2@example.invalid",
            Faculty = ProgramRoles.ProgramFaculty, Department = "Bilgisayar" };
        var participation = new Participation { Student = student, Start = new(2026, 11, 1),
            End = new(2027, 3, 31), Unit = unit.Name, UnitId = unit.Id };
        var otherParticipation = new Participation { Student = otherStudent,
            Start = participation.Start, End = participation.End,
            Unit = otherUnit.Name, UnitId = otherUnit.Id };
        db.Units.AddRange(unit, otherUnit);
        db.Participations.AddRange(participation, otherParticipation);

        SqlStaffEntity Staff(string name, string role) => new()
        {
            Id = Guid.NewGuid(), Username = $"{name}@selcuk.edu.tr", FullName = name,
            Faculty = ProgramRoles.ProgramFaculty, Role = role, IsActive = true
        };
        var secretary = Staff("notify-secretary", ProgramRoles.Secretary);
        var worker = Staff("notify-worker", ProgramRoles.ResponsibleStaff);
        var foreignWorker = Staff("notify-foreign-worker", ProgramRoles.ResponsibleStaff);
        foreignWorker.Faculty = "Fen Fakültesi";
        accounts.Staff.AddRange(secretary, worker, foreignWorker);
        SqlStudentEntity StudentAccount(ProgramStudent profile) => new()
        {
            Id = Guid.NewGuid(), StudentNo = profile.StudentNo, TcNo = profile.TcNo,
            StudentEmail = profile.Email, Faculty = profile.Faculty
        };
        var studentAccount = StudentAccount(student);
        var otherAccount = StudentAccount(otherStudent);
        accounts.Students.AddRange(studentAccount, otherAccount);
        accounts.AccountLinks.AddRange(
            new StudentAccountLink { AccountId = studentAccount.Id,
                ProgramStudentId = student.Id, MemberId = Guid.NewGuid() },
            new StudentAccountLink { AccountId = otherAccount.Id,
                ProgramStudentId = otherStudent.Id, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();

        db.StudentUnitAssignments.AddRange(
            new ProgramStudentUnitAssignment { ParticipationId = participation.Id,
                UnitId = unit.Id, Kind = "Actual", From = new(2026, 11, 1),
                Until = new(2026, 11, 10), AssignedBy = secretary.Id },
            new ProgramStudentUnitAssignment { ParticipationId = otherParticipation.Id,
                UnitId = otherUnit.Id, Kind = "Actual", From = new(2026, 11, 1),
                AssignedBy = secretary.Id });
        db.UnitStaffAssignments.Add(new ProgramUnitStaffAssignment
        {
            UnitId = unit.Id, StaffId = worker.Id, Role = ProgramRoles.ResponsibleStaff,
            Period = "2026-2027", From = new(2026, 11, 1),
            Until = new(2026, 11, 10), AssignedBy = secretary.Id
        });
        DateTimeOffset At(int day) => new(2026, 11, day, 10, 0, 0,
            TimeSpan.FromHours(3));
        ProgramMessage Message(Guid sender, string senderRole, Guid recipient,
            string recipientRole, Guid? period, Guid? relatedUnit, int day,
            string subject, string body) => new()
        {
            Faculty = ProgramRoles.ProgramFaculty, SenderId = sender,
            SenderRole = senderRole, RecipientId = recipient,
            RecipientRole = recipientRole, ParticipationId = period,
            UnitId = relatedUnit, SentAt = At(day), Subject = subject, Body = body
        };
        var historical = Message(studentAccount.Id, ProgramRoles.Student, worker.Id,
            ProgramRoles.ResponsibleStaff, participation.Id, null, 5,
            "Tarihli görev", "Öğrencinin eski çalışma mesajı");
        var later = Message(studentAccount.Id, ProgramRoles.Student, worker.Id,
            ProgramRoles.ResponsibleStaff, participation.Id, null, 20,
            "Yetki sonrası", "Eski personel yeni mesaja ulaşmamalı");
        var other = Message(otherAccount.Id, ProgramRoles.Student, worker.Id,
            ProgramRoles.ResponsibleStaff, otherParticipation.Id, null, 5,
            "Başka öğrenci", "Kapsam dışı öğrenci mesajı");
        var direct = Message(secretary.Id, ProgramRoles.Secretary, worker.Id,
            ProgramRoles.ResponsibleStaff, null, null, 6,
            "Doğrudan personel mesajı", "Yalnız alıcı için not");
        var wrongUnit = Message(secretary.Id, ProgramRoles.Secretary, worker.Id,
            ProgramRoles.ResponsibleStaff, null, otherUnit.Id, 6,
            "Başka birim", "Birim bağlamı yetkisiz");
        var mismatchedSender = Message(otherAccount.Id, ProgramRoles.Student, worker.Id,
            ProgramRoles.ResponsibleStaff, participation.Id, null, 5,
            "Sahte öğrenci", "Gönderen katılımla eşleşmiyor");
        var toStudent = Message(secretary.Id, ProgramRoles.Secretary, studentAccount.Id,
            ProgramRoles.Student, participation.Id, null, 20,
            "TC 10000009801", "IBAN TR123456789012345678901234; öğrenci 100 000 098 01");
        var otherStudentMessage = Message(secretary.Id, ProgramRoles.Secretary,
            otherAccount.Id, ProgramRoles.Student, otherParticipation.Id, null, 20,
            "Diğer alıcı", "Bu içerik görünmemeli");
        var foreignFaculty = Message(foreignWorker.Id, ProgramRoles.ResponsibleStaff,
            studentAccount.Id, ProgramRoles.Student, participation.Id, null, 20,
            "Başka fakülte", "Görünmemeli");
        db.Messages.AddRange(historical, later, other, direct, wrongUnit,
            mismatchedSender, toStudent, otherStudentMessage, foreignFaculty);
        db.Messages.AddRange(Enumerable.Range(0, 105).Select(index =>
            Message(otherAccount.Id, ProgramRoles.Student, worker.Id,
                ProgramRoles.ResponsibleStaff, otherParticipation.Id, null, 21,
                $"Yeni kapsam dışı {index}", "Eski geçerli mesajı gizlememeli")));
        await db.SaveChangesAsync();

        ProgramNotificationsApiController Api(Guid actorId, bool staff)
        {
            var session = new MemorySession();
            if (staff)
            {
                session.SetString(LoginController.AdminSessionKey, "true");
                session.SetString("StaffId", actorId.ToString());
            }
            else session.SetString(IskurController.StudentIdKey, actorId.ToString());
            var access = new ProgramAccess(accounts, db, clock);
            Check(access.Load(session).GetAwaiter().GetResult(), "Bildirim aktör oturumu açılır");
            return new ProgramNotificationsApiController(db, accounts, access, clock)
            { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = session } } };
        }
        var workerApi = Api(worker.Id, true);
        var studentApi = Api(studentAccount.Id, false);
        var workerItems = (await workerApi.List() as OkObjectResult)?.Value
            as List<ProgramApiNotification>;
        Check(workerItems?.Select(x => x.BildirimKimligi).ToHashSet()
                .SetEquals(new[] { historical.Id, direct.Id }) == true,
            "105 yeni kapsam dışı kayıt, personelin eski geçerli mesajlarını gizlemez");
        var studentItems = (await studentApi.List() as OkObjectResult)?.Value
            as List<ProgramApiNotification>;
        Check(studentItems?.Count == 1 && studentItems[0].BildirimKimligi == toStudent.Id &&
              !JsonSerializer.Serialize(studentItems).Contains(student.TcNo, StringComparison.Ordinal) &&
              !JsonSerializer.Serialize(studentItems).Contains("TR123456789012345678901234",
                  StringComparison.Ordinal) &&
              !JsonSerializer.Serialize(studentItems).Contains("100 000 098 01",
                  StringComparison.Ordinal),
            "Öğrenci yalnız kendi bildirimini alır; içerikte T.C. ve IBAN maskelenir");
        Check(await workerApi.MarkRead(other.Id) is NotFoundResult &&
              await workerApi.MarkRead(later.Id) is NotFoundResult &&
              await studentApi.MarkRead(historical.Id) is NotFoundResult,
            "Kapsam dışı veya başkasının bildirimi PATCH ile açılamaz");
        Check(await workerApi.MarkRead(historical.Id) is OkObjectResult &&
              await db.Messages.AsNoTracking().AnyAsync(m => m.Id == historical.Id &&
                  m.ReadAt != null) &&
              await db.Audits.CountAsync(a => a.Action == "Program mesajı okundu") == 1,
            "Okundu işareti ve içeriksiz audit birlikte kaydedilir");
        Check(await workerApi.MarkRead(historical.Id) is OkObjectResult &&
              await db.Audits.CountAsync(a => a.Action == "Program mesajı okundu") == 1 &&
              !await db.Audits.AnyAsync(a => a.Detail.Contains("Öğrencinin eski çalışma mesajı")),
            "Tekrarlı PATCH idempotenttir ve audit içeriğe sızdırmaz");
        var patch = typeof(ProgramNotificationsApiController)
            .GetMethod(nameof(ProgramNotificationsApiController.MarkRead))!;
        Check(patch.GetCustomAttribute<HttpPatchAttribute>()?.Template ==
                  "bildirimler/{id:guid}" &&
              patch.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null,
            "PATCH rotasında antiforgery filtresi zorunludur");

        // Exercise routing, the legacy role filter, session and antiforgery together.
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramNotificationsApiController).Assembly);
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
            if (kind == "staff")
            {
                context.Session.SetString(LoginController.AdminSessionKey, "true");
                context.Session.SetString("StaffId", worker.Id.ToString());
            }
            else context.Session.SetString(IskurController.StudentIdKey,
                studentAccount.Id.ToString());
            return Results.Ok();
        });
        app.MapGet("/_test/csrf", (HttpContext context, IAntiforgery antiforgery) =>
            antiforgery.GetAndStoreTokens(context).RequestToken!);
        app.MapControllers();
        await app.StartAsync();
        using var client = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = new Uri(app.Urls.Single()) };
        Check((await client.GetAsync("/api/v1/bildirimler")).StatusCode ==
              HttpStatusCode.Unauthorized, "Anonim HTTP bildirim isteği 401 döner");
        Check((await client.GetAsync("/_test/login/staff")).StatusCode == HttpStatusCode.OK &&
              (await client.GetAsync("/api/v1/bildirimler")).StatusCode == HttpStatusCode.OK,
            "Personel HTTP oturumu yeni API whitelist üzerinden 200 döner");
        var calendarResponse = await client.GetAsync(
            $"/api/v1/katilimlar/{participation.Id}/takvim?yil=2026&ay=11");
        Check(calendarResponse.StatusCode == HttpStatusCode.OK,
            "Personel takvim REST GET gerçek HTTP üzerinden whitelist ile 200 döner");
        var path = $"/api/v1/bildirimler/{direct.Id}";
        Check((await client.PatchAsync(path, null)).StatusCode == HttpStatusCode.BadRequest &&
              await db.Messages.AsNoTracking().AnyAsync(m => m.Id == direct.Id &&
                  m.ReadAt == null), "CSRF belirteci olmayan HTTP PATCH reddedilir");
        var token = await client.GetStringAsync("/_test/csrf");
        HttpRequestMessage AuthorizedPatch(Guid id)
        {
            var request = new HttpRequestMessage(HttpMethod.Patch,
                $"/api/v1/bildirimler/{id}");
            request.Headers.Add("RequestVerificationToken", token);
            return request;
        }
        using (var request = AuthorizedPatch(direct.Id))
            Check((await client.SendAsync(request)).StatusCode == HttpStatusCode.OK &&
                  await db.Audits.CountAsync(a => a.Action == "Program mesajı okundu") == 2,
                "Geçerli CSRF ile HTTP PATCH okundu işaretler ve audit yazar");
        using (var request = AuthorizedPatch(direct.Id))
            Check((await client.SendAsync(request)).StatusCode == HttpStatusCode.OK &&
                  await db.Audits.CountAsync(a => a.Action == "Program mesajı okundu") == 2,
                "Tekrarlanan HTTP PATCH ek audit üretmez");
        using (var request = AuthorizedPatch(other.Id))
            Check((await client.SendAsync(request)).StatusCode == HttpStatusCode.NotFound,
                "Gerçek HTTP'de kapsam dışı bildirime 404 döner");
        Check((await client.GetAsync("/_test/login/student")).StatusCode == HttpStatusCode.OK,
            "Öğrenci HTTP oturumu açılır");
        var studentHttp = await client.GetAsync("/api/v1/bildirimler");
        var studentJson = await studentHttp.Content.ReadAsStringAsync();
        Check(studentHttp.StatusCode == HttpStatusCode.OK &&
              !studentJson.Contains(student.TcNo, StringComparison.Ordinal) &&
              !studentJson.Contains("TR123456789012345678901234", StringComparison.Ordinal) &&
              studentJson.Contains(toStudent.Id.ToString(), StringComparison.OrdinalIgnoreCase) &&
              !studentJson.Contains(otherStudentMessage.Id.ToString(), StringComparison.OrdinalIgnoreCase),
            "Öğrenci gerçek HTTP yanıtı alıcı kapsamını ve hassas veri maskelemesini korur");
        student.Active = false;
        await db.SaveChangesAsync();
        var inactiveHistory = await client.GetAsync("/api/v1/bildirimler");
        Check(inactiveHistory.StatusCode == HttpStatusCode.OK &&
              (await inactiveHistory.Content.ReadAsStringAsync()).Contains(
                  toStudent.Id.ToString(), StringComparison.OrdinalIgnoreCase),
            "Pasif öğrenci kendi geçmiş bildirimini salt okunur görür");
        token = await client.GetStringAsync("/_test/csrf");
        using (var request = AuthorizedPatch(toStudent.Id))
            Check((await client.SendAsync(request)).StatusCode == HttpStatusCode.Forbidden &&
                  await db.Messages.AsNoTracking().AnyAsync(m => m.Id == toStudent.Id &&
                      m.ReadAt == null),
                "Pasif öğrenci geçmiş bildirimin okundu durumunu değiştiremez");
        await client.GetAsync("/_test/login/staff");
        var staffHistory = await client.GetAsync("/api/v1/bildirimler");
        Check(staffHistory.StatusCode == HttpStatusCode.OK &&
              (await staffHistory.Content.ReadAsStringAsync()).Contains(
                  historical.Id.ToString(), StringComparison.OrdinalIgnoreCase),
            "Personel pasifleşen öğrencinin kendi tarihli kapsamındaki eski mesajını okuyabilir");
        worker.IsActive = false;
        await accounts.SaveChangesAsync();
        Check((await client.GetAsync("/api/v1/bildirimler")).StatusCode ==
              HttpStatusCode.Unauthorized,
            "Pasif personel hesabının bildirim oturumu reddedilir");
        await app.StopAsync();

        Console.WriteLine($"RESULT: {checks} notification API checks passed.");
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
