using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

/// <summary>
/// Imports the placement workbook and hash-only manifest into staging tables on
/// the existing hosted database. It never creates a student or participation.
/// </summary>
internal static class OneTimePlacementCohortImport
{
    internal const string MarkerFileName = "import-placement-cohort-20261201.once.json";
    internal const string WorkbookFileName = "iskur_yerlestirme.xlsx";
    internal const string ManifestFileName = "iskur_pilot_hashed_manifest.json";
    private const string DatabaseName = "softetro_iskur";
    private const string MigrationId = "20261201161239_PlacementCohortStaging";
    private const string ActorUsername = "233301066";

    internal sealed record Marker(int Version, string ExpectedServer,
        string ExpectedDatabase, string Period, string SourceFileSha256);
    private sealed record Receipt(string Database, Guid BatchId, string SourceFileSha256,
        int Staged, int Prepared, int Selected, int Active, DateTime CompletedAtUtc);

    internal static Marker ParseMarker(string json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > 2048)
            throw new InvalidDataException("Yerleştirme aktarım işaretçisi geçersiz boyutta.");
        using var document = JsonDocument.Parse(json);
        var expectedFields = new[] { "Version", "ExpectedServer", "ExpectedDatabase",
            "Period", "SourceFileSha256" };
        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !document.RootElement.EnumerateObject().Select(p => p.Name)
                .Order(StringComparer.Ordinal)
                .SequenceEqual(expectedFields.Order(StringComparer.Ordinal)))
            throw new InvalidDataException("Yerleştirme işaretçisinde beklenmeyen alan var.");
        var marker = JsonSerializer.Deserialize<Marker>(json)
            ?? throw new InvalidDataException("Yerleştirme işaretçisi okunamadı.");
        if (marker.Version != 1 || marker.ExpectedDatabase != DatabaseName ||
            string.IsNullOrWhiteSpace(marker.ExpectedServer) ||
            marker.ExpectedServer != marker.ExpectedServer.Trim() ||
            marker.ExpectedServer.Length > 256 ||
            marker.Period != "2026-2027" ||
            marker.SourceFileSha256?.Length != 64 ||
            !marker.SourceFileSha256.All(Uri.IsHexDigit))
            throw new InvalidDataException("Yerleştirme işaretçisinin SQL hedefi veya kaynak özeti geçersiz.");
        return marker;
    }

    internal static async Task ApplyIfRequestedAsync(WebApplication app)
    {
        var dataDirectory = Path.Combine(app.Environment.ContentRootPath, "App_Data");
        var markerPath = Path.Combine(dataDirectory, MarkerFileName);
        if (!File.Exists(markerPath)) return;
        var marker = ParseMarker(await File.ReadAllTextAsync(markerPath));
        var connectionString = app.Configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Yerleştirme için SQL bağlantısı bulunamadı.");
        var target = new SqlConnectionStringBuilder(connectionString);
        if (!string.Equals(target.InitialCatalog, marker.ExpectedDatabase, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(target.DataSource, marker.ExpectedServer, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Yerleştirme işaretçisi canlı SQL bağlantısıyla eşleşmiyor.");

        using var scope = app.Services.CreateScope();
        var program = scope.ServiceProvider.GetRequiredService<ProgramDbContext>();
        var accounts = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        PilotEnvironmentGuard.EnsureAllowed(app.Configuration, accounts);
        if (!program.Database.IsSqlServer() ||
            !(await program.Database.GetAppliedMigrationsAsync()).Contains(MigrationId, StringComparer.Ordinal) ||
            (await program.Database.GetPendingMigrationsAsync()).Any())
            throw new InvalidOperationException("Yerleştirme için program şeması güncel değil.");

        try
        {
            var actor = await accounts.Staff.AsNoTracking().SingleOrDefaultAsync(s =>
                s.Username == ActorUsername && s.IsActive && s.Role == ProgramRoles.TechnicalAdmin)
                ?? throw new InvalidOperationException("Yetkili canlı yönetici hesabı bulunamadı.");
            var workbookPath = Path.Combine(dataDirectory, WorkbookFileName);
            var manifestPath = Path.Combine(dataDirectory, ManifestFileName);
            var workbookBytes = await File.ReadAllBytesAsync(workbookPath);
            if (!string.Equals(Convert.ToHexString(SHA256.HashData(workbookBytes)),
                    marker.SourceFileSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Yerleştirme Excel dosyası beklenen kaynak özetiyle eşleşmiyor.");
            var preview = PlacementCohortImportService.Parse(workbookBytes);
            var manifest = PlacementPilotManifestService.Parse(await File.ReadAllBytesAsync(manifestPath));
            if (preview.Rows.Count != 150 || manifest.Accounts.Count != 150 ||
                !string.Equals(preview.FileSha256, manifest.FileSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Yerleştirme paketi 150 satır veya manifest bütünlüğü koşulunu sağlamıyor.");

            Guid batchId;
            await using (var tx = await program.Database.BeginTransactionAsync(IsolationLevel.Serializable))
            {
                var temporaryNumbers = manifest.Accounts.Select(a => a.StudentNo).ToArray();
                if (await program.Students.AsNoTracking()
                        .AnyAsync(s => temporaryNumbers.Contains(s.StudentNo)) ||
                    await program.LegacyMembers.AsNoTracking()
                        .AnyAsync(m => temporaryNumbers.Contains(m.StudentNo)))
                    throw new InvalidDataException("Geçici öğrenci numarası mevcut program veya arşiv kaydıyla çakışıyor.");
                var (batch, _) = await PlacementCohortStageService.StageAsync(program, preview,
                    marker.Period, WorkbookFileName, actor.Id, "placement-startup-import",
                    DateTime.UtcNow);
                await PlacementPilotManifestService.PrepareAsync(program, accounts,
                    app.Configuration, batch.Id, manifest, actor.Id,
                    "placement-startup-import", DateTime.UtcNow);
                var rows = await program.PlacementCohortRows.AsNoTracking()
                    .Where(r => r.BatchId == batch.Id).ToListAsync();
                if (rows.Count != 150 || rows.Any(r => r.Selected || r.PilotActive ||
                    !r.IsPilot || r.PilotLoginId == null || r.PilotPasswordHash == null) ||
                    rows.Select(r => r.PilotLoginId).Distinct().Count() != 150)
                    throw new InvalidDataException("Aktarım sonrası inaktif pilot satırlarının bütünlüğü sağlanamadı.");
                await tx.CommitAsync();
                batchId = batch.Id;
                app.Logger.LogInformation(
                    "Placement cohort staging completed: batch={BatchId}, rows={Count}, sha256={Hash}",
                    batchId, rows.Count, preview.FileSha256);
            }

            var receipt = new Receipt(DatabaseName, batchId, preview.FileSha256,
                150, 150, 0, 0, DateTime.UtcNow);
            await File.WriteAllTextAsync(Path.Combine(dataDirectory,
                "placement-cohort-import-receipt.json"),
                JsonSerializer.Serialize(receipt, new JsonSerializerOptions { WriteIndented = true }));
            File.Delete(markerPath);
            try
            {
                File.Delete(workbookPath);
                File.Delete(manifestPath);
            }
            catch (Exception cleanupError) when (cleanupError is IOException or UnauthorizedAccessException)
            {
                app.Logger.LogWarning(cleanupError,
                    "Placement import succeeded; remove remaining source files from App_Data.");
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            await RecordFailureAsync(app, dataDirectory, error);
        }
        catch (Exception error) when (error is InvalidDataException or InvalidOperationException or
            SqlException or DbUpdateException or JsonException)
        {
            await RecordFailureAsync(app, dataDirectory, error);
        }
    }

    private static async Task RecordFailureAsync(WebApplication app, string dataDirectory,
        Exception error)
    {
        app.Logger.LogError(error, "Placement cohort staging did not finish; marker retained for retry.");
        try
        {
            await File.AppendAllTextAsync(Path.Combine(dataDirectory,
                    "placement-cohort-import-error.log"),
                $"{DateTime.UtcNow:O} {error.GetType().Name}: import incomplete; see application log.{Environment.NewLine}");
        }
        catch (Exception logError) when (logError is IOException or UnauthorizedAccessException)
        {
            app.Logger.LogWarning(logError, "Could not write placement import failure receipt.");
        }
    }
}
