using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace IskurOtomasyonu.Services;

/// <summary>
/// Pilot identities contain fabricated institutional fields. Shared-database
/// provisioning is opt-in and locked to one staged source batch.
/// </summary>
public static class PilotEnvironmentGuard
{
    // Shared SQL hosting may prepend the subscription name to database names.
    // Isolated pilot mode only accepts these namespaces. The shared target has
    // its own explicit staging and provisioning gates below.
    private static readonly Regex PilotDatabaseName = new(
        @"\A(?:IskurPilot_|softetro_IskurPilot_)[A-Za-z0-9][A-Za-z0-9_]{0,74}\z",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    public static bool IsPilotDatabaseName(string? name) =>
        !string.IsNullOrWhiteSpace(name) &&
        !string.Equals(name, "softetro_iskur", StringComparison.OrdinalIgnoreCase) &&
        PilotDatabaseName.IsMatch(name);

    public static bool IsAllowed(IConfiguration configuration, ApplicationDbContext accounts)
    {
        try { EnsureAllowed(configuration, accounts); return true; }
        catch (InvalidOperationException) { return false; }
        catch (ArgumentException) { return false; }
    }

    public static void EnsureAllowed(IConfiguration configuration, ApplicationDbContext accounts)
    {
        if (!accounts.Database.IsSqlServer())
            throw new InvalidOperationException("Yerleştirme aktarımı SQL Server gerektirir.");

        var isolated = configuration.GetValue<bool>("PilotEnvironment:Enabled");
        var sharedStaging = configuration.GetValue<bool>("PlacementCohort:SharedDatabaseStagingEnabled");
        if (isolated == sharedStaging)
            throw new InvalidOperationException("Yerleştirme aktarımı için yalnız bir hedef modu açık olmalıdır.");

        var expectedDatabase = configuration[isolated
            ? "PilotEnvironment:ExpectedDatabase" : "PlacementCohort:ExpectedDatabase"];
        var expectedServer = configuration[isolated
            ? "PilotEnvironment:ExpectedServer" : "PlacementCohort:ExpectedServer"];
        var connectionString = accounts.Database.GetConnectionString();
        if (!(isolated ? IsPilotDatabaseName(expectedDatabase) :
                string.Equals(expectedDatabase, "softetro_iskur", StringComparison.OrdinalIgnoreCase)) ||
            string.IsNullOrWhiteSpace(expectedServer) ||
            string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Yerleştirme aktarımının SQL hedefi açıkça tanımlanmalıdır.");

        var target = new SqlConnectionStringBuilder(connectionString);
        if (!string.Equals(target.InitialCatalog, expectedDatabase, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(target.DataSource, expectedServer, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Yerleştirme aktarımının SQL hedefi bağlantı dizesiyle eşleşmiyor.");
    }

    public static bool IsProvisioningAllowed(IConfiguration configuration, ApplicationDbContext accounts)
    {
        try { EnsureProvisioningAllowed(configuration, accounts); return true; }
        catch (InvalidOperationException) { return false; }
        catch (ArgumentException) { return false; }
    }

    public static void EnsureProvisioningAllowed(IConfiguration configuration, ApplicationDbContext accounts)
    {
        EnsureAllowed(configuration, accounts);
        if (configuration.GetValue<bool>("PilotEnvironment:Enabled")) return;

        if (!configuration.GetValue<bool>("PlacementCohort:SharedDatabaseProvisioningEnabled") ||
            !Guid.TryParseExact(configuration["PlacementCohort:ProvisioningBatchId"], "D", out var batchId) ||
            batchId == Guid.Empty || !ValidSha256(configuration["PlacementCohort:ProvisioningSourceSha256"]))
            throw new InvalidOperationException("Paylaşılan veritabanında pilot hesap açma ayarı ve kaynak parti kilidi eksik.");
    }

    public static bool IsProvisioningBatchAllowed(IConfiguration configuration, PlacementCohortBatch batch)
    {
        try { EnsureProvisioningBatchAllowed(configuration, batch); return true; }
        catch (InvalidOperationException) { return false; }
    }

    public static void EnsureProvisioningBatchAllowed(IConfiguration configuration, PlacementCohortBatch batch)
    {
        if (configuration.GetValue<bool>("PilotEnvironment:Enabled")) return;
        if (!configuration.GetValue<bool>("PlacementCohort:SharedDatabaseStagingEnabled") ||
            !configuration.GetValue<bool>("PlacementCohort:SharedDatabaseProvisioningEnabled") ||
            !Guid.TryParseExact(configuration["PlacementCohort:ProvisioningBatchId"], "D", out var expectedId) ||
            expectedId == Guid.Empty ||
            !ValidSha256(configuration["PlacementCohort:ProvisioningSourceSha256"]) ||
            batch.Id != expectedId ||
            !string.Equals(batch.FileSha256, configuration["PlacementCohort:ProvisioningSourceSha256"],
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Pilot hesap açma isteği izin verilen kaynak partiyle eşleşmiyor.");
    }

    private static bool ValidSha256(string? value)
    {
        if (value is not { Length: 64 }) return false;
        return value.All(Uri.IsHexDigit);
    }
}
