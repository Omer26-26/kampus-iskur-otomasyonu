using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace IskurOtomasyonu.Data;

// The archive context has its own migration history. EF tooling uses this
// isolated design-time target instead of starting the web application.
public sealed class LegacyDbContextFactory : IDesignTimeDbContextFactory<LegacyDbContext>
{
    public LegacyDbContext CreateDbContext(string[] args)
    {
        const string designTimeConnection =
            "Server=127.0.0.1;Database=IskurVerification_DesignTime;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=1";
        var options = new DbContextOptionsBuilder<LegacyDbContext>()
            .UseSqlServer(designTimeConnection, sql => sql.MigrationsHistoryTable("LegacyMigrationHistory"))
            .Options;
        return new LegacyDbContext(options);
    }
}
