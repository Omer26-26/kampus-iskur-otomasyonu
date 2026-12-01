using IskurOtomasyonu.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace IskurOtomasyonu.Services;

/// <summary>
/// Pilot identities contain fabricated institutional fields. They may only be
/// provisioned into a separately named SQL Server database for test use.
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
        if (!configuration.GetValue<bool>("PilotEnvironment:Enabled") || !accounts.Database.IsSqlServer())
            throw new InvalidOperationException("Pilot hesapları yalnız açıkça etkinleştirilmiş ayrı SQL test veritabanında oluşturulabilir.");

        var expectedDatabase = configuration["PilotEnvironment:ExpectedDatabase"];
        var expectedServer = configuration["PilotEnvironment:ExpectedServer"];
        var connectionString = accounts.Database.GetConnectionString();
        if (!IsPilotDatabaseName(expectedDatabase) ||
            string.IsNullOrWhiteSpace(expectedServer) ||
            string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Pilot test ortamının SQL hedefi açıkça tanımlanmalıdır.");

        var target = new SqlConnectionStringBuilder(connectionString);
        if (!string.Equals(target.InitialCatalog, expectedDatabase, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(target.DataSource, expectedServer, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Pilot test veritabanı hedefi bağlantı dizesiyle eşleşmiyor.");
    }
}
