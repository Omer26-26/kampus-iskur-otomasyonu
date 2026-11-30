using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations;

/// <summary>
/// Renames the existing application, archive and program SQL objects in place.
/// All data and relationships remain in their original physical tables.
/// </summary>
public partial class TurkishPhysicalDatabaseNames : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
            throw new NotSupportedException("Physical Turkish schema rename requires SQL Server.");
        TurkishPhysicalRenameOperations.Up(migrationBuilder);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        if (ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
            throw new NotSupportedException("Physical Turkish schema rollback requires SQL Server.");
        TurkishPhysicalRenameOperations.Down(migrationBuilder);
    }
}
