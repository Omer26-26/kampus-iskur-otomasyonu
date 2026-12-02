using IskurOtomasyonu.Data;
using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text.RegularExpressions;

internal static class UnitHierarchyMigrationTests
{
    public static async Task Run(string connectionString)
    {
        var parsed = new SqlConnectionStringBuilder(connectionString);
        if (!parsed.InitialCatalog.StartsWith("IskurVerification_", StringComparison.Ordinal))
            throw new InvalidOperationException("Yalnız ayrı sentetik test SQL veritabanı kullanılabilir.");
        var programOptions = new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("ProgramMigrationHistory"))
            .Options;
        var accountOptions = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(connectionString).Options;
        var legacyOptions = new DbContextOptionsBuilder<LegacyDbContext>()
            .UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("LegacyMigrationHistory"))
            .Options;
        await using var db = new ProgramDbContext(programOptions);
        if ((await db.Database.GetAppliedMigrationsAsync()).Any())
            throw new InvalidOperationException("Geçiş testi için boş, ayrı bir SQL veritabanı gerekir.");
        await using var accounts = new ApplicationDbContext(accountOptions);
        foreach (var file in new[] { "Data/local-application-schema.sql", "Data/local-staff-schema.sql" })
            foreach (var batch in Regex.Split(await File.ReadAllTextAsync(file), @"(?im)^GO\s*$"))
                if (!string.IsNullOrWhiteSpace(batch))
                    await accounts.Database.ExecuteSqlRawAsync(batch);

        var migrator = db.Database.GetService<IMigrator>();
        await migrator.MigrateAsync("20261023173037_RegistrationDecisions");
        await using (var legacy = new LegacyDbContext(legacyOptions))
            await legacy.Database.MigrateAsync();
        await migrator.MigrateAsync("20261117182712_WeeklyClassSchedule");

        // All fixtures are synthetic and inserted in the old schema before the new assignment table exists.
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO dbo.ProgramProgramWorkUnit (Id,Faculty,Name,Active) VALUES
            ('a0000000-0000-0000-0000-000000000001',N'Teknoloji Fakültesi',N'Test Teknoloji Birimi',1),
            ('a0000000-0000-0000-0000-000000000002',N'Edebiyat Fakültesi',N'Test Yabancı Birim',1);
            INSERT INTO dbo.ProgramProgramStudent
                (Id,TcNo,StudentNo,Name,Faculty,Department,Email,Phone,Iban,RegistrationYear,Active) VALUES
            ('b0000000-0000-0000-0000-000000000001','90000000001','900000001',N'Tech Student A',N'Teknoloji Fakültesi',N'Test','a@example.invalid','05000000001','TR00',2026,1),
            ('b0000000-0000-0000-0000-000000000002','90000000002','900000002',N'Tech Student B',N'Teknoloji Fakültesi',N'Test','b@example.invalid','05000000002','TR00',2026,1),
            ('b0000000-0000-0000-0000-000000000003','90000000003','900000003',N'Foreign Student',N'Edebiyat Fakültesi',N'Test','c@example.invalid','05000000003','TR00',2026,1),
            ('b0000000-0000-0000-0000-000000000004','90000000004','900000004',N'Tech Ended',N'Teknoloji Fakültesi',N'Test','d@example.invalid','05000000004','TR00',2026,0);
            INSERT INTO dbo.ProgramParticipation (Id,StudentId,[Start],[End],Unit,UnitId,Decision) VALUES
            ('c0000000-0000-0000-0000-000000000001','b0000000-0000-0000-0000-000000000001','20261001',NULL,N'Test Teknoloji Birimi','a0000000-0000-0000-0000-000000000001',N'Test'),
            ('c0000000-0000-0000-0000-000000000002','b0000000-0000-0000-0000-000000000002','20261001',NULL,N'Test Yabancı Birim','a0000000-0000-0000-0000-000000000002',N'Test'),
            ('c0000000-0000-0000-0000-000000000003','b0000000-0000-0000-0000-000000000003','20261001',NULL,N'Test Yabancı Birim','a0000000-0000-0000-0000-000000000002',N'Test'),
            ('c0000000-0000-0000-0000-000000000004','b0000000-0000-0000-0000-000000000004','20261001','20261031',N'Test Teknoloji Birimi','a0000000-0000-0000-0000-000000000001',N'Test');
            INSERT INTO dbo.Staff
                (Id,Username,FullName,PasswordHash,PasswordSalt,[Role],Faculty,Department,IsActive,Title) VALUES
            ('d0000000-0000-0000-0000-000000000001','legacy_secretary@example.invalid',N'Legacy Secretary','hash','salt','FACULTY',N'Teknoloji Fakültesi',N'',1,N'Fakülte sekreteri'),
            ('d0000000-0000-0000-0000-000000000002','legacy_other@example.invalid',N'Legacy Other','hash','salt','FACULTY',N'Teknoloji Fakültesi',N'',1,N'Farklı unvan');
            """);

        await db.Database.MigrateAsync();
        var assignments = await db.StudentUnitAssignments.AsNoTracking()
            .Where(a => a.AssignedBy == Guid.Empty).OrderBy(a => a.ParticipationId).ToListAsync();
        Check(assignments.Count == 2, "Yalnız geçerli Teknoloji Fakültesi atamaları taşındı");
        Check(assignments.All(a => a.Kind == "Actual" && a.UnitId == Guid.Parse("a0000000-0000-0000-0000-000000000001")
            && a.From == new DateOnly(2026, 10, 1)), "Eski birim ve başlangıç tarihi korundu");
        Check(assignments.Single(a => a.ParticipationId == Guid.Parse("c0000000-0000-0000-0000-000000000001")).Until == null
            && assignments.Single(a => a.ParticipationId == Guid.Parse("c0000000-0000-0000-0000-000000000004")).Until == new DateOnly(2026, 10, 31),
            "Açık ve bitmiş katılım tarihleri korundu");
        Check(await accounts.Staff.Where(s => s.Id == Guid.Parse("d0000000-0000-0000-0000-000000000001"))
            .Select(s => s.Role).SingleAsync() == ProgramRoles.Secretary, "Tanımlı eski sekreter rolü taşındı");
        Check(await accounts.Staff.Where(s => s.Id == Guid.Parse("d0000000-0000-0000-0000-000000000002"))
            .Select(s => s.Role).SingleAsync() == "FACULTY", "Belirsiz unvan geniş yetki almadı");
        var session = new MemorySession();
        session.SetString(LoginController.AdminSessionKey, "true");
        session.SetString("StaffId", "d0000000-0000-0000-0000-000000000001");
        var access = new ProgramAccess(accounts, db);
        Check(await access.Load(session) && access.Role == ProgramRoles.Secretary,
            "Taşınan sekreter oturumu güncel rol ile açılır");
        UnitHierarchyController Controller()
        {
            var context = new DefaultHttpContext { Session = session };
            var controller = new UnitHierarchyController(db, accounts, access, TimeProvider.System,
                NullLogger<UnitHierarchyController>.Instance)
            { ControllerContext = new ControllerContext { HttpContext = context } };
            controller.TempData = new TempDataDictionary(context, new MemoryTempData());
            return controller;
        }

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER dbo.TR_TestAuditFailure ON dbo.ProgramIslemKayitlari AFTER INSERT AS
            BEGIN
                IF EXISTS (SELECT 1 FROM inserted WHERE [Islem] = N'Personel oluşturuldu')
                    THROW 51001, 'Synthetic audit failure', 1;
            END
            """);
        var denied = Controller();
        await denied.CreateStaff("rollback_test@selcuk.edu.tr", "Rollback Test", ProgramRoles.ResponsibleStaff,
            null, "2026-2027");
        Check(denied.TempData["UnitError"]?.ToString()?.Contains("geri alındı") == true &&
            !await accounts.Staff.AsNoTracking().AnyAsync(s => s.Username == "rollback_test@selcuk.edu.tr"),
            "Audit başarısızsa personel hesabı atomik geri alınır");
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER dbo.TR_TestAuditFailure");
        accounts.ChangeTracker.Clear();
        var created = Controller();
        await created.CreateStaff("created_test", "Created Test", ProgramRoles.ResponsibleStaff,
            null, "2026-2027");
        Check(!created.TempData.ContainsKey("UnitError") &&
            await accounts.Staff.AsNoTracking().AnyAsync(s => s.Username == "created_test@selcuk.edu.tr") &&
            await db.Audits.AsNoTracking().AnyAsync(a => a.Action == "Personel oluşturuldu" &&
                a.Detail.Contains("created_test@selcuk.edu.tr")),
            "Başarılı personel hesabı ve audit birlikte kaydedilir");
        Check(created.TempData["NewStaffQuickLoginUsername"]?.ToString() == "created_test@selcuk.edu.tr" &&
            created.TempData["NewStaffQuickLoginLabel"]?.ToString() == "Created Test",
            "Yeni hesap hızlı giriş listesine yalnız kullanıcı adı ve adla aktarılır");
        var firstPassword = created.TempData["UnitCredential"]?.ToString()?.Split("İlk giriş parolası: ").Last();
        Check(AccountConventions.ValidStaffPassword(firstPassword) &&
            (await new StaffService(accounts, NullLogger<StaffService>.Instance)
                .AuthenticateAsync("created_test", firstPassword))?.Username == "created_test@selcuk.edu.tr",
            "Üretilen ilk parola ile kurumsal kısaltmadan giriş yapılır");
        Console.WriteLine("RESULT: 10 SQL migration and transaction checks passed.");
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("FAIL: " + name);
        Console.WriteLine("PASS: " + name);
    }
}
