using IskurOtomasyonu.Data;
using IskurOtomasyonu.Security;
using IskurOtomasyonu.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace IskurOtomasyonu.Tests;

public sealed class StaffWorkQuerySqlServerTests
{
    [SqlServerFact]
    public async Task DailyQueryRespectsRoleScopeAndCombinedFilters()
    {
        var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ISKUR_SQL_TEST_CONNECTION")!)
        {
            InitialCatalog = "KampusIskurWorkQueryTest_" + Guid.NewGuid().ToString("N")
        };
        var options = new DbContextOptionsBuilder<IskurDbContext>()
            .UseSqlServer(connection.ConnectionString).Options;
        var date = DateOnly.FromDateTime(DateTime.Today);
        var departmentA = Guid.NewGuid();
        var departmentB = Guid.NewGuid();
        var unitA = Guid.NewGuid();
        var unitB = Guid.NewGuid();
        var advisorId = Guid.NewGuid();
        var headId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var studentA = Guid.NewGuid();
        var studentB = Guid.NewGuid();
        var profileA = Guid.NewGuid();
        var profileB = Guid.NewGuid();
        var participationA = Guid.NewGuid();
        var participationB = Guid.NewGuid();
        try
        {
            await using (var setup = new IskurDbContext(options))
            {
                await setup.Database.MigrateAsync();
                setup.Departments.AddRange(
                    new Department { Id = departmentA, Code = "WQA", Name = "Bölüm A" },
                    new Department { Id = departmentB, Code = "WQB", Name = "Bölüm B" });
                setup.WorkUnits.AddRange(
                    new WorkUnit { Id = unitA, Name = "Birim A" },
                    new WorkUnit { Id = unitB, Name = "Birim B" });
                setup.Users.AddRange(
                    User(studentA, "work.student.a@example.test", RoleNames.Student, departmentA, "Öğrenci A"),
                    User(studentB, "work.student.b@example.test", RoleNames.Student, departmentB, "Öğrenci B"),
                    User(advisorId, "work.advisor@example.test", RoleNames.Advisor, departmentA, "Danışman"),
                    User(headId, "work.head@example.test", RoleNames.DepartmentHead, departmentA, "Bölüm Başkanı"),
                    User(managerId, "work.manager@example.test", RoleNames.Coordinator, null, "Yönetici"));
                setup.StudentProfiles.AddRange(
                    new StudentProfile { Id = profileA, UserId = studentA, DepartmentId = departmentA, StudentNumber = "10001" },
                    new StudentProfile { Id = profileB, UserId = studentB, DepartmentId = departmentB, StudentNumber = "20002" });
                setup.ProgramParticipations.AddRange(
                    Participation(participationA, profileA, unitA, date),
                    Participation(participationB, profileB, unitB, date));
                setup.AdvisorAssignments.Add(new AdvisorAssignment
                {
                    Id = Guid.NewGuid(), ProgramParticipationId = participationA,
                    AdvisorUserId = advisorId, AssignedByUserId = managerId,
                    StartDate = date.AddDays(-10)
                });
                AddPlan(setup, participationA, date, MonthlyPlanStatus.Approved);
                AddPlan(setup, participationB, date, MonthlyPlanStatus.Submitted);
                await setup.SaveChangesAsync();
            }

            await using var queryDb = new IskurDbContext(options);
            var service = new StaffWorkQueryService(queryDb);
            var advisor = await service.GetAsync("work.advisor@example.test", date);
            Assert.Single(advisor.Shifts);
            Assert.Equal(profileA, advisor.Shifts[0].StudentId);
            Assert.Single(advisor.Departments);
            Assert.Single(advisor.WorkUnits);

            var head = await service.GetAsync("work.head@example.test", date);
            Assert.Single(head.Shifts);
            Assert.Equal(profileA, head.Shifts[0].StudentId);

            var manager = await service.GetAsync("work.manager@example.test", date);
            Assert.Equal(2, manager.StudentCount);
            Assert.Equal(2, manager.UnitCount);
            Assert.Equal(15m, manager.TotalHours);
            Assert.Single((await service.GetAsync("work.manager@example.test", date,
                workUnitId: unitA, planStatus: MonthlyPlanStatus.Approved,
                search: "10001")).Shifts);
            Assert.Empty((await service.GetAsync("work.manager@example.test", date,
                departmentId: departmentB, planStatus: MonthlyPlanStatus.Approved)).Shifts);
            Assert.Empty((await service.GetAsync("work.advisor@example.test", date,
                workUnitId: unitB)).Shifts);
            Assert.Empty((await service.GetAsync("work.manager@example.test", date.AddDays(1))).Shifts);

            var studentList = await new VizeStudentService(queryDb).ListAsync(
                "work.manager@example.test", RoleNames.Coordinator, null, null,
                date.Year, date.Month, null, unitA, MonthlyPlanStatus.Approved);
            Assert.Single(studentList.Students);
            Assert.Equal(profileA, studentList.Students[0].Id);
        }
        finally
        {
            await using var cleanup = new IskurDbContext(options);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    private static AppUser User(Guid id, string email, string role, Guid? departmentId, string name) => new()
    {
        Id = id, Email = email, Role = role, DepartmentId = departmentId,
        DisplayName = name, IsActive = true, CreatedAt = DateTimeOffset.UtcNow
    };

    private static ProgramParticipation Participation(Guid id, Guid profileId, Guid unitId, DateOnly date) => new()
    {
        Id = id, StudentProfileId = profileId, WorkUnitId = unitId,
        TermCode = "TEST", StartDate = date.AddDays(-10), Status = "Active"
    };

    private static void AddPlan(IskurDbContext db, Guid participationId, DateOnly date, string status)
    {
        var planId = Guid.NewGuid();
        db.MonthlyWorkPlans.Add(new MonthlyWorkPlan
        {
            Id = planId, ProgramParticipationId = participationId, Year = date.Year,
            Month = date.Month, Status = status, CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        });
        db.PlannedWorkDays.Add(new PlannedWorkDay
        {
            Id = Guid.NewGuid(), MonthlyWorkPlanId = planId, Date = date,
            StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(16, 30), DayPart = "Full"
        });
    }
}
