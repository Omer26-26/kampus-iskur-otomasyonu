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

internal static class LeaveNotificationTests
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

        var clock = new FrozenClock(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(3)));
        var student = new ProgramStudent
        {
            TcNo = "10000008001", StudentNo = "233301801", Name = "İzin Bildirim Öğrencisi",
            Faculty = ProgramRoles.ProgramFaculty, Department = "Bilgisayar Mühendisliği",
            Email = "leave-notice@example.invalid"
        };
        var period = new Participation { Student = student, Start = new(2026, 11, 1) };
        var upper = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "İzin üst birim", Code = "LEAVE-UPPER" };
        var child = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "İzin çalışma birimi", Code = "LEAVE-CHILD", ParentUnit = upper };
        var dates = new[] { new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 8),
            new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 14) };
        db.Plans.Add(new MonthlyPlan
        {
            Participation = period, Year = 2026, Month = 12, State = "Onaylandı",
            Days = dates.Select(date => new PlannedDay { Date = date, Slot = "Tam",
                Hours = 7.5m }).ToList()
        });
        db.Units.AddRange(upper, child);
        await db.SaveChangesAsync();

        var worker = new SqlStaffEntity { Id = Guid.NewGuid(), Username = "leave-worker@selcuk.edu.tr",
            FullName = "Sorumlu Personel", Role = ProgramRoles.ResponsibleStaff,
            Faculty = ProgramRoles.ProgramFaculty, IsActive = true };
        var manager = new SqlStaffEntity { Id = Guid.NewGuid(), Username = "leave-manager@selcuk.edu.tr",
            FullName = "Birim Sorumlusu", Role = ProgramRoles.UnitResponsible,
            Faculty = ProgramRoles.ProgramFaculty, IsActive = true };
        var unrelated = new SqlStaffEntity { Id = Guid.NewGuid(), Username = "leave-other@selcuk.edu.tr",
            FullName = "Başka Birim", Role = ProgramRoles.UnitResponsible,
            Faculty = ProgramRoles.ProgramFaculty, IsActive = true };
        var secretary = new SqlStaffEntity { Id = Guid.NewGuid(), Username = "leave-secretary@selcuk.edu.tr",
            FullName = "Fakülte Sekreteri", Role = ProgramRoles.Secretary,
            Faculty = ProgramRoles.ProgramFaculty, IsActive = true };
        var studentAccount = new SqlStudentEntity { Id = Guid.NewGuid(), TcNo = student.TcNo,
            StudentNo = student.StudentNo, StudentEmail = student.Email, Faculty = student.Faculty };
        accounts.Staff.AddRange(worker, manager, unrelated, secretary);
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink { AccountId = studentAccount.Id,
            ProgramStudentId = student.Id, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();

        db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment
        {
            ParticipationId = period.Id, UnitId = child.Id, Kind = "Actual",
            From = new(2026, 12, 1), Until = dates[1], AssignedBy = manager.Id
        });
        db.StudentStaffAssignments.Add(new ProgramStudentStaffAssignment
        {
            ParticipationId = period.Id, StaffId = worker.Id, From = new(2026, 12, 1),
            Until = dates[0], AssignedBy = manager.Id
        });
        db.UnitStaffAssignments.Add(new ProgramUnitStaffAssignment
        {
            UnitId = upper.Id, StaffId = manager.Id, Role = ProgramRoles.UnitResponsible,
            Period = "2026-2027", From = new(2026, 12, 1), Until = dates[1],
            AssignedBy = manager.Id
        });
        await db.SaveChangesAsync();

        var session = new MemorySession();
        session.SetString(IskurController.StudentIdKey, studentAccount.Id.ToString());
        var access = new ProgramAccess(accounts, db, clock);
        check(await access.Load(session), "İzin bildirimi öğrenci oturumu doğrulandı");
        var controller = new ProgramController(db, accounts, access, clock)
        { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = session } } };
        controller.TempData = new TempDataDictionary(controller.HttpContext, new MemoryTempData());

        var firstResult = await controller.TakeLeave(period.Id, dates[0], "Ders dışı kişisel izin");
        check(firstResult is RedirectToActionResult { RouteValues: { } route } &&
              route["view"]?.ToString() == "leave" &&
              route["year"]?.ToString() == dates[0].Year.ToString() &&
              route["month"]?.ToString() == dates[0].Month.ToString(),
            "İzin doğrudan alınır ve aynı ayın izin takvimine dönülür");
        var first = await db.Leaves.SingleAsync(l => l.Start == dates[0]);
        var firstMessage = await db.Set<ProgramMessage>().SingleAsync();
        check(firstMessage.RecipientId == worker.Id &&
              firstMessage.RecipientRole == ProgramRoles.ResponsibleStaff &&
              firstMessage.RelatedKind == "Leave" && firstMessage.RelatedRecordId == first.Id &&
              firstMessage.ParticipationId == period.Id &&
              firstMessage.SenderId == studentAccount.Id,
            "İzin tarihindeki bireysel Sorumlu Personel aynı kayıtla bildirilir");

        check(await controller.TakeLeave(period.Id, dates[1], "Ailevi sebeple izin kullanımı")
              is RedirectToActionResult, "Sorumlu personel ataması bitince izin alınır");
        var second = await db.Leaves.SingleAsync(l => l.Start == dates[1]);
        var secondMessage = await db.Set<ProgramMessage>().SingleAsync(m => m.RelatedRecordId == second.Id);
        check(secondMessage.RecipientId == manager.Id &&
              secondMessage.RecipientRole == ProgramRoles.UnitResponsible &&
              secondMessage.UnitId == upper.Id &&
              !await db.Set<ProgramMessage>().AnyAsync(m => m.RecipientId == unrelated.Id),
            "Sorumlu personel yoksa fiilî birimin tarihli Birim Sorumlusu bilgilendirilir");

        check(await controller.TakeLeave(period.Id, dates[2], "Üçüncü gün için izin isteği")
              is RedirectToActionResult, "Kişisel ve birim ataması yokken doğrudan izin sürer");
        var third = await db.Leaves.SingleAsync(l => l.Start == dates[2]);
        var thirdMessage = await db.Set<ProgramMessage>().SingleAsync(m => m.RelatedRecordId == third.Id);
        check(thirdMessage.RecipientId == secretary.Id &&
              thirdMessage.RecipientRole == ProgramRoles.Secretary &&
              thirdMessage.ParticipationId == period.Id,
            "Atama yoksa etkin Teknoloji Fakültesi sekreterine bildirilir");

        secretary.IsActive = false;
        await accounts.SaveChangesAsync();
        check(await controller.TakeLeave(period.Id, dates[3], "Dördüncü gün için izin isteği")
              is ConflictObjectResult &&
              await db.Leaves.CountAsync() == 3 && await db.Set<ProgramMessage>().CountAsync() == 3 &&
              await db.LeaveMovements.CountAsync() == 3,
            "Hiçbir etkin bildirim alıcısı yoksa izin ve hak hareketi oluşmaz");
    }
}
