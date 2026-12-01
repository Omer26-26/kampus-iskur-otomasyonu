using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

internal static class DirectLeaveSqlTests
{
    public static async Task Run(string connection)
    {
        if (!new SqlConnectionStringBuilder(connection).InitialCatalog.StartsWith("IskurVerification_", StringComparison.Ordinal))
            throw new InvalidOperationException("Yalnız ayrı sentetik SQL veritabanı kullanılabilir.");

        var programOptions = new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer(connection).Options;
        var accountOptions = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options;
        await using var db = new ProgramDbContext(programOptions);
        await using var accounts = new ApplicationDbContext(accountOptions);
        await db.Database.ExecuteSqlRawAsync("""
            IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE parent_object_id = OBJECT_ID(N'dbo.ProgramIzinler')
                AND name = N'FK_ProgramIzinler_Personeller_InceleyenId')
                ALTER TABLE dbo.ProgramIzinler WITH CHECK ADD CONSTRAINT FK_ProgramIzinler_Personeller_InceleyenId
                    FOREIGN KEY (InceleyenId) REFERENCES dbo.Personeller(Id);
            """);
        var suffix = System.Security.Cryptography.RandomNumberGenerator.GetInt32(100, 900).ToString("000");

        var student = new ProgramStudent
        {
            TcNo = "10000000" + suffix, StudentNo = "990101" + suffix, Name = "SENTETİK SQL İzin Öğrencisi",
            Faculty = ProgramRoles.ProgramFaculty, Department = "Sentetik Bölüm",
            Email = "sql-leave-" + suffix + "@example.invalid"
        };
        var participation = new Participation { Student = student, Start = new DateOnly(2026, 10, 1) };
        var day = new PlannedDay
        {
            Date = new DateOnly(2026, 12, 25), Hours = 3.75m, Slot = "Öğleden sonra",
            StartTime = new TimeOnly(13, 0), EndTime = new TimeOnly(16, 45)
        };
        db.Plans.Add(new MonthlyPlan
        {
            Participation = participation, Year = 2026, Month = 12,
            State = "Onaylandı", Days = [day]
        });
        var memberId = Guid.NewGuid();
        db.LegacyMembers.Add(new()
        {
            Id = memberId, TcNo = student.TcNo, StudentNo = student.StudentNo,
            Email = student.Email, FirstName = "SENTETİK", LastName = "İzin Öğrencisi",
            Faculty = student.Faculty, Department = student.Department
        });
        await db.SaveChangesAsync();

        var account = new SqlStudentEntity
        {
            Id = Guid.NewGuid(), StudentNo = student.StudentNo, TcNo = student.TcNo,
            StudentEmail = student.Email, Faculty = student.Faculty
        };
        accounts.Students.Add(account);
        accounts.Staff.Add(new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = "sql-leave-secretary-" + suffix + "@selcuk.edu.tr",
            FullName = "SENTETİK SQL Sekreter", Role = ProgramRoles.Secretary,
            Faculty = ProgramRoles.ProgramFaculty, IsActive = true
        });
        accounts.AccountLinks.Add(new StudentAccountLink
        {
            AccountId = account.Id, ProgramStudentId = student.Id, MemberId = memberId
        });
        await accounts.SaveChangesAsync();

        var clock = new FrozenClock(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(3)));
        var session = new MemorySession();
        session.SetString(IskurController.StudentIdKey, account.Id.ToString());
        var access = new ProgramAccess(accounts, db, clock);
        if (!await access.Load(session)) throw new Exception("Sentetik öğrenci kapsamı yüklenmedi.");

        var result = await new ProgramDirectLeaveService(db, accounts, access, clock).TakeAsync(
            participation.Id, day.Date, day.Date, "İzin", "Sentetik hastane randevusu");
        var leave = await db.Leaves.SingleAsync(l => l.Id == result.LeaveId);
        var movement = await db.LeaveMovements.SingleAsync(m => m.LeaveId == result.LeaveId);
        var message = await db.Messages.SingleAsync(m => m.RelatedRecordId == result.LeaveId);
        if (result.UsedDays != 1m || leave.State != "Onaylandı" || leave.ReviewedBy != null ||
            leave.ReviewedAt == null || movement.ActorId != account.Id ||
            message.SenderId != account.Id || !await db.Audits.AnyAsync(a =>
                a.Record == leave.Id.ToString() && a.Actor == account.Id.ToString()))
            throw new Exception("SQL Server izin, hareket ve mesaj kaydı doğrulanamadı.");
        Console.WriteLine("SQL Server doğrudan izin testi geçti.");
    }
}
