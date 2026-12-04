using System.Net;
using System.Text.Json;
using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

internal static class ProgramCalendarReadTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("FAIL " + name);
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

        var student = new ProgramStudent
        {
            Name = "Sentetik takvim öğrencisi", StudentNo = "233301991", TcNo = "10000009991",
            Iban = "TR000000000000000000000000", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Sentetik Bölüm", Email = "calendar-api@example.invalid"
        };
        var peer = new ProgramStudent
        {
            Name = "Başka öğrenci", StudentNo = "233301992", TcNo = "10000009992",
            Faculty = ProgramRoles.ProgramFaculty, Department = "Sentetik Bölüm",
            Email = "calendar-peer@example.invalid"
        };
        var own = new Participation { Student = student, Start = new(2026, 12, 3),
            PlannedEnd = new(2027, 3, 31) };
        var other = new Participation { Student = peer, Start = own.Start };
        db.Participations.AddRange(own, other);
        var course = new ProgramCourse
        {
            Faculty = ProgramRoles.ProgramFaculty, Term = "2026-2027", Code = "SYN101",
            Name = "Sentetik Ders", StartsOn = new(2026, 12, 1), EndsOn = new(2027, 2, 28)
        };
        var section = new ProgramCourseSection { Course = course, Code = "A", EducationCode = "11" };
        db.CourseDeclarations.Add(new ProgramCourseDeclaration
        { Participation = own, Course = course, Section = section });
        db.AcademicEvents.AddRange(
            new AcademicEvent { Participation = own, Date = new(2026, 12, 7), Kind = "Class",
                Title = "Sabah dersi", StartTime = new(8, 0), EndTime = new(12, 0) },
            new AcademicEvent { Participation = own, Date = new(2026, 12, 7), Kind = "Class",
                Title = "Öğleden sonra dersi", StartTime = new(13, 0), EndTime = new(20, 0) },
            new AcademicEvent { Participation = own, Date = new(2026, 12, 8), Kind = "Class",
                Title = "Öğleden sonra laboratuvar", StartTime = new(13, 0), EndTime = new(20, 0) },
            new AcademicEvent { Participation = own, Date = new(2026, 12, 9), Kind = "Class",
                Title = "İkinci öğretim dersi", StartTime = new(18, 0), EndTime = new(20, 0) },
            new AcademicEvent { Participation = own, Date = new(2026, 12, 10), Kind = "Exam",
                Title = "Ara sınav", StartTime = new(10, 0), EndTime = new(11, 0) });
        db.Holidays.Add(new ProgramHoliday { Date = new(2026, 12, 11), Name = "Sentetik tatil" });
        var approved = new MonthlyPlan { Participation = own, Year = 2026, Month = 12,
            State = "Onaylandı", Days =
            [
                new PlannedDay { Date = new(2026, 12, 15), Slot = "Tam", Hours = 7.5m,
                    StartTime = new(9, 0), EndTime = new(17, 0) },
                new PlannedDay { Date = new(2026, 12, 16), Slot = "Öğleden önce", Hours = 3.75m,
                    StartTime = new(8, 0), EndTime = new(11, 45) }
            ] };
        db.Plans.Add(approved);
        db.Leaves.Add(new ProgramLeave { Participation = own, Start = new(2026, 12, 16),
            End = new(2026, 12, 16), State = "Onaylandı", Type = "İzin", Days = 1 });
        var training = new ProgramTraining { Faculty = ProgramRoles.ProgramFaculty,
            Date = new(2026, 12, 17), Title = "Ortak eğitim" };
        db.Trainings.AddRange(training, new ProgramTraining
        { Faculty = ProgramRoles.ProgramFaculty, Date = new(2026, 12, 2),
            Title = "Katılım öncesi eğitim" });
        db.TrainingAttendance.Add(new TrainingAttendance { Participation = own, Training = training,
            VerifiedBy = Guid.NewGuid() });
        await db.SaveChangesAsync();

        var account = new SqlStudentEntity { Id = Guid.NewGuid(), StudentNo = student.StudentNo,
            TcNo = student.TcNo, StudentEmail = student.Email, Faculty = student.Faculty };
        var secretary = new SqlStaffEntity { Id = Guid.NewGuid(),
            Username = "calendar-secretary@selcuk.edu.tr", Role = ProgramRoles.Secretary,
            Faculty = ProgramRoles.ProgramFaculty, IsActive = true };
        var manager = new SqlStaffEntity { Id = Guid.NewGuid(),
            Username = "calendar-manager@selcuk.edu.tr", Role = ProgramRoles.UnitResponsible,
            Faculty = ProgramRoles.ProgramFaculty, IsActive = true };
        accounts.Students.Add(account);
        accounts.Staff.AddRange(secretary, manager);
        accounts.AccountLinks.Add(new StudentAccountLink { AccountId = account.Id,
            ProgramStudentId = student.Id, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();
        var unit = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Sentetik birim", Code = "CAL-API" };
        db.Units.Add(unit);
        db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment
        { ParticipationId = own.Id, UnitId = unit.Id, Kind = "Actual",
            From = new(2026, 12, 15), AssignedBy = secretary.Id });
        db.UnitStaffAssignments.Add(new ProgramUnitStaffAssignment
        { UnitId = unit.Id, StaffId = manager.Id, Role = ProgramRoles.UnitResponsible,
            Period = "2026-2027", From = new(2026, 12, 15), AssignedBy = secretary.Id });
        await db.SaveChangesAsync();

        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 23, 10, 0, 0,
            TimeSpan.FromHours(3)));
        var studentSession = new MemorySession();
        studentSession.SetString(IskurController.StudentIdKey, account.Id.ToString());
        var studentAccess = new ProgramAccess(accounts, db, clock);
        Check(await studentAccess.Load(studentSession), "Öğrenci oturumu açıldı");
        var studentApi = new ProgramCalendarReadController(db, studentAccess, clock)
        { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = studentSession } } };
        var ownResponse = (await studentApi.Month(own.Id, 2026, 12) as OkObjectResult)?.Value
            as ProgramApiCalendarMonth;
        Check(ownResponse?.Gunler.Count == 31, "Öğrenci ayın tüm günlerini görür");
        var days = ownResponse!.Gunler.ToDictionary(d => d.Tarih.Day);
        Check(days[2].Egitimler.Count == 0,
            "Katılım başlamadan önceki fakülte eğitimi öğrenci takvimine sızmaz");
        Check(days[7].Dersler.Count == 2 && !days[7].Secilebilir &&
              days[7].NedenKodu == "DERS_SAATI_CAKISMASI",
            "İki dilimi dersli gün plan seçimine kapanır");
        Check(days[8].Secilebilir &&
              days[8].SecilebilirDilimler.Select(s => s.Dilim)
                  .SequenceEqual(["Öğleden önce"]) &&
              days[8].SecilebilirDilimler[0].AciklamaGerekli,
            "Saatli öğleden sonra dersi tam günü engeller; yalnız boş sabah seçilir");
        Check(days[9].Dersler.Single().Baslik == "İkinci öğretim dersi" &&
              days[9].SecilebilirDilimler.Any(s => s.Dilim == "Tam"),
            "Akşam dersi gerçek saatleriyle görünür ve gündüz çalışma seçilebilir");
        Check(days[10].Sinavlar.Single().Baslik == "Ara sınav" &&
              !days[10].Secilebilir && days[10].NedenKodu == "SINAV",
            "Sınav tarihi çalışma seçimine kapalıdır");
        Check(!days[11].Secilebilir && days[11].ResmiTatil == "Sentetik tatil",
            "Resmî tatil metin ve kodla görünür");
        Check(days[15].PlanGunu?.PlanGunuKimligi == approved.Days.Single(d => d.Date.Day == 15).Id &&
              days[15].PlanGunu?.Baslangic == new TimeOnly(9, 0),
            "Onaylı plan günü kimliği ve gerçek saatleriyle görünür");
        Check(days[16].Izin?.Tur == "İzin" && !days[16].Secilebilir,
            "İzinli plan günü geçmişi korunur, değişime kapanır");
        Check(days[17].Egitimler.Single().KatilimDogrulandi &&
              days[17].DurumKodu == "EGITIM",
            "Doğrulanmış ortak eğitim gün kartında görünür");
        Check(await studentApi.Month(other.Id, 2026, 12) is NotFoundResult,
            "Öğrenci başka katılımcının takvimini göremez");
        var json = JsonSerializer.Serialize(ownResponse);
        Check(!json.Contains(student.TcNo, StringComparison.Ordinal) &&
              !json.Contains(student.Iban, StringComparison.Ordinal) &&
              !json.Contains("TcNo", StringComparison.OrdinalIgnoreCase) &&
              !json.Contains("Iban", StringComparison.OrdinalIgnoreCase),
            "Takvim sözleşmesi T.C. ve IBAN taşımaz");

        var decemberFourth = new FrozenClock(new DateTimeOffset(2026, 12, 4, 10, 0, 0,
            TimeSpan.FromHours(3)));
        var startedMonthApi = new ProgramCalendarReadController(db, studentAccess, decemberFourth)
        { ControllerContext = studentApi.ControllerContext };
        var startedMonth = (await startedMonthApi.Month(own.Id, 2026, 12) as OkObjectResult)?.Value
            as ProgramApiCalendarMonth;
        Check(startedMonth is not null && startedMonth.Gunler.All(d => !d.Secilebilir &&
              d.SecilebilirDilimler.Count == 0) &&
              startedMonth.Gunler.Single(d => d.Tarih.Day == 9).NedenKodu == "PLAN_DONEMI_KAPALI" &&
              startedMonth.Gunler.Single(d => d.Tarih.Day == 15).PlanGunu?.PlanGunuKimligi ==
                  approved.Days.Single(d => d.Date.Day == 15).Id,
            "4 Aralıkta ayın kalan günleri de seçime kapanır ve onaylı plan okunur");

        student.Active = false;
        await db.SaveChangesAsync();
        var passive = (await studentApi.Month(own.Id, 2026, 12) as OkObjectResult)?.Value
            as ProgramApiCalendarMonth;
        Check(passive is { OgrenciAktif: false } && passive.Gunler.All(d => !d.Secilebilir) &&
              passive.Gunler.Single(d => d.Tarih.Day == 15).PlanGunu is not null,
            "Pasif öğrenci geçmiş takvimini okur ama plan seçemez");
        var laterClock = new FrozenClock(new DateTimeOffset(2027, 1, 3, 10, 0, 0,
            TimeSpan.FromHours(3)));
        var formerAccess = new ProgramAccess(accounts, db, laterClock);
        Check(await formerAccess.Load(studentSession), "Pasif öğrencinin oturumu geçmiş okuma için yüklendi");
        var formerApi = new ProgramCalendarReadController(db, formerAccess, laterClock)
        { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = studentSession } } };
        var former = (await formerApi.Month(own.Id, 2026, 12) as OkObjectResult)?.Value
            as ProgramApiCalendarMonth;
        Check(former?.Gunler.Single(d => d.Tarih.Day == 17).Egitimler.Single()
                  .KatilimDogrulandi == true &&
              former.Gunler.Single(d => d.Tarih.Day == 2).Egitimler.Count == 0 &&
              former.Gunler.All(d => !d.Secilebilir),
            "Pasif öğrenci geçmişte uygun ve doğrulanmış eğitimi okur; katılım dışını görmez");

        var managerSession = new MemorySession();
        managerSession.SetString(LoginController.AdminSessionKey, "true");
        managerSession.SetString("StaffId", manager.Id.ToString());
        var managerAccess = new ProgramAccess(accounts, db, clock);
        Check(await managerAccess.Load(managerSession), "Birim sorumlusu oturumu açıldı");
        var managerApi = new ProgramCalendarReadController(db, managerAccess, clock)
        { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = managerSession } } };
        var scoped = (await managerApi.Month(own.Id, 2026, 12) as OkObjectResult)?.Value
            as ProgramApiCalendarMonth;
        Check(scoped?.Gunler.Count == 17 && scoped.Gunler.All(d => d.Tarih.Day >= 15 &&
              !d.Secilebilir) && scoped.Gunler.All(d => d.Dersler.Count == 0),
            "Personel yalnız tarihli atama kapsamındaki günleri salt okunur görür");
        Check(await managerApi.Month(other.Id, 2026, 12) is NotFoundResult,
            "Yetkisiz birimin katılımcısı gizlenir");

        var secretarySession = new MemorySession();
        secretarySession.SetString(LoginController.AdminSessionKey, "true");
        secretarySession.SetString("StaffId", secretary.Id.ToString());
        var secretaryAccess = new ProgramAccess(accounts, db, clock);
        Check(await secretaryAccess.Load(secretarySession), "Sekreter oturumu açıldı");
        var secretaryApi = new ProgramCalendarReadController(db, secretaryAccess, clock)
        { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = secretarySession } } };
        Check((await secretaryApi.Month(own.Id, 2026, 12) as OkObjectResult)?.Value is
                ProgramApiCalendarMonth { Gunler.Count: 31 },
            "Sekreter program kapsamındaki ayı okur");
        Check(await secretaryApi.Month(own.Id, 2026, 13) is BadRequestObjectResult,
            "Geçersiz ay 400 döner");

        Check(ProgramRules.ValidatePlanMonthAccess(2026, 12, new ProgramPolicy(),
                  clock.GetUtcNow(), false) is null &&
              ProgramRules.ValidatePlanMonthAccess(2027, 2, new ProgramPolicy(),
                  clock.GetUtcNow(), false) == "Bu dönem için plan oluşturma henüz açılmadı.",
            "Ayrıştırılan aylık erişim kuralı mevcut plan penceresini korur");
        var istanbulMidnight = new DateTimeOffset(2026, 11, 30, 21, 0, 0, TimeSpan.Zero);
        var defaultPolicy = new ProgramPolicy();
        Check(ProgramRules.ValidatePlanMonthAccess(2026, 12, defaultPolicy,
                  istanbulMidnight.AddTicks(-1), manager: false) is null &&
              ProgramRules.ValidatePlanMonthAccess(2026, 12, defaultPolicy,
                  istanbulMidnight, manager: false) is not null &&
              ProgramRules.ValidatePlanMonthAccess(2026, 11, defaultPolicy,
                  decemberFourth.GetUtcNow(), manager: false) is not null &&
              ProgramRules.ValidatePlanMonthAccess(2027, 1, defaultPolicy,
                  decemberFourth.GetUtcNow(), manager: false) is null,
            "Türkiye saatiyle ay başlangıcı son andır; yıl geçişinde gelecek ay seçilebilir");

        // Route/filter check through the real ASP.NET Core pipeline.
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options => options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramCalendarReadController).Assembly);
        builder.Services.AddSingleton(db);
        builder.Services.AddSingleton(accounts);
        builder.Services.AddSingleton<TimeProvider>(clock);
        builder.Services.AddScoped<ProgramAccess>();
        builder.Services.AddDistributedMemoryCache();
        builder.Services.AddSession();
        await using var app = builder.Build();
        app.UseRouting();
        app.UseSession();
        app.MapGet("/_test/calendar-login", (HttpContext context) =>
        {
            context.Session.SetString(IskurController.StudentIdKey, account.Id.ToString());
            return Results.Ok();
        });
        app.MapControllers();
        await app.StartAsync();
        using var client = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = new Uri(app.Urls.Single()) };
        var path = $"/api/v1/katilimlar/{own.Id}/takvim?yil=2026&ay=12";
        Check((await client.GetAsync(path)).StatusCode == HttpStatusCode.Unauthorized,
            "HTTP anonim takvim isteği 401 döner");
        Check((await client.GetAsync("/_test/calendar-login")).IsSuccessStatusCode,
            "HTTP öğrenci oturumu açıldı");
        var httpOwn = await client.GetAsync(path);
        Check(httpOwn.StatusCode == HttpStatusCode.OK &&
              httpOwn.Headers.CacheControl?.NoStore == true,
            "HTTP takvim kendi katılımını önbelleksiz döner");
        using (var payload = JsonDocument.Parse(await httpOwn.Content.ReadAsStringAsync()))
            Check(payload.RootElement.GetProperty("gunler").GetArrayLength() == 31 &&
                  payload.RootElement.GetProperty("gunler")[14]
                      .GetProperty("planGunu").GetProperty("planGunuKimligi").GetGuid() != Guid.Empty,
                "HTTP JSON gün ve plan günü kimliği içerir");
        Check((await client.GetAsync(
                $"/api/v1/katilimlar/{other.Id}/takvim?yil=2026&ay=12")).StatusCode ==
              HttpStatusCode.NotFound,
            "HTTP öğrenci başka katılımı okuyamaz");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} calendar read API checks passed.");
    }

    private sealed class FrozenClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
