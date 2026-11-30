using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

internal static class CourseCatalogFlowTests
{
    public static async Task Run(Action<bool, string> check)
    {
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
        await accounts.Database.ExecuteSqlRawAsync("CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var clock = new FixedClock(new DateTimeOffset(2026, 11, 22, 10, 0, 0, TimeSpan.FromHours(3)));
        var department = new ProgramDepartment { Faculty = ProgramRoles.ProgramFaculty, Name = "Bilgisayar Mühendisliği" };
        db.Departments.Add(department);
        var normal = new ProgramStudent { TcNo = "10000003001", StudentNo = "233301301", Name = "Normal Öğrenci",
            Faculty = department.Faculty, Department = department.Name, DepartmentId = department.Id,
            Email = "normal-course@example.invalid" };
        var evening = new ProgramStudent { TcNo = "10000003002", StudentNo = "233311302", Name = "İkinci Öğretim Öğrencisi",
            Faculty = department.Faculty, Department = department.Name, DepartmentId = department.Id,
            Email = "evening-course@example.invalid" };
        var normalPeriod = new Participation { Student = normal, Start = new(2026, 11, 1) };
        var eveningPeriod = new Participation { Student = evening, Start = normalPeriod.Start };
        db.Participations.AddRange(normalPeriod, eveningPeriod);
        await db.SaveChangesAsync();
        var secretary = new SqlStaffEntity { Id = Guid.NewGuid(), Username = "courses_secretary@selcuk.edu.tr",
            Role = ProgramRoles.Secretary, Faculty = department.Faculty, IsActive = true };
        var responsible = new SqlStaffEntity { Id = Guid.NewGuid(), Username = "courses_responsible@selcuk.edu.tr",
            Role = ProgramRoles.ResponsibleStaff, Faculty = department.Faculty, IsActive = true };
        accounts.Staff.AddRange(secretary, responsible);
        var normalAccount = StudentAccount(normal);
        var eveningAccount = StudentAccount(evening);
        SqlStudentEntity StudentAccount(ProgramStudent student) => new() { Id = Guid.NewGuid(),
            TcNo = student.TcNo, StudentNo = student.StudentNo, StudentEmail = student.Email,
            Faculty = student.Faculty };
        accounts.Students.AddRange(normalAccount, eveningAccount);
        foreach (var (account, student) in new[] { (normalAccount, normal), (eveningAccount, evening) })
            accounts.AccountLinks.Add(new StudentAccountLink { AccountId = account.Id,
                ProgramStudentId = student.Id, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();

        async Task<(ProgramCoursesController Controller, ProgramAccess Access, MemorySession Session)> Api(Guid id, bool staff)
        {
            var session = new MemorySession();
            if (staff)
            {
                session.SetString(LoginController.AdminSessionKey, "true");
                session.SetString("StaffId", id.ToString());
            }
            else session.SetString(IskurController.StudentIdKey, id.ToString());
            var access = new ProgramAccess(accounts, db, clock);
            check(await access.Load(session), "Ders kataloğu aktör oturumu doğrulandı");
            var controller = new ProgramCoursesController(db, access, clock)
                { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = session } } };
            controller.TempData = new TempDataDictionary(controller.HttpContext, new FakeTempData());
            return (controller, access, session);
        }

        var (admin, _, _) = await Api(secretary.Id, true);
        var (nonSecretary, _, _) = await Api(responsible.Id, true);
        var (own, ownAccess, ownSession) = await Api(normalAccount.Id, false);
        var (eveningController, _, _) = await Api(eveningAccount.Id, false);
        check(await own.CreateCourse(department.Id, "2026-2027 Güz", new(2026, 11, 23),
            new(2026, 12, 13), "BMU401", "Yazılım Mimarisi") is StatusCodeResult { StatusCode: 403 },
            "Öğrenci idari ders kataloğu oluşturamaz");
        check(await nonSecretary.CreateCourse(department.Id, "2026-2027 Güz", new(2026, 11, 23),
            new(2026, 12, 13), "BMU401", "Yazılım Mimarisi") is StatusCodeResult { StatusCode: 403 },
            "Sekreter dışındaki personel idari ders kataloğu oluşturamaz");
        check(await admin.CreateCourse(department.Id, "2026-2027 Güz", new(2026, 11, 23),
            new(2026, 12, 13), "BMU401", "Yazılım Mimarisi") is RedirectToActionResult,
            "Sekreter dönem dersini kaydeder");
        var course = await db.Set<ProgramCourse>().SingleAsync();
        check(await admin.CreateCourse(department.Id, "2026-2027 Güz", course.StartsOn,
            course.EndsOn, course.Code, course.Name) is ConflictObjectResult,
            "Aynı dönem ders kodu tekrarlanmaz");
        check(await admin.CreateSection(course.Id, "A", "01") is RedirectToActionResult &&
            await admin.CreateSection(course.Id, "I", "11") is RedirectToActionResult,
            "Normal ve ikinci öğretim şubeleri ayrı kaydedilir");
        var sections = await db.Set<ProgramCourseSection>().ToListAsync();
        var normalSection = sections.Single(s => s.EducationCode == "01");
        var eveningSection = sections.Single(s => s.EducationCode == "11");
        check(await own.AddSession(normalSection.Id, 1, new(9, 0), new(10, 0), "A101")
            is StatusCodeResult { StatusCode: 403 }, "Öğrenci şube saatini değiştiremez");
        check(await admin.AddSession(normalSection.Id, 1, new(9, 0), new(10, 0), "A101")
            is RedirectToActionResult &&
            await admin.AddSession(eveningSection.Id, 1, new(18, 0), new(20, 0), "A201")
            is RedirectToActionResult, "Sekreter ikinci öğretimin gerçek akşam saatini kaydeder");
        check(await admin.AddSession(normalSection.Id, 1, new(9, 30), new(10, 30), "A101")
            is ConflictObjectResult, "Şube içindeki çakışan saatler reddedilir");
        var normalPage = (await own.Index() as ViewResult)?.Model as ProgramCoursesPage;
        var eveningPage = (await eveningController.Index() as ViewResult)?.Model as ProgramCoursesPage;
        check(normalPage is not null && eveningPage is not null &&
            normalPage.Sections.Count == 1 && normalPage.Sections[0].Id == normalSection.Id &&
            eveningPage.Sections.Count == 1 && eveningPage.Sections[0].Id == eveningSection.Id,
            "Öğrenci kataloğunda yalnız kendi öğretim türünün şubesini görür");
        check(await own.DeclareSection(normalPeriod.Id, eveningSection.Id) is StatusCodeResult { StatusCode: 403 },
            "Normal öğretim öğrencisi ikinci öğretim şubesini seçemez");
        check(await own.DeclareSection(eveningPeriod.Id, normalSection.Id) is NotFoundResult,
            "Öğrenci başkasının katılımıyla ders beyan edemez");

        var approved = new MonthlyPlan { ParticipationId = eveningPeriod.Id, Year = 2026, Month = 11,
            State = "Onaylandı", Days = [new PlannedDay { Date = new(2026, 11, 23), Slot = "Öğleden sonra",
                Hours = 3.75m, StartTime = new(18, 0), EndTime = new(21, 45) }] };
        db.Plans.Add(approved);
        await db.SaveChangesAsync();
        check(await eveningController.DeclareSection(eveningPeriod.Id, eveningSection.Id)
            is ConflictObjectResult && await db.Set<ProgramCourseDeclaration>().CountAsync() == 0,
            "Onaylı çalışma saatine çakışan yeni ders beyanı reddedilir");
        db.Days.RemoveRange(approved.Days);
        db.Plans.Remove(approved);
        await db.SaveChangesAsync();

        var manualClass = new AcademicEvent { ParticipationId = normalPeriod.Id,
            Date = new(2026, 11, 23), Kind = "Class", Source = "Declared",
            Title = "Beyan edilmiş başka ders", StartTime = new(9, 30), EndTime = new(10, 30) };
        db.AcademicEvents.Add(manualClass);
        await db.SaveChangesAsync();
        check(await own.DeclareSection(normalPeriod.Id, normalSection.Id) is ConflictObjectResult,
            "Katalog dersi öğrencinin diğer saatli ders beyanıyla çakışamaz");
        db.AcademicEvents.Remove(manualClass);
        await db.SaveChangesAsync();

        check(await own.DeclareSection(normalPeriod.Id, normalSection.Id) is RedirectToActionResult &&
            await eveningController.DeclareSection(eveningPeriod.Id, eveningSection.Id) is RedirectToActionResult,
            "Öğrenciler kendi öğretim türlerinin şubelerini seçer");
        var ownEvents = await db.AcademicEvents.AsNoTracking()
            .Where(e => e.ParticipationId == normalPeriod.Id && e.Source == "Catalog").ToListAsync();
        var eveningEvents = await db.AcademicEvents.AsNoTracking()
            .Where(e => e.ParticipationId == eveningPeriod.Id && e.Source == "Catalog").ToListAsync();
        check(ownEvents.Count > 0 && eveningEvents.Count > 0 &&
            eveningEvents.All(e => e.StartTime == new TimeOnly(18, 0) && e.EndTime == new TimeOnly(20, 0)) &&
            await db.WeeklyClasses.CountAsync() == 0,
            "Takvim saatleri yalnız katalog şubesinden üretilir, eski haftalık kutular tahmin edilmez");
        var item = ownEvents.First();
        var legacyController = new ProgramController(db, accounts, ownAccess, clock)
            { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = ownSession } } };
        check(await legacyController.SaveAcademicEvent(normalPeriod.Id, item.Id, item.Date, "Class",
            "Değiştirildi", item.StartTime, item.EndTime) is StatusCodeResult { StatusCode: 403 },
            "Katalogdan üretilen saatli ders manuel etkinlik ekranında değiştirilemez");
        check(await admin.AddSession(normalSection.Id, 3, new(11, 0), new(12, 0), "A101")
            is ConflictObjectResult, "Beyan edilen şubenin saatleri sonradan sessizce değişmez");
        var declaration = await db.Set<ProgramCourseDeclaration>()
            .SingleAsync(d => d.ParticipationId == normalPeriod.Id);
        check(await eveningController.Withdraw(declaration.Id) is NotFoundResult,
            "Başka öğrencinin şube beyanı geri çekilemez");
        check(await own.Withdraw(declaration.Id) is RedirectToActionResult &&
            await db.Set<ProgramCourseDeclaration>().AnyAsync(d => d.Id == declaration.Id && d.WithdrawnAt != null) &&
            !await db.AcademicEvents.AnyAsync(e => e.ParticipationId == normalPeriod.Id && e.Source == "Catalog"),
            "Beyan geri çekilince gelecek katalog dersleri kaldırılır");
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
    private sealed class FakeTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
