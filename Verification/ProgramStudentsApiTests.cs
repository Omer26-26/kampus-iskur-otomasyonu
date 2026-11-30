using System.Net;
using System.Net.Http.Json;
using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

internal static class ProgramStudentsApiTests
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
        var sql = Environment.GetEnvironmentVariable("ISKUR_STUDENTS_SQL");
        var options = new DbContextOptionsBuilder<ProgramDbContext>();
        if (string.IsNullOrWhiteSpace(sql))
        {
            await programConnection.OpenAsync();
            options.UseSqlite(programConnection);
        }
        else
        {
            if (!new SqlConnectionStringBuilder(sql).InitialCatalog.StartsWith(
                    "IskurVerification_", StringComparison.Ordinal))
                throw new InvalidOperationException(
                    "SQL odak testi yalnız IskurVerification_ sentetik veritabanında çalışır.");
            options.UseSqlServer(sql);
        }
        await using var db = new ProgramDbContext(options.Options);
        if (string.IsNullOrWhiteSpace(sql)) await db.Database.EnsureCreatedAsync();
        await using var accountConnection = new SqliteConnection("Data Source=:memory:");
        await accountConnection.OpenAsync();
        await using var accounts = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(accountConnection).Options);
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync(
            "CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var technology = ProgramRoles.ProgramFaculty;
        var departmentA = new ProgramDepartment { Faculty = technology, Name = "Bilgisayar" };
        var departmentB = new ProgramDepartment { Faculty = technology, Name = "Elektrik" };
        db.Departments.AddRange(departmentA, departmentB);
        var upper = new ProgramWorkUnit { Faculty = technology, Name = "Merkez",
            Code = "STUDENT-UP" };
        var source = new ProgramWorkUnit { Faculty = technology, Name = "Eski masa",
            Code = "STUDENT-A", ParentUnit = upper };
        var target = new ProgramWorkUnit { Faculty = technology, Name = "Yeni masa",
            Code = "STUDENT-B", ParentUnit = upper };
        var otherUnit = new ProgramWorkUnit { Faculty = technology, Name = "Diğer birim",
            Code = "STUDENT-OTHER" };
        var foreignUnit = new ProgramWorkUnit { Faculty = "Fen Fakültesi",
            Name = "Yabancı birim", Code = "STUDENT-FOREIGN" };
        db.Units.AddRange(upper, source, target, otherUnit, foreignUnit);
        ProgramStudent Student(string no, ProgramDepartment? department,
            bool active = true, string? faculty = null) => new()
        {
            Name = "Öğrenci " + no, StudentNo = no,
            TcNo = "1000000" + no[^4..], Email = no + "@example.invalid",
            Phone = "05000000000", Iban = "TR123456789012345678901234",
            Faculty = faculty ?? technology, Department = department?.Name ?? "Fizik",
            DepartmentId = department?.Id, Active = active
        };
        var studentA = Student("202601101", departmentA);
        var studentB = Student("202601102", departmentB);
        var studentC = Student("202601103", departmentA, active: false);
        var studentD = Student("202601104", departmentA);
        var foreign = Student("202601105", null, faculty: "Fen Fakültesi");
        Participation Period(ProgramStudent student, DateOnly start, Guid? unitId) => new()
        {
            Student = student, Start = start, UnitId = unitId,
            Unit = unitId == source.Id ? source.Name : "Atanmadı"
        };
        var participationA = Period(studentA, new(2026, 10, 1), source.Id);
        var participationB = Period(studentB, new(2026, 10, 1), otherUnit.Id);
        var participationC = Period(studentC, new(2026, 10, 1), source.Id);
        var participationD = Period(studentD, new(2026, 11, 28), null);
        var foreignParticipation = Period(foreign, new(2026, 10, 1), foreignUnit.Id);
        db.Participations.AddRange(participationA, participationB, participationC,
            participationD, foreignParticipation);

        SqlStaffEntity Staff(string name, string role) => new()
        {
            Id = Guid.NewGuid(), Username = name + "@selcuk.edu.tr", FullName = name,
            Faculty = technology, Role = role, IsActive = true
        };
        var secretary = Staff("students-secretary", ProgramRoles.Secretary);
        var pastManager = Staff("students-past-manager", ProgramRoles.UnitResponsible);
        var currentManager = Staff("students-manager", ProgramRoles.UnitResponsible);
        var worker = Staff("students-worker", ProgramRoles.ResponsibleStaff);
        accounts.Staff.AddRange(secretary, pastManager, currentManager, worker);
        var studentAccount = new SqlStudentEntity
        {
            Id = Guid.NewGuid(), StudentNo = studentA.StudentNo, TcNo = studentA.TcNo,
            StudentEmail = studentA.Email, Faculty = technology
        };
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink
        {
            AccountId = studentAccount.Id, ProgramStudentId = studentA.Id,
            MemberId = Guid.NewGuid()
        });
        await accounts.SaveChangesAsync();

        db.StudentUnitAssignments.AddRange(
            Assignment(participationA.Id, source.Id, new(2026, 10, 1), new(2026, 11, 10)),
            Assignment(participationA.Id, target.Id, new(2026, 11, 11), null),
            Assignment(participationB.Id, otherUnit.Id, new(2026, 10, 1), null),
            Assignment(participationC.Id, source.Id, new(2026, 10, 1), null),
            Assignment(participationD.Id, source.Id, new(2026, 11, 28), null));
        ProgramStudentUnitAssignment Assignment(Guid participationId, Guid unitId,
            DateOnly from, DateOnly? until) => new()
        {
            ParticipationId = participationId, UnitId = unitId, Kind = "Actual",
            From = from, Until = until, AssignedBy = secretary.Id
        };
        db.UnitStaffAssignments.AddRange(
            StaffAssignment(pastManager.Id, upper.Id, ProgramRoles.UnitResponsible,
                new(2026, 10, 1), new(2026, 11, 10)),
            StaffAssignment(currentManager.Id, upper.Id, ProgramRoles.UnitResponsible,
                new(2026, 11, 11), null),
            StaffAssignment(worker.Id, target.Id, ProgramRoles.ResponsibleStaff,
                new(2026, 11, 11), null));
        ProgramUnitStaffAssignment StaffAssignment(Guid staffId, Guid unitId,
            string role, DateOnly from, DateOnly? until) => new()
        {
            StaffId = staffId, UnitId = unitId, Role = role, Period = "2026-2027",
            From = from, Until = until, AssignedBy = secretary.Id
        };
        await db.SaveChangesAsync();

        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 23, 10, 0, 0,
            TimeSpan.FromHours(3)));
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options =>
            options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramStudentsApiController).Assembly);
        builder.Services.AddSingleton(db);
        builder.Services.AddSingleton(accounts);
        builder.Services.AddSingleton<TimeProvider>(clock);
        builder.Services.AddScoped<ProgramAccess>();
        builder.Services.AddDistributedMemoryCache();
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
                context.Session.SetString("StaffId", kind switch
                {
                    "past" => pastManager.Id.ToString(),
                    "manager" => currentManager.Id.ToString(),
                    "worker" => worker.Id.ToString(),
                    _ => secretary.Id.ToString()
                });
            }
            return Results.Ok();
        });
        app.MapControllers();
        await app.StartAsync();
        using var client = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = new Uri(app.Urls.Single()) };
        Check((await client.GetAsync("/api/v1/ogrenciler")).StatusCode ==
            HttpStatusCode.Unauthorized, "Oturumsuz liste 401 döner");

        await client.GetAsync("/_test/login/secretary");
        var allResponse = await client.GetAsync("/api/v1/ogrenciler?yil=2026&ay=11");
        if (allResponse.StatusCode != HttpStatusCode.OK)
            throw new Exception("Student list HTTP " + (int)allResponse.StatusCode + ": " +
                await allResponse.Content.ReadAsStringAsync());
        var all = await allResponse.Content.ReadFromJsonAsync<ProgramStudentsPageResponse>();
        var raw = await allResponse.Content.ReadAsStringAsync();
        Check(allResponse.StatusCode == HttpStatusCode.OK && all?.ToplamKayit == 4 &&
            all.GorunumTarihi == new DateOnly(2026, 11, 23) &&
            all.Ogrenciler.All(s => s.OgrenciKimligi != foreign.Id) &&
            !raw.Contains(studentA.TcNo, StringComparison.Ordinal) &&
            !raw.Contains(studentA.Iban, StringComparison.Ordinal) &&
            !raw.Contains(studentA.Email, StringComparison.Ordinal),
            "Sekreter yalnız Teknoloji Fakültesini görür; kimlik/IBAN/iletişim sızmaz");
        var active = await client.GetFromJsonAsync<ProgramStudentsPageResponse>(
            "/api/v1/ogrenciler?durum=aktif");
        var passive = await client.GetFromJsonAsync<ProgramStudentsPageResponse>(
            "/api/v1/ogrenciler?durum=pasif");
        var future = await client.GetFromJsonAsync<ProgramStudentsPageResponse>(
            "/api/v1/ogrenciler?durum=gelecek");
        Check(active?.ToplamKayit == 2 && passive?.ToplamKayit == 1 &&
            future?.ToplamKayit == 1 && future.Ogrenciler.Single().OgrenciKimligi == studentD.Id,
            "Aktif, pasif ve gelecek durumları bugünkü ay kesitinde ayrılır");
        var department = await client.GetFromJsonAsync<ProgramStudentsPageResponse>(
            $"/api/v1/ogrenciler?bolumKimligi={departmentA.Id}");
        var unit = await client.GetFromJsonAsync<ProgramStudentsPageResponse>(
            $"/api/v1/ogrenciler?birimKimligi={target.Id}");
        Check(department?.ToplamKayit == 3 && unit?.ToplamKayit == 1 &&
            unit.Ogrenciler.Single().OgrenciKimligi == studentA.Id,
            "Bölüm ve tarihli fiilî birim filtreleri doğru çalışır");
        var pastUnit = await client.GetFromJsonAsync<ProgramStudentsPageResponse>(
            $"/api/v1/ogrenciler?yil=2026&ay=10&birimKimligi={source.Id}");
        Check(pastUnit?.GorunumTarihi == new DateOnly(2026, 10, 31) &&
            pastUnit.Ogrenciler.Any(s => s.OgrenciKimligi == studentA.Id) &&
            !pastUnit.Ogrenciler.Any(s => s.OgrenciKimligi == studentD.Id),
            "Geçmiş ay, ay sonundaki fiilî birimi kullanır");
        using var invalid = await client.GetAsync("/api/v1/ogrenciler?yil=2026");
        using var invalidUnit = await client.GetAsync(
            $"/api/v1/ogrenciler?birimKimligi={foreignUnit.Id}");
        Check(invalid.StatusCode == HttpStatusCode.BadRequest &&
            invalidUnit.StatusCode == HttpStatusCode.BadRequest &&
            (await client.GetAsync("/api/v1/ogrenciler?sayfa=0")).StatusCode ==
                HttpStatusCode.BadRequest,
            "Eksik ay, başka fakülte birimi ve geçersiz sayfa reddedilir");

        await client.GetAsync("/_test/login/past");
        var pastManagerList = await client.GetFromJsonAsync<ProgramStudentsPageResponse>(
            "/api/v1/ogrenciler?yil=2026&ay=10");
        var currentManagerDenied = await client.GetAsync(
            $"/api/v1/ogrenciler/{studentA.Id}?yil=2026&ay=11");
        Check(pastManagerList?.Ogrenciler.Any(s => s.OgrenciKimligi == studentA.Id) == true &&
            currentManagerDenied.StatusCode == HttpStatusCode.NotFound,
            "Eski birim sorumlusu yalnız atama tarihlerindeki öğrenciyi görür");
        await client.GetAsync("/_test/login/manager");
        var managerList = await client.GetFromJsonAsync<ProgramStudentsPageResponse>(
            "/api/v1/ogrenciler?yil=2026&ay=11");
        var managerPast = await client.GetAsync(
            $"/api/v1/ogrenciler/{studentA.Id}?yil=2026&ay=10");
        var otherDetail = await client.GetAsync($"/api/v1/ogrenciler/{studentB.Id}");
        Check(managerList?.Ogrenciler.Any(s => s.OgrenciKimligi == studentA.Id) == true &&
            !managerList.Ogrenciler.Any(s => s.OgrenciKimligi == studentB.Id) &&
            managerPast.StatusCode == HttpStatusCode.NotFound &&
            otherDetail.StatusCode == HttpStatusCode.NotFound,
            "Güncel sorumluya önceki dönem ve başka birim IDOR'u kapalıdır");
        await client.GetAsync("/_test/login/worker");
        var workerDetail = await client.GetFromJsonAsync<ProgramStudentResponse>(
            $"/api/v1/ogrenciler/{studentA.Id}");
        Check(workerDetail?.BirimKimligi == target.Id &&
            (await client.GetAsync($"/api/v1/ogrenciler/{studentB.Id}")).StatusCode ==
                HttpStatusCode.NotFound,
            "Sorumlu personel yalnız kendi tarihli birim öğrencisine erişir");
        await client.GetAsync("/_test/login/student");
        var own = await client.GetFromJsonAsync<ProgramStudentsPageResponse>(
            "/api/v1/ogrenciler");
        Check(own?.ToplamKayit == 1 && own.Ogrenciler.Single().OgrenciKimligi == studentA.Id &&
            (await client.GetAsync($"/api/v1/ogrenciler/{studentB.Id}")).StatusCode ==
                HttpStatusCode.NotFound,
            "Öğrenci yalnız kendi profilini görür");

        // Page size is fixed and the count is computed after all filters.
        db.Participations.AddRange(Enumerable.Range(0, 56).Select(i => new Participation
        {
            Student = Student($"202601{i + 200:000}", departmentB),
            Start = new(2026, 10, 1)
        }));
        await db.SaveChangesAsync();
        await client.GetAsync("/_test/login/secretary");
        var pageOne = await client.GetFromJsonAsync<ProgramStudentsPageResponse>(
            "/api/v1/ogrenciler?sayfa=1");
        var pageTwo = await client.GetFromJsonAsync<ProgramStudentsPageResponse>(
            "/api/v1/ogrenciler?sayfa=2");
        Check(pageOne?.ToplamKayit == 60 && pageOne.Ogrenciler.Count == 50 &&
            pageTwo?.ToplamKayit == 60 && pageTwo.Ogrenciler.Count == 10 &&
            !pageOne.Ogrenciler.Select(s => s.OgrenciKimligi)
                .Intersect(pageTwo.Ogrenciler.Select(s => s.OgrenciKimligi)).Any(),
            "Liste en fazla 50 kayıtlık sıralı sayfalara ayrılır");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} students API checks passed.");
    }

    private sealed class FrozenClock(DateTimeOffset at) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => at;
    }
}
