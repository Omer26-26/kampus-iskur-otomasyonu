using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class WorkUnitAttendanceLocation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "ProgramProgramWorkUnit",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "ProgramProgramWorkUnit",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "RadiusMeters",
                table: "ProgramProgramWorkUnit",
                type: "float",
                nullable: false,
                defaultValue: 50.0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "ProgramProgramWorkUnit");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "ProgramProgramWorkUnit");

            migrationBuilder.DropColumn(
                name: "RadiusMeters",
                table: "ProgramProgramWorkUnit");
        }
    }
}

