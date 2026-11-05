using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class ManualRegistrationPeriod : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProgramManualRegistrationReview",
                columns: table => new
                {
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Period = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: false),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    At = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramManualRegistrationReview", x => new { x.MemberId, x.Period });
                    table.ForeignKey(
                        name: "FK_ProgramManualRegistrationReview_LegacyMember_MemberId",
                        column: x => x.MemberId,
                        principalTable: "LegacyMember",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramRegistrationPeriod",
                columns: table => new
                {
                    Period = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: false),
                    Manual = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramRegistrationPeriod", x => x.Period);
                });

            migrationBuilder.InsertData(
                table: "ProgramRegistrationPeriod",
                columns: new[] { "Period", "Manual" },
                values: new object[] { "2026-2027", true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProgramManualRegistrationReview");

            migrationBuilder.DropTable(
                name: "ProgramRegistrationPeriod");
        }
    }
}
