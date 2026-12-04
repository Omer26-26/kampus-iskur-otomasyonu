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
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

internal static class ProgramPlanDraftApiTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool condition, string name)
        { if (!condition) throw new Exception("FAIL " + name); checks++; }

        await using var pc = new SqliteConnection("Data Source=:memory:");
        await pc.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlite(pc).Options);
        await db.Database.EnsureCreatedAsync();
        await using var ac = new SqliteConnection("Data Source=:memory:");
        await ac.OpenAsync();
        await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(ac).Options);
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync(
            "CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");
        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 2, 10, 0, 0,
            TimeSpan.FromHours(3)));
        var student = new ProgramStudent { Name = "Sentetik taslak öğrencisi",
            StudentNo = "233301971", TcNo = "10000009711",
            Email = "plan-draft@example.invalid", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Sentetik bölüm" };
        var peer = new ProgramStudent { Name = "Sentetik diğer öğrenci",
            StudentNo = "233301972", TcNo = "10000009712",
            Email = "plan-draft-peer@example.invalid", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Sentetik bölüm" };
        var own = new Participation { Student = student, Start = new(2026, 11, 1) };
        var other = new Participation { Student = peer, Start = own.Start };
        db.Participations.AddRange(own, other);
        db.Policies.Add(new ProgramPolicy { EditFromDay = 1, EditUntilDay = 31,
            MaxPlanningMonthsAhead = 2 });
        db.WeeklyClasses.AddRange(Enumerable.Range(1, 5).Select(weekday =>
            new WeeklyClassDay { Student = student, Weekday = weekday }));
        db.Holidays.Add(new ProgramHoliday { Date = new(2026, 12, 9), Name = "Sentetik tatil" });
        db.AcademicEvents.Add(new AcademicEvent { Participation = own, Date = new(2026, 12, 8),
            Kind = "Class", Source = "Declared", Title = "Sentetik ders",
            StartTime = new(9, 0), EndTime = new(12, 0) });
        await db.SaveChangesAsync();
        var account = new SqlStudentEntity { Id = Guid.NewGuid(), StudentNo = student.StudentNo,
            TcNo = student.TcNo, StudentEmail = student.Email, Faculty = student.Faculty };
        var peerAccount = new SqlStudentEntity { Id = Guid.NewGuid(), StudentNo = peer.StudentNo,
            TcNo = peer.TcNo, StudentEmail = peer.Email, Faculty = peer.Faculty };
        var secretary = new SqlStaffEntity { Id = Guid.NewGuid(),
            Username = "plan-draft-secretary@selcuk.edu.tr", Role = ProgramRoles.Secretary,
            Faculty = ProgramRoles.ProgramFaculty, IsActive = true };
        accounts.Students.AddRange(account, peerAccount);
        accounts.Staff.Add(secretary);
        accounts.AccountLinks.AddRange(
            new StudentAccountLink { AccountId = account.Id, ProgramStudentId = student.Id,
                MemberId = Guid.NewGuid() },
            new StudentAccountLink { AccountId = peerAccount.Id, ProgramStudentId = peer.Id,
                MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();

        async Task<(ProgramPlanDraftApiController Api, ProgramAccess Access, MemorySession Session)> Actor(
            Guid accountId, bool staff)
        {
            var session = new MemorySession();
            if (staff)
            {
                session.SetString(LoginController.AdminSessionKey, "true");
                session.SetString("StaffId", accountId.ToString());
            }
            else session.SetString(IskurController.StudentIdKey, accountId.ToString());
            var access = new ProgramAccess(accounts, db, clock);
            Check(await access.Load(session), "Plan aktör oturumu yüklendi");
            var api = new ProgramPlanDraftApiController(db, accounts, access, clock)
            { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = session } } };
            return (api, access, session);
        }
        var (ownApi, ownAccess, ownSession) = await Actor(account.Id, false);
        var (peerApi, _, _) = await Actor(peerAccount.Id, false);
        var (secretaryApi, secretaryAccess, secretarySession) = await Actor(secretary.Id, true);
        var initial = await new ProgramPlanSubmissionService(db, accounts, ownAccess, clock)
            .ReadDraftAsync(own.Id, 2026, 12);
        Check(initial.DraftId is null && initial.ETag == "\"d0-p0\"",
            "İlk taslak ETag ve boş plan sürümü okunur");
        var dates = new[] { 3, 7, 14, 21, 28 }.Select(day =>
            new DateOnly(2026, 12, day)).ToArray();
        PlanDraftPutInput Input(params DateOnly[] selected) =>
            new(selected.Select(date => new PlanDraftDayInput(date, "Tam",
                new(9, 0), new(17, 0))).ToArray(), [], true, "Derssiz günler");
        ownApi.Request.Headers.IfMatch = initial.ETag;
        Check(await ownApi.Save(own.Id, 2026, 12, Input(dates[0]), default)
            is CreatedResult && await db.PlanDrafts.CountAsync() == 1 &&
            await db.Plans.CountAsync() == 0 && await db.Days.CountAsync() == 0,
            "Kısmi taslak kaydolur; gönderilmiş plan ve devam günü oluşmaz");
        var first = await new ProgramPlanSubmissionService(db, accounts, ownAccess, clock)
            .ReadDraftAsync(own.Id, 2026, 12);
        Check(first.DraftRevision == 1 && first.Snapshot?.Days.Count == 1,
            "Taslak okunabilir ve kendi sürümünü taşır");
        ownApi.Request.Headers.IfMatch = initial.ETag;
        Check(await ownApi.Save(own.Id, 2026, 12, Input(dates), default)
            is ObjectResult { StatusCode: 412 } && first.DraftRevision == 1,
            "Eski If-Match ile taslak üzerine yazılamaz");
        ownApi.Request.Headers.IfMatch = first.ETag;
        Check(await ownApi.Save(own.Id, 2026, 12, Input(dates), default)
            is OkObjectResult && await db.PlanDrafts.SingleAsync() is { Revision: 2 },
            "Taslak bütün uygun günlerle yeni sürümde saklanır");
        var ready = await new ProgramPlanSubmissionService(db, accounts, ownAccess, clock)
            .ReadDraftAsync(own.Id, 2026, 12);
        ownApi.Request.Headers.IfMatch = ready.ETag;
        Check(await ownApi.Save(own.Id, 2026, 12, Input(dates), default)
            is OkObjectResult && await db.PlanDrafts.SingleAsync() is { Revision: 2 },
            "Aynı taslak PUT işlemi idempotenttir");
        var originalTime = clock.Current;
        clock.Current = new DateTimeOffset(2026, 11, 30, 21, 0, 0, TimeSpan.Zero);
        Check(await ownApi.Submit(ready.DraftId!.Value, default) is ObjectResult { StatusCode: 400 },
            "Türkiye'de ayın ilk anında REST taslak gönderimi kapanır");
        clock.Current = new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.FromHours(3));
        Check(await ownApi.Save(own.Id, 2026, 12, Input(new DateOnly(2026, 12, 1)), default)
                is ObjectResult { StatusCode: 409 } &&
            await ownApi.Submit(ready.DraftId.Value, default) is ObjectResult { StatusCode: 400 } &&
            await db.PlanDrafts.SingleAsync() is { Revision: 2 } && await db.Plans.CountAsync() == 0,
            "4 Aralıkta Aralık taslağı güncellenemez veya gönderilemez, eski taslak korunur");
        clock.Current = originalTime;
        async Task<ProgramPlanFailure?> InvalidSubmission(params DateOnly[] invalidDates)
        {
            try
            {
                await new ProgramPlanSubmissionService(db, accounts, ownAccess, clock)
                    .SubmitDirectAsync(own.Id, 2026, 12,
                        new ProgramPlanDraftSnapshot(invalidDates.Select(d =>
                            new ProgramPlanDraftDay(d, "Tam", new(9, 0), new(17, 0)))
                            .ToArray(), [], true, "Sentetik gerekçe"), "validation-test");
                return null;
            }
            catch (ProgramPlanFailure error) { return error; }
        }
        Check(await InvalidSubmission(dates[0], new(2026, 12, 9),
                dates[2], dates[3], dates[4]) is { StatusCode: 400 } &&
            await db.Plans.CountAsync() == 0,
            "Resmî tatil seçimi gönderimde plan oluşturmadan reddedilir");
        Check(await InvalidSubmission(dates[0], new(2026, 12, 8),
                dates[2], dates[3], dates[4]) is { StatusCode: 400 } &&
            await db.Plans.CountAsync() == 0,
            "Saatli dersle çakışan gün gönderimde reddedilir");
        Check(await InvalidSubmission(dates[0], dates[1],
                new(2026, 12, 14), new(2026, 12, 15),
                new(2026, 12, 16), new(2026, 12, 17),
                dates[3], dates[4]) is { StatusCode: 400 } &&
            await db.Plans.CountAsync() == 0,
            "Haftada üç tarihi aşan plan gönderimde reddedilir");
        peerApi.Request.Headers.IfMatch = ready.ETag;
        Check(await peerApi.Read(own.Id, 2026, 12, default)
            is ObjectResult { StatusCode: 404 } &&
            await peerApi.Save(own.Id, 2026, 12, Input(dates), default)
                is ObjectResult { StatusCode: 404 },
            "Yabancı öğrenci taslağı okuyamaz ve değiştiremez");
        secretaryApi.Request.Headers.IfMatch = ready.ETag;
        Check(await secretaryApi.Save(own.Id, 2026, 12, Input(dates), default)
            is ObjectResult { StatusCode: 403 },
            "Sekreter öğrenci taslağını değiştiremez");
        ownApi.Request.Headers.IfMatch = "\"d1-p0\"";
        Check(await ownApi.Submit(ready.DraftId!.Value, default)
            is ObjectResult { StatusCode: 412 } && await db.Plans.CountAsync() == 0,
            "Eski sürümle taslak gönderilemez");
        ownApi.Request.Headers.IfMatch = ready.ETag;
        Check(await ownApi.Submit(ready.DraftId.Value, default) is CreatedResult &&
            await db.PlanDrafts.CountAsync() == 0 &&
            await db.Plans.SingleAsync() is { State: "Bekliyor", Version: 1 } &&
            await db.Days.CountAsync() == dates.Length,
            "Taslak açık gönderimle ilk plana dönüşür");
        var plan = await db.Plans.Include(p => p.Days).SingleAsync();
        var submittedRead = (await ownApi.Read(own.Id, 2026, 12, default)
            as OkObjectResult)?.Value;
        Check(submittedRead is not null &&
            JsonSerializer.Serialize(submittedRead).Contains(plan.Id.ToString()) &&
            JsonSerializer.Serialize(submittedRead).Contains("\"Durum\":\"Bekliyor\"") &&
            await ownApi.ReadPublished(plan.Id, default) is OkObjectResult &&
            await peerApi.ReadPublished(plan.Id, default)
                is ObjectResult { StatusCode: 404 },
            "Gönderim sonrası ay kaynağı doğru plan kimliğini ve durumunu okur");
        var beforeEdit = await new ProgramPlanSubmissionService(db, accounts, ownAccess, clock)
            .ReadDraftAsync(own.Id, 2026, 12);
        ownApi.Request.Headers.IfMatch = beforeEdit.ETag;
        Check(await ownApi.Save(own.Id, 2026, 12, Input(dates), default)
            is CreatedResult,
            "Gönderilmiş planın yanında bağımsız yeni taslak açılır");
        var mvc = new ProgramController(db, accounts, secretaryAccess, clock)
        { ControllerContext = new() { HttpContext =
            new DefaultHttpContext { Session = secretarySession } } };
        mvc.TempData = new TempDataDictionary(mvc.HttpContext, new MemoryTempData());
        var editResult = await secretaryApi.RequestEdit(plan.Id,
            new PlanEditRequestInput("Bir gün değiştiriniz"), default);
        Check(editResult is CreatedResult { Location: not null } editCreated &&
            editCreated.Location == $"/api/v1/planlar/{plan.Id}" &&
            plan.State == "Düzenleme İstendi" && plan.Version == 2 &&
            await db.Messages.AnyAsync(m => m.RecipientId == account.Id &&
                m.RelatedRecordId == plan.Id && m.Body == "Bir gün değiştiriniz"),
            "Sekreter REST ile gerekçeli düzenleme ve öğrenci bildirimi oluşturur");
        Check(await secretaryApi.ReadPublished(plan.Id, default) is OkObjectResult,
            "Düzenleme isteği Location hedefi okunabilir plan kaynağıdır");
        var second = await new ProgramPlanSubmissionService(db, accounts, ownAccess, clock)
            .ReadDraftAsync(own.Id, 2026, 12);
        ownApi.Request.Headers.IfMatch = second.ETag;
        Check(await ownApi.Submit(second.DraftId!.Value, default)
            is ObjectResult { StatusCode: 412 } &&
            plan.State == "Düzenleme İstendi",
            "Sekreterin yeni plan sürümü eski temelli taslağın gönderimini durdurur");
        Check(await ownApi.Save(own.Id, 2026, 12, Input(dates), default)
            is OkObjectResult,
            "Öğrenci güncel sürümle taslağı yeniden temellendirir");
        second = await new ProgramPlanSubmissionService(db, accounts, ownAccess, clock)
            .ReadDraftAsync(own.Id, 2026, 12);
        ownApi.Request.Headers.IfMatch = second.ETag;
        var changed = new[] { new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 10) }
            .Concat(dates.Skip(2)).ToArray();
        Check(await ownApi.Save(own.Id, 2026, 12, Input(changed), default)
            is OkObjectResult, "Öğrenci düzenleme isteği için taslağı günceller");
        var updated = await new ProgramPlanSubmissionService(db, accounts, ownAccess, clock)
            .ReadDraftAsync(own.Id, 2026, 12);
        ownApi.Request.Headers.IfMatch = updated.ETag;
        Check(await ownApi.Submit(updated.DraftId!.Value, default) is CreatedResult &&
            plan.State == "Bekliyor" && plan.Version == 3 &&
            await db.PlanRevisions.AnyAsync(r => r.PlanId == plan.Id &&
                r.Action == "Resubmitted"),
            "Öğrenci aynı planı yeni sürümle yeniden gönderir");
        Check(await mvc.ApprovePlan(plan.Id, true, "Uygun") is RedirectToActionResult &&
            plan.State == "Onaylandı" && plan.Version == 4,
            "MVC karar akışı REST gönderimini onaylar");
        var approvedState = await new ProgramPlanSubmissionService(db, accounts, ownAccess, clock)
            .ReadDraftAsync(own.Id, 2026, 12);
        ownApi.Request.Headers.IfMatch = approvedState.ETag;
        var correction = new[] { dates[0], new DateOnly(2026, 12, 11) }
            .Concat(dates.Skip(2)).ToArray();
        Check(await ownApi.Save(own.Id, 2026, 12, Input(correction), default)
            is CreatedResult, "Onaylı planda düzeltme ayrı taslakta hazırlanır");
        var correctionState = await new ProgramPlanSubmissionService(db, accounts, ownAccess, clock)
            .ReadDraftAsync(own.Id, 2026, 12);
        ownApi.Request.Headers.IfMatch = correctionState.ETag;
        var protectedDay = plan.Days.Single(d => d.Date == new DateOnly(2026, 12, 10));
        var evidence = new ProgramAttendance { PlannedDayId = protectedDay.Id,
            State = "Open", Hours = 0m, At = clock.GetUtcNow() };
        db.Attendance.Add(evidence);
        await db.SaveChangesAsync();
        Check(await ownApi.Correct(plan.Id,
            new PlanCorrectionRequestInput(correctionState.DraftId!.Value), default)
            is ObjectResult { StatusCode: 409 } &&
            await db.PlanChangeRequests.CountAsync() == 0 &&
            await db.PlanDrafts.AnyAsync(d => d.Id == correctionState.DraftId),
            "Devam kanıtı olan gün düzeltme talebiyle kaldırılamaz");
        db.Attendance.Remove(evidence);
        await db.SaveChangesAsync();
        Check(await ownApi.Correct(Guid.NewGuid(),
            new PlanCorrectionRequestInput(correctionState.DraftId!.Value), default)
            is ObjectResult { StatusCode: 404 } &&
            await db.PlanChangeRequests.CountAsync() == 0,
            "Yanlış plan kimliği düzeltme talebini başlatmaz");
        Check(await ownApi.Correct(plan.Id,
            new PlanCorrectionRequestInput(correctionState.DraftId.Value), default)
            is CreatedResult && plan.State == "Onaylandı" && plan.Version == 4 &&
            await db.PlanChangeRequests.SingleAsync() is { State: "Bekliyor", BaseVersion: 4 } &&
            plan.Days.Any(d => d.Date == new DateOnly(2026, 12, 10)) &&
            !plan.Days.Any(d => d.Date == new DateOnly(2026, 12, 11)),
            "Düzeltme talebi açılırken son onaylı günler geçerli kalır");
        Check(await mvc.ApprovePlan(plan.Id, false, "Değişiklik uygun değil")
            is RedirectToActionResult && plan.State == "Onaylandı" &&
            plan.Version == 4 &&
            await db.PlanChangeRequests.SingleAsync() is { State: "Reddedildi" },
            "Mevcut MVC kararı düzeltme talebini sonuçlandırır, onaylı planı korur");
        Check(typeof(ProgramPlanDraftApiController)
                .GetMethod(nameof(ProgramPlanDraftApiController.Save))!
                .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null &&
              typeof(ProgramPlanDraftApiController)
                .GetMethod(nameof(ProgramPlanDraftApiController.Submit))!
                .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null &&
              typeof(ProgramPlanDraftApiController)
                .GetMethod(nameof(ProgramPlanDraftApiController.RequestEdit))!
                .GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() is not null,
            "Taslak, gönderim ve düzenleme isteği CSRF koruması taşır");

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramPlanDraftApiController).Assembly);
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
        app.MapGet("/_test/csrf", (HttpContext context, [FromServices] IAntiforgery antiforgery) =>
            antiforgery.GetAndStoreTokens(context).RequestToken!);
        app.MapControllers();
        await app.StartAsync();
        using var client = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = new Uri(app.Urls.Single()) };
        var januaryUrl = $"/api/v1/katilimlar/{own.Id}/planlar/2027/1";
        Check((await client.GetAsync(januaryUrl)).StatusCode == HttpStatusCode.Unauthorized,
            "Anonim HTTP taslak okuması kapalıdır");
        await client.GetAsync("/_test/student");
        var january = await client.GetAsync(januaryUrl);
        var tag = january.Headers.ETag?.ToString() ?? "";
        Check(january.StatusCode == HttpStatusCode.OK && tag == "\"d0-p0\"",
            "HTTP GET taslak başlangıç sürümünü ETag ile verir");
        var januaryDays = new[] { 1, 4, 11, 18, 25 }
            .Select(day => new DateOnly(2027, 1, day)).ToArray();
        async Task<HttpResponseMessage> PutHttp(string etag, string? token)
        {
            using var message = new HttpRequestMessage(HttpMethod.Put, januaryUrl)
            { Content = JsonContent.Create(Input(januaryDays)) };
            message.Headers.TryAddWithoutValidation("If-Match", etag);
            if (token is not null)
                message.Headers.TryAddWithoutValidation("RequestVerificationToken", token);
            return await client.SendAsync(message);
        }
        Check((await PutHttp(tag, null)).StatusCode == HttpStatusCode.BadRequest &&
            !await db.PlanDrafts.AnyAsync(d => d.ParticipationId == own.Id &&
                d.Year == 2027 && d.Month == 1),
            "HTTP PUT CSRF olmadan taslak yazmaz");
        var csrf = await client.GetStringAsync("/_test/csrf");
        var created = await PutHttp(tag, csrf);
        var draftTag = created.Headers.ETag?.ToString() ?? "";
        Check(created.StatusCode == HttpStatusCode.Created && draftTag == "\"d1-p0\"" &&
            await db.PlanDrafts.AnyAsync(d => d.ParticipationId == own.Id &&
                d.Year == 2027 && d.Month == 1),
            "Tokenli HTTP PUT taslağı kaydeder ve sürüm döndürür");
        var stale = await PutHttp(tag, csrf);
        Check(stale.StatusCode == HttpStatusCode.PreconditionFailed &&
            stale.Content.Headers.ContentType?.MediaType == "application/problem+json",
            "Eski ETag HTTP 412 problem yanıtı üretir");
        var januaryDraftId = (await db.PlanDrafts.SingleAsync(d =>
            d.ParticipationId == own.Id && d.Year == 2027 && d.Month == 1)).Id;
        Check((await client.PostAsJsonAsync($"/api/v1/planlar/{januaryDraftId}/gonderimler",
            new { })).StatusCode == HttpStatusCode.BadRequest &&
            !await db.Plans.AnyAsync(p => p.ParticipationId == own.Id &&
                p.Year == 2027 && p.Month == 1),
            "HTTP gönderim CSRF olmadan plan oluşturmaz");
        using var submitMessage = new HttpRequestMessage(HttpMethod.Post,
            $"/api/v1/planlar/{januaryDraftId}/gonderimler");
        submitMessage.Headers.TryAddWithoutValidation("If-Match", draftTag);
        submitMessage.Headers.TryAddWithoutValidation("RequestVerificationToken", csrf);
        var submitted = await client.SendAsync(submitMessage);
        Check(submitted.StatusCode == HttpStatusCode.Created &&
            await db.Plans.AnyAsync(p => p.ParticipationId == own.Id &&
                p.Year == 2027 && p.Month == 1 && p.State == "Bekliyor") &&
            !await db.PlanDrafts.AnyAsync(d => d.Id == januaryDraftId),
            "Tokenli HTTP POST taslağı gönderilmiş plana dönüştürür");
        var location = submitted.Headers.Location;
        var published = location is null ? null : await client.GetAsync(location);
        Check(published?.StatusCode == HttpStatusCode.OK &&
            (await published.Content.ReadAsStringAsync()).Contains("\"durum\":\"Bekliyor\"") &&
            (await client.GetStringAsync(januaryUrl)).Contains("\"durum\":\"Bekliyor\""),
            "Gönderim Location adresi okunabilir planı ve ay görünümü gönderilmiş durumu gösterir");
        Check((await client.GetAsync($"/api/v1/katilimlar/{other.Id}/planlar/2027/1"))
            .StatusCode == HttpStatusCode.NotFound,
            "Gerçek HTTP üzerinden diğer öğrencinin taslağına erişilemez");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} plan draft API checks passed.");
    }

    private sealed class FrozenClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Current { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Current;
    }
}
