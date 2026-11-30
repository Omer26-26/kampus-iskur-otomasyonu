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

static class TrainingFlowTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("FAIL " + name);
            Console.WriteLine("PASS " + name);
            checks++;
        }

        await using var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlite(conn).Options);
        await db.Database.EnsureCreatedAsync();
        await using var accountConn = new SqliteConnection("Data Source=:memory:");
        await accountConn.OpenAsync();
        await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(accountConn).Options);
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync("CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var person = new ProgramStudent
        {
            TcNo = "10000000003", StudentNo = "233301035", Name = "Eğitim Test Öğrencisi",
            Faculty = TrainingRules.ProgramFaculty, Department = "Test",
            Email = "training-student@example.invalid"
        };
        var participation = new Participation { Student = person, Start = new(2026, 10, 1), End = new(2027, 9, 30) };
        db.Participations.Add(participation);
        await db.SaveChangesAsync();

        var account = new SqlStudentEntity
        {
            Id = Guid.NewGuid(), StudentNo = person.StudentNo, TcNo = person.TcNo,
            StudentEmail = person.Email, Faculty = person.Faculty
        };
        var secretary = new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = "training-secretary@example.invalid", FullName = "Test Sekreter",
            Role = "SECRETARY", Faculty = TrainingRules.ProgramFaculty, IsActive = true
        };
        accounts.Students.Add(account);
        accounts.Staff.Add(secretary);
        accounts.AccountLinks.Add(new() { AccountId = account.Id, ProgramStudentId = person.Id, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();

        async Task<TrainingController> Controller(bool student)
        {
            var session = new MemorySession();
            if (student) session.SetString(IskurController.StudentIdKey, account.Id.ToString());
            else
            {
                session.SetString(LoginController.AdminSessionKey, "true");
                session.SetString("StaffId", secretary.Id.ToString());
            }
            var access = new ProgramAccess(accounts);
            Check(await access.Load(session), student ? "Öğrenci oturumu" : "Sekreter oturumu");
            var api = new TrainingController(db, access,
                new FrozenClock(new DateTimeOffset(2026, 11, 18, 13, 0, 0, TimeSpan.FromHours(3))))
            {
                ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = session } }
            };
            api.TempData = new TempDataDictionary(api.HttpContext, new MemoryTempData());
            return api;
        }

        var staffApi = await Controller(false);
        var studentApi = await Controller(true);
        var date = new DateOnly(2026, 11, 18);
        Check(await staffApi.Create(date, "İş sağlığı eğitimi", "Tüm katılımcılar içindir.") is RedirectToActionResult,
            "Sekreter ortak eğitim açar");
        var training = await db.Set<ProgramTraining>().SingleAsync();
        Check(await staffApi.Create(date, "Yinelenen eğitim", "") is ConflictObjectResult,
            "Aynı tarihte mükerrer eğitim açılmaz");
        var studentPage = (await studentApi.Index("2026-11", null) as ViewResult)?.Model as TrainingPageViewModel;
        Check(studentPage?.Items is [{ Training.Id: var id }] && id == training.Id,
            "Öğrenci aktif dönemindeki zorunlu eğitimi görür");
        Check(await studentApi.SubmitExcuse(training.Id, participation.Id, "Ders nedeniyle katılamadım.", null, null!)
              is RedirectToActionResult, "Öğrenci kendi eğitimine mazeret sunar");
        Check(await db.Set<TrainingExcuse>().CountAsync() == 1
              && await db.Set<TrainingAttendance>().CountAsync() == 0,
            "Mazeret kendiliğinden katılım doğrulamaz");
        Check(await studentApi.SubmitExcuse(training.Id, participation.Id, "Yeniden yazılmış mazeret.", null, null!)
              is ConflictObjectResult, "Mükerrer mazeret reddedilir");
        var workDates = Enumerable.Range(0, 300).Select(n => new DateOnly(2026, 10, 1).AddDays(n))
            .Where(d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && d != date)
            .Take(140).ToList();
        db.Plans.AddRange(workDates.GroupBy(d => (d.Year, d.Month)).Select(group => new MonthlyPlan
        {
            ParticipationId = participation.Id, Year = group.Key.Year, Month = group.Key.Month,
            State = "Onaylandı", Days = group.Select(d => new PlannedDay { Date = d, Slot = "Tam", Hours = 7.5m }).ToList()
        }));
        await db.SaveChangesAsync();
        Check(await staffApi.Verify(training.Id, participation.Id, "Sınır denemesi") is ConflictObjectResult,
            "140 çalışma tarihine ayrı eğitim tarihi eklenemez");
        var leave = new ProgramLeave
        {
            ParticipationId = participation.Id, Start = workDates[0], End = workDates[0],
            Type = "Sağlık raporu", State = "Onaylandı", Days = 1m, Reason = "Eski rapor kaydı"
        };
        db.Leaves.Add(leave);
        await db.SaveChangesAsync();
        Check(await staffApi.Verify(training.Id, participation.Id, "Rapor 140 sınırını düşürmez")
              is ConflictObjectResult,
            "Sağlık raporu 140 günlük rezervasyondan çalışma tarihini düşürmez");
        leave.Type = "İzin";
        await db.SaveChangesAsync();
        Check(await staffApi.Verify(training.Id, participation.Id, "Eğitim salonunda görüldü") is RedirectToActionResult,
            "İzinli tarih düşülünce 139 çalışma ve bir eğitim 140 sınırında doğrulanır");
        Check(await staffApi.Verify(training.Id, participation.Id, "Tekrar") is ConflictObjectResult,
            "Aynı katılım ikinci kez doğrulanmaz");
        Check(await db.Set<TrainingAttendance>().CountAsync() == 1,
            "Doğrulanmış katılım tek kayıt tutar");
        Console.WriteLine($"RESULT: {checks} training-flow checks passed.");
    }
}
