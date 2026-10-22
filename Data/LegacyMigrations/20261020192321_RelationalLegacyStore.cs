using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.LegacyMigrations
{
    /// <inheritdoc />
    public partial class RelationalLegacyStore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LegacyCompletion",
                columns: table => new
                {
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Faculty = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    At = table.Column<DateTime>(type: "datetime2", nullable: false),
                    By = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacyCompletion", x => new { x.Date, x.Faculty });
                });

            migrationBuilder.CreateTable(
                name: "LegacyMember",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FirstName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LastName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TcNo = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    StudentNo = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Faculty = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Department = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    ClosureReason = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacyMember", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LegacyMonth",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Month = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Faculty = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Locked = table.Column<bool>(type: "bit", nullable: false),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ApprovedBy = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacyMonth", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LegacyState",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    SourceFingerprint = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ImportedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacyState", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LegacyTraining",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Faculty = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacyTraining", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LegacyChange",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    At = table.Column<DateTime>(type: "datetime2", nullable: false),
                    By = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Faculty = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Before = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    After = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacyChange", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LegacyChange_LegacyMember_MemberId",
                        column: x => x.MemberId,
                        principalTable: "LegacyMember",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LegacyCorrection",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    RequestedStatus = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    State = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReviewNote = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacyCorrection", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LegacyCorrection_LegacyMember_MemberId",
                        column: x => x.MemberId,
                        principalTable: "LegacyMember",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LegacyEntry",
                columns: table => new
                {
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    LeaveReceivedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LeaveReceivedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacyEntry", x => new { x.MemberId, x.Date });
                    table.ForeignKey(
                        name: "FK_LegacyEntry_LegacyMember_MemberId",
                        column: x => x.MemberId,
                        principalTable: "LegacyMember",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LegacyProfile",
                columns: table => new
                {
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsReserve = table.Column<bool>(type: "bit", nullable: false),
                    Grade = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ScheduleFile = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ScheduleName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: true),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacyProfile", x => x.MemberId);
                    table.ForeignKey(
                        name: "FK_LegacyProfile_LegacyMember_MemberId",
                        column: x => x.MemberId,
                        principalTable: "LegacyMember",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LegacyWorkdayChange",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    MorningClass = table.Column<bool>(type: "bit", nullable: false),
                    AfternoonClass = table.Column<bool>(type: "bit", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    State = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NewDays = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacyWorkdayChange", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LegacyWorkdayChange_LegacyMember_MemberId",
                        column: x => x.MemberId,
                        principalTable: "LegacyMember",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StudentAccountLink",
                columns: table => new
                {
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProgramStudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentAccountLink", x => x.AccountId);
                    table.ForeignKey(
                        name: "FK_StudentAccountLink_LegacyMember_MemberId",
                        column: x => x.MemberId,
                        principalTable: "LegacyMember",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentAccountLink_ProgramProgramStudent_ProgramStudentId",
                        column: x => x.ProgramStudentId,
                        principalTable: "ProgramProgramStudent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentAccountLink_Students_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LegacySnapshot",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MonthId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SnapshotMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Member_FirstName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Member_LastName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Member_TcNo = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Member_StudentNo = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Member_Faculty = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Member_Department = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Member_Email = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Member_Phone = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Member_CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Member_IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Member_ClosureReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Unit = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacySnapshot", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LegacySnapshot_LegacyMonth_MonthId",
                        column: x => x.MonthId,
                        principalTable: "LegacyMonth",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LegacyProfileDay",
                columns: table => new
                {
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Day = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacyProfileDay", x => new { x.MemberId, x.Day });
                    table.ForeignKey(
                        name: "FK_LegacyProfileDay_LegacyProfile_MemberId",
                        column: x => x.MemberId,
                        principalTable: "LegacyProfile",
                        principalColumn: "MemberId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LegacyWeek",
                columns: table => new
                {
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Week = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacyWeek", x => new { x.MemberId, x.Week });
                    table.ForeignKey(
                        name: "FK_LegacyWeek_LegacyProfile_MemberId",
                        column: x => x.MemberId,
                        principalTable: "LegacyProfile",
                        principalColumn: "MemberId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LegacyCell",
                columns: table => new
                {
                    SnapshotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacyCell", x => new { x.SnapshotId, x.Date });
                    table.ForeignKey(
                        name: "FK_LegacyCell_LegacySnapshot_SnapshotId",
                        column: x => x.SnapshotId,
                        principalTable: "LegacySnapshot",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LegacyWeekDay",
                columns: table => new
                {
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Week = table.Column<DateOnly>(type: "date", nullable: false),
                    Day = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacyWeekDay", x => new { x.MemberId, x.Week, x.Day });
                    table.ForeignKey(
                        name: "FK_LegacyWeekDay_LegacyWeek_MemberId_Week",
                        columns: x => new { x.MemberId, x.Week },
                        principalTable: "LegacyWeek",
                        principalColumns: new[] { "MemberId", "Week" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LegacyChange_MemberId",
                table: "LegacyChange",
                column: "MemberId");

            migrationBuilder.CreateIndex(
                name: "IX_LegacyCorrection_MemberId",
                table: "LegacyCorrection",
                column: "MemberId");

            migrationBuilder.CreateIndex(
                name: "IX_LegacyMember_StudentNo",
                table: "LegacyMember",
                column: "StudentNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LegacyMember_TcNo",
                table: "LegacyMember",
                column: "TcNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LegacyMonth_Month_Faculty",
                table: "LegacyMonth",
                columns: new[] { "Month", "Faculty" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LegacySnapshot_MonthId_MemberId",
                table: "LegacySnapshot",
                columns: new[] { "MonthId", "MemberId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LegacyWorkdayChange_MemberId",
                table: "LegacyWorkdayChange",
                column: "MemberId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentAccountLink_MemberId",
                table: "StudentAccountLink",
                column: "MemberId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentAccountLink_ProgramStudentId",
                table: "StudentAccountLink",
                column: "ProgramStudentId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LegacyCell");

            migrationBuilder.DropTable(
                name: "LegacyChange");

            migrationBuilder.DropTable(
                name: "LegacyCompletion");

            migrationBuilder.DropTable(
                name: "LegacyCorrection");

            migrationBuilder.DropTable(
                name: "LegacyEntry");

            migrationBuilder.DropTable(
                name: "LegacyProfileDay");

            migrationBuilder.DropTable(
                name: "LegacyState");

            migrationBuilder.DropTable(
                name: "LegacyTraining");

            migrationBuilder.DropTable(
                name: "LegacyWeekDay");

            migrationBuilder.DropTable(
                name: "LegacyWorkdayChange");

            migrationBuilder.DropTable(
                name: "StudentAccountLink");

            migrationBuilder.DropTable(
                name: "LegacySnapshot");

            migrationBuilder.DropTable(
                name: "LegacyWeek");

            migrationBuilder.DropTable(
                name: "LegacyMonth");

            migrationBuilder.DropTable(
                name: "LegacyProfile");

            migrationBuilder.DropTable(
                name: "LegacyMember");
        }
    }
}
