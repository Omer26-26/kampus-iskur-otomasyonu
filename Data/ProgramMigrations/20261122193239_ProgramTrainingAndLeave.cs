using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class ProgramTrainingAndLeave : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LocationDescription",
                table: "ProgramProgramWorkUnit",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "ProgramLeaveMovement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParticipationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LeaveId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Delta = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramLeaveMovement", x => x.Id);
                    table.CheckConstraint("CK_LeaveMovementDelta", "[Delta] <> 0");
                    table.ForeignKey(
                        name: "FK_ProgramLeaveMovement_ProgramParticipation_ParticipationId",
                        column: x => x.ParticipationId,
                        principalTable: "ProgramParticipation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProgramLeaveMovement_ProgramProgramLeave_LeaveId",
                        column: x => x.LeaveId,
                        principalTable: "ProgramProgramLeave",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramTraining",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Faculty = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Announcement = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramTraining", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProgramTrainingAttendance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrainingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParticipationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VerifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VerifiedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramTrainingAttendance", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramTrainingAttendance_ProgramParticipation_ParticipationId",
                        column: x => x.ParticipationId,
                        principalTable: "ProgramParticipation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProgramTrainingAttendance_ProgramTraining_TrainingId",
                        column: x => x.TrainingId,
                        principalTable: "ProgramTraining",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramTrainingExcuse",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrainingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParticipationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Explanation = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    StoredFileName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    OriginalFileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramTrainingExcuse", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramTrainingExcuse_ProgramParticipation_ParticipationId",
                        column: x => x.ParticipationId,
                        principalTable: "ProgramParticipation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProgramTrainingExcuse_ProgramTraining_TrainingId",
                        column: x => x.TrainingId,
                        principalTable: "ProgramTraining",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramLeaveMovement_LeaveId",
                table: "ProgramLeaveMovement",
                column: "LeaveId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramLeaveMovement_ParticipationId_At",
                table: "ProgramLeaveMovement",
                columns: new[] { "ParticipationId", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramTraining_Faculty_Date",
                table: "ProgramTraining",
                columns: new[] { "Faculty", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramTrainingAttendance_ParticipationId",
                table: "ProgramTrainingAttendance",
                column: "ParticipationId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramTrainingAttendance_TrainingId_ParticipationId",
                table: "ProgramTrainingAttendance",
                columns: new[] { "TrainingId", "ParticipationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramTrainingExcuse_ParticipationId",
                table: "ProgramTrainingExcuse",
                column: "ParticipationId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramTrainingExcuse_TrainingId_ParticipationId",
                table: "ProgramTrainingExcuse",
                columns: new[] { "TrainingId", "ParticipationId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProgramLeaveMovement");

            migrationBuilder.DropTable(
                name: "ProgramTrainingAttendance");

            migrationBuilder.DropTable(
                name: "ProgramTrainingExcuse");

            migrationBuilder.DropTable(
                name: "ProgramTraining");

            migrationBuilder.DropColumn(
                name: "LocationDescription",
                table: "ProgramProgramWorkUnit");
        }
    }
}
