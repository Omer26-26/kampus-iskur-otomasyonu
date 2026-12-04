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

internal static class PlanEditRequestTests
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

        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 2, 10, 0, 0,
            TimeSpan.FromHours(3)));
        var student = new ProgramStudent { TcNo = "10000009301", StudentNo = "233301931",
            Name = "Sentetik plan öğrencisi", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Sentetik bölüm", Email = "plan-edit@example.invalid" };
        var otherStudent = new ProgramStudent { TcNo = "10000009302", StudentNo = "233301932",
            Name = "Başka öğrenci", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Sentetik bölüm", Email = "plan-edit-other@example.invalid" };
        var participation = new Participation { Student = student, Start = new(2026, 11, 1) };
        var otherParticipation = new Participation { Student = otherStudent,
            Start = participation.Start };
        var original = new[] { 3, 7, 14, 21, 28 }
            .Select(day => new DateOnly(2026, 12, day)).ToArray();
        var revised = new[] { 3, 8, 14, 21, 28 }
            .Select(day => new DateOnly(2026, 12, day)).ToArray();
        var plan = new MonthlyPlan { Participation = participation, Year = 2026,
            Month = 12, State = "Bekliyor", Version = 1,
            Days = original.Select(date => new PlannedDay { Date = date, Slot = "Tam",
                Hours = 7.5m, StartTime = new(9, 0), EndTime = new(17, 0) }).ToList() };
        var approved = new MonthlyPlan { Participation = participation, Year = 2027,
            Month = 1, State = "Onaylandı", Days =
            [new PlannedDay { Date = new(2027, 1, 4), Hours = 7.5m }] };
        var currentMonthRequest = new MonthlyPlan { Participation = participation, Year = 2026,
            Month = 11, State = "Düzenleme İstendi", Version = 2,
            Days = [new PlannedDay { Date = new(2026, 11, 23), Hours = 7.5m }] };
        db.Plans.AddRange(plan, approved, currentMonthRequest);
        db.Participations.Add(otherParticipation);
        db.Policies.Add(new ProgramPolicy { EditFromDay = 1, EditUntilDay = 1 });
        db.WeeklyClasses.AddRange(Enumerable.Range(1, 5).Select(weekday =>
            new WeeklyClassDay { Student = student, Weekday = weekday }));
        await db.SaveChangesAsync();

        SqlStaffEntity Staff(string name, string role) => new()
        {
            Id = Guid.NewGuid(), Username = name + "@selcuk.edu.tr",
            Role = role, Faculty = ProgramRoles.ProgramFaculty, IsActive = true
        };
        var secretary = Staff("plan-edit-secretary", ProgramRoles.Secretary);
        var unrelatedStaff = Staff("plan-edit-other-role", ProgramRoles.UnitResponsible);
        var ownAccount = new SqlStudentEntity { Id = Guid.NewGuid(),
            StudentNo = student.StudentNo, TcNo = student.TcNo,
            StudentEmail = student.Email, Faculty = student.Faculty };
        var otherAccount = new SqlStudentEntity { Id = Guid.NewGuid(),
            StudentNo = otherStudent.StudentNo, TcNo = otherStudent.TcNo,
            StudentEmail = otherStudent.Email, Faculty = otherStudent.Faculty };
        accounts.Staff.AddRange(secretary, unrelatedStaff);
        accounts.Students.AddRange(ownAccount, otherAccount);
        accounts.AccountLinks.AddRange(
            new StudentAccountLink { AccountId = ownAccount.Id,
                ProgramStudentId = student.Id, MemberId = Guid.NewGuid() },
            new StudentAccountLink { AccountId = otherAccount.Id,
                ProgramStudentId = otherStudent.Id, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();

        async Task<ProgramController> Actor(Guid id, bool staff)
        {
            var session = new MemorySession();
            if (staff)
            {
                session.SetString(LoginController.AdminSessionKey, "true");
                session.SetString("StaffId", id.ToString());
            }
            else session.SetString(IskurController.StudentIdKey, id.ToString());
            var access = new ProgramAccess(accounts, db, clock);
            Check(await access.Load(session), "Plan aktör oturumu açıldı");
            var http = new DefaultHttpContext { Session = session };
            var controller = new ProgramController(db, accounts, access, clock)
            { ControllerContext = new() { HttpContext = http } };
            controller.TempData = new TempDataDictionary(http, new MemoryTempData());
            return controller;
        }
        var admin = await Actor(secretary.Id, true);
        var own = await Actor(ownAccount.Id, false);
        var foreign = await Actor(otherAccount.Id, false);
        var wrongRole = await Actor(unrelatedStaff.Id, true);

        Check(await own.Plan(participation.Id, 2027, 1,
                  [new DateOnly(2027, 1, 4)], ["Tam"], [false], true,
                  "Normal ay penceresi kapalı", [], ["09:00"], ["17:00"])
              is BadRequestObjectResult,
            "İstek bulunmayan başka plan düzenleme penceresi dışında açılmaz");
        Check(await own.Plan(participation.Id, 2026, 11,
                  [new DateOnly(2026, 11, 23)], ["Tam"], [false], true,
                  "Başlamış ayı düzenleme", [], ["09:00"], ["17:00"])
              is BadRequestObjectResult && currentMonthRequest.Version == 2,
            "Başlamış ayın düzenleme isteği öğrenciye yazma hakkı vermez");

        var originalTime = clock.Current;
        var decemberFourth = new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.FromHours(3));
        clock.Current = decemberFourth;
        Check(await own.Plan(participation.Id, 2026, 12,
                  [new DateOnly(2026, 12, 1), .. original.Skip(1)],
                  original.Select(_ => "Tam").ToArray(), original.Select(_ => false).ToArray(),
                  true, "Aralık planı", [], original.Select(_ => "09:00").ToArray(),
                  original.Select(_ => "17:00").ToArray())
              is BadRequestObjectResult && plan.Version == 1,
            "4 Aralıkta formdan ayın birinci gününe çalışma eklenemez");
        Check(await admin.RequestPlanEdit(plan.Id, "Başlamış ay için düzenleme")
              is ConflictObjectResult && plan.State == "Bekliyor",
            "Ay başladıktan sonra bekleyen plan öğrenciye yeniden gönderilmez");
        clock.Current = originalTime;

        Check(await own.RequestPlanEdit(plan.Id, "Öğrenci değerlendirme isteği") is
                StatusCodeResult { StatusCode: 403 } &&
              await wrongRole.RequestPlanEdit(plan.Id, "Yetkisiz personel isteği") is
                StatusCodeResult { StatusCode: 403 },
            "Öğrenci ve yabancı rol düzenleme kararı veremez");
        Check(await admin.RequestPlanEdit(plan.Id, null) is BadRequestObjectResult &&
              await admin.RequestPlanEdit(plan.Id, "  ") is BadRequestObjectResult &&
              plan.State == "Bekliyor" && plan.Version == 1,
            "Düzenleme gerekçesi zorunlu; geçersiz istek planı değiştirmez");
        Check(await admin.RequestPlanEdit(approved.Id, "Onaylı planı aç") is
                ConflictObjectResult && approved.State == "Onaylandı",
            "Onaylı plan ilk plan düzenleme isteğine kapalıdır");

        var note = "Derssiz Salı gününü seçip gerekçeyi tamamlayınız.";
        Check(await admin.RequestPlanEdit(plan.Id, note) is RedirectToActionResult &&
              plan.State == "Düzenleme İstendi" && plan.Version == 2 &&
              plan.Days.Select(day => day.Date).Order()
                  .SequenceEqual(original.Order()),
            "Sekreter bekleyen ilk planı koruyarak gerekçeli düzenleme ister");
        var requested = await db.PlanRevisions.SingleAsync(r =>
            r.PlanId == plan.Id && r.Version == 2);
        Check(requested.Action == "RevisionRequested" && requested.Reason == note &&
              requested.ActorId == secretary.Id && requested.At == clock.GetUtcNow() &&
              await db.PlanRevisions.AnyAsync(r => r.PlanId == plan.Id &&
                  r.Version == 1 && r.Action == "LegacyBaseline") &&
              await db.Audits.AnyAsync(a => a.Action == "Plan düzenleme istendi" &&
                  a.Record == plan.Id.ToString()),
            "İstek aktör, zaman, sürüm, eski plan ve denetim iziyle saklanır");
        Check(await admin.ApprovePlan(plan.Id, true, null) is ConflictObjectResult &&
              plan.State == "Düzenleme İstendi" &&
              await admin.RequestPlanEdit(plan.Id, note) is ConflictObjectResult,
            "Yeniden gönderilmeden plan onaylanamaz ve ikinci istek açılamaz");

        async Task<IActionResult> Resubmit(ProgramController actor, Guid participationId) =>
            await actor.Plan(participationId, 2026, 12,
                revised, revised.Select(_ => "Tam").ToArray(),
                revised.Select(_ => false).ToArray(), true,
                "Derssiz tarihe yeniden düzenledim", [],
                revised.Select(_ => "09:00").ToArray(),
                revised.Select(_ => "17:00").ToArray());

        Check(await Resubmit(admin, participation.Id) is StatusCodeResult { StatusCode: 403 } &&
              await Resubmit(foreign, participation.Id) is StatusCodeResult { StatusCode: 403 } &&
              plan.State == "Düzenleme İstendi",
            "Yalnız planın öğrencisi yeniden gönderim yapar");
        clock.Current = decemberFourth;
        Check(await Resubmit(own, participation.Id) is BadRequestObjectResult &&
              plan.State == "Düzenleme İstendi" && plan.Version == 2,
            "Ay başladıktan sonra daha önce düzenleme istenmiş plan yeniden gönderilemez");
        clock.Current = originalTime;
        var evidence = new ProgramAttendance { PlannedDayId = plan.Days[0].Id,
            State = "Open", Hours = 0m, At = clock.GetUtcNow() };
        db.Attendance.Add(evidence);
        await db.SaveChangesAsync();
        Check(await Resubmit(own, participation.Id) is BadRequestObjectResult &&
              plan.State == "Düzenleme İstendi" && plan.Version == 2,
            "Devam kanıtı bulunan ilk plan pencereden bağımsız olarak değiştirilemez");
        db.Attendance.Remove(evidence);
        await db.SaveChangesAsync();
        Check(await Resubmit(own, participation.Id) is RedirectToActionResult &&
              plan.State == "Bekliyor" && plan.Version == 3 &&
              plan.Days.Select(day => day.Date).Order()
                  .SequenceEqual(revised.Order()) &&
              await db.PlanRevisions.AnyAsync(r => r.PlanId == plan.Id &&
                  r.Version == 3 && r.Action == "Resubmitted" &&
                  r.ActorId == ownAccount.Id) &&
              await db.Audits.AnyAsync(a => a.Action == "Plan yeniden gönderildi" &&
                  a.Record == plan.Id.ToString()),
            "Öğrenci aynı planı düzenleyip yeni sürümle yeniden gönderir");
        Check(await db.PlanRevisions.CountAsync(r => r.PlanId == plan.Id) == 3 &&
              requested.Reason == note,
            "Önceki sürüm ve sekreter gerekçesi yeniden gönderimden sonra korunur");
        var rendered = (await own.Index(2026, 12, null, null, null, null, null,
            null, null, null, null) as ViewResult)?.Model as ProgramDashboard;
        Check(rendered?.PlanReviewNotes.Any(r => r.PlanId == plan.Id &&
              r.Reason == note && r.Version == 2) == true,
            "Öğrenci görünümü sekreterin tarihli gerekçesini yükler");
        clock.Current = decemberFourth;
        Check(await admin.ApprovePlan(plan.Id, true, "Düzeltme uygun") is
                RedirectToActionResult && plan.State == "Onaylandı" &&
              plan.Version == 4 &&
              await db.PlanRevisions.CountAsync(r => r.PlanId == plan.Id) == 4,
            "Ay başlamadan gönderilmiş plan ay başladıktan sonra onaylanabilir");

        Console.WriteLine($"RESULT: {checks} plan edit request checks passed.");
    }

    private sealed class FrozenClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Current { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Current;
    }
}
