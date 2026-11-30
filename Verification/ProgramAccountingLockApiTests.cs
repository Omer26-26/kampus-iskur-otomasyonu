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
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

internal static class ProgramAccountingLockApiTests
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
        await using var accounts = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(ac).Options);
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync(
            "CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 22, 12, 0, 0,
            TimeSpan.FromHours(3)));
        SqlStaffEntity Staff(string name, string role) => new()
        { Id = Guid.NewGuid(), Username = name + "@example.invalid", FullName = name,
            Faculty = ProgramRoles.ProgramFaculty, Role = role, IsActive = true };
        var secretary = Staff("Puantaj sekreteri", ProgramRoles.Secretary);
        var unitResponsible = Staff("Birim sorumlusu", ProgramRoles.UnitResponsible);
        accounts.Staff.AddRange(secretary, unitResponsible);
        await accounts.SaveChangesAsync();

        var student = new ProgramStudent
        {
            Name = "Sentetik öğrenci", StudentNo = "000000901", TcNo = "10000000901",
            Email = "accounting-api@example.invalid", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Sentetik bölüm", Iban = "TR38999991TESTACCOUNT00001",
            IbanOwnerName = "Sentetik öğrenci", IbanVerificationStatus = "Verified",
            IbanVerificationSource = "Sentetik banka teyidi", IbanVerifiedBy = secretary.Id,
            IbanVerifiedAt = clock.GetUtcNow()
        };
        var participation = new Participation { Student = student, Start = new(2026, 1, 1) };
        var unit = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Sentetik atölye", Active = true };
        var day = new PlannedDay { Date = new(2026, 10, 5), Hours = 7.5m };
        var plan = new MonthlyPlan { Participation = participation, Year = 2026,
            Month = 10, State = "Onaylandı", Days = [day] };
        db.Participations.Add(participation);
        db.Units.Add(unit);
        db.Plans.Add(plan);
        db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment
        { Participation = participation, Unit = unit, Kind = "Actual",
            From = new(2026, 10, 1), AssignedBy = secretary.Id });
        db.UnitStaffAssignments.Add(new ProgramUnitStaffAssignment
        { Unit = unit, StaffId = unitResponsible.Id, Role = ProgramRoles.UnitResponsible,
            Period = "2026-2027", From = new(2026, 10, 1), AssignedBy = secretary.Id });
        await db.SaveChangesAsync();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramAccountingLockApiController).Assembly);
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
        app.MapGet("/_test/secretary", (HttpContext context) =>
        {
            context.Session.Clear();
            context.Session.SetString(LoginController.AdminSessionKey, "true");
            context.Session.SetString("StaffId", secretary.Id.ToString());
            return Results.Ok();
        });
        app.MapGet("/_test/unit", (HttpContext context) =>
        {
            context.Session.Clear();
            context.Session.SetString(LoginController.AdminSessionKey, "true");
            context.Session.SetString("StaffId", unitResponsible.Id.ToString());
            return Results.Ok();
        });
        app.MapGet("/_test/csrf", (HttpContext context, [FromServices] IAntiforgery anti) =>
            anti.GetAndStoreTokens(context).RequestToken!);
        app.MapControllers();
        await app.StartAsync();
        using var client = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = new Uri(app.Urls.Single()) };
        const string path = "/api/v1/puantaj-surumleri";
        var input = new AccountingCloseCreateInput(2026, 10,
            "Sentetik aylık puantaj denetimi tamamlandı");
        var anonymousToken = await client.GetStringAsync("/_test/csrf");
        async Task<HttpResponseMessage> Post(string token, AccountingCloseCreateInput body)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, path)
            { Content = JsonContent.Create(body) };
            message.Headers.TryAddWithoutValidation("RequestVerificationToken", token);
            return await client.SendAsync(message);
        }
        Check((await Post(anonymousToken, input)).StatusCode == HttpStatusCode.Unauthorized,
            "Anonim puantaj kilidi açılamaz");
        await client.GetAsync("/_test/unit");
        var unitToken = await client.GetStringAsync("/_test/csrf");
        Check((await Post(unitToken, input)).StatusCode == HttpStatusCode.Forbidden,
            "Birim sorumlusu puantaj kilitleyemez");
        await client.GetAsync("/_test/secretary");
        Check((await client.PostAsJsonAsync(path, input)).StatusCode == HttpStatusCode.BadRequest &&
            await db.MonthlyCloses.CountAsync() == 0,
            "CSRF olmadan puantaj kilidi açılmaz");
        var token = await client.GetStringAsync("/_test/csrf");
        Check((await Post(token, input with { Gerekce = "Kısa" })).StatusCode ==
            HttpStatusCode.BadRequest, "Kısa gerekçe reddedilir");
        var missing = await Post(token, input);
        Check(missing.StatusCode == HttpStatusCode.Conflict &&
            missing.Content.Headers.ContentType?.MediaType == "application/problem+json" &&
            (await missing.Content.ReadAsStringAsync()).Contains("Ayda en az bir") &&
            await db.MonthlyCloses.CountAsync() == 0,
            "Doğrulanmış aylık etkinlik yoksa 409 ve kontrol gerekçesi döner");

        var attendance = new ProgramAttendance { PlannedDayId = day.Id,
            State = "Corrected", Hours = 7m, CorrectedBy = unitResponsible.Id,
            Reason = "Sentetik günlük yoklama doğrulaması" };
        db.Attendance.Add(attendance);
        await db.SaveChangesAsync();
        var created = await Post(token, input);
        var createdBody = await created.Content.ReadAsStringAsync();
        Check(created.StatusCode == HttpStatusCode.Created &&
            created.Headers.Location?.ToString().StartsWith(path + "/") == true &&
            createdBody.Contains("\"surumNo\":1"),
            "Sekreter kilitli ilk puantajı 201 ve okunabilir konumla oluşturur");
        var location = created.Headers.Location!;
        var read = await client.GetAsync(location);
        Check(read.StatusCode == HttpStatusCode.OK &&
            (await read.Content.ReadAsStringAsync()).Contains("\"surumNo\":1"),
            "201 konumu salt okunur sürüm kaynağıdır");
        Check(await db.MonthlyCloseRows.CountAsync() == 1 &&
            await db.Audits.AnyAsync(a => a.Action == "Aylık puantaj kilidi") &&
            (await db.MonthlyCloses.Include(c => c.Rows).SingleAsync()).Rows.Single()
                .VerifiedWorkMinutes == 420,
            "Kilit atomik satır ve denetim izi oluşturur");
        Check((await Post(token, input)).StatusCode == HttpStatusCode.Conflict &&
            await db.MonthlyCloses.CountAsync() == 1,
            "Aynı kaynak ikinci sürüm oluşturmaz");
        attendance.Hours = 5m;
        attendance.Reason = "Gerekçeli sentetik saat düzeltmesi";
        await db.SaveChangesAsync();
        var revised = await Post(token, input);
        Check(revised.StatusCode == HttpStatusCode.Created &&
            (await revised.Content.ReadAsStringAsync()).Contains("\"surumNo\":2") &&
            await db.MonthlyCloses.CountAsync() == 2,
            "Değişen kaynak ikinci kilitli sürümü açar");
        var versions = await db.MonthlyCloses.Include(c => c.Rows)
            .OrderBy(c => c.Version).ToArrayAsync();
        Check(versions[1].PreviousVersionId == versions[0].Id &&
            versions[0].Rows.Single().VerifiedWorkMinutes == 420 &&
            versions[1].Rows.Single().VerifiedWorkMinutes == 300,
            "İkinci sürüm ilk kilitli snapshotı değiştirmez");
        var listing = await client.GetAsync(path + "?yil=2026&ay=10");
        Check(listing.StatusCode == HttpStatusCode.OK &&
            (await listing.Content.ReadAsStringAsync()).Contains("\"surumNo\":2"),
            "Mevcut sürüm listesi REST ile açılan sürümü de gösterir");
        await client.GetAsync("/_test/unit");
        Check((await client.GetAsync(location)).StatusCode == HttpStatusCode.Forbidden,
            "Birim sorumlusu kilitli sürüm metaverisini okuyamaz");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} accounting lock API checks passed.");
    }

    private sealed class FrozenClock(DateTimeOffset now) : TimeProvider
    { public override DateTimeOffset GetUtcNow() => now; }
}
