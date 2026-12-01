using System.Security.Cryptography;
using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

internal static class PilotProvisioningSqlTests
{
    private const string DisposableDatabase = "IskurPilot_Verification20261201";

    public static async Task Run(string[] args)
    {
        static string Option(string[] values, string key) =>
            values.SkipWhile(value => value != key).Skip(1).FirstOrDefault()
            ?? throw new ArgumentException($"{key} gereklidir.");

        var expectedServer = Option(args, "--expect-server");
        var expectedDatabase = Option(args, "--expect-database");
        if (expectedDatabase != DisposableDatabase)
            throw new InvalidOperationException("Bu SQL testi yalnız ayrılmış atılabilir pilot doğrulama veritabanında çalışır.");
        var connection = (await File.ReadAllTextAsync(Option(args, "--connection-file"))).Trim();
        var target = new SqlConnectionStringBuilder(connection);
        if (!string.Equals(target.InitialCatalog, expectedDatabase, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(target.DataSource, expectedServer, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Pilot SQL testi için açıkça belirtilen hedef bağlantı dizesiyle uyuşmuyor.");

        var accountOptions = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(connection).Options;
        var programOptions = new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlServer(connection, sql => sql.MigrationsHistoryTable("ProgramMigrationHistory")).Options;
        await using var accounts = new ApplicationDbContext(accountOptions);
        await using var program = new ProgramDbContext(programOptions);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["PilotEnvironment:Enabled"] = "true",
                ["PilotEnvironment:ExpectedDatabase"] = expectedDatabase,
                ["PilotEnvironment:ExpectedServer"] = expectedServer
            }).Build();
        PilotEnvironmentGuard.EnsureAllowed(configuration, accounts);
        if (!await program.Database.CanConnectAsync() ||
            (await program.Database.GetPendingMigrationsAsync()).Any())
            throw new InvalidOperationException("Atılabilir pilot SQL şeması hazır ve güncel olmalıdır.");
        if (await accounts.Students.AnyAsync(student =>
                student.StudentNo == "269901001" || student.StudentNo == "269901002") ||
            await program.PlacementCohortRows.AnyAsync(row =>
                row.PilotLoginId == "269901001" || row.PilotLoginId == "269901002"))
            throw new InvalidOperationException("Bu doğrulama veritabanında pilot test numaraları kullanılmış; yeni boş bir test veritabanı gerekir.");

        var actorId = Guid.NewGuid();
        var salt = RandomNumberGenerator.GetBytes(16);
        var staffPassword = AccountConventions.NewTechnicalAdminPassword();
        accounts.Staff.Add(new SqlStaffEntity
        {
            Id = actorId, Username = "pilot-sql-" + actorId.ToString("N")[..12] + "@selcuk.edu.tr",
            FullName = "Sentetik Pilot Test Yetkilisi", Role = ProgramRoles.TechnicalAdmin,
            Title = "Sentetik test", Faculty = ProgramRoles.ProgramFaculty, IsActive = true,
            PasswordSalt = Convert.ToBase64String(salt),
            PasswordHash = Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(
                staffPassword, salt, 100_000, HashAlgorithmName.SHA256, 32))
        });
        await accounts.SaveChangesAsync();

        var batch = new PlacementCohortBatch
        {
            Period = "2098-2099", SourceFileName = "synthetic-sql-fixture.xlsx",
            FileSha256 = Convert.ToHexString(SHA256.HashData(RandomNumberGenerator.GetBytes(32))),
            UploadedBy = actorId, RowCount = 2,
            Rows =
            [
                new PlacementCohortRow
                {
                    SourceRow = 2, SourceNumber = 1, FullName = "Pilot Sentetik",
                    Gender = "E", SourcePlace = "Doğrulanmamış test yeri",
                    Department = "Sentetik Bölüm", Selected = true,
                    SelectedAt = DateTime.UtcNow, SelectedBy = actorId,
                    PilotFacultyConfirmed = true, PilotFacultyConfirmedAt = DateTime.UtcNow,
                    PilotFacultyConfirmedBy = actorId,
                    PilotFacultyEvidence = "Sentetik SQL pilot testi için açık doğrulama",
                    PilotLoginId = "269901001", PilotPasswordHash = StudentPassword.Hash("123456"),
                    IsPilot = true, PilotActive = false
                },
                new PlacementCohortRow
                {
                    SourceRow = 3, SourceNumber = 2, FullName = "İkinci Sentetik",
                    Gender = "K", SourcePlace = "Doğrulanmamış test yeri",
                    Department = "Sentetik Bölüm", Selected = false,
                    PilotLoginId = "269901002", PilotPasswordHash = StudentPassword.Hash("654321"),
                    IsPilot = true, PilotActive = false
                }
            ]
        };
        program.PlacementCohortBatches.Add(batch);
        await program.SaveChangesAsync();

        var frozen = new FrozenClock(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
        var service = new PilotCohortProvisioningService(accounts, configuration, frozen);
        var count = await service.ProvisionSelectedAsync(batch.Id, actorId);
        if (count != 1) throw new Exception("Yalnız seçilen bir pilot hesabı açılmalıydı.");

        var account = await accounts.Students.AsNoTracking()
            .SingleAsync(student => student.StudentNo == "269901001");
        var profile = await program.Students.AsNoTracking()
            .SingleAsync(student => student.StudentNo == "269901001");
        var member = await program.LegacyMembers.AsNoTracking()
            .SingleAsync(student => student.StudentNo == "269901001");
        var link = await accounts.AccountLinks.AsNoTracking()
            .SingleAsync(item => item.AccountId == account.Id);
        var participation = await program.Participations.AsNoTracking()
            .SingleAsync(item => item.StudentId == profile.Id);
        var events = await program.AcademicEvents.AsNoTracking()
            .Where(item => item.ParticipationId == participation.Id).ToListAsync();
        var active = await program.PlacementCohortRows.AsNoTracking()
            .SingleAsync(item => item.BatchId == batch.Id && item.SourceNumber == 1);
        if (!StudentPassword.Verify(account.Password, "123456") ||
            account.TcNo != profile.TcNo || profile.TcNo != member.TcNo ||
            link.ProgramStudentId != profile.Id || link.MemberId != member.Id ||
            participation.UnitId != null || participation.Start != new DateOnly(2026, 12, 1) ||
            !active.PilotActive || active.PilotActivatedBy != actorId ||
            events.Count < 9 || events.Any(item => item.Source != "SyntheticPilot" ||
                !item.Title.Contains("SÜMOB verisi değil", StringComparison.Ordinal)))
            throw new Exception("Pilot hesap/profil/katılım veya etiketli akademik örnek veriler tutarsız.");
        if (await accounts.Students.AnyAsync(student => student.StudentNo == "269901002") ||
            await program.Students.AnyAsync(student => student.StudentNo == "269901002") ||
            await program.Participations.AnyAsync(item => item.Student.StudentNo == "269901002"))
            throw new Exception("Seçilmeyen pilot öğrenci için operasyonel hesap açıldı.");

        var session = new MemorySession();
        session.SetString(IskurController.StudentIdKey, account.Id.ToString());
        if (!await new ProgramAccess(accounts, program, frozen).Load(session))
            throw new Exception("Etkin pilot öğrencinin normal program erişimi açılmadı.");
        if (await service.ProvisionSelectedAsync(batch.Id, actorId) != 0 ||
            await accounts.Students.CountAsync(student => student.StudentNo == "269901001") != 1 ||
            await program.Participations.CountAsync(item => item.StudentId == profile.Id) != 1)
            throw new Exception("Tekrarlanan pilot açma işlemi yeni hesap veya katılım oluşturdu.");
        Console.WriteLine("Pilot SQL uçtan uca testi geçti: 1 seçili hesap, 1 katılım, etiketli akademik olaylar, 0 seçilmemiş hesap; tekrar güvenli.");
    }
}
