using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class WeeklyClassSchedule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProgramWeeklyClassDay",
                columns: table => new
                {
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Weekday = table.Column<int>(type: "int", nullable: false),
                    MorningClass = table.Column<bool>(type: "bit", nullable: false),
                    AfternoonClass = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramWeeklyClassDay", x => new { x.StudentId, x.Weekday });
                    table.CheckConstraint("CK_WeeklyClassWeekday", "[Weekday] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_ProgramWeeklyClassDay_ProgramProgramStudent_StudentId",
                        column: x => x.StudentId,
                        principalTable: "ProgramProgramStudent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProgramWeeklyClassDay");
        }
    }
}
