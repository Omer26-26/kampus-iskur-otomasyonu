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

internal static class ProgramWeeklyLeaveCorrectionApiTests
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
        var clock = new FrozenClock(new DateTimeOffset(2026, 12, 2, 10, 0, 0,
            TimeSpan.FromHours(3)));
        var unit = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Sentetik fiilî birim", Code = "LEAVE-UNIT-A" };
        var foreignUnit = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Başka fiilî birim", Code = "LEAVE-UNIT-B" };
        db.Units.AddRange(unit, foreignUnit);
        var dates = new[] { 7, 8, 9 }.Select(day => new DateOnly(2026, 12, day)).ToArray();
        Participation MakeParticipation(int number)
        {
            var student = new ProgramStudent { Name = $"Sentetik öğrenci {number}",
                StudentNo = $"2333019{number:00}", TcNo = $"10000009{number:000}",
                Email = $"weekly-leave-{number}@example.invalid",
                Faculty = ProgramRoles.ProgramFaculty, Department = "Sentetik bölüm" };
            return new Participation { Student = student, Start = new(2026, 11, 1) };
        }
        var own = MakeParticipation(61);
        var httpParticipation = MakeParticipation(62);
        db.Participations.AddRange(own, httpParticipation);
        MonthlyPlan AddWeek(Participation p)
        {
            var plan = new MonthlyPlan { Participation = p, Year = 2026,
                Month = 12, State = "Onaylandı", Version = 1,
                Days = dates.Select(date => new PlannedDay { Date = date,
                    Slot = "Tam", Hours = 7.5m,
                    StartTime = new(9, 0), EndTime = new(17, 0) }).ToList() };
            db.Plans.Add(plan);
            db.Leaves.AddRange(dates.Select(date => new ProgramLeave
            { Participation = p, Start = date, End = date, Type = "İzin",
                State = "Onaylandı", Days = 1m }));
            db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment
            { Participation = p, Unit = unit, Kind = "Actual",
                From = new(2026, 12, 1), AssignedBy = Guid.NewGuid() });
            return plan;
        }
        var plan = AddWeek(own);
        var httpPlan = AddWeek(httpParticipation);
        await db.SaveChangesAsync();
        SqlStaffEntity Staff(string name, string role) => new()
        { Id = Guid.NewGuid(), Username = name + "@selcuk.edu.tr", Role = role,
            Faculty = ProgramRoles.ProgramFaculty, IsActive = true };
        var secretary = Staff("leave-week-secretary", ProgramRoles.Secretary);
        var manager = Staff("leave-week-manager", ProgramRoles.UnitResponsible);
        var foreignManager = Staff("leave-week-foreign", ProgramRoles.UnitResponsible);
        var worker = Staff("leave-week-worker", ProgramRoles.ResponsibleStaff);
        accounts.Staff.AddRange(secretary, manager, foreignManager, worker);
        db.UnitStaffAssignments.AddRange(
            new ProgramUnitStaffAssignment { UnitId = unit.Id, StaffId = manager.Id,
                Role = ProgramRoles.UnitResponsible, Period = "2026-2027",
                From = new(2026, 12, 1), AssignedBy = secretary.Id },
            new ProgramUnitStaffAssignment { UnitId = foreignUnit.Id,
                StaffId = foreignManager.Id, Role = ProgramRoles.UnitResponsible,
                Period = "2026-2027", From = new(2026, 12, 1),
                AssignedBy = secretary.Id });
        var studentAccount = new SqlStudentEntity { Id = Guid.NewGuid(),
            StudentNo = own.Student.StudentNo, TcNo = own.Student.TcNo,
            StudentEmail = own.Student.Email, Faculty = own.Student.Faculty };
        var httpAccount = new SqlStudentEntity { Id = Guid.NewGuid(),
            StudentNo = httpParticipation.Student.StudentNo,
            TcNo = httpParticipation.Student.TcNo,
            StudentEmail = httpParticipation.Student.Email,
            Faculty = httpParticipation.Student.Faculty };
        accounts.Students.AddRange(studentAccount, httpAccount);
        accounts.AccountLinks.AddRange(
            new StudentAccountLink { AccountId = studentAccount.Id,
                ProgramStudentId = own.StudentId, MemberId = Guid.NewGuid() },
            new StudentAccountLink { AccountId = httpAccount.Id,
                ProgramStudentId = httpParticipation.StudentId, MemberId = Guid.NewGuid() });
        await db.SaveChangesAsync();
        await accounts.SaveChangesAsync();

        async Task<ProgramAccess> StaffAccess(Guid id)
        {
            var session = new MemorySession();
            session.SetString(LoginController.AdminSessionKey, "true");
            session.SetString("StaffId", id.ToString());
            var access = new ProgramAccess(accounts, db, clock);
            Check(await access.Load(session), "Sentetik personel oturumu açıldı");
            return access;
        }
        var managerAccess = await StaffAccess(manager.Id);
        var foreignAccess = await StaffAccess(foreignManager.Id);
        var workerAccess = await StaffAccess(worker.Id);
        var secretaryAccess = await StaffAccess(secretary.Id);
        async Task<WeeklyLeaveCorrectionFailure?> Failure(ProgramAccess actor,
            Guid participationId, string note,
            IReadOnlyCollection<WeeklyLeavePlanVersion>? versions)
        {
            try
            {
                await new ProgramWeeklyLeaveCorrectionService(db, accounts, actor, clock)
                    .ResolveAsync(participationId, dates[0], note, versions, "test");
                return null;
            }
            catch (WeeklyLeaveCorrectionFailure error) { return error; }
        }
        var versions = new[] { new WeeklyLeavePlanVersion(plan.Id, plan.Version) };
        Check(await Failure(workerAccess, own.Id, "Yetkisiz düzeltme girişimi", versions)
            is { StatusCode: 403 }, "Sorumlu personel haftalık düzeltme yapamaz");
        Check(await Failure(managerAccess, own.Id, "Kısa", versions)
            is { StatusCode: 400 }, "Gerekçe en az on karakterdir");
        Check(await Failure(foreignAccess, own.Id, "Yabancı birim düzenlemesi", versions)
            is { StatusCode: 403 }, "Başka fiilî birimin sorumlusu yetkili değildir");
        Check(await Failure(managerAccess, own.Id, "Eski sürümle düzeltme",
                [new WeeklyLeavePlanVersion(plan.Id, 0)])
            is { StatusCode: 412 }, "Eski plan sürümü değişiklik yapamaz");
        var evidence = new ProgramAttendance { PlannedDayId = plan.Days[1].Id,
            State = "Open", Hours = 0m, At = clock.GetUtcNow() };
        db.Attendance.Add(evidence);
        await db.SaveChangesAsync();
        Check(await Failure(managerAccess, own.Id, "Kanıtlı tarih düzeltilmez", versions)
            is { StatusCode: 409 } && await db.LeaveMovements.CountAsync() == 0,
            "Devam kanıtı olan çıkarılacak tarih korunur");
        db.Attendance.Remove(evidence);
        await db.SaveChangesAsync();
        var closed = new ProgramMonthlyClose { Faculty = ProgramRoles.ProgramFaculty,
            Year = 2026, Month = 12, Version = 1, SourceSha256 = new string('A', 64),
            Reason = "Kilit testi", LockedBy = secretary.Id,
            LockedAt = clock.GetUtcNow(), State = "Locked" };
        db.MonthlyCloses.Add(closed);
        await db.SaveChangesAsync();
        Check(await Failure(managerAccess, own.Id, "Kilitli ay düzeltilmez", versions)
            is { StatusCode: 409 } && plan.Days.Count == 3,
            "Kapanmış ayın planı değişmez");
        db.MonthlyCloses.Remove(closed);
        await db.SaveChangesAsync();
        var result = await new ProgramWeeklyLeaveCorrectionService(
            db, accounts, managerAccess, clock).ResolveAsync(own.Id, dates[0],
                "Fiilî birimde izin düzenlemesi", versions, "test");
        Check(result.RemovedDates.SequenceEqual(dates.Skip(1)) &&
            result.RefundedDays == 2m && result.PreviousBalance == 7m &&
            result.NewBalance == 9m && result.ProgramDatesBefore == 0 &&
            result.ProgramDatesAfter == 0,
            "İki tarih kalkar, izin bakiyesi iki gün artar; 140 sınırı çift sayılmaz");
        Check(plan.Days.Single().Date == dates[0] && plan.Version == 2 &&
            await db.LeaveMovements.CountAsync(m => m.ParticipationId == own.Id &&
                m.Kind == "Refund" && m.Delta == 1m) == 2 &&
            await db.Leaves.CountAsync(l => l.ParticipationId == own.Id &&
                l.State == "İade edildi") == 2,
            "Tek gün ve iki bağlı iade hareketi atomik kaydedilir");
        Check(await db.PlanRevisions.AnyAsync(r => r.PlanId == plan.Id &&
                r.Version == 1 && r.Action == "LegacyBaseline") &&
            await db.PlanRevisions.AnyAsync(r => r.PlanId == plan.Id &&
                r.Version == 2 && r.Action == "LeaveWeekCorrection") &&
            await db.Messages.AnyAsync(m => m.RecipientId == studentAccount.Id &&
                m.ParticipationId == own.Id) &&
            await db.Audits.AnyAsync(a => a.Record == own.Id.ToString() &&
                a.Action == "Üç izinli gün düzeltmesi"),
            "Plan sürümleri, öğrenci bildirimi ve denetim izi tutulur");
        Check(await Failure(managerAccess, own.Id, "Tekrarlı düzeltme reddedilir",
                [new WeeklyLeavePlanVersion(plan.Id, 2)])
            is { StatusCode: 409 } &&
            await db.LeaveMovements.CountAsync(m => m.ParticipationId == own.Id) == 2,
            "İkinci işlem izinleri tekrar iade etmez");
        var httpAssignment = await db.StudentUnitAssignments.SingleAsync(a =>
            a.ParticipationId == httpParticipation.Id);
        httpAssignment.Kind = "Initial";
        await db.SaveChangesAsync();
        Check(await Failure(managerAccess, httpParticipation.Id,
                "İlk atama fiilî birim sayılmaz",
                [new WeeklyLeavePlanVersion(httpPlan.Id, 1)])
            is { StatusCode: 403 },
            "İlk birim ataması fiilî sorumlu yetkisi vermez");
        httpAssignment.Kind = "Actual";
        await db.SaveChangesAsync();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramWeeklyLeaveCorrectionApiController).Assembly);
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
        app.MapGet("/_test/manager", (HttpContext context) =>
        {
            context.Session.SetString(LoginController.AdminSessionKey, "true");
            context.Session.SetString("StaffId", manager.Id.ToString());
            return Results.Ok();
        });
        app.MapGet("/_test/foreign", (HttpContext context) =>
        {
            context.Session.Clear();
            context.Session.SetString(LoginController.AdminSessionKey, "true");
            context.Session.SetString("StaffId", foreignManager.Id.ToString());
            return Results.Ok();
        });
        app.MapGet("/_test/csrf", (HttpContext context, [FromServices] IAntiforgery anti) =>
            anti.GetAndStoreTokens(context).RequestToken!);
        app.MapControllers();
        await app.StartAsync();
        using var client = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = new Uri(app.Urls.Single()) };
        var path = $"/api/v1/katilimlar/{httpParticipation.Id}/haftalik-izin-duzeltmeleri";
        var input = new WeeklyLeaveCorrectionInput(dates[0],
            "Telefon üzerinden fiilî birim düzeltmesi",
            [new WeeklyLeavePlanVersion(httpPlan.Id, 1)]);
        var anonymousToken = await client.GetStringAsync("/_test/csrf");
        using var anonymousMessage = new HttpRequestMessage(HttpMethod.Post, path)
        { Content = JsonContent.Create(input) };
        anonymousMessage.Headers.TryAddWithoutValidation("RequestVerificationToken", anonymousToken);
        Check((await client.SendAsync(anonymousMessage)).StatusCode == HttpStatusCode.Unauthorized,
            "Anonim HTTP haftalık düzeltme erişimi kapalıdır");
        await client.GetAsync("/_test/manager");
        Check((await client.PostAsJsonAsync(path, input)).StatusCode == HttpStatusCode.BadRequest &&
            await db.LeaveMovements.CountAsync(m => m.ParticipationId == httpParticipation.Id) == 0,
            "CSRF'siz HTTP POST iade yapmaz");
        var token = await client.GetStringAsync("/_test/csrf");
        async Task<HttpResponseMessage> Post(WeeklyLeaveCorrectionInput body)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, path)
            { Content = JsonContent.Create(body) };
            message.Headers.TryAddWithoutValidation("RequestVerificationToken", token);
            return await client.SendAsync(message);
        }
        Check((await Post(input with { PlanSurumleri = [] })).StatusCode ==
            (HttpStatusCode)428, "HTTP yazma plan sürümü ister");
        var stale = await Post(input with { PlanSurumleri =
            [new WeeklyLeavePlanVersion(httpPlan.Id, 0)] });
        Check(stale.StatusCode == HttpStatusCode.PreconditionFailed &&
            stale.Content.Headers.ContentType?.MediaType == "application/problem+json",
            "Eski sürüm HTTP 412 problem yanıtı verir");
        var created = await Post(input);
        var bodyText = await created.Content.ReadAsStringAsync();
        Check(created.StatusCode == HttpStatusCode.Created &&
            bodyText.Contains("\"iadeEdilenIzinGunu\":2") &&
            await db.LeaveMovements.CountAsync(m =>
                m.ParticipationId == httpParticipation.Id) == 2,
            "Yetkili HTTP POST iki günü ve kota hareketini kaydeder");
        Check((await Post(input)).StatusCode is HttpStatusCode.PreconditionFailed
                or HttpStatusCode.Conflict &&
            await db.LeaveMovements.CountAsync(m =>
                m.ParticipationId == httpParticipation.Id) == 2,
            "Tekrarlı HTTP POST ikinci iade oluşturmaz");
        await client.GetAsync("/_test/foreign");
        Check((await Post(input)).StatusCode == HttpStatusCode.Forbidden,
            "Başka birimin sorumlusu HTTP üzerinden yabancı katılımı değiştiremez");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} weekly leave correction checks passed.");
    }

    private sealed class FrozenClock(DateTimeOffset now) : TimeProvider
    { public override DateTimeOffset GetUtcNow() => now; }
}
