using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

static class PlacementCohortCli
{
    public static async Task Run(string[] args, bool import)
    {
        static string? Option(string[] args, string name)
        {
            var index = Array.FindIndex(args, arg => arg == name);
            return index < 0 || index + 1 >= args.Length ? null : args[index + 1];
        }

        var source = Option(args, "--source-file") ??
            throw new ArgumentException("--source-file gereklidir.");
        if (!string.Equals(Path.GetExtension(source), ".xlsx", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Yerleştirme kaynağı .xlsx olmalıdır.");
        var preview = PlacementCohortImportService.Parse(await File.ReadAllBytesAsync(source));
        Console.WriteLine($"Kaynak doğrulandı: satır={preview.Rows.Count}, inceleme={preview.Rows.Count(row => row.ReviewNote.Length > 0)}, SHA256={preview.FileSha256}");
        var manifestPath = Option(args, "--manifest-file");
        if (!import)
        {
            if (manifestPath != null)
            {
                var manifest = PlacementPilotManifestService.Parse(await File.ReadAllBytesAsync(manifestPath));
                if (!string.Equals(manifest.FileSha256, preview.FileSha256, StringComparison.OrdinalIgnoreCase) ||
                    manifest.Accounts.Count != preview.Rows.Count ||
                    preview.Rows.Any(row => !manifest.Accounts.Any(account => account.SourceOrdinal == row.SourceNumber)))
                    throw new InvalidDataException("Manifest kaynak dosyayla eşleşmiyor.");
                Console.WriteLine($"Manifest doğrulandı: inaktif giriş hazırlığı={manifest.Accounts.Count}");
            }
            return;
        }

        var period = Option(args, "--period") ?? throw new ArgumentException("--period gereklidir.");
        if (period.Length != 9 || period[4] != '-' ||
            !int.TryParse(period[..4], out var start) || !int.TryParse(period[5..], out var end) ||
            start is < 2000 or > 2100 || end != start + 1)
            throw new InvalidDataException("Dönem YYYY-YYYY biçiminde ardışık yıllar olmalıdır.");
        var connectionFile = Option(args, "--connection-file") ??
            throw new ArgumentException("--connection-file gereklidir.");
        var expectedServer = Option(args, "--expect-server") ??
            throw new ArgumentException("--expect-server gereklidir.");
        var expectedDatabase = Option(args, "--expect-database") ??
            throw new ArgumentException("--expect-database gereklidir.");
        var sharedStaging = args.Contains("--shared-staging", StringComparer.Ordinal);
        var connection = (await File.ReadAllTextAsync(connectionFile)).Trim();
        var target = new SqlConnectionStringBuilder(connection);
        if (!(sharedStaging
                ? string.Equals(expectedDatabase, "softetro_iskur", StringComparison.OrdinalIgnoreCase)
                : PilotEnvironmentGuard.IsPilotDatabaseName(expectedDatabase)) ||
            !string.Equals(target.InitialCatalog, expectedDatabase, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(target.DataSource, expectedServer, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("SQL hedefi istenen aktarım moduyla eşleşmiyor.");

        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlServer(connection, sql => sql.MigrationsHistoryTable("ProgramMigrationHistory")).Options);
        await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(connection).Options);
        if (!await db.Database.CanConnectAsync())
            throw new InvalidOperationException("SQL veritabanına erişilemiyor.");
        if ((await db.Database.GetPendingMigrationsAsync()).Any())
            throw new InvalidOperationException("SQL şeması güncel değil; migration ayrı uygulanmalıdır.");

        var stagingConfiguration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["PilotEnvironment:Enabled"] = (!sharedStaging).ToString(),
                ["PilotEnvironment:ExpectedServer"] = sharedStaging ? null : expectedServer,
                ["PilotEnvironment:ExpectedDatabase"] = sharedStaging ? null : expectedDatabase,
                ["PlacementCohort:SharedDatabaseStagingEnabled"] = sharedStaging.ToString(),
                ["PlacementCohort:ExpectedServer"] = sharedStaging ? expectedServer : null,
                ["PlacementCohort:ExpectedDatabase"] = sharedStaging ? expectedDatabase : null
            }).Build();
        PilotEnvironmentGuard.EnsureAllowed(stagingConfiguration, accounts);

        var actorText = Option(args, "--actor-id");
        var actorId = Guid.Empty;
        if (actorText != null && !Guid.TryParse(actorText, out actorId))
            throw new InvalidDataException("--actor-id GUID olmalıdır.");
        if (sharedStaging && actorId == Guid.Empty)
            throw new InvalidDataException("Canlı veritabanında aktarım için yetkili --actor-id zorunludur.");
        if (actorId != Guid.Empty)
        {
            if (!await accounts.Staff.AsNoTracking().AnyAsync(staff => staff.Id == actorId && staff.IsActive &&
                (staff.Role == ProgramRoles.TechnicalAdmin ||
                 staff.Role == ProgramRoles.Secretary && staff.Faculty == ProgramRoles.ProgramFaculty)))
                throw new UnauthorizedAccessException("Pilot paketinin işlem yapan personeli yetkili değil.");
        }
        var (batch, created) = await PlacementCohortStageService.StageAsync(db, preview, period,
            Path.GetFileName(source), actorId, "pilot-stage-cli", DateTime.UtcNow);
        if (manifestPath != null)
        {
            var manifest = PlacementPilotManifestService.Parse(await File.ReadAllBytesAsync(manifestPath));
            await PlacementPilotManifestService.PrepareAsync(db, accounts, stagingConfiguration,
                batch.Id, manifest, actorId, "pilot-stage-cli", DateTime.UtcNow);
        }
        var rows = await db.PlacementCohortRows.AsNoTracking().Where(row => row.BatchId == batch.Id)
            .Select(row => new { row.Selected, row.PilotActive, row.PilotLoginId }).ToListAsync();
        Console.WriteLine($"{(created ? "Yeni paket" : "Var olan paket")}: id={batch.Id}, satır={rows.Count}, seçili={rows.Count(row => row.Selected)}, aktif={rows.Count(row => row.PilotActive)}, inaktif giriş hazır={rows.Count(row => row.PilotLoginId != null && !row.PilotActive)}");
    }
}
