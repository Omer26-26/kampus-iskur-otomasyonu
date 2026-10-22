using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class ProgramInitial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF COL_LENGTH('dbo.Staff','Department') IS NULL
                    ALTER TABLE dbo.Staff ADD Department nvarchar(150) NOT NULL CONSTRAINT DF_Staff_Department DEFAULT N'';
                DECLARE @drop nvarchar(max) = N'';
                SELECT @drop = @drop + N'ALTER TABLE dbo.Staff DROP CONSTRAINT ' + QUOTENAME(name) + N';'
                FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID('dbo.Staff') AND definition LIKE '%Role%';
                EXEC sp_executesql @drop;
                ALTER TABLE dbo.Staff ADD CONSTRAINT CK_Staff_ProgramRole CHECK (Role IN ('SUPER','FACULTY','HEAD','ADVISOR'));
                """);
            migrationBuilder.CreateTable(
                name: "ProgramProgramAudit",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    At = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Actor = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Record = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Detail = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramProgramAudit", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProgramProgramHoliday",
                columns: table => new
                {
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramProgramHoliday", x => x.Date);
                });

            migrationBuilder.CreateTable(
                name: "ProgramProgramPolicy",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LeaveDays = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    WarningDays = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    AbsenceLimit = table.Column<int>(type: "int", nullable: false),
                    DailyHours = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    EditFromDay = table.Column<int>(type: "int", nullable: false),
                    EditUntilDay = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramProgramPolicy", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProgramProgramStudent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TcNo = table.Column<string>(type: "nvarchar(11)", maxLength: 11, nullable: false),
                    StudentNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Faculty = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Department = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Iban = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RegistrationYear = table.Column<int>(type: "int", nullable: false),
                    Active = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramProgramStudent", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProgramQrWindow",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Faculty = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Start = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    End = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Secret = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramQrWindow", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProgramParticipation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Start = table.Column<DateOnly>(type: "date", nullable: false),
                    End = table.Column<DateOnly>(type: "date", nullable: true),
                    Unit = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AdvisorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Decision = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramParticipation", x => x.Id);
                    table.CheckConstraint("CK_ProgramPeriod", "[End] IS NULL OR [End] >= [Start]");
                    table.ForeignKey(
                        name: "FK_ProgramParticipation_ProgramProgramStudent_StudentId",
                        column: x => x.StudentId,
                        principalTable: "ProgramProgramStudent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramAdvisorAssignment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParticipationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdvisorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    From = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Until = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramAdvisorAssignment", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramAdvisorAssignment_ProgramParticipation_ParticipationId",
                        column: x => x.ParticipationId,
                        principalTable: "ProgramParticipation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramMonthlyPlan",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParticipationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<int>(type: "int", nullable: false),
                    State = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ApprovedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Explanation = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ProfileSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramMonthlyPlan", x => x.Id);
                    table.CheckConstraint("CK_ProgramMonth", "[Month] BETWEEN 1 AND 12 AND [Year] BETWEEN 2000 AND 2100");
                    table.ForeignKey(
                        name: "FK_ProgramMonthlyPlan_ProgramParticipation_ParticipationId",
                        column: x => x.ParticipationId,
                        principalTable: "ProgramParticipation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramProgramLeave",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParticipationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Start = table.Column<DateOnly>(type: "date", nullable: false),
                    End = table.Column<DateOnly>(type: "date", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    State = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Days = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    AppliedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReviewedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramProgramLeave", x => x.Id);
                    table.CheckConstraint("CK_ProgramLeave", "[End] >= [Start] AND [Days] >= 0");
                    table.ForeignKey(
                        name: "FK_ProgramProgramLeave_ProgramParticipation_ParticipationId",
                        column: x => x.ParticipationId,
                        principalTable: "ProgramParticipation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramProgramNotice",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParticipationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    By = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Message = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    State = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    At = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramProgramNotice", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramProgramNotice_ProgramParticipation_ParticipationId",
                        column: x => x.ParticipationId,
                        principalTable: "ProgramParticipation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramProgramTask",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParticipationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Due = table.Column<DateOnly>(type: "date", nullable: false),
                    Completed = table.Column<bool>(type: "bit", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramProgramTask", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramProgramTask_ProgramParticipation_ParticipationId",
                        column: x => x.ParticipationId,
                        principalTable: "ProgramParticipation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramPlannedDay",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Slot = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Hours = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    HasClass = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramPlannedDay", x => x.Id);
                    table.CheckConstraint("CK_ProgramHours", "CAST([Hours] AS decimal(9,2)) > 0 AND CAST([Hours] AS decimal(9,2)) <= 12");
                    table.ForeignKey(
                        name: "FK_ProgramPlannedDay_ProgramMonthlyPlan_PlanId",
                        column: x => x.PlanId,
                        principalTable: "ProgramMonthlyPlan",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramTaskEvaluation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    By = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    At = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Completed = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramTaskEvaluation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramTaskEvaluation_ProgramProgramTask_TaskId",
                        column: x => x.TaskId,
                        principalTable: "ProgramProgramTask",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramProgramAttendance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlannedDayId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WindowId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Hours = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CorrectedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramProgramAttendance", x => x.Id);
                    table.CheckConstraint("CK_ProgramActualHours", "CAST([Hours] AS decimal(9,2)) >= 0 AND CAST([Hours] AS decimal(9,2)) <= 12");
                    table.ForeignKey(
                        name: "FK_ProgramProgramAttendance_ProgramPlannedDay_PlannedDayId",
                        column: x => x.PlannedDayId,
                        principalTable: "ProgramPlannedDay",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProgramProgramAttendance_ProgramQrWindow_WindowId",
                        column: x => x.WindowId,
                        principalTable: "ProgramQrWindow",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramAdvisorAssignment_ParticipationId",
                table: "ProgramAdvisorAssignment",
                column: "ParticipationId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramMonthlyPlan_ParticipationId_Year_Month",
                table: "ProgramMonthlyPlan",
                columns: new[] { "ParticipationId", "Year", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramParticipation_StudentId",
                table: "ProgramParticipation",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramPlannedDay_PlanId_Date",
                table: "ProgramPlannedDay",
                columns: new[] { "PlanId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramAttendance_PlannedDayId",
                table: "ProgramProgramAttendance",
                column: "PlannedDayId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramAttendance_WindowId",
                table: "ProgramProgramAttendance",
                column: "WindowId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramLeave_ParticipationId",
                table: "ProgramProgramLeave",
                column: "ParticipationId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramNotice_ParticipationId",
                table: "ProgramProgramNotice",
                column: "ParticipationId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramStudent_Email",
                table: "ProgramProgramStudent",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramStudent_StudentNo",
                table: "ProgramProgramStudent",
                column: "StudentNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramStudent_TcNo",
                table: "ProgramProgramStudent",
                column: "TcNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramTask_ParticipationId",
                table: "ProgramProgramTask",
                column: "ParticipationId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramTaskEvaluation_TaskId",
                table: "ProgramTaskEvaluation",
                column: "TaskId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProgramAdvisorAssignment");

            migrationBuilder.DropTable(
                name: "ProgramProgramAttendance");

            migrationBuilder.DropTable(
                name: "ProgramProgramAudit");

            migrationBuilder.DropTable(
                name: "ProgramProgramHoliday");

            migrationBuilder.DropTable(
                name: "ProgramProgramLeave");

            migrationBuilder.DropTable(
                name: "ProgramProgramNotice");

            migrationBuilder.DropTable(
                name: "ProgramProgramPolicy");

            migrationBuilder.DropTable(
                name: "ProgramTaskEvaluation");

            migrationBuilder.DropTable(
                name: "ProgramPlannedDay");

            migrationBuilder.DropTable(
                name: "ProgramQrWindow");

            migrationBuilder.DropTable(
                name: "ProgramProgramTask");

            migrationBuilder.DropTable(
                name: "ProgramMonthlyPlan");

            migrationBuilder.DropTable(
                name: "ProgramParticipation");

            migrationBuilder.DropTable(
                name: "ProgramProgramStudent");
        }
    }
}
