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
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

static class LeaveFlowTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool ok, string name) { if (!ok) throw new Exception("FAIL " + name); Console.WriteLine("PASS " + name); checks++; }

        using (var schema = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
                   .UseSqlServer("Server=localhost;Database=SchemaOnly;Trusted_Connection=True;TrustServerCertificate=True").Options))
        {
            Check(!schema.Database.HasPendingModelChanges(), "Migration snapshot matches model");
            var script = schema.GetService<IMigrator>().GenerateScript(
                "20261105210810_AcademicCalendarEvents", "20261117120000_ParticipationLeaveEntitlement");
            Check(script.Contains("[IsReserve]") && script.Contains("lp.StartDate = p.Start"),
                "Migration preserves matching legacy reserve status");
        }
        Check(ProgramLeaveRules.Entitlement(false) == 10m && ProgramLeaveRules.Entitlement(true) == 10m,
            "Default leave quota is ten days for both principal and reserve students");
        var holidays = new HashSet<DateOnly> { new(2026, 12, 9) };
        Check(ProgramLeaveRules.CountDays([
                new PlannedDay { Date = new(2026, 12, 7) },
                new PlannedDay { Date = new(2026, 12, 8), Slot = "Öğleden önce" },
                new PlannedDay { Date = new(2026, 12, 9) },
                new PlannedDay { Date = new(2026, 12, 12) }
            ], holidays) == 2m, "Each work date counts one day; holidays and weekends do not count");

        await using var pc = new SqliteConnection("Data Source=:memory:"); await pc.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlite(pc).Options);
        await db.Database.EnsureCreatedAsync();
        await using var ac = new SqliteConnection("Data Source=:memory:"); await ac.OpenAsync();
        await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(ac).Options);
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync("CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var student = new ProgramStudent { TcNo = "10000000001", StudentNo = "233301033", Name = "Sentetik Öğrenci",
            Faculty = ProgramRoles.ProgramFaculty, Department = "Test", Email = "leave@example.invalid" };
        var period = new Participation { Student = student, Start = new(2026, 11, 1), End = new(2027, 3, 31), IsReserve = true };
        var other = new Participation { Student = new ProgramStudent { TcNo = "10000000002", StudentNo = "233301034",
            Name = "Başka Öğrenci", Faculty = ProgramRoles.ProgramFaculty, Department = "Test", Email = "other@example.invalid" },
            Start = period.Start, End = period.End };
        var days = new[] { 7, 8, 9, 10, 14 }.Select(day => new PlannedDay { Date = new(2026, 12, day),
            Slot = day == 8 ? "Öğleden önce" : "Tam", Hours = day == 8 ? 3.75m : 7.5m }).ToArray();
        db.Plans.Add(new MonthlyPlan { Participation = period, Year = 2026, Month = 12, State = "Onaylandı", Days = days.ToList() });
        db.Participations.Add(other);
        db.Holidays.Add(new() { Date = new(2026, 12, 9), Name = "Sentetik tatil" });
        await db.SaveChangesAsync();

        var account = new SqlStudentEntity { Id = Guid.NewGuid(), StudentNo = student.StudentNo, TcNo = student.TcNo,
            StudentEmail = student.Email, Faculty = student.Faculty };
        var secretary = new SqlStaffEntity { Id = Guid.NewGuid(), Username = "leave-secretary@selcuk.edu.tr",
            FullName = "Sentetik Sekreter", Role = ProgramRoles.Secretary, Faculty = ProgramRoles.ProgramFaculty, IsActive = true };
        accounts.Students.Add(account); accounts.Staff.Add(secretary);
        accounts.AccountLinks.Add(new StudentAccountLink { AccountId = account.Id, ProgramStudentId = student.Id, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();
        var clock = new FrozenClock(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(3)));
        async Task<ProgramController> Controller(bool staff)
        {
            var session = new MemorySession();
            if (staff) { session.SetString(LoginController.AdminSessionKey, "true"); session.SetString("StaffId", secretary.Id.ToString()); }
            else session.SetString(IskurController.StudentIdKey, account.Id.ToString());
            var access = new ProgramAccess(accounts, db, clock);
            Check(await access.Load(session), staff ? "Secretary session loads" : "Student session loads");
            var http = new DefaultHttpContext { Session = session };
            var controller = new ProgramController(db, accounts, access, clock)
            { ControllerContext = new ControllerContext { HttpContext = http } };
            controller.TempData = new TempDataDictionary(http, new MemoryTempData());
            return controller;
        }
        var own = await Controller(false); var secretaryController = await Controller(true);
        DateOnly D(int day) => new(2026, 12, day);
        Task<IActionResult> Request(int day, string type = "İzin", string reason = "Sentetik izin gerekçesi") =>
            own.Leave(period.Id, D(day), D(day), type, reason);

        Check(await own.Leave(other.Id, D(7), D(7), "İzin", "Sentetik izin gerekçesi") is StatusCodeResult { StatusCode: 403 },
            "Another student's participation cannot be used");
        Check(await own.Leave(period.Id, D(8), D(7), "İzin", "Sentetik izin gerekçesi") is BadRequestObjectResult,
            "A leave cannot span dates");
        Check(await Request(7, "Sağlık raporu") is BadRequestObjectResult, "Unsupported leave type is rejected");
        Check(await Request(7, reason: "Kısa") is BadRequestObjectResult, "A reason is required");
        Check(await Request(9) is BadRequestObjectResult, "A holiday cannot be used as leave");
        Check(await Request(11) is BadRequestObjectResult, "An unscheduled day cannot be used as leave");

        Check(await Request(7) is RedirectToActionResult, "A planned work date creates leave without staff approval");
        var first = await db.Leaves.SingleAsync();
        Check(first.State == "Onaylandı" && first.Days == 1m &&
              ProgramLeaveRules.Available(10m, await db.Leaves.ToListAsync()) == 9m,
            "Approved leave immediately uses one day of the ten-day quota");
        Check(await db.LeaveMovements.AnyAsync(m => m.LeaveId == first.Id && m.Delta == -1m && m.Kind == "Use") &&
              await db.Messages.AnyAsync(m => m.RelatedRecordId == first.Id && m.RecipientId == secretary.Id) &&
              await db.Audits.AnyAsync(a => a.Action == "Doğrudan izin" && a.Record == first.Id.ToString()),
            "Quota movement, secretary notification and audit are saved together");
        Check(await Request(7) is ConflictObjectResult && await db.Leaves.CountAsync() == 1,
            "Duplicate leave is rejected without another record");
        Check(await secretaryController.ReviewLeave(first.Id, true, "Uygun bulundu") is StatusCodeResult { StatusCode: 403 },
            "Retired staff approval action cannot change direct leave");
        Check(await own.CancelLeave(first.Id) is RedirectToActionResult && first.State == "İptal edildi" &&
              ProgramLeaveRules.Available(10m, await db.Leaves.ToListAsync()) == 10m &&
              await db.LeaveMovements.AnyAsync(m => m.LeaveId == first.Id && m.Delta == 1m && m.Kind == "Refund"),
            "A future leave can be cancelled and its quota refunded");
        var eighth = D(8);
        Check(await Request(8) is RedirectToActionResult &&
              (await db.Leaves.SingleAsync(l => l.Start == eighth)).Days == 1m,
            "A half-day work slot uses one leave day");

        Check(await secretaryController.SetLeaveEntitlement(period.Id, 1m, "Öğrenciye özel izin kotası") is RedirectToActionResult,
            "Secretary can set an individual quota with a reason");
        Check(await Request(14) is BadRequestObjectResult, "The direct leave flow enforces the individual quota");
        Check(await secretaryController.SetLeaveEntitlement(period.Id, 2m, "Öğrenciye ek izin kotası") is RedirectToActionResult,
            "Secretary can raise the individual quota");
        Check(await Request(14) is RedirectToActionResult &&
              ProgramLeaveRules.Available(2m, await db.Leaves.ToListAsync()) == 0m,
            "The new quota permits exactly one more planned date");
        db.Attendance.Add(new ProgramAttendance { PlannedDayId = days.Single(d => d.Date == D(10)).Id,
            Hours = 1m, State = "Corrected" });
        await db.SaveChangesAsync();
        Check(await Request(10) is BadRequestObjectResult, "Attendance blocks leave on that work date");
        Console.WriteLine($"RESULT: {checks} current leave flow checks passed.");
    }
}
