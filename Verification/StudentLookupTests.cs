using System.Text.Json;
using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

internal static class StudentLookupTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("FAIL: " + name);
            checks++;
        }

        await using var programConnection = new SqliteConnection("Data Source=:memory:");
        await programConnection.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlite(programConnection).Options);
        await db.Database.EnsureCreatedAsync();
        await using var accountConnection = new SqliteConnection("Data Source=:memory:");
        await accountConnection.OpenAsync();
        await using var accounts = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(accountConnection).Options);
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync(
            "CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        Participation Participant(string number, string name, string faculty) => new()
        {
            Student = new ProgramStudent
            {
                StudentNo = number, TcNo = "1000000" + number[^4..], Name = name,
                Faculty = faculty, Department = "Bilgisayar Mühendisliği",
                Email = number + "@example.invalid"
            },
            Start = new DateOnly(2026, 9, 1)
        };
        var first = Participant("233301951", "Birinci Öğrenci", ProgramRoles.ProgramFaculty);
        var second = Participant("233301952", "İkinci Öğrenci", ProgramRoles.ProgramFaculty);
        var outside = Participant("233301953", "Başka Fakülte Öğrencisi", "Fen Fakültesi");
        var unstarted = new ProgramStudent
        {
            StudentNo = "233301954", TcNo = "10000009554", Name = "Üçüncü Aday",
            Faculty = ProgramRoles.ProgramFaculty, Department = "Bilgisayar Mühendisliği",
            Email = "233301954@example.invalid"
        };
        var unit = new ProgramWorkUnit
        {
            Name = "Test Birimi", Code = "LOOKUP", Faculty = ProgramRoles.ProgramFaculty
        };
        first.UnitId = unit.Id;
        first.Unit = "Eski Birim";
        first.End = new DateOnly(2027, 1, 1);
        db.Units.Add(unit);
        db.Students.Add(unstarted);
        db.Participations.AddRange(first, second, outside);
        await db.SaveChangesAsync();

        var secretary = new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = "lookup-secretary@selcuk.edu.tr",
            FullName = "Sekreter", Role = ProgramRoles.Secretary,
            Faculty = ProgramRoles.ProgramFaculty, IsActive = true
        };
        var unitManager = new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = "lookup-manager@selcuk.edu.tr",
            FullName = "Birim Sorumlusu", Role = ProgramRoles.UnitResponsible,
            Faculty = ProgramRoles.ProgramFaculty, IsActive = true
        };
        var studentAccount = new SqlStudentEntity
        {
            StudentNo = first.Student.StudentNo, TcNo = first.Student.TcNo,
            StudentEmail = first.Student.Email, Faculty = first.Student.Faculty
        };
        accounts.Staff.AddRange(secretary, unitManager);
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink
        {
            AccountId = studentAccount.Id, ProgramStudentId = first.StudentId,
            MemberId = Guid.NewGuid()
        });
        await accounts.SaveChangesAsync();

        var today = new DateOnly(2026, 12, 2);
        db.UnitStaffAssignments.Add(new ProgramUnitStaffAssignment
        {
            UnitId = unit.Id, StaffId = unitManager.Id, Role = ProgramRoles.UnitResponsible,
            Period = "2026-2027", From = today.AddDays(-5), AssignedBy = secretary.Id
        });
        db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment
        {
            ParticipationId = first.Id, UnitId = unit.Id, Kind = "Actual",
            From = today.AddDays(-5), AssignedBy = secretary.Id
        });
        db.Tasks.Add(new ProgramTask
        {
            ParticipationId = first.Id, AssignedBy = unitManager.Id,
            Description = "Gelecek haftanın görevi", Due = today.AddDays(7)
        });
        await db.SaveChangesAsync();

        var clock = new FrozenClock(new DateTimeOffset(2026, 12, 2, 10, 0, 0,
            TimeSpan.FromHours(3)));
        ProgramStudentLookupController Controller(ISession session) => new(
            db, new ProgramAccess(accounts, db, clock))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { Session = session }
            }
        };
        static IReadOnlyList<Guid> ResultIds(IActionResult result)
        {
            if (result is not JsonResult json) throw new Exception("Search did not return JSON");
            using var document = JsonDocument.Parse(JsonSerializer.Serialize(json.Value));
            return document.RootElement.EnumerateArray()
                .Select(row => row.GetProperty("id").GetGuid()).ToArray();
        }

        var secretarySession = new MemorySession();
        secretarySession.SetString(LoginController.AdminSessionKey, "true");
        secretarySession.SetString("StaffId", secretary.Id.ToString());
        var secretaryApi = Controller(secretarySession);
        Check(ResultIds(await secretaryApi.Search("Öğrenci", CancellationToken.None))
            .Order().SequenceEqual(new[] { first.Id, second.Id }.Order()),
            "Secretary search includes only program faculty students");
        var importedResult = await secretaryApi.Search("Üçüncü", CancellationToken.None) as JsonResult;
        using (var importedJson = JsonDocument.Parse(JsonSerializer.Serialize(importedResult?.Value)))
        {
            var row = importedJson.RootElement.EnumerateArray().Single();
            Check(row.GetProperty("id").ValueKind == JsonValueKind.Null &&
                row.GetProperty("studentId").GetGuid() == unstarted.Id,
                "Secretary search includes imported students without participation");
        }
        Check(await secretaryApi.Detail(outside.Id, null, CancellationToken.None) is NotFoundResult,
            "Secretary cannot open a student outside the program faculty");
        Check(await secretaryApi.Detail(null, null, CancellationToken.None, unstarted.Id)
            is PartialViewResult { Model: StudentProfileQuickDetail },
            "Secretary can open an imported student before participation starts");
        Check(await secretaryApi.Detail(null, null, CancellationToken.None, outside.StudentId)
            is NotFoundResult,
            "Secretary cannot inspect an outside-faculty student by profile ID");

        var managerSession = new MemorySession();
        managerSession.SetString(LoginController.AdminSessionKey, "true");
        managerSession.SetString("StaffId", unitManager.Id.ToString());
        var managerApi = Controller(managerSession);
        Check(ResultIds(await managerApi.Search("Öğrenci", CancellationToken.None))
            .SequenceEqual(new[] { first.Id }),
            "Unit manager search is limited to dated unit assignments");
        Check(await managerApi.Detail(second.Id, null, CancellationToken.None) is NotFoundResult,
            "Unit manager cannot open an unassigned student");
        Check(await managerApi.Detail(null, null, CancellationToken.None, unstarted.Id)
            is NotFoundResult,
            "Unit manager cannot open an unstarted profile");

        var studentSession = new MemorySession();
        studentSession.SetString(IskurController.StudentIdKey, studentAccount.Id.ToString());
        var studentApi = Controller(studentSession);
        Check(ResultIds(await studentApi.Search("Öğrenci", CancellationToken.None))
            .SequenceEqual(new[] { first.Id }),
            "Student search returns only the student's own participation");
        Check(await studentApi.Detail(second.Id, null, CancellationToken.None) is NotFoundResult,
            "Student cannot open another student's detail");
        Check(await studentApi.Detail(null, null, CancellationToken.None, unstarted.Id)
            is NotFoundResult,
            "Student cannot open an imported profile");
        Check(await studentApi.Detail(first.Id, null, CancellationToken.None) is PartialViewResult
            { Model: StudentQuickDetail detail } && detail.StudentId == first.StudentId &&
            detail.Unit == unit.Name && detail.OpenTasks == 1 && detail.End > today,
            "Student detail uses dated unit, future task and scheduled participation end");
        Check(!new[] { typeof(StudentQuickDetail), typeof(StudentProfileQuickDetail) }
            .SelectMany(type => type.GetProperties()).Any(property =>
                property.Name is "TcNo" or "Iban" or "Phone" or "Email"),
            "Quick detail does not serialize sensitive identifiers or contact fields");

        var anonymousApi = Controller(new MemorySession());
        Check(await anonymousApi.Detail(first.Id, null, CancellationToken.None) is UnauthorizedResult,
            "Anonymous detail request is denied");
        Console.WriteLine($"Student lookup: {checks} checks passed.");
    }
}
