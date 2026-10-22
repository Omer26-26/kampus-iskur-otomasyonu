using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Security;
using IskurOtomasyonu.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace IskurOtomasyonu.Tests;

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ISKUR_SQL_TEST_CONNECTION")))
            Skip = "SQL Server entegrasyon testi için ISKUR_SQL_TEST_CONNECTION ayarlayın.";
    }
}

public sealed class LeaveSqlServerTests
{
    [SqlServerFact]
    public async Task RequestDecisionAndBalanceArePersistedAndScopedToFullDays()
    {
        var source = Environment.GetEnvironmentVariable("ISKUR_SQL_TEST_CONNECTION")!;
        var builder = new SqlConnectionStringBuilder(source)
        {
            InitialCatalog = "KampusIskurLeaveTest_" + Guid.NewGuid().ToString("N")
        };
        // Only this unique, test-owned database is created and deleted; never touch the app database.
        Assert.StartsWith("KampusIskurLeaveTest_", builder.InitialCatalog);
        var options = new DbContextOptionsBuilder<IskurDbContext>()
            .UseSqlServer(builder.ConnectionString).Options;
        try
        {
            await using (var setup = new IskurDbContext(options))
            {
                await setup.Database.MigrateAsync();
                var departmentId = Guid.NewGuid();
                var studentId = Guid.NewGuid();
                var managerId = Guid.NewGuid();
                var profileId = Guid.NewGuid();
                var participationId = Guid.NewGuid();
                var planId = Guid.NewGuid();
                var first = new DateOnly(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(1);
                setup.Departments.Add(new Department { Id = departmentId, Code = "TEST", Name = "Test" });
                setup.Users.AddRange(
                    new AppUser { Id = studentId, Email = "leave.student@example.test", DisplayName = "Test Student",
                        Role = RoleNames.Student, DepartmentId = departmentId, CreatedAt = DateTimeOffset.UtcNow },
                    new AppUser { Id = managerId, Email = "leave.manager@example.test", DisplayName = "Test Manager",
                        Role = RoleNames.Coordinator, DepartmentId = departmentId, CreatedAt = DateTimeOffset.UtcNow });
                setup.StudentProfiles.Add(new StudentProfile
                {
                    Id = profileId, UserId = studentId, DepartmentId = departmentId, StudentNumber = "LEAVE-TEST"
                });
                setup.ProgramParticipations.Add(new ProgramParticipation
                {
                    Id = participationId, StudentProfileId = profileId, TermCode = "TEST-TERM",
                    StartDate = DateOnly.FromDateTime(DateTime.Today), Status = "Active"
                });
                setup.MonthlyWorkPlans.Add(new MonthlyWorkPlan
                {
                    Id = planId, ProgramParticipationId = participationId, Year = first.Year, Month = first.Month,
                    Status = MonthlyPlanStatus.Approved, CreatedAt = DateTimeOffset.UtcNow,
                    UpdatedAt = DateTimeOffset.UtcNow
                });
                for (var offset = 1; offset <= 3; offset++)
                    setup.PlannedWorkDays.Add(new PlannedWorkDay
                    {
                        Id = Guid.NewGuid(), MonthlyWorkPlanId = planId, Date = first.AddDays(offset),
                        StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(16, 30), DayPart = "Full"
                    });
                setup.PlannedWorkDays.Add(new PlannedWorkDay
                {
                    Id = Guid.NewGuid(), MonthlyWorkPlanId = planId, Date = first.AddDays(4),
                    StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(12, 45), DayPart = "Half"
                });
                await setup.SaveChangesAsync();
            }

            var fullDate = new DateOnly(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(1).AddDays(1);
            var rejectedDate = fullDate.AddDays(1);
            var halfDate = fullDate.AddDays(3);
            await using (var ownDb = new IskurDbContext(options))
            {
                var service = new LeaveService(ownDb);
                var state = await service.GetOwnAsync("leave.student@example.test");
                Assert.Contains(fullDate, state.EligibleDates);
                Assert.DoesNotContain(halfDate, state.EligibleDates);
                Assert.NotNull(await service.RequestAsync("leave.student@example.test", halfDate,
                    "Yarım gün için izin denemesi."));
                Assert.Null(await service.RequestAsync("leave.student@example.test", fullDate,
                    "Tam günlük kişisel işim var."));
            }

            Guid approvedId;
            await using (var reviewDb = new IskurDbContext(options))
            {
                var service = new LeaveService(reviewDb);
                var state = await service.GetOwnAsync("leave.student@example.test");
                Assert.Equal(10, state.RemainingDays);
                Assert.Equal(1, state.PendingDays);
                Assert.Equal(0, state.UsedDays);
                approvedId = Assert.Single(state.Requests).Id;
                Assert.NotNull(await service.DecideAsync(approvedId, "leave.student@example.test",
                    LeaveStatus.Approved, null));
                Assert.Null(await service.DecideAsync(approvedId, "leave.manager@example.test",
                    LeaveStatus.Approved, null));
            }

            await using (var followUpDb = new IskurDbContext(options))
            {
                var service = new LeaveService(followUpDb);
                var state = await service.GetOwnAsync("leave.student@example.test");
                Assert.Equal(9, state.RemainingDays);
                Assert.Equal(1, state.UsedDays);
                Assert.Equal(0, state.PendingDays);
                Assert.Equal(2, state.Movements.Count);
                Assert.NotNull(await service.RequestAsync("leave.student@example.test", fullDate,
                    "Aynı gün için mükerrer talep."));
                Assert.Null(await service.RequestAsync("leave.student@example.test", rejectedDate,
                    "Başka bir tam günlük kişisel işim var."));
            }

            await using (var rejectDb = new IskurDbContext(options))
            {
                var service = new LeaveService(rejectDb);
                var state = await service.GetOwnAsync("leave.student@example.test");
                var rejectedId = Assert.Single(state.Requests, x => x.Status == LeaveStatus.Pending).Id;
                Assert.Null(await service.DecideAsync(rejectedId, "leave.manager@example.test",
                    LeaveStatus.Rejected, "Plan kapsamı yeniden değerlendirilecek."));
            }

            await using (var verifyDb = new IskurDbContext(options))
            {
                var state = await new LeaveService(verifyDb).GetOwnAsync("leave.student@example.test");
                Assert.Equal(9, state.RemainingDays);
                Assert.Equal(1, state.UsedDays);
                Assert.Equal(0, state.PendingDays);
                Assert.Equal(2, state.Movements.Count);
                Assert.Equal(2, await verifyDb.LeaveRequests.CountAsync());
                Assert.Equal(4, await verifyDb.AuditEvents.CountAsync());
            }
        }
        finally
        {
            await using var cleanup = new IskurDbContext(options);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }
}
