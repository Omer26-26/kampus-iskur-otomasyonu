using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Security;
using IskurOtomasyonu.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace IskurOtomasyonu.Tests;

public sealed class StudentTaskSqlServerTests
{
    [SqlServerFact]
    public async Task AssignmentScopeProgressAndCancellationArePersisted()
    {
        var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ISKUR_SQL_TEST_CONNECTION")!)
        {
            InitialCatalog = "KampusIskurTaskTest_" + Guid.NewGuid().ToString("N")
        };
        Assert.StartsWith("KampusIskurTaskTest_", connection.InitialCatalog);
        var options = new DbContextOptionsBuilder<IskurDbContext>().UseSqlServer(connection.ConnectionString).Options;
        var departmentId = Guid.NewGuid();
        var otherDepartmentId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var otherStudentId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var otherProfileId = Guid.NewGuid();
        var participationId = Guid.NewGuid();
        var otherParticipationId = Guid.NewGuid();
        var advisorId = Guid.NewGuid();
        var coordinatorId = Guid.NewGuid();
        var due = DateOnly.FromDateTime(DateTime.Today).AddDays(7);
        try
        {
            await using (var setup = new IskurDbContext(options))
            {
                await setup.Database.MigrateAsync();
                setup.Departments.AddRange(
                    new Department { Id = departmentId, Code = "TASK-A", Name = "Task A" },
                    new Department { Id = otherDepartmentId, Code = "TASK-B", Name = "Task B" });
                setup.Users.AddRange(
                    User(studentId, "task.student@example.test", RoleNames.Student, departmentId),
                    User(otherStudentId, "task.other@example.test", RoleNames.Student, otherDepartmentId),
                    User(advisorId, "task.advisor@example.test", RoleNames.Advisor, departmentId),
                    User(coordinatorId, "task.manager@example.test", RoleNames.Coordinator, null));
                setup.StudentProfiles.AddRange(
                    new StudentProfile { Id = profileId, UserId = studentId, DepartmentId = departmentId, StudentNumber = "TASK-1" },
                    new StudentProfile { Id = otherProfileId, UserId = otherStudentId, DepartmentId = otherDepartmentId, StudentNumber = "TASK-2" });
                setup.ProgramParticipations.AddRange(
                    new ProgramParticipation { Id = participationId, StudentProfileId = profileId, TermCode = "TEST", StartDate = due.AddMonths(-1), Status = "Active" },
                    new ProgramParticipation { Id = otherParticipationId, StudentProfileId = otherProfileId, TermCode = "TEST", StartDate = due.AddMonths(-1), Status = "Active" });
                setup.AdvisorAssignments.Add(new AdvisorAssignment
                {
                    Id = Guid.NewGuid(), ProgramParticipationId = participationId, AdvisorUserId = advisorId,
                    AssignedByUserId = coordinatorId, StartDate = due.AddMonths(-1)
                });
                await setup.SaveChangesAsync();
            }

            var input = new TaskCreateInput
            {
                StudentProfileId = profileId, Title = "Envanteri kontrol et",
                Description = "Bilgisayar laboratuvarındaki cihazları say.", DueDate = due, Priority = "High"
            };
            Guid taskId;
            await using (var assignDb = new IskurDbContext(options))
            {
                var service = new StudentTaskService(assignDb);
                var page = await service.GetStaffPageAsync("task.advisor@example.test");
                Assert.Single(page.Students);
                input.StudentProfileId = otherProfileId;
                Assert.NotNull(await service.CreateAsync("task.advisor@example.test", input));
                input.StudentProfileId = profileId;
                Assert.Null(await service.CreateAsync("task.advisor@example.test", input));
                taskId = Assert.Single((await service.GetOwnPageAsync("task.student@example.test")).Tasks).Id;
                Assert.Empty((await service.GetOwnPageAsync("task.other@example.test")).Tasks);
            }

            await using (var progressDb = new IskurDbContext(options))
            {
                var service = new StudentTaskService(progressDb);
                Assert.NotNull(await service.SetOwnStatusAsync("task.other@example.test", taskId, StudentTaskStatus.Completed));
                Assert.Null(await service.SetOwnStatusAsync("task.student@example.test", taskId, StudentTaskStatus.InProgress));
                Assert.Null(await service.SetOwnStatusAsync("task.student@example.test", taskId, StudentTaskStatus.Completed));
                Assert.NotNull(await service.CancelAsync("task.advisor@example.test", taskId));
            }

            await using (var verifyDb = new IskurDbContext(options))
            {
                Assert.Equal(StudentTaskStatus.Completed, (await verifyDb.StudentTasks.SingleAsync()).Status);
                Assert.Equal(3, await verifyDb.AuditEvents.CountAsync(x => x.EntityType == "StudentTask"));
                Assert.Single((await new StudentTaskService(verifyDb).GetStaffPageAsync("task.manager@example.test")).Tasks);
            }
        }
        finally
        {
            await using var cleanup = new IskurDbContext(options);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    private static AppUser User(Guid id, string email, string role, Guid? departmentId) => new()
    {
        Id = id, Email = email, DisplayName = email, Role = role,
        DepartmentId = departmentId, IsActive = true, CreatedAt = DateTimeOffset.UtcNow
    };
}
