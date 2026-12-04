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

internal static class PlanChangeRequestTests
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
        await accounts.Database.ExecuteSqlRawAsync(
            "CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.FromHours(3)));
        var student = new ProgramStudent
        {
            TcNo = "10000004001", StudentNo = "233301401", Name = "Plan Değişiklik Öğrencisi",
            Faculty = ProgramRoles.ProgramFaculty, Department = "Bilgisayar Mühendisliği",
            Email = "plan-change@example.invalid"
        };
        var participation = new Participation { Student = student, Start = new(2026, 11, 1) };
        var originalDates = new[]
        {
            new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 14),
            new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 28)
        };
        var proposedDates = new[]
        {
            originalDates[0], new DateOnly(2026, 12, 8), originalDates[2],
            originalDates[3], originalDates[4]
        };
        var plan = new MonthlyPlan
        {
            Participation = participation, Year = 2026, Month = 12, Version = 2,
            State = "Onaylandı", ProfileSnapshot = "{}",
            Days = originalDates.Select(date => new PlannedDay
            {
                Date = date, Slot = "Tam", Hours = 7.5m,
                StartTime = new TimeOnly(8, 30), EndTime = new TimeOnly(16, 30)
            }).ToList()
        };
        db.Plans.Add(plan);
        db.WeeklyClasses.AddRange(Enumerable.Range(1, 5).Select(weekday =>
            new WeeklyClassDay { Student = student, Weekday = weekday }));
        var evidenceDay = plan.Days.Single(day => day.Date == originalDates[0]);
        db.Attendance.Add(new ProgramAttendance
        {
            PlannedDay = evidenceDay, State = "Evidence", Hours = 0m,
            At = new DateTimeOffset(2026, 12, 1, 8, 35, 0, TimeSpan.FromHours(3)),
            CheckoutAt = new DateTimeOffset(2026, 12, 1, 16, 35, 0, TimeSpan.FromHours(3))
        });
        await db.SaveChangesAsync();

        var secretary = new SqlStaffEntity { Id = Guid.NewGuid(), Username = "plan-secretary@selcuk.edu.tr",
            Role = ProgramRoles.Secretary, Faculty = ProgramRoles.ProgramFaculty, IsActive = true };
        var studentAccount = new SqlStudentEntity { Id = Guid.NewGuid(), TcNo = student.TcNo,
            StudentNo = student.StudentNo, StudentEmail = student.Email, Faculty = student.Faculty };
        accounts.Staff.Add(secretary);
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink { AccountId = studentAccount.Id,
            ProgramStudentId = student.Id, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();

        async Task<ProgramController> Api(Guid actorId, bool staff)
        {
            var session = new MemorySession();
            if (staff)
            {
                session.SetString(LoginController.AdminSessionKey, "true");
                session.SetString("StaffId", actorId.ToString());
            }
            else session.SetString(IskurController.StudentIdKey, actorId.ToString());
            var access = new ProgramAccess(accounts, db, clock);
            check(await access.Load(session), "Plan değişikliği aktör oturumu doğrulandı");
            var controller = new ProgramController(db, accounts, access, clock)
            { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = session } } };
            controller.TempData = new TempDataDictionary(controller.HttpContext, new MemoryTempData());
            return controller;
        }

        var own = await Api(studentAccount.Id, false);
        var admin = await Api(secretary.Id, true);
        Task<IActionResult> Propose(DateOnly[] dates) => own.Plan(participation.Id, 2026, 12,
            dates, dates.Select(_ => "Tam").ToArray(), dates.Select(_ => false).ToArray(),
            true, "Haftalık çalışma gününü değiştirme gerekçesi",
            startTimes: dates.Select(_ => "08:30").ToArray(),
            endTimes: dates.Select(_ => "16:30").ToArray());

        check(await Propose(proposedDates) is RedirectToActionResult,
            "Onaylı plan için düzeltme talebi oluşturulur");
        var request = await db.PlanChangeRequests.SingleAsync();
        check(request.State == "Bekliyor" && request.BaseVersion == 2 &&
              plan.State == "Onaylandı" && plan.Version == 2 &&
              plan.Days.Select(day => day.Date).Order().SequenceEqual(originalDates.Order()) &&
              await db.Attendance.AnyAsync(a => a.PlannedDayId == evidenceDay.Id),
            "Talep beklerken onaylı plan, sürüm ve QR kanıtı korunur");
        check(await Propose(proposedDates) is ConflictObjectResult &&
              await db.PlanChangeRequests.CountAsync() == 1,
            "Aynı onaylı plan için ikinci bekleyen talep açılamaz");
        check(await own.ApprovePlan(plan.Id, true, "Öğrenci kendi talebini onaylamaya çalıştı")
              is StatusCodeResult { StatusCode: 403 },
            "Öğrenci düzeltme talebini kendisi onaylayamaz");
        check(await admin.ApprovePlan(plan.Id, false, "Gün değişikliği bu hafta uygun değil")
              is RedirectToActionResult && request.State == "Reddedildi" &&
              plan.State == "Onaylandı" && plan.Version == 2 &&
              plan.Days.Select(day => day.Date).Order().SequenceEqual(originalDates.Order()),
            "Ret kararı eski onaylı takvimi ve sürümü korur");

        check(await Propose(proposedDates) is RedirectToActionResult,
            "Reddedilen talep sonrası yeni düzeltme istenebilir");
        var stale = await db.PlanChangeRequests.SingleAsync(r => r.State == "Bekliyor");
        plan.Version++;
        await db.SaveChangesAsync();
        check(await admin.ApprovePlan(plan.Id, true, "Eski sürümlü talep onaylanmamalı")
              is ConflictObjectResult && stale.State == "Geçersiz" &&
              !await db.PlanChangeRequests.AnyAsync(r => r.State == "Bekliyor") &&
              plan.Days.Select(day => day.Date).Order().SequenceEqual(originalDates.Order()),
            "Etkin plan sürümü değişirse talep geçersizleşir ve yeni talep yolu açılır");

        check(await Propose(proposedDates) is RedirectToActionResult,
            "Geçersiz talep sonrası güncel sürümden yeni talep gönderilir");
        var approvedRequest = await db.PlanChangeRequests.SingleAsync(r => r.State == "Bekliyor");
        check(approvedRequest.BaseVersion == 3 &&
              await admin.ApprovePlan(plan.Id, true, "Derssiz güne değişiklik uygun bulundu")
              is RedirectToActionResult && approvedRequest.State == "Onaylandı" &&
              plan.State == "Onaylandı" && plan.Version == 4 &&
              plan.Days.Select(day => day.Date).Order().SequenceEqual(proposedDates.Order()) &&
              !plan.Days.Any(day => day.Date == originalDates[1]) &&
              plan.Days.Any(day => day.Id == evidenceDay.Id) &&
              await db.Attendance.AnyAsync(a => a.PlannedDayId == evidenceDay.Id) &&
              await db.PlanRevisions.AnyAsync(r => r.PlanId == plan.Id &&
                  r.Version == 4 && r.Action == "ApprovedCorrection"),
            "Onay günleri atomik değiştirir, QR kanıtını korur ve yeni sürüm kaydeder");

        check(await Propose(originalDates) is RedirectToActionResult,
            "Onay sonrası başka düzeltme talebi açılabilir");
        var withdrawn = await db.PlanChangeRequests.SingleAsync(r => r.State == "Bekliyor");
        check(await own.WithdrawPlanChange(withdrawn.Id) is RedirectToActionResult &&
              withdrawn.State == "İptal edildi" && plan.Version == 4 &&
              !await db.PlanChangeRequests.AnyAsync(r => r.State == "Bekliyor") &&
              plan.Days.Select(day => day.Date).Order().SequenceEqual(proposedDates.Order()),
            "Öğrenci bekleyen isteğini geri çekince onaylı plan korunur");

        var leave = new ProgramLeave
        {
            ParticipationId = participation.Id, Start = proposedDates[1], End = proposedDates[1],
            Type = "İzin", State = "Onaylandı", Days = 1m, Reason = "Korunan izin günü"
        };
        db.Leaves.Add(leave);
        await db.SaveChangesAsync();
        check(await Propose(originalDates) is ConflictObjectResult &&
              !await db.PlanChangeRequests.AnyAsync(r => r.State == "Bekliyor") &&
              plan.Days.Any(day => day.Date == proposedDates[1]),
            "İzinli onaylı çalışma günü düzeltme talebiyle kaldırılamaz");
        db.Leaves.Remove(leave);
        await db.SaveChangesAsync();

        db.MonthlyCloses.Add(new ProgramMonthlyClose
        {
            Faculty = ProgramRoles.ProgramFaculty, Year = 2026, Month = 12, Version = 1,
            SourceSha256 = new string('A', 64), Reason = "Kilitli ay testi",
            LockedBy = secretary.Id, LockedAt = clock.GetUtcNow(), State = "Locked"
        });
        await db.SaveChangesAsync();
        check(await Propose(originalDates) is ConflictObjectResult &&
              !await db.PlanChangeRequests.AnyAsync(r => r.State == "Bekliyor") &&
              plan.Days.Select(day => day.Date).Order().SequenceEqual(proposedDates.Order()),
            "Kilitli ay için düzeltme talebi açılmaz ve onaylı takvim korunur");
    }
}
