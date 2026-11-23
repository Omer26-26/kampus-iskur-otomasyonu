using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class ProgramArchiveMessagesPlanRevisions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "ProgramMonthlyPlan",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "ProgramArchiveBatch",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Faculty = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AcademicPeriod = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SourceFileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SourceOwner = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ColumnMeaning = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ReliabilityNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    FileSha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    RowCount = table.Column<int>(type: "int", nullable: false),
                    ImportedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UploadedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ImportedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RevertedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RevertedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RevertReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramArchiveBatch", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProgramMessage",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Faculty = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SenderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderRole = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    RecipientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientRole = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ParticipationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RelatedKind = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    RelatedRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Subject = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReadAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramMessage", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProgramProgramPlanRevision",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    State = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramProgramPlanRevision", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramProgramPlanRevision_ProgramMonthlyPlan_PlanId",
                        column: x => x.PlanId,
                        principalTable: "ProgramMonthlyPlan",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramArchiveEvent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Faculty = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AcademicPeriod = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SourceRow = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    StudentNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    TcNo = table.Column<string>(type: "nvarchar(11)", maxLength: 11, nullable: false),
                    StudentName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AcademicDepartment = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    WorkUnitName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    UnitResponsibleName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResponsibleStaffName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PlannedMinutes = table.Column<int>(type: "int", nullable: true),
                    ActualMinutes = table.Column<int>(type: "int", nullable: true),
                    SourceReference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Active = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramArchiveEvent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramArchiveEvent_ProgramArchiveBatch_BatchId",
                        column: x => x.BatchId,
                        principalTable: "ProgramArchiveBatch",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramArchiveBatch_FileSha256",
                table: "ProgramArchiveBatch",
                column: "FileSha256",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramArchiveEvent_BatchId",
                table: "ProgramArchiveEvent",
                column: "BatchId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramArchiveEvent_Faculty_AcademicPeriod_Kind_StudentNo_Date",
                table: "ProgramArchiveEvent",
                columns: new[] { "Faculty", "AcademicPeriod", "Kind", "StudentNo", "Date" },
                unique: true,
                filter: "[Active] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramMessage_RecipientId_SentAt",
                table: "ProgramMessage",
                columns: new[] { "RecipientId", "SentAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramMessage_SenderId_SentAt",
                table: "ProgramMessage",
                columns: new[] { "SenderId", "SentAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramPlanRevision_PlanId_Version",
                table: "ProgramProgramPlanRevision",
                columns: new[] { "PlanId", "Version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProgramArchiveEvent");

            migrationBuilder.DropTable(
                name: "ProgramMessage");

            migrationBuilder.DropTable(
                name: "ProgramProgramPlanRevision");

            migrationBuilder.DropTable(
                name: "ProgramArchiveBatch");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "ProgramMonthlyPlan");
        }
    }
}
