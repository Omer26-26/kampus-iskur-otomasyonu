using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class QrDailyScheduleSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProgramQrSchedule",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DayKey = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    EntryTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    ExitTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    WindowMinutes = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramQrSchedule", x => x.Id);
                    table.CheckConstraint("CK_QrScheduleMinutes", "[WindowMinutes] BETWEEN 1 AND 120");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramQrSchedule_Scope_DayKey",
                table: "ProgramQrSchedule",
                columns: new[] { "Scope", "DayKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProgramQrSchedule");
        }
    }
}
