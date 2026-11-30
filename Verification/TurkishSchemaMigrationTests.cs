using IskurOtomasyonu.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using System.Text.RegularExpressions;

internal static class TurkishSchemaMigrationTests
{
    private const string PreviousProgramMigration = "20261123152133_ProgramPlanDraft";

    public static async Task Run(string connectionString)
    {
        var target = new SqlConnectionStringBuilder(connectionString);
        if (!target.InitialCatalog.StartsWith("IskurVerification_", StringComparison.Ordinal))
            throw new InvalidOperationException("Yalnız ayrı IskurVerification_ sentetik SQL veritabanı kullanılabilir.");

        var programOptions = new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("ProgramMigrationHistory")).Options;
        var legacyOptions = new DbContextOptionsBuilder<LegacyDbContext>()
            .UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("LegacyMigrationHistory")).Options;
        var accountOptions = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(connectionString).Options;
        await using var program = new ProgramDbContext(programOptions);
        if ((await program.Database.GetAppliedMigrationsAsync()).Any())
            throw new InvalidOperationException("Şema geçiş testi boş ve ayrı bir sentetik veritabanı gerektirir.");

        await using var account = new ApplicationDbContext(accountOptions);
        foreach (var file in new[] { "Data/local-application-schema.sql", "Data/local-staff-schema.sql" })
            foreach (var batch in Regex.Split(await File.ReadAllTextAsync(file), @"(?im)^GO\s*$"))
                if (!string.IsNullOrWhiteSpace(batch))
                    await account.Database.ExecuteSqlRawAsync(batch);

        var migrator = program.Database.GetService<IMigrator>();
        await migrator.MigrateAsync("20261023173037_RegistrationDecisions");
        await using var legacy = new LegacyDbContext(legacyOptions);
        await legacy.Database.MigrateAsync(); // The Turkish snapshot migration has no physical operations.
        await migrator.MigrateAsync(PreviousProgramMigration);

        await program.Database.ExecuteSqlRawAsync("""
            INSERT dbo.Staff
                (Id,Username,FullName,PasswordHash,PasswordSalt,[Role],Faculty,Department,IsActive,Title,PersonnelNumber)
            VALUES
                ('10000000-0000-0000-0000-000000000001','migration_staff@example.invalid',N'Örnek Sorumlu',
                 'hash','salt','SECRETARY',N'Teknoloji Fakültesi',N'',1,N'Sekreter','SICIL-001');
            INSERT dbo.Students
                (Id,StudentEmail,Password,FirstName,LastName,TcNo,StudentNo,Faculty,Department,Grade,Phone)
            VALUES
                ('20000000-0000-0000-0000-000000000001','migration_student@example.invalid','hash',
                 N'Örnek',N'Öğrenci','90000000001','900000001',N'Teknoloji Fakültesi',N'Bilgisayar Mühendisliği',
                 N'1. Sınıf','05000000001');
            INSERT dbo.LegacyMember
                (Id,FirstName,LastName,TcNo,StudentNo,Faculty,Department,Email,Phone,CreatedAt,IsActive)
            VALUES
                ('30000000-0000-0000-0000-000000000001',N'Örnek',N'Öğrenci','90000000001','900000001',
                 N'Teknoloji Fakültesi',N'Bilgisayar Mühendisliği','migration_student@example.invalid',
                 '05000000001',SYSUTCDATETIME(),1);
            INSERT dbo.ProgramProgramStudent
                (Id,TcNo,StudentNo,Name,Faculty,Department,Email,Phone,Iban,RegistrationYear,Active)
            VALUES
                ('40000000-0000-0000-0000-000000000001','90000000001','900000001',N'Örnek Öğrenci',
                 N'Teknoloji Fakültesi',N'Bilgisayar Mühendisliği','migration_student@example.invalid',
                 '05000000001','TR00',2026,1);
            INSERT dbo.StudentAccountLink (AccountId,ProgramStudentId,MemberId)
            VALUES
                ('20000000-0000-0000-0000-000000000001',
                 '40000000-0000-0000-0000-000000000001',
                 '30000000-0000-0000-0000-000000000001');
            """);

        Check(await Scalar(connectionString, "SELECT COUNT(*) FROM dbo.StudentAccountLink") == 1,
            "Eski şemada bağlantılı sentetik satır var");
        await migrator.MigrateAsync();

        Check(await Scalar(connectionString, "SELECT COUNT(*) FROM dbo.OgrenciHesapBaglantilari") == 1,
            "Öğrenci bağlantısı veri kaybı olmadan taşındı");
        Check(await Scalar(connectionString, "SELECT COUNT(*) FROM dbo.Personeller WHERE SicilNo='SICIL-001'") == 1,
            "Personel kaydı ve Türkçe sütun korundu");
        Check(await Scalar(connectionString, "SELECT COUNT(*) FROM dbo.ArsivUyeler WHERE OgrenciNo='900000001'") == 1,
            "Arşiv kaydı korundu");
        Check(await Scalar(connectionString, "SELECT COUNT(*) FROM dbo.ProgramOgrenciler WHERE OgrenciNo='900000001'") == 1,
            "Program kaydı korundu");
        Check(await Scalar(connectionString, "SELECT CASE WHEN OBJECT_ID(N'dbo.ProgramProgramStudent',N'U') IS NULL AND COL_LENGTH(N'dbo.ArsivAnlikGoruntuler',N'UyeIlkAd') IS NOT NULL THEN 1 ELSE 0 END") == 1,
            "Eski tablo adı kalktı ve owned arşiv sütunu taşındı");
        Check(await Scalar(connectionString, "SELECT COUNT(*) FROM sys.foreign_keys WHERE parent_object_id=OBJECT_ID(N'dbo.OgrenciHesapBaglantilari') AND is_disabled=0 AND is_not_trusted=0") >= 3,
            "Öğrenci bağlantısının FK'leri etkin ve güvenilir");

        await using (var sql = new SqlConnection(connectionString))
        {
            await sql.OpenAsync();
            await using var filter = new SqlCommand("SELECT filter_definition FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.Personeller') AND name=N'IX_Personeller_SicilNo'", sql);
            Check((await filter.ExecuteScalarAsync())?.ToString()?.Contains("SicilNo", StringComparison.Ordinal) == true,
                "Filtreli sicil indeksi yeni sütunu kullanıyor");
        }
        try
        {
            await program.Database.ExecuteSqlRawAsync("""
                INSERT dbo.Personeller
                    (Id,KullaniciAdi,AdSoyad,ParolaOzet,ParolaTuz,[Rol],Fakulte,Bolum,AktifMi,Unvan,SicilNo)
                VALUES
                    ('10000000-0000-0000-0000-000000000002','duplicate_staff@example.invalid',N'Tekrar',
                     'hash','salt','SECRETARY',N'Teknoloji Fakültesi',N'',1,N'Sekreter','SICIL-001');
                """);
            throw new InvalidOperationException("Filtreli unique indeks yinelenen sicili reddetmedi.");
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            // The filtered unique index rejects the duplicate as expected.
        }

        Check(await account.Students.AsNoTracking().AnyAsync(s => s.StudentNo == "900000001"),
            "ApplicationDbContext yeni fiziksel adları okuyor");
        Check(await legacy.Members.AsNoTracking().AnyAsync(m => m.StudentNo == "900000001"),
            "LegacyDbContext yeni fiziksel adları okuyor");
        var snapshotSql = legacy.Snapshots.AsNoTracking().ToQueryString();
        Check(snapshotSql.Contains("[UyeIlkAd]", StringComparison.Ordinal) &&
              snapshotSql.Contains("[UyeOgrenciNo]", StringComparison.Ordinal) &&
              snapshotSql.Contains("[UyeKapanmaGerekce]", StringComparison.Ordinal),
            "Arşiv anlık görüntüsü üye alanları mevcut sütunlarla eşleşiyor");
        await legacy.Snapshots.AsNoTracking().ToListAsync();
        Check(await program.Students.AsNoTracking().AnyAsync(s => s.StudentNo == "900000001"),
            "ProgramDbContext yeni fiziksel adları okuyor");

        await migrator.MigrateAsync(PreviousProgramMigration);
        Check(await Scalar(connectionString, "SELECT COUNT(*) FROM dbo.StudentAccountLink") == 1,
            "Geri dönüşte bağlantılı satır korundu");
        Check(await Scalar(connectionString, "SELECT COUNT(*) FROM dbo.Students WHERE StudentNo='900000001'") == 1,
            "Geri dönüşte hesap eski tablo ve sütun adında");
        Check(await Scalar(connectionString, "SELECT COUNT(*) FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.Students') AND name=N'IX_Students_Email'") == 1,
            "Geri dönüşte tarihsel indeks adı korundu");
        await migrator.MigrateAsync();
        Check(await Scalar(connectionString, "SELECT COUNT(*) FROM dbo.OgrenciHesapBaglantilari") == 1,
            "İkinci ileri geçiş de satırları korudu");

        Console.WriteLine("RESULT: Turkish schema Up/Down and linked synthetic data passed.");
    }

    private static async Task<int> Scalar(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private static void Check(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException("FAIL: " + description);
        Console.WriteLine("PASS: " + description);
    }
}
