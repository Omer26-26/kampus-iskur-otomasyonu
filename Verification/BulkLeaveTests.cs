using System.Text.Json;
using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

internal static class BulkLeaveTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("FAIL: " + name);
            checks++;
        }
        static async Task<int?> FailureStatus(Func<Task> action)
        {
            try { await action(); return null; }
            catch (LeaveEntitlementFailure error) { return error.StatusCode; }
        }

        await using var programConnection = new SqliteConnection("Data Source=:memory:");
        await programConnection.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlite(programConnection).Options);
        await db.Database.EnsureCreatedAsync();
        await using var accountConnection = new SqliteConnection("Data Source=:memory:");
        await accountConnection.OpenAsync();
        await using var accounts = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(accountConnection).Options);
        await accounts.Database.EnsureCreatedAsync();

        Participation ParticipationFor(string number, string name, string faculty)
            => new()
            {
                Student = new ProgramStudent
                {
                    StudentNo = number, TcNo = "1000000" + number[^4..], Name = name,
                    Faculty = faculty, Department = "Bilgisayar Mühendisliği",
                    Email = number + "@example.invalid"
                },
                Start = new DateOnly(2026, 9, 1)
            };
        var first = ParticipationFor("233301951", "Birinci Öğrenci", ProgramRoles.ProgramFaculty);
        var second = ParticipationFor("233301952", "İkinci Öğrenci", ProgramRoles.ProgramFaculty);
        var outside = ParticipationFor("233301953", "Başka Fakülte", "Fen Fakültesi");
        var synthetic = ParticipationFor("990101903", "Sentetik Öğrenci", ProgramRoles.ProgramFaculty);
        db.Participations.AddRange(first, second, outside, synthetic);
        db.Leaves.Add(new ProgramLeave
        {
            ParticipationId = second.Id, Start = new DateOnly(2026, 11, 5),
            End = new DateOnly(2026, 11, 5), Type = "İzin", State = "Onaylandı",
            Days = 8m, Reason = "Önceden kullanılan izin"
        });
        await db.SaveChangesAsync();

        var secretary = new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = "batch-secretary@selcuk.edu.tr",
            FullName = "Fakülte Sekreteri", Role = ProgramRoles.Secretary,
            Faculty = ProgramRoles.ProgramFaculty, IsActive = true
        };
        var unitManager = new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = "batch-manager@selcuk.edu.tr",
            FullName = "Birim Amiri", Role = ProgramRoles.UnitResponsible,
            Faculty = ProgramRoles.ProgramFaculty, IsActive = true
        };
        accounts.Staff.AddRange(secretary, unitManager);
        await accounts.SaveChangesAsync();
        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 23, 10, 0, 0,
            TimeSpan.FromHours(3)));
        var secretarySession = new MemorySession();
        secretarySession.SetString(LoginController.AdminSessionKey, "true");
        secretarySession.SetString("StaffId", secretary.Id.ToString());
        var access = new ProgramAccess(accounts, db, clock);
        Check(await access.Load(secretarySession), "Secretary session loads");
        var service = new ProgramLeaveEntitlementService(db, access, clock);
        const string reason = "Dönem içi toplu izin hakkı düzenlemesi";
        var ids = new[] { first.Id, second.Id };
        var start = new DateOnly(2026, 9, 1);
        var end = new DateOnly(2027, 8, 31);
        LeaveEntitlementBulkCommand Command(string operation, decimal amount,
            IReadOnlyList<Guid>? selected = null) =>
            new(selected ?? ids, operation, amount, reason, start, end);
        static Dictionary<Guid, decimal> Expected(LeaveEntitlementBulkPreview preview) =>
            preview.Rows.ToDictionary(row => row.ParticipationId,
                row => row.PreviousTotalDays);

        var increase = await service.PreviewBulkAsync(Command("increase", 2m));
        Check(increase.CanApply && increase.Rows.All(r => r.PreviousTotalDays == 10m &&
            r.TotalDays == 12m), "Increase preview uses the current default quota");
        var raised = await service.UpdateBulkAsync(Command("increase", 2m),
            Expected(increase), "bulk-test-increase");
        Check(raised.Count == 2 && first.LeaveEntitlement == 12m &&
            second.LeaveEntitlement == 12m, "Increase changes both participants");
        var audit = await db.Audits.Where(a => a.Action == "Toplu öğrenci izin kotası")
            .ToListAsync();
        var operationIds = audit.Select(a =>
            JsonDocument.Parse(a.Detail).RootElement.GetProperty("BulkId").GetGuid()).ToArray();
        Check(audit.Count == 2 && operationIds.Distinct().Count() == 1 &&
            audit.All(a => a.Actor == secretary.Id.ToString() &&
                a.RequestId == "bulk-test-increase"),
            "Each changed student has an audit linked to one batch");

        var decrease = await service.PreviewBulkAsync(Command("decrease", 3m));
        Check(decrease.CanApply && decrease.Rows.All(r => r.TotalDays == 9m),
            "Decrease preview computes from each current quota");
        await service.UpdateBulkAsync(Command("decrease", 3m), Expected(decrease));
        Check(first.LeaveEntitlement == 9m && second.LeaveEntitlement == 9m,
            "Decrease changes both participants");

        var set = await service.PreviewBulkAsync(Command("set", 8m));
        Check(set.CanApply && set.Rows.All(r => r.TotalDays == 8m),
            "Set preview accepts the allocated-leave boundary");
        await service.UpdateBulkAsync(Command("set", 8m), Expected(set));
        Check(first.LeaveEntitlement == 8m && second.LeaveEntitlement == 8m,
            "Set changes both participants to the selected total");

        var invalid = await service.PreviewBulkAsync(Command("decrease", 1m));
        var beforeAuditCount = await db.Audits.CountAsync();
        Check(!invalid.CanApply && invalid.Rows.Single(r =>
                r.ParticipationId == second.Id).Error is not null,
            "Preview identifies the student below allocated leave");
        Check(await FailureStatus(() => service.UpdateBulkAsync(
                  Command("decrease", 1m), Expected(invalid))) == 409 &&
              first.LeaveEntitlement == 8m && second.LeaveEntitlement == 8m &&
              await db.Audits.CountAsync() == beforeAuditCount,
            "An invalid member aborts the whole batch without audit writes");

        var stale = await service.PreviewBulkAsync(Command("increase", 1m));
        var wrongExpected = Expected(stale);
        wrongExpected[first.Id] = 7m;
        Check(await FailureStatus(() => service.UpdateBulkAsync(
                  Command("increase", 1m), wrongExpected)) == 409 &&
              first.LeaveEntitlement == 8m,
            "Stale preview cannot overwrite a changed quota");
        Check(await FailureStatus(() => service.PreviewBulkAsync(
                  Command("set", 10m, [first.Id, outside.Id]))) == 403,
            "Cross-faculty selection is rejected");
        Check(await FailureStatus(() => service.PreviewBulkAsync(
                  Command("set", 10m, [synthetic.Id]))) == 403,
            "Explicit demo participant is excluded from official batch changes");

        var managerSession = new MemorySession();
        managerSession.SetString(LoginController.AdminSessionKey, "true");
        managerSession.SetString("StaffId", unitManager.Id.ToString());
        var managerAccess = new ProgramAccess(accounts, db, clock);
        Check(await managerAccess.Load(managerSession), "Unit manager session loads");
        var managerService = new ProgramLeaveEntitlementService(db, managerAccess, clock);
        Check(await FailureStatus(() => managerService.PreviewBulkAsync(
                  Command("increase", 1m))) == 403 &&
              await FailureStatus(() => managerService.UpdateBulkAsync(
                  Command("increase", 1m), Expected(stale))) == 403,
            "Non-secretary cannot preview or apply batch quota changes");
        Console.WriteLine($"Bulk leave: {checks} checks passed.");
    }
}
