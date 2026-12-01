using IskurOtomasyonu.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace IskurOtomasyonu.Services;

/// <summary>
/// Pilot identities contain fabricated institutional fields. A shared live
/// database may hold inactive staging rows, but account provisioning still
/// requires an isolated pilot database.
/// </summary>
public static class PilotEnvironmentGuard
{
    // Shared SQL hosting may prepend the subscription name to database names.
    // Only these two explicit pilot namespaces are allowed; the existing live
    // database must never become a pilot target through configuration alone.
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
        if (!configuration.GetValue<bool>("PilotEnvironment:Enabled") ||
            configuration.GetValue<bool>("PlacementCohort:SharedDatabaseStagingEnabled"))
            throw new InvalidOperationException("Canlı veritabanındaki hazırlık kayıtlarından pilot hesabı açılamaz.");
        EnsureAllowed(configuration, accounts);
    }
}
