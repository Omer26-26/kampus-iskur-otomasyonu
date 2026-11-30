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

internal static class TrainingPreviewTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool value, string name)
        {
            if (!value) throw new Exception("FAIL " + name);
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

        var date = new DateOnly(2026, 12, 7);
        Participation AddParticipant(int number, string faculty = TrainingRules.ProgramFaculty,
            bool active = true, DateOnly? end = null)
        {
            var student = new ProgramStudent
            {
                TcNo = $"{10000000000L + number}", StudentNo = $"233301{number:000}",
                Name = $"Öğrenci {number:000}", Faculty = faculty, Department = "Test",
                Email = $"training-preview-{number}@example.invalid", Active = active
            };
            var participation = new Participation { Student = student,
                Start = new(2026, 11, 1), End = end ?? new DateOnly(2027, 3, 31) };
            db.Participations.Add(participation);
            return participation;
        }
        void AddPlan(Participation participation, bool approved = true)
            => db.Plans.Add(new MonthlyPlan { Participation = participation, Year = date.Year,
                Month = date.Month, State = approved ? "Onaylandı" : "Bekliyor",
                Days = [new PlannedDay { Date = date, Hours = 7.5m }] });
        void AddLeave(Participation participation, bool approved = true)
            => db.Leaves.Add(new ProgramLeave { Participation = participation,
                Start = date, End = date, Type = "İzin", Days = 1m,
                State = approved ? "Onaylandı" : "Bekliyor", Reason = "Sentetik izin" });

        var both = AddParticipant(901);
        AddPlan(both); AddLeave(both);
        var workOnly = AddParticipant(902);
        AddPlan(workOnly);
        var leaveOnly = AddParticipant(903);
        AddLeave(leaveOnly);
        var clear = AddParticipant(904);
        AddPlan(clear, approved: false); AddLeave(clear, approved: false);
        var inactive = AddParticipant(905, active: false);
        AddPlan(inactive);
        var otherFaculty = AddParticipant(906, faculty: "Fen Fakültesi");
        AddPlan(otherFaculty);
        var ended = AddParticipant(907, end: new DateOnly(2026, 11, 30));
        AddPlan(ended);
        await db.SaveChangesAsync();

        var secretary = new SqlStaffEntity { Id = Guid.NewGuid(),
            Username = "training-preview-secretary@selcuk.edu.tr", FullName = "Sekreter",
            Role = ProgramRoles.Secretary, Faculty = TrainingRules.ProgramFaculty, IsActive = true };
        var studentAccount = new SqlStudentEntity { Id = Guid.NewGuid(), StudentNo = both.Student.StudentNo,
            TcNo = both.Student.TcNo, StudentEmail = both.Student.Email,
            Faculty = both.Student.Faculty };
        accounts.Staff.Add(secretary);
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink { AccountId = studentAccount.Id,
            ProgramStudentId = both.StudentId, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();

        var clock = new FrozenClock(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(3)));
        var secretarySession = new MemorySession();
        secretarySession.SetString(LoginController.AdminSessionKey, "true");
        secretarySession.SetString("StaffId", secretary.Id.ToString());
        var secretaryAccess = new ProgramAccess(accounts, db, clock);
        Check(await secretaryAccess.Load(secretarySession), "Secretary preview actor loaded");
        var controller = new TrainingController(db, secretaryAccess, clock)
        { ControllerContext = new ControllerContext
            { HttpContext = new DefaultHttpContext { Session = secretarySession } } };
        controller.TempData = new TempDataDictionary(controller.HttpContext, new MemoryTempData());

        var result = await controller.Preview(date) as ViewResult;
        var preview = result?.Model as TrainingPreviewViewModel;
        Check(preview is { ActiveParticipantCount: 4, ApprovedWorkCount: 2,
            ApprovedLeaveCount: 2, AffectedParticipantCount: 3 },
            "Only active Technology participants and approved records count");
        Check(preview!.Students.Count == 3 &&
              preview.Students.Single(s => s.StudentNo == both.Student.StudentNo)
                  is { HasApprovedWork: true, HasApprovedLeave: true } &&
              preview.Students.All(s => s.StudentNo != inactive.Student.StudentNo &&
                  s.StudentNo != otherFaculty.Student.StudentNo &&
                  s.StudentNo != ended.Student.StudentNo),
            "Affected list includes both conflict flags and excludes inactive or out-of-scope students");
        Check(typeof(TrainingPreviewStudent).GetProperties().Select(p => p.Name)
                .OrderBy(n => n).SequenceEqual(new[]
                    { "HasApprovedLeave", "HasApprovedWork", "Name", "StudentNo" }),
            "Preview student contract excludes TC and IBAN");
        Check(await db.Trainings.CountAsync() == 0 && await db.Audits.CountAsync() == 0 &&
              await db.Plans.CountAsync() == 6 && await db.Leaves.CountAsync() == 3,
            "Preview makes no training, plan, leave or audit writes");
        Check(await controller.Preview(default) is BadRequestObjectResult,
            "Missing preview date rejected");

        var studentSession = new MemorySession();
        studentSession.SetString(IskurController.StudentIdKey, studentAccount.Id.ToString());
        var studentAccess = new ProgramAccess(accounts, db, clock);
        Check(await studentAccess.Load(studentSession), "Student preview actor loaded");
        var studentController = new TrainingController(db, studentAccess, clock)
        { ControllerContext = new ControllerContext
            { HttpContext = new DefaultHttpContext { Session = studentSession } } };
        Check(await studentController.Preview(date) is StatusCodeResult { StatusCode: 403 },
            "Student cannot inspect secretary conflict roster");

        for (var number = 100; number < 152; number++) AddPlan(AddParticipant(number));
        await db.SaveChangesAsync();
        var capped = (await controller.Preview(date) as ViewResult)?.Model as TrainingPreviewViewModel;
        Check(capped is { ActiveParticipantCount: 56, ApprovedWorkCount: 54,
            ApprovedLeaveCount: 2, AffectedParticipantCount: 55, UnlistedCount: 5 }
              && capped.Students.Count == 50,
            "Preview counts all affected participants but caps the displayed roster at 50");
        var index = (await controller.Index("2026-12", null, date) as ViewResult)?.Model
            as TrainingPageViewModel;
        Check(index?.DraftDate == date, "Return to announcement form preserves proposed date");
        Check(await controller.Create(date, "İş sağlığı eğitimi", "Çakışmalar incelendi")
              is RedirectToActionResult && await db.Trainings.CountAsync() == 1,
            "Preview does not automatically prevent secretary announcement");
        Console.WriteLine($"RESULT: {checks} training preview checks passed.");
    }
}
