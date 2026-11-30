using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.LegacyMigrations;

/// <summary>
/// Updates the archive model snapshot. The physical archive tables are renamed
/// atomically by the final ProgramDbContext migration together with the account
/// and program tables in the same SQL Server database.
/// </summary>
public partial class TurkishLegacySnapshot : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
