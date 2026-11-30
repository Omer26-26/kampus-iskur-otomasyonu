using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace IskurOtomasyonu.Data;

// EF tooling must be able to scaffold a migration before the production schema
// has been upgraded. This inert local target is only a design-time default;
// database update commands must pass their intended connection explicitly.
public sealed class ProgramDbContextFactory : IDesignTimeDbContextFactory<ProgramDbContext>
{
    public ProgramDbContext CreateDbContext(string[] args)
    {
        const string designTimeConnection =
            "Server=127.0.0.1;Database=IskurVerification_DesignTime;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=1";
        var options = new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlServer(designTimeConnection, sql => sql.MigrationsHistoryTable("ProgramMigrationHistory"))
            .Options;
        return new ProgramDbContext(options);
    }
}
