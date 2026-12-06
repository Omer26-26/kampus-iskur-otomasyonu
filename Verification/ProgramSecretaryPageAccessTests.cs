using System.Text.Json;
using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

internal static class ProgramSecretaryPageAccessTests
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
        await using var accountConnection = new SqliteConnection("Data Source=:memory:");
        await accountConnection.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlite(programConnection).Options);
        await using var accounts = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(accountConnection).Options);
        await db.Database.EnsureCreatedAsync();
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync("""
            CREATE TABLE OgrenciHesapBaglantilari
            (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)
            """);

        SqlStaffEntity Staff(string name, string role, string faculty = ProgramRoles.ProgramFaculty)
            => new()
            {
                Id = Guid.NewGuid(), Username = name + "@selcuk.edu.tr",
                FullName = name, Role = role, Faculty = faculty, IsActive = true
            };
        var secretary = Staff("secretary-page", ProgramRoles.Secretary);
        var super = Staff("super-page", ProgramRoles.TechnicalAdmin);
        var manager = Staff("manager-page", ProgramRoles.UnitResponsible);
        var responsible = Staff("responsible-page", ProgramRoles.ResponsibleStaff);
        var foreignSecretary = Staff("foreign-secretary-page", ProgramRoles.Secretary,
            "Fen Fakültesi");
        accounts.Staff.AddRange(secretary, super, manager, responsible, foreignSecretary);

        var programStudent = new ProgramStudent
        {
            StudentNo = "233301977", TcNo = "10000000977", Name = "Test Öğrenci",
            Faculty = ProgramRoles.ProgramFaculty, Department = "Bilgisayar Mühendisliği",
            Email = "233301977@ogr.selcuk.edu.tr"
        };
        db.Students.Add(programStudent);
        await db.SaveChangesAsync();
        var student = new SqlStudentEntity
        {
            StudentNo = programStudent.StudentNo, TcNo = programStudent.TcNo,
            StudentEmail = programStudent.Email, FirstName = "Test", LastName = "Öğrenci",
            Faculty = programStudent.Faculty, Department = programStudent.Department
        };
        accounts.Students.Add(student);
        accounts.AccountLinks.Add(new StudentAccountLink
        {
            AccountId = student.Id, ProgramStudentId = programStudent.Id,
            MemberId = Guid.NewGuid()
        });
        await accounts.SaveChangesAsync();

        var clock = new FrozenClock(new DateTimeOffset(2026, 12, 4, 10, 0, 0,
            TimeSpan.FromHours(3)));
        MemorySession StaffSession(SqlStaffEntity actor)
        {
            var session = new MemorySession();
            session.SetString(LoginController.AdminSessionKey, "true");
            session.SetString(LoginController.AdminRoleKey, actor.Role);
            session.SetString(LoginController.AdminFacultyKey, actor.Faculty);
            session.SetString("StaffId", actor.Id.ToString());
            return session;
        }
        var studentSession = new MemorySession();
        studentSession.SetString(IskurController.StudentIdKey, student.Id.ToString());

        var today = ProgramRules.Today(clock.GetUtcNow());
        var library = new ProgramWorkUnit
        {
            Id = Guid.Parse("f1910000-0000-4000-8000-000000000002"),
            Name = "Kütüphane", Code = "PAGE-LIB", Faculty = ProgramRoles.ProgramFaculty, Capacity = 1
        };
        var lab = new ProgramWorkUnit
        {
            Name = "Laboratuvar", Code = "PAGE-LAB", Faculty = ProgramRoles.ProgramFaculty
        };
        var child = new ProgramWorkUnit
        {
            Name = "Laboratuvar alt birimi", Code = "PAGE-CHILD", Faculty = ProgramRoles.ProgramFaculty,
            ParentUnitId = lab.Id
        };
        var first = new Participation { StudentId = programStudent.Id, Start = today.AddMonths(-1) };
        var nextStudent = new ProgramStudent
        {
            Name = "İkinci Öğrenci", StudentNo = "233301978", TcNo = "10000000978",
            Faculty = ProgramRoles.ProgramFaculty, Department = "Makine Mühendisliği"
        };
        var second = new Participation { Student = nextStudent, Start = today.AddMonths(-1) };
        db.Units.AddRange(library, lab, child);
        db.Participations.AddRange(first, second);
        db.UnitStaffAssignments.Add(new ProgramUnitStaffAssignment
        {
            UnitId = library.Id, StaffId = manager.Id, Role = ProgramRoles.UnitResponsible,
            Period = "2026-2027", From = today.AddMonths(-1), AssignedBy = secretary.Id
        });
        await db.SaveChangesAsync();

        ProgramUnitAssignmentController AssignmentController(MemorySession session)
        {
            var context = new DefaultHttpContext { Session = session };
            var controller = new ProgramUnitAssignmentController(db, accounts,
                new ProgramAccess(accounts, db, clock), clock, NullLogger<ProgramUnitAssignmentController>.Instance)
            { ControllerContext = new ControllerContext { HttpContext = context } };
            controller.TempData = new TempDataDictionary(context, new MemoryTempData());
            return controller;
        }

        Task<IActionResult> UnitAssignment(MemorySession session) => AssignmentController(session).Index();

        async Task<(IActionResult? Denial, bool Executed)> BulkLeaveGate(MemorySession session)
        {
            var context = new DefaultHttpContext { Session = session };
            context.Request.Method = HttpMethods.Get;
            var controller = new ProgramBulkLeaveController(db,
                new ProgramAccess(accounts, db, clock), clock)
            { ControllerContext = new ControllerContext { HttpContext = context } };
            var action = new ActionContext(context, new RouteData(), new ActionDescriptor());
            var filter = new ActionExecutingContext(action, [],
                new Dictionary<string, object?>(), controller);
            var executed = false;
            await controller.OnActionExecutionAsync(filter, () =>
            {
                executed = true;
                return Task.FromResult(new ActionExecutedContext(action, [], controller));
            });
            return (filter.Result, executed);
        }

        async Task<(IActionResult? Denial, bool Executed)> GlobalGate(
            MemorySession session, string controllerName, string method)
        {
            var context = new DefaultHttpContext { Session = session };
            context.Request.Method = method;
            var route = new RouteData();
            route.Values["controller"] = controllerName;
            route.Values["action"] = method == HttpMethods.Get ? "Index" : "Apply";
            var action = new ActionContext(context, route, new ActionDescriptor());
            var filter = new ActionExecutingContext(action, [],
                new Dictionary<string, object?>(), new object());
            var executed = false;
            await new LegacyRoleFilter(accounts, db).OnActionExecutionAsync(filter, () =>
            {
                executed = true;
                return Task.FromResult(new ActionExecutedContext(action, [], new object()));
            });
            return (filter.Result, executed);
        }

        foreach (var controllerName in new[]
        {
            "ProgramUnitAssignment", "ProgramBulkLeave", "ProgramStudentRegistration",
            "ProgramStudentLookup", "PlacementCohort"
        })
        {
            var get = await GlobalGate(StaffSession(secretary), controllerName, HttpMethods.Get);
            Check(get is { Denial: null, Executed: true },
                controllerName + " reaches its own authorization on GET");
            var auditCount = await db.Audits.CountAsync();
            var post = await GlobalGate(StaffSession(secretary), controllerName, HttpMethods.Post);
            Check(post is { Denial: null, Executed: true } &&
                  await db.Audits.CountAsync() == auditCount,
                controllerName + " is not treated as a legacy write");
        }
        var legacy = await GlobalGate(StaffSession(secretary), "Uyeler", HttpMethods.Get);
        Check(legacy is { Denial: StatusCodeResult { StatusCode: 403 }, Executed: false },
            "Secretary remains blocked from a legacy management controller");

        var secretaryAssignment = await UnitAssignment(StaffSession(secretary)) as ViewResult;
        Check(secretaryAssignment?.Model is ProgramUnitAssignmentPage initialPage &&
            initialPage.Students.Count == 2 && initialPage.Students.All(row => row.CurrentUnitId is null) &&
            initialPage.Units.Any(unit => unit.Id == library.Id && unit.ResponsibleName == manager.FullName &&
                unit.StudentCount == 0 && unit.RemainingCapacity == 1) &&
            initialPage.Units.All(unit => unit.Id != child.Id),
            "Secretary sees unassigned participants and only authorized targets with current capacity");
        var secretaryGate = await BulkLeaveGate(StaffSession(secretary));
        Check(secretaryGate is { Denial: null, Executed: true },
            "Secretary may reach the bulk leave action");
        var secretaryContext = new DefaultHttpContext { Session = StaffSession(secretary) };
        var secretaryAccess = new ProgramAccess(accounts, db, clock);
        Check(await secretaryAccess.Load(secretaryContext.Session),
            "Secretary identity loads from the database for the page action");
        var bulkPage = new ProgramBulkLeaveController(db, secretaryAccess, clock)
        { ControllerContext = new ControllerContext { HttpContext = secretaryContext } };
        bulkPage.TempData = new TempDataDictionary(secretaryContext, new MemoryTempData());
        Check(await bulkPage.Index("2026-2027") is ViewResult
            { Model: ProgramBulkLeavePage },
            "Secretary bulk leave page returns its filtered view");

        foreach (var actor in new[] { super, manager, responsible })
        {
            Check(await UnitAssignment(StaffSession(actor)) is StatusCodeResult
                { StatusCode: 403 }, actor.Role + " cannot open unit assignment");
            var gate = await BulkLeaveGate(StaffSession(actor));
            Check(gate is { Denial: StatusCodeResult { StatusCode: 403 }, Executed: false },
                actor.Role + " cannot reach bulk leave");
        }

        Check(await UnitAssignment(studentSession) is StatusCodeResult { StatusCode: 403 },
            "Student cannot open unit assignment");
        var studentGate = await BulkLeaveGate(studentSession);
        Check(studentGate is { Denial: StatusCodeResult { StatusCode: 403 }, Executed: false },
            "Student cannot reach bulk leave");

        Check(await UnitAssignment(new MemorySession()) is UnauthorizedResult,
            "Anonymous unit assignment request is unauthorized");
        var anonymousGate = await BulkLeaveGate(new MemorySession());
        Check(anonymousGate is { Denial: UnauthorizedResult, Executed: false },
            "Anonymous bulk leave request is unauthorized");

        Check(await UnitAssignment(StaffSession(foreignSecretary)) is UnauthorizedResult,
            "Foreign-faculty secretary cannot establish a program session");
        var foreignGate = await BulkLeaveGate(StaffSession(foreignSecretary));
        Check(foreignGate is { Denial: UnauthorizedResult, Executed: false },
            "Foreign-faculty secretary cannot reach bulk leave");

        var staleSession = StaffSession(super);
        staleSession.SetString(LoginController.AdminRoleKey, ProgramRoles.Secretary);
        Check(await UnitAssignment(staleSession) is StatusCodeResult { StatusCode: 403 },
            "Stale secretary menu role does not override the database SUPER role");
        var staleGate = await BulkLeaveGate(staleSession);
        Check(staleGate is { Denial: StatusCodeResult { StatusCode: 403 }, Executed: false },
            "Stale secretary menu role does not grant bulk leave access");

        var selection = new ProgramUnitAssignmentForm { SelectedIds = [first.Id, second.Id], UnitId = library.Id };
        Check(await AssignmentController(studentSession).Assign(selection) is StatusCodeResult { StatusCode: 403 },
            "Student cannot submit a unit assignment");
        await AssignmentController(StaffSession(secretary)).Assign(selection);
        Check(!await db.StudentUnitAssignments.AnyAsync() && !await db.Audits.AnyAsync(),
            "A batch over capacity changes neither students nor audit history");

        library.Capacity = 2;
        await db.SaveChangesAsync();
        Check(await AssignmentController(StaffSession(secretary)).Assign(selection) is RedirectToActionResult &&
            await db.StudentUnitAssignments.CountAsync(row => row.UnitId == library.Id && row.From == today) == 2,
            "A valid batch assigns both participants from today");
        var assignedPage = await UnitAssignment(StaffSession(secretary)) as ViewResult;
        Check(assignedPage?.Model is ProgramUnitAssignmentPage afterAssignment &&
            afterAssignment.Students.All(row => row.CurrentUnitId == library.Id) &&
            afterAssignment.Units.Any(unit => unit.Id == library.Id && unit.StudentCount == 2 &&
                unit.RemainingCapacity == 0),
            "Assignment status and available capacity reflect the saved batch");

        const string reason = "Öğrencinin görev yeri değişti";
        var move = new ProgramUnitAssignmentForm { SelectedIds = [first.Id], UnitId = lab.Id };
        await AssignmentController(StaffSession(secretary)).Assign(move);
        Check(await db.StudentUnitAssignments.AnyAsync(row => row.ParticipationId == first.Id && row.UnitId == library.Id) &&
            !await db.StudentUnitAssignments.AnyAsync(row => row.UnitId == lab.Id),
            "Changing the assigned unit requires a reason on the server");
        var moveWithReason = new ProgramUnitAssignmentForm { SelectedIds = [first.Id], UnitId = lab.Id, Reason = reason };
        var moveResult = await AssignmentController(StaffSession(secretary)).Assign(moveWithReason);
        var movement = await db.Audits.Where(row => row.Record == first.Id.ToString()).OrderByDescending(row => row.Id)
            .Select(row => row.Detail).FirstAsync();
        using var movementDetail = JsonDocument.Parse(movement);
        Check(moveResult is RedirectToActionResult &&
            await db.StudentUnitAssignments.CountAsync(row => row.ParticipationId == first.Id) == 1 &&
            await db.StudentUnitAssignments.AnyAsync(row => row.ParticipationId == first.Id && row.UnitId == lab.Id) &&
            movementDetail.RootElement.GetProperty("Reason").GetString() == reason &&
            movementDetail.RootElement.GetProperty("PreviousUnitId").GetGuid() == library.Id,
            "Same-day reassignment records the reason and keeps one effective unit");

        var inactiveStudent = new ProgramStudent
        {
            Name = "Pasif Öğrenci", StudentNo = "233301979", TcNo = "10000000979",
            Faculty = ProgramRoles.ProgramFaculty, Department = "Makine Mühendisliği", Active = false,
            Email = "inactive-student@example.invalid"
        };
        var retiredStudent = new ProgramStudent
        {
            Name = "Test Öğrenci Bir", StudentNo = HostedDemoAccountCatalog.StudentOneNumber,
            TcNo = "10000000980", Faculty = ProgramRoles.ProgramFaculty, Email = "retired-student@example.invalid"
        };
        var retiredUnit = new ProgramWorkUnit
        {
            Name = HostedDemoAccountCatalog.StudentOneDemoUnitName,
            Code = "RETIRED-DEMO", Faculty = ProgramRoles.ProgramFaculty
        };
        var inactiveParticipation = new Participation { Student = inactiveStudent, Start = today.AddDays(-1) };
        var retiredParticipation = new Participation
        {
            Student = retiredStudent, Start = today.AddDays(-1), WorkUnit = retiredUnit, Unit = retiredUnit.Name
        };
        db.Participations.AddRange(inactiveParticipation, retiredParticipation);
        await db.SaveChangesAsync();

        Check(await bulkPage.Index() is ViewResult { Model: ProgramBulkLeavePage allLeaveStudents } &&
            allLeaveStudents.Rows.Select(row => row.ParticipationId).ToHashSet()
                .SetEquals([first.Id, second.Id, inactiveParticipation.Id]),
            "Bulk leave immediately lists all eligible active and inactive students");
        var currentAssignment = await UnitAssignment(StaffSession(secretary)) as ViewResult;
        Check(currentAssignment?.Model is ProgramUnitAssignmentPage assignmentWithRetiredDemo &&
            assignmentWithRetiredDemo.Students.All(row => row.ParticipationId != retiredParticipation.Id) &&
            assignmentWithRetiredDemo.Units.All(row => row.Id != retiredUnit.Id),
            "Retired student and demo unit do not appear as assignment options");
        var dashboardController = new ProgramController(db, accounts, secretaryAccess, clock)
        {
            ControllerContext = new ControllerContext { HttpContext = secretaryContext },
            TempData = new TempDataDictionary(secretaryContext, new MemoryTempData())
        };
        Check(await dashboardController.Index(null, null, null, null, null, null, null, null, null, null, null)
                is ViewResult { Model: ProgramDashboard dashboard } &&
            dashboard.Students.Any(row => row.Id == first.Id) &&
            dashboard.Students.All(row => row.Id != retiredParticipation.Id) &&
            dashboard.WorkUnits.All(unit => unit.Id != retiredUnit.Id),
            "Program workspace hides only the retired student and demo unit");

        Console.WriteLine($"Secretary pages: {checks} access and workflow checks passed.");
    }
}
