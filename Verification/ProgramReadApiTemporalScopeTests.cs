using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

internal static class ProgramReadApiTemporalScopeTests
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

        var clock = new FixedClock(new DateTimeOffset(2026, 11, 22, 10, 0, 0, TimeSpan.FromHours(3)));
        var unit = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Tarihli API birimi", Code = "API-TEMP" };
        var student = new ProgramStudent { TcNo = "10000009001", StudentNo = "233301901",
            Name = "Tarihli API Öğrencisi", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Bilgisayar", Email = "temporal-api@example.invalid" };
        var period = new Participation { Student = student, Start = new(2026, 11, 1), UnitId = unit.Id };
        var early = new DateOnly(2026, 11, 5);
        var late = new DateOnly(2026, 11, 24);
        var plan = new MonthlyPlan { Participation = period, Year = 2026, Month = 11,
            State = "Onaylandı", Days = [new PlannedDay { Date = early, Slot = "Tam", Hours = 7.5m },
                new PlannedDay { Date = late, Slot = "Tam", Hours = 7.5m }] };
        var earlyTraining = new ProgramTraining { Faculty = ProgramRoles.ProgramFaculty,
            Date = early, Title = "Önceki birim eğitimi" };
        var lateTraining = new ProgramTraining { Faculty = ProgramRoles.ProgramFaculty,
            Date = late, Title = "Güncel birim eğitimi" };
        db.Units.Add(unit);
        db.Plans.Add(plan);
        db.Leaves.AddRange(new ProgramLeave { Participation = period, Start = early, End = early,
                State = "Onaylandı", Type = "İzin", Days = 1, Reason = "Eski birim izni" },
            new ProgramLeave { Participation = period, Start = new(2026, 11, 10),
                End = new(2026, 11, 13), State = "Onaylandı", Type = "Sağlık raporu",
                Days = 4, Reason = "Atama sınırını geçen özel kayıt" },
            new ProgramLeave { Participation = period, Start = late, End = late,
                State = "Onaylandı", Type = "İzin", Days = 1, Reason = "Güncel birim izni" });
        db.AcademicEvents.AddRange(new AcademicEvent { Participation = period, Date = early,
                Kind = "Class", Title = "Eski tarih dersi", StartTime = new(9, 0), EndTime = new(10, 0) },
            new AcademicEvent { Participation = period, Date = late,
                Kind = "Class", Title = "Güncel tarih dersi", StartTime = new(9, 0), EndTime = new(10, 0) });
        db.Trainings.AddRange(earlyTraining, lateTraining);
        await db.SaveChangesAsync();
        foreach (var day in plan.Days)
            db.Attendance.Add(new ProgramAttendance { PlannedDayId = day.Id, State = "Corrected",
                Hours = 7.5m, At = new DateTimeOffset(day.Date.ToDateTime(new TimeOnly(9, 0)),
                    TimeSpan.FromHours(3)) });
        db.TrainingAttendance.AddRange(new TrainingAttendance { ParticipationId = period.Id,
                TrainingId = earlyTraining.Id, VerifiedBy = Guid.NewGuid() },
            new TrainingAttendance { ParticipationId = period.Id,
                TrainingId = lateTraining.Id, VerifiedBy = Guid.NewGuid() });

        var secretary = Staff("api-temporal-secretary", ProgramRoles.Secretary);
        var unitResponsible = Staff("api-temporal-unit", ProgramRoles.UnitResponsible);
        var responsibleStaff = Staff("api-temporal-staff", ProgramRoles.ResponsibleStaff);
        SqlStaffEntity Staff(string name, string role) => new() { Id = Guid.NewGuid(),
            Username = name + "@selcuk.edu.tr", Role = role,
            Faculty = ProgramRoles.ProgramFaculty, IsActive = true };
        accounts.Staff.AddRange(secretary, unitResponsible, responsibleStaff);
        await accounts.SaveChangesAsync();
        var from = new DateOnly(2026, 11, 12);
        var assignment = new ProgramStudentUnitAssignment { ParticipationId = period.Id,
            UnitId = unit.Id, Kind = "Actual", From = from, AssignedBy = secretary.Id };
        db.StudentUnitAssignments.Add(assignment);
        db.UnitStaffAssignments.AddRange(
            new ProgramUnitStaffAssignment { UnitId = unit.Id, StaffId = unitResponsible.Id,
                Role = ProgramRoles.UnitResponsible, Period = "2026-2027", From = from,
                AssignedBy = secretary.Id },
            new ProgramUnitStaffAssignment { UnitId = unit.Id, StaffId = responsibleStaff.Id,
                Role = ProgramRoles.ResponsibleStaff, Period = "2026-2027", From = from,
                AssignedBy = secretary.Id });
        await db.SaveChangesAsync();

        async Task<ProgramReadApiController> Api(SqlStaffEntity staff)
        {
            var session = new MemorySession();
            session.SetString(LoginController.AdminSessionKey, "true");
            session.SetString("StaffId", staff.Id.ToString());
            var access = new ProgramAccess(accounts, db, clock);
            check(await access.Load(session), $"{staff.Role} tarihli API aktörü giriş yaptı");
            return new ProgramReadApiController(db, access)
            { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = session } } };
        }

        var secretaryApi = await Api(secretary);
        var secretaryPlans = (await secretaryApi.Plans(student.Id, 2026, 11) as OkObjectResult)?.Value
            as ProgramApiMonthPlans;
        check(secretaryPlans?.Plans.Single().Days.Count == 2,
            "Sekreter fakülteye ait geçmiş ve güncel plan tarihlerini görür");
        var secretaryLeaves = (await secretaryApi.Leaves(student.Id) as OkObjectResult)?.Value
            as List<ProgramApiLeave>;
        check(secretaryLeaves?.Any(l => l.Start == late && l.Reason == "Güncel birim izni") == true,
            "Sekreter izin gerekçesini denetim kapsamında görür");

        var unitApi = await Api(unitResponsible);
        var unitPlans = (await unitApi.Plans(student.Id, 2026, 11) as OkObjectResult)?.Value
            as ProgramApiMonthPlans;
        check(unitPlans?.Plans.Single().Days.Single().Date == late,
            "Birim sorumlusu yalnız atama tarihindeki plan gününü görür");
        var unitAttendance = (await unitApi.Attendance(student.Id, 2026, 11) as OkObjectResult)?.Value
            as ProgramApiMonthAttendance;
        check(unitAttendance?.Days.Single().Date == late,
            "Birim sorumlusu önceki birimin devam kaydını göremez");
        var unitLeaves = (await unitApi.Leaves(student.Id) as OkObjectResult)?.Value
            as List<ProgramApiLeave>;
        check(unitLeaves?.Single().Start == late && unitLeaves.Single().Reason == "",
            "Birim sorumlusu yalnız kendi tarihindeki izin durumunu görür; özel gerekçeyi görmez");
        var unitClasses = (await unitApi.AcademicEvents(student.Id, 2026, 11) as OkObjectResult)?.Value
            as List<ProgramApiAcademicEvent>;
        check(unitClasses?.Single().Date == late,
            "Birim sorumlusu önceki birimin saatli dersini göremez");
        var unitTrainings = (await unitApi.Trainings(student.Id, 2026, 11) as OkObjectResult)?.Value
            as ProgramApiTraining[];
        check(unitTrainings?.Single().Date == late && unitTrainings[0].Verified,
            "Birim sorumlusu yalnız kendi tarihindeki eğitim doğrulamasını görür");

        var responsibleApi = await Api(responsibleStaff);
        var responsiblePlans = (await responsibleApi.Plans(student.Id, 2026, 11) as OkObjectResult)?.Value
            as ProgramApiMonthPlans;
        check(responsiblePlans?.Plans.Single().Days.Single().Date == late,
            "Sorumlu personelin tarihsel plan kapsamı birim atamasıyla eşleşir");

        var todayEvent = new AcademicEvent { ParticipationId = period.Id,
            Date = new(2026, 11, 22), Kind = "Exam", Title = "Bugünkü sınav",
            StartTime = new(13, 0), EndTime = new(14, 0) };
        db.AcademicEvents.Add(todayEvent);
        db.StudentUnitAssignments.Remove(assignment);
        await db.SaveChangesAsync();
        check((await unitApi.Students() as OkObjectResult)?.Value is List<ProgramApiStudent> current &&
            current.Single().Id == student.Id,
            "Eski UnitId kaydı yalnız bugünün öğrenci listesi için güvenli geri dönüş sağlar");
        check(await unitApi.Plans(student.Id, 2026, 11) is NotFoundResult,
            "Eski değişebilir UnitId değeri geçmiş plan tarihlerini açmaz");
        var legacyEvents = (await unitApi.AcademicEvents(student.Id, 2026, 11) as OkObjectResult)?.Value
            as List<ProgramApiAcademicEvent>;
        check(legacyEvents?.Single().Date == todayEvent.Date,
            "Eski UnitId yalnız bugünün akademik kaydını açar, diğer günleri açmaz");
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
