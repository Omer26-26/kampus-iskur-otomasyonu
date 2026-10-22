using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class ProgramExamDeclarations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MaxPlanningMonthsAhead",
                table: "ProgramProgramPolicy",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "ProgramPlanExcludedDay",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramPlanExcludedDay", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramPlanExcludedDay_ProgramMonthlyPlan_PlanId",
                        column: x => x.PlanId,
                        principalTable: "ProgramMonthlyPlan",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramPlanExcludedDay_PlanId_Date",
                table: "ProgramPlanExcludedDay",
                columns: new[] { "PlanId", "Date" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProgramPlanExcludedDay");

            migrationBuilder.DropColumn(
                name: "MaxPlanningMonthsAhead",
                table: "ProgramProgramPolicy");
        }
    }
}
