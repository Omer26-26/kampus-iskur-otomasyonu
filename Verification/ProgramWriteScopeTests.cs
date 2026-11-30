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

internal static class ProgramWriteScopeTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool condition, string description)
        {
            if (!condition) throw new Exception("FAIL: " + description);
            Console.WriteLine("PASS: " + description);
            checks++;
        }

        await using var programConnection = new SqliteConnection("Data Source=:memory:");
        await programConnection.OpenAsync();
        await using var accountConnection = new SqliteConnection("Data Source=:memory:");
        await accountConnection.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlite(programConnection).Options);
        await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(accountConnection).Options);
        await db.Database.EnsureCreatedAsync();
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync(
            "CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var clock = new FrozenClock(new DateTimeOffset(2026, 12, 2, 9, 0, 0, TimeSpan.Zero));
        var today = ProgramRules.Today(clock.GetUtcNow());
        var oldDay = new DateOnly(2026, 12, 1);
        var otherUnitDay = new DateOnly(2026, 12, 3);
        var student = new ProgramStudent
        {
            TcNo = "10000009001", StudentNo = "233301901", Name = "Tarihli Yetki Öğrencisi",
            Faculty = ProgramRoles.ProgramFaculty, Department = "Bilgisayar Mühendisliği",
            Email = "write-scope@example.invalid", Phone = "05000000000",
            Iban = "TR000000000000000000000000"
        };
        var upperA = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty, Name = "Yetki A", Code = "SCOPE-A" };
        var childA = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty, Name = "Yetki A Çalışma", Code = "SCOPE-A-1", ParentUnit = upperA };
        var upperB = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty, Name = "Yetki B", Code = "SCOPE-B" };
        var childB = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty, Name = "Yetki B Çalışma", Code = "SCOPE-B-1", ParentUnit = upperB };
        var participation = new Participation { Student = student, Start = new(2026, 11, 1), UnitId = childA.Id, Unit = childA.Name };
        var approved = new MonthlyPlan
        {
            Participation = participation, Year = 2026, Month = 12, State = "Onaylandı", ProfileSnapshot = "{}",
            Days = new[] { oldDay, today, new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 8),
                new DateOnly(2026, 12, 9) }.Select(date => new PlannedDay
                { Date = date, Slot = "Tam", Hours = 7.5m }).ToList()
        };
        var pending = new MonthlyPlan
        {
            Participation = participation, Year = 2027, Month = 1, State = "Bekliyor", ProfileSnapshot = "{}",
            Days = [new PlannedDay { Date = new DateOnly(2027, 1, 4), Slot = "Tam", Hours = 7.5m }]
        };
        var futureLeave = new ProgramLeave
        {
            Participation = participation, Start = new(2026, 12, 10), End = new(2026, 12, 10),
            Type = "İzin", State = "Onaylandı", Days = 1
        };
        var academic = new AcademicEvent
        {
            Participation = participation, Date = new(2026, 12, 10), Kind = "Class",
            Title = "Beyan edilen ders", StartTime = new(10, 0), EndTime = new(11, 0)
        };
        var oldTask = new ProgramTask { Participation = participation, Description = "Önceki birim görevi", Due = oldDay };
        var oldNotice = new ProgramNotice { Participation = participation, Date = oldDay,
            Message = "Önceki birimin devamsızlık bildirimi", State = "Birimde" };
        db.Units.AddRange(upperA, childA, upperB, childB);
        db.Plans.AddRange(approved, pending);
        db.Leaves.Add(futureLeave);
        db.AcademicEvents.Add(academic);
        db.Tasks.Add(oldTask);
        db.Notices.Add(oldNotice);
        db.WeeklyClasses.AddRange(Enumerable.Range(1, 5).Select(weekday =>
            new WeeklyClassDay { Student = student, Weekday = weekday }));

        SqlStaffEntity Staff(string name, string role) => new()
        {
            Id = Guid.NewGuid(), Username = name + "@selcuk.edu.tr", FullName = name,
            Role = role, Faculty = ProgramRoles.ProgramFaculty, IsActive = true
        };
        var secretary = Staff("scope-secretary", ProgramRoles.Secretary);
        var managerA = Staff("scope-manager-a", ProgramRoles.UnitResponsible);
        var managerC = Staff("scope-manager-current", ProgramRoles.UnitResponsible);
        var workerA = Staff("scope-worker-a", ProgramRoles.ResponsibleStaff);
        var workerC = Staff("scope-worker-current", ProgramRoles.ResponsibleStaff);
        accounts.Staff.AddRange(secretary, managerA, managerC, workerA, workerC);
        var studentAccount = new SqlStudentEntity
        {
            Id = Guid.NewGuid(), TcNo = student.TcNo, StudentNo = student.StudentNo,
            StudentEmail = student.Email, Faculty = student.Faculty
        };
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink
        { AccountId = studentAccount.Id, ProgramStudentId = student.Id, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();

        void StudentUnit(ProgramWorkUnit unit, DateOnly from, DateOnly? until) =>
            db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment
            { Participation = participation, UnitId = unit.Id, Kind = "Actual", From = from, Until = until });
        StudentUnit(childA, new(2026, 11, 1), today);
        StudentUnit(childB, otherUnitDay, new(2026, 12, 6));
        StudentUnit(childA, new(2026, 12, 7), new(2026, 12, 8));
        StudentUnit(childB, new(2026, 12, 9), null);
        db.UnitStaffAssignments.AddRange(
            new ProgramUnitStaffAssignment { UnitId = upperA.Id, StaffId = managerA.Id,
                Role = ProgramRoles.UnitResponsible, Period = "2026-2027", From = new(2026, 11, 1), Until = new(2026, 12, 8) },
            new ProgramUnitStaffAssignment { UnitId = upperA.Id, StaffId = managerC.Id,
                Role = ProgramRoles.UnitResponsible, Period = "2026-2027", From = today },
            new ProgramUnitStaffAssignment { UnitId = childA.Id, StaffId = workerA.Id,
                Role = ProgramRoles.ResponsibleStaff, Period = "2026-2027", From = new(2026, 11, 1), Until = new(2026, 12, 8) });
        db.StudentStaffAssignments.Add(new ProgramStudentStaffAssignment
        { Participation = participation, StaffId = workerC.Id, From = today });
        await db.SaveChangesAsync();

        async Task<ProgramController> Controller(Guid actorId, bool staff)
        {
            var session = new MemorySession();
            if (staff)
            {
                session.SetString(LoginController.AdminSessionKey, "true");
                session.SetString("StaffId", actorId.ToString());
            }
            else session.SetString(IskurController.StudentIdKey, actorId.ToString());
            var access = new ProgramAccess(accounts, db, clock);
            Check(await access.Load(session), "Test aktörünün oturumu açıldı");
            var context = new DefaultHttpContext { Session = session };
            var controller = new ProgramController(db, accounts, access, clock)
            { ControllerContext = new ControllerContext { HttpContext = context } };
            controller.TempData = new TempDataDictionary(context, new MemoryTempData());
            return controller;
        }
        var secretaryApi = await Controller(secretary.Id, true);
        var managerAApi = await Controller(managerA.Id, true);
        var managerCApi = await Controller(managerC.Id, true);
        var workerAApi = await Controller(workerA.Id, true);
        var workerCApi = await Controller(workerC.Id, true);
        var studentApi = await Controller(studentAccount.Id, false);
        var oldPlannedDay = approved.Days.Single(day => day.Date == oldDay);

        student.Active = false;
        await db.SaveChangesAsync();
        Check(await workerAApi.MarkAttendance(oldPlannedDay.Id, false, "Pasif öğrenci düzeltmesi") is ConflictObjectResult &&
            !await db.Attendance.AnyAsync(a => a.PlannedDayId == oldPlannedDay.Id),
            "Pasif öğrencinin devamı değiştirilemez");
        Check(await secretaryApi.ApprovePlan(pending.Id, true, null) is ConflictObjectResult && pending.State == "Bekliyor",
            "Pasif öğrencinin bekleyen planı onaylanamaz");
        Check(await workerAApi.Task(participation.Id, "Pasif öğrenci görevi", today) is StatusCodeResult { StatusCode: 403 } &&
            await db.Tasks.CountAsync(t => t.ParticipationId == participation.Id) == 1,
            "Pasif öğrenciye görev atanamaz");
        Check(await studentApi.CancelLeave(futureLeave.Id) is ConflictObjectResult && futureLeave.State == "Onaylandı",
            "Pasif öğrenci iznini iptal edemez");
        Check(await studentApi.DeleteAcademicEvent(academic.Id) is ConflictObjectResult &&
            await db.AcademicEvents.AnyAsync(e => e.Id == academic.Id),
            "Pasif öğrenci ders beyanını silemez");

        student.Active = true;
        participation.End = new DateOnly(2026, 11, 30);
        await db.SaveChangesAsync();
        Check(await workerAApi.MarkAttendance(oldPlannedDay.Id, false, "Biten katılım düzeltmesi") is ConflictObjectResult &&
            !await db.Attendance.AnyAsync(a => a.PlannedDayId == oldPlannedDay.Id),
            "Katılım sonrası devam kararı yazılamaz");
        Check(await secretaryApi.ApprovePlan(pending.Id, true, null) is ConflictObjectResult && pending.State == "Bekliyor",
            "Katılım sonrasına düşen bekleyen plan onaylanamaz");
        Check(await workerAApi.Task(participation.Id, "Biten katılım görevi", today) is StatusCodeResult { StatusCode: 403 },
            "Katılım sonrası güne görev atanamaz");
        Check(await studentApi.CancelLeave(futureLeave.Id) is ConflictObjectResult && futureLeave.State == "Onaylandı" &&
            await db.LeaveMovements.CountAsync() == 0,
            "Biten katılımın izni iptal edilip hak iadesi yazılamaz");
        Check(await studentApi.DeleteAcademicEvent(academic.Id) is ConflictObjectResult &&
            await db.AcademicEvents.AnyAsync(e => e.Id == academic.Id),
            "Biten katılımın ders beyanı silinemez");

        participation.End = null;
        await db.SaveChangesAsync();
        Check(await workerAApi.Task(participation.Id, "Başka birimin gelecek görevi", otherUnitDay)
            is StatusCodeResult { StatusCode: 403 } && await db.Tasks.CountAsync() == 1,
            "Personel gelecek başka birimin tarihine görev yazamaz");
        Check(await workerAApi.Task(participation.Id, "Bugünkü birim görevi", today)
            is RedirectToActionResult && await db.Tasks.CountAsync() == 2,
            "Personel kendi tarihindeki görevi yazabilir");
        Check(await workerCApi.Evaluate(oldTask.Id, "Geçmiş görevi değerlendirme", true)
            is StatusCodeResult { StatusCode: 403 } && !await db.Evaluations.AnyAsync(e => e.TaskId == oldTask.Id),
            "Bugün atanan personel önceki görev tarihini değerlendiremez");
        Check(await workerAApi.Evaluate(oldTask.Id, "Yetkili görev değerlendirmesi", true)
            is RedirectToActionResult && await db.Evaluations.AnyAsync(e => e.TaskId == oldTask.Id),
            "Görev tarihinde yetkili personel değerlendirme yapabilir");
        Check(await workerCApi.Notify(participation.Id, oldDay, "Eski birim devamsızlığı")
            is StatusCodeResult { StatusCode: 403 } && await db.Notices.CountAsync() == 1,
            "Bugün atanan personel önceki güne devamsızlık bildirimi yazamaz");
        Check(await workerAApi.Notify(participation.Id, new DateOnly(2026, 11, 30), "Plansız gün")
            is ConflictObjectResult && await db.Notices.CountAsync() == 1,
            "Onaysız çalışma gününe devamsızlık bildirimi yazılamaz");
        Check(await workerAApi.Notify(participation.Id, oldDay, "Onaylı gündeki devamsızlık")
            is RedirectToActionResult && await db.Notices.CountAsync() == 2,
            "Tarihli yetkili onaylı gün için bildirim yapabilir");
        Check(await managerCApi.Escalate(oldNotice.Id, "Önceki birim bildirimi")
            is StatusCodeResult { StatusCode: 403 } && oldNotice.State == "Birimde",
            "Bugünkü birim sorumlusu eski bildirim tarihini devralamaz");
        Check(await managerAApi.Escalate(oldNotice.Id, "Tarihli yetkili bildirimi")
            is RedirectToActionResult && oldNotice.State == "Sekreterlikte",
            "Bildirim tarihindeki birim sorumlusu üst mercie taşıyabilir");
        Check(await secretaryApi.ApprovePlan(pending.Id, true, null) is RedirectToActionResult &&
            pending.State == "Onaylandı", "Geçerli katılımın bekleyen planı onaylanabilir");
        Check(await workerAApi.MarkAttendance(oldPlannedDay.Id, false, "Yetkili tarihli yoklama")
            is RedirectToActionResult && await db.Attendance.AnyAsync(a => a.PlannedDayId == oldPlannedDay.Id),
            "Geçerli geçmiş günün devamı tarihli yetkili tarafından karara bağlanır");

        var leaveWeek = new[] { new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 8), new DateOnly(2026, 12, 9) };
        db.Leaves.AddRange(leaveWeek.Select(date => new ProgramLeave
        { Participation = participation, Start = date, End = date, Type = "İzin", State = "Onaylandı", Days = 1 }));
        await db.SaveChangesAsync();
        Check(await managerAApi.ResolveThreeLeaveWeek(participation.Id, leaveWeek[0],
                "Başka birime geçen günün iznini düzeltme") is StatusCodeResult { StatusCode: 403 } &&
            approved.Days.Count(day => leaveWeek.Contains(day.Date)) == 3 &&
            await db.LeaveMovements.CountAsync() == 0,
            "Birim sorumlusu üç günlük düzeltmede başka birimin gününü silemez");
        Check(await secretaryApi.ResolveThreeLeaveWeek(participation.Id, leaveWeek[0],
                "Üç izinli gün için idari düzeltme") is RedirectToActionResult &&
            approved.Days.Count(day => leaveWeek.Contains(day.Date)) == 1 &&
            await db.LeaveMovements.CountAsync() == 2,
            "Sekreter üç izinli günün ikisini gerekçeyle düzeltebilir");
        Check(await studentApi.CancelLeave(futureLeave.Id) is RedirectToActionResult &&
            futureLeave.State == "İptal edildi", "Aktif katılımın gelecekteki izni iptal edilebilir");
        Check(await studentApi.DeleteAcademicEvent(academic.Id) is RedirectToActionResult &&
            !await db.AcademicEvents.AnyAsync(e => e.Id == academic.Id),
            "Aktif katılımın ders beyanı silinebilir");
        Console.WriteLine($"RESULT: {checks} program write scope checks passed.");
    }
}
