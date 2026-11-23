using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class ProgramOperationsAndCourses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Capacity",
                table: "ProgramProgramWorkUnit",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IbanOwnerName",
                table: "ProgramProgramStudent",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "IbanVerificationSource",
                table: "ProgramProgramStudent",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "IbanVerificationStatus",
                table: "ProgramProgramStudent",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Unverified");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "IbanVerifiedAt",
                table: "ProgramProgramStudent",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "IbanVerifiedBy",
                table: "ProgramProgramStudent",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProgramCourse",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Faculty = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Term = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    StartsOn = table.Column<DateOnly>(type: "date", nullable: false),
                    EndsOn = table.Column<DateOnly>(type: "date", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Active = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramCourse", x => x.Id);
                    table.CheckConstraint("CK_ProgramCourseDates", "[EndsOn] >= [StartsOn]");
                    table.ForeignKey(
                        name: "FK_ProgramCourse_ProgramProgramDepartment_DepartmentId",
                        column: x => x.DepartmentId,
                        principalTable: "ProgramProgramDepartment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramMonthlyClose",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Faculty = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    PreviousVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceSha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    LockedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LockedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    State = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramMonthlyClose", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProgramProgramIbanChange",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousIban = table.Column<string>(type: "nvarchar(26)", maxLength: 26, nullable: false),
                    CurrentIban = table.Column<string>(type: "nvarchar(26)", maxLength: 26, nullable: false),
                    OwnerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramProgramIbanChange", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramProgramIbanChange_ProgramProgramStudent_StudentId",
                        column: x => x.StudentId,
                        principalTable: "ProgramProgramStudent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramSignatureEvent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlannedDayId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    SignedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RecordedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SheetReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramSignatureEvent", x => x.Id);
                    table.CheckConstraint("CK_SignatureKind", "[Kind] IN ('Entry','Exit')");
                    table.ForeignKey(
                        name: "FK_ProgramSignatureEvent_ProgramPlannedDay_PlannedDayId",
                        column: x => x.PlannedDayId,
                        principalTable: "ProgramPlannedDay",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProgramSignatureEvent_ProgramProgramWorkUnit_UnitId",
                        column: x => x.UnitId,
                        principalTable: "ProgramProgramWorkUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramCourseSection",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    EducationCode = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    Active = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramCourseSection", x => x.Id);
                    table.CheckConstraint("CK_ProgramEducationCode", "[EducationCode] IN ('01','11')");
                    table.ForeignKey(
                        name: "FK_ProgramCourseSection_ProgramCourse_CourseId",
                        column: x => x.CourseId,
                        principalTable: "ProgramCourse",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramMonthlyCloseRow",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CloseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParticipationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    TcNo = table.Column<string>(type: "nvarchar(11)", maxLength: 11, nullable: false),
                    StudentName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AcademicDepartment = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ActualUnitNames = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ResponsibleNames = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    VerifiedWorkDates = table.Column<int>(type: "int", nullable: false),
                    VerifiedWorkMinutes = table.Column<int>(type: "int", nullable: false),
                    VerifiedTrainingDates = table.Column<int>(type: "int", nullable: false),
                    TrainingExcuseDates = table.Column<int>(type: "int", nullable: false),
                    LeaveDates = table.Column<int>(type: "int", nullable: false),
                    LeaveDebit = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    AbsentDates = table.Column<int>(type: "int", nullable: false),
                    Iban = table.Column<string>(type: "nvarchar(34)", maxLength: 34, nullable: false),
                    IbanVerificationStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                    PaymentReady = table.Column<bool>(type: "bit", nullable: false),
                    ControlState = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramMonthlyCloseRow", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramMonthlyCloseRow_ProgramMonthlyClose_CloseId",
                        column: x => x.CloseId,
                        principalTable: "ProgramMonthlyClose",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramCourseDeclaration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParticipationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeclaredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    WithdrawnAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramCourseDeclaration", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramCourseDeclaration_ProgramCourseSection_SectionId",
                        column: x => x.SectionId,
                        principalTable: "ProgramCourseSection",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProgramCourseDeclaration_ProgramCourse_CourseId",
                        column: x => x.CourseId,
                        principalTable: "ProgramCourse",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProgramCourseDeclaration_ProgramParticipation_ParticipationId",
                        column: x => x.ParticipationId,
                        principalTable: "ProgramParticipation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramCourseSession",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Weekday = table.Column<int>(type: "int", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    Place = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramCourseSession", x => x.Id);
                    table.CheckConstraint("CK_ProgramCourseSession", "[Weekday] BETWEEN 1 AND 7 AND [EndTime] > [StartTime]");
                    table.ForeignKey(
                        name: "FK_ProgramCourseSession_ProgramCourseSection_SectionId",
                        column: x => x.SectionId,
                        principalTable: "ProgramCourseSection",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramMonthlyCloseDay",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    WorkCode = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    TrainingVerified = table.Column<bool>(type: "bit", nullable: false),
                    TrainingExcuse = table.Column<bool>(type: "bit", nullable: false),
                    ActualMinutes = table.Column<int>(type: "int", nullable: false),
                    ActualUnitName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ResponsibleName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramMonthlyCloseDay", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramMonthlyCloseDay_ProgramMonthlyCloseRow_RowId",
                        column: x => x.RowId,
                        principalTable: "ProgramMonthlyCloseRow",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramCourseEventLink",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeclarationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AcademicEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramCourseEventLink", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramCourseEventLink_ProgramAcademicEvent_AcademicEventId",
                        column: x => x.AcademicEventId,
                        principalTable: "ProgramAcademicEvent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProgramCourseEventLink_ProgramCourseDeclaration_DeclarationId",
                        column: x => x.DeclarationId,
                        principalTable: "ProgramCourseDeclaration",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProgramIbanStatus",
                table: "ProgramProgramStudent",
                sql: "[IbanVerificationStatus] IN ('Unverified','Verified','Rejected')");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramMessage_ParticipationId",
                table: "ProgramMessage",
                column: "ParticipationId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramMessage_UnitId",
                table: "ProgramMessage",
                column: "UnitId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramCourse_DepartmentId",
                table: "ProgramCourse",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramCourse_Faculty_Term_Code",
                table: "ProgramCourse",
                columns: new[] { "Faculty", "Term", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramCourseDeclaration_CourseId",
                table: "ProgramCourseDeclaration",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramCourseDeclaration_ParticipationId_CourseId",
                table: "ProgramCourseDeclaration",
                columns: new[] { "ParticipationId", "CourseId" },
                unique: true,
                filter: "[WithdrawnAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramCourseDeclaration_SectionId",
                table: "ProgramCourseDeclaration",
                column: "SectionId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramCourseEventLink_AcademicEventId",
                table: "ProgramCourseEventLink",
                column: "AcademicEventId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramCourseEventLink_DeclarationId",
                table: "ProgramCourseEventLink",
                column: "DeclarationId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramCourseSection_CourseId_Code_EducationCode",
                table: "ProgramCourseSection",
                columns: new[] { "CourseId", "Code", "EducationCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramCourseSession_SectionId_Weekday_StartTime",
                table: "ProgramCourseSession",
                columns: new[] { "SectionId", "Weekday", "StartTime" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramMonthlyClose_Faculty_Year_Month_Version",
                table: "ProgramMonthlyClose",
                columns: new[] { "Faculty", "Year", "Month", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramMonthlyCloseDay_RowId_Date",
                table: "ProgramMonthlyCloseDay",
                columns: new[] { "RowId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramMonthlyCloseRow_CloseId_ParticipationId",
                table: "ProgramMonthlyCloseRow",
                columns: new[] { "CloseId", "ParticipationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramIbanChange_StudentId_At",
                table: "ProgramProgramIbanChange",
                columns: new[] { "StudentId", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramSignatureEvent_PlannedDayId_Kind",
                table: "ProgramSignatureEvent",
                columns: new[] { "PlannedDayId", "Kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramSignatureEvent_UnitId",
                table: "ProgramSignatureEvent",
                column: "UnitId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProgramMessage_ProgramParticipation_ParticipationId",
                table: "ProgramMessage",
                column: "ParticipationId",
                principalTable: "ProgramParticipation",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProgramMessage_ProgramProgramWorkUnit_UnitId",
                table: "ProgramMessage",
                column: "UnitId",
                principalTable: "ProgramProgramWorkUnit",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProgramMessage_ProgramParticipation_ParticipationId",
                table: "ProgramMessage");

            migrationBuilder.DropForeignKey(
                name: "FK_ProgramMessage_ProgramProgramWorkUnit_UnitId",
                table: "ProgramMessage");

            migrationBuilder.DropTable(
                name: "ProgramCourseEventLink");

            migrationBuilder.DropTable(
                name: "ProgramCourseSession");

            migrationBuilder.DropTable(
                name: "ProgramMonthlyCloseDay");

            migrationBuilder.DropTable(
                name: "ProgramProgramIbanChange");

            migrationBuilder.DropTable(
                name: "ProgramSignatureEvent");

            migrationBuilder.DropTable(
                name: "ProgramCourseDeclaration");

            migrationBuilder.DropTable(
                name: "ProgramMonthlyCloseRow");

            migrationBuilder.DropTable(
                name: "ProgramCourseSection");

            migrationBuilder.DropTable(
                name: "ProgramMonthlyClose");

            migrationBuilder.DropTable(
                name: "ProgramCourse");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ProgramIbanStatus",
                table: "ProgramProgramStudent");

            migrationBuilder.DropIndex(
                name: "IX_ProgramMessage_ParticipationId",
                table: "ProgramMessage");

            migrationBuilder.DropIndex(
                name: "IX_ProgramMessage_UnitId",
                table: "ProgramMessage");

            migrationBuilder.DropColumn(
                name: "Capacity",
                table: "ProgramProgramWorkUnit");

            migrationBuilder.DropColumn(
                name: "IbanOwnerName",
                table: "ProgramProgramStudent");

            migrationBuilder.DropColumn(
                name: "IbanVerificationSource",
                table: "ProgramProgramStudent");

            migrationBuilder.DropColumn(
                name: "IbanVerificationStatus",
                table: "ProgramProgramStudent");

            migrationBuilder.DropColumn(
                name: "IbanVerifiedAt",
                table: "ProgramProgramStudent");

            migrationBuilder.DropColumn(
                name: "IbanVerifiedBy",
                table: "ProgramProgramStudent");
        }
    }
}
