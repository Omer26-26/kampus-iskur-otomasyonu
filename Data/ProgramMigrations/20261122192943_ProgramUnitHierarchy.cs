using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class ProgramUnitHierarchy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_AttendanceLifecycle",
                table: "ProgramProgramAttendance");

            if (ActiveProvider == "Microsoft.EntityFrameworkCore.SqlServer")
                migrationBuilder.Sql("""
                    IF OBJECT_ID(N'dbo.Staff', N'U') IS NOT NULL
                    BEGIN
                        IF COL_LENGTH(N'dbo.Staff', N'PersonnelNumber') IS NULL
                            ALTER TABLE dbo.Staff ADD PersonnelNumber nvarchar(30) NULL;
                        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Staff') AND name = N'IX_Staff_PersonnelNumber')
                            EXEC(N'CREATE UNIQUE INDEX IX_Staff_PersonnelNumber ON dbo.Staff(PersonnelNumber) WHERE PersonnelNumber IS NOT NULL');
                        DECLARE @roleChecks nvarchar(max) = N'';
                        SELECT @roleChecks += N'ALTER TABLE dbo.Staff DROP CONSTRAINT ' + QUOTENAME(name) + N';'
                        FROM sys.check_constraints
                        WHERE parent_object_id = OBJECT_ID(N'dbo.Staff') AND CHARINDEX(N'Role', definition) > 0;
                        IF @roleChecks <> N'' EXEC sp_executesql @roleChecks;
                        ALTER TABLE dbo.Staff ADD CONSTRAINT CK_Staff_ProgramRoles
                            CHECK ([Role] IN ('SUPER','SECRETARY','UNIT_RESPONSIBLE','RESPONSIBLE_STAFF','FACULTY','HEAD','ADVISOR','DEAN'));
                        UPDATE dbo.Staff SET [Role] = 'SECRETARY'
                        WHERE [Role] = 'FACULTY' AND Faculty = N'Teknoloji Fakültesi'
                          AND (Title = N'Fakülte sekreteri'
                               OR (Id = 'f1900000-0000-4000-8000-000000000104'
                                   AND Username = N'test_sekreter@selcuk.edu.tr'
                                   AND FullName = N'Test Fakülte Sekreteri'));
                    END
                    """);

            migrationBuilder.AddColumn<Guid>(
                name: "UnitId",
                table: "ProgramQrWindow",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AcademicDepartmentId",
                table: "ProgramProgramWorkUnit",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AttendanceMethod",
                table: "ProgramProgramWorkUnit",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "QR");

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "ProgramProgramWorkUnit",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "LocationType",
                table: "ProgramProgramWorkUnit",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Inside");

            migrationBuilder.AddColumn<bool>(
                name: "OutsideFaculty",
                table: "ProgramProgramWorkUnit",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "ParentUnitId",
                table: "ProgramProgramWorkUnit",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LeaveEntitlement",
                table: "ProgramParticipation",
                type: "decimal(9,2)",
                precision: 9,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProgramProgramStudentStaffAssignment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParticipationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StaffId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    From = table.Column<DateOnly>(type: "date", nullable: false),
                    Until = table.Column<DateOnly>(type: "date", nullable: true),
                    AssignedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramProgramStudentStaffAssignment", x => x.Id);
                    table.CheckConstraint("CK_ProgramStudentStaffDates", "[Until] IS NULL OR [Until] >= [From]");
                    table.ForeignKey(
                        name: "FK_ProgramProgramStudentStaffAssignment_ProgramParticipation_ParticipationId",
                        column: x => x.ParticipationId,
                        principalTable: "ProgramParticipation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramProgramStudentUnitAssignment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParticipationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    From = table.Column<DateOnly>(type: "date", nullable: false),
                    Until = table.Column<DateOnly>(type: "date", nullable: true),
                    AssignedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramProgramStudentUnitAssignment", x => x.Id);
                    table.CheckConstraint("CK_ProgramStudentUnitDates", "[Kind] IN ('Initial','Actual') AND ([Until] IS NULL OR [Until] >= [From])");
                    table.ForeignKey(
                        name: "FK_ProgramProgramStudentUnitAssignment_ProgramParticipation_ParticipationId",
                        column: x => x.ParticipationId,
                        principalTable: "ProgramParticipation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProgramProgramStudentUnitAssignment_ProgramProgramWorkUnit_UnitId",
                        column: x => x.UnitId,
                        principalTable: "ProgramProgramWorkUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProgramProgramUnitStaffAssignment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StaffId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Period = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    From = table.Column<DateOnly>(type: "date", nullable: false),
                    Until = table.Column<DateOnly>(type: "date", nullable: true),
                    AssignedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramProgramUnitStaffAssignment", x => x.Id);
                    table.CheckConstraint("CK_ProgramUnitStaffDates", "[Until] IS NULL OR [Until] >= [From]");
                    table.ForeignKey(
                        name: "FK_ProgramProgramUnitStaffAssignment_ProgramProgramWorkUnit_UnitId",
                        column: x => x.UnitId,
                        principalTable: "ProgramProgramWorkUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // The old schema stored only the latest unit on Participation. Preserve that
            // known assignment for legacy records; later dated transfers use the new table.
            if (ActiveProvider == "Microsoft.EntityFrameworkCore.SqlServer")
                migrationBuilder.Sql("""
                    INSERT INTO dbo.ProgramProgramStudentUnitAssignment
                        (Id, ParticipationId, UnitId, Kind, [From], [Until], AssignedBy, AssignedAt)
                    SELECT NEWID(), p.Id, p.UnitId, N'Actual', p.[Start], p.[End],
                        CONVERT(uniqueidentifier, '00000000-0000-0000-0000-000000000000'), SYSUTCDATETIME()
                    FROM dbo.ProgramParticipation AS p
                    INNER JOIN dbo.ProgramProgramStudent AS s ON s.Id = p.StudentId
                    INNER JOIN dbo.ProgramProgramWorkUnit AS u ON u.Id = p.UnitId
                    WHERE p.UnitId IS NOT NULL
                      AND s.Faculty = N'Teknoloji Fakültesi'
                      AND u.Faculty = s.Faculty
                      AND p.[Start] > '19000101'
                      AND (p.[End] IS NULL OR p.[End] >= p.[Start])
                      AND NOT EXISTS (
                          SELECT 1 FROM dbo.ProgramProgramStudentUnitAssignment AS a
                          WHERE a.ParticipationId = p.Id AND a.Kind = N'Actual');
                    """);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramQrWindow_UnitId_Start",
                table: "ProgramQrWindow",
                columns: new[] { "UnitId", "Start" });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramWorkUnit_AcademicDepartmentId",
                table: "ProgramProgramWorkUnit",
                column: "AcademicDepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramWorkUnit_Code",
                table: "ProgramProgramWorkUnit",
                column: "Code",
                unique: true,
                filter: "[Code] <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramWorkUnit_ParentUnitId",
                table: "ProgramProgramWorkUnit",
                column: "ParentUnitId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProgramUnitAttendance",
                table: "ProgramProgramWorkUnit",
                sql: "([OutsideFaculty] = 0 AND [AttendanceMethod] = 'QR') OR ([OutsideFaculty] = 1 AND [AttendanceMethod] = 'Signature')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AttendanceLifecycle",
                table: "ProgramProgramAttendance",
                sql: "[State] IN ('Legacy','Open','Evidence','Complete','Corrected') AND ([State] <> 'Open' OR ([CheckoutAt] IS NULL AND CAST([Hours] AS decimal(9,2)) = 0)) AND ([State] <> 'Evidence' OR ([CheckoutAt] IS NOT NULL AND CAST([Hours] AS decimal(9,2)) = 0)) AND ([State] <> 'Complete' OR [CheckoutAt] IS NOT NULL) AND ([CheckoutAt] IS NULL OR [CheckoutAt] > [At])");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramStudentStaffAssignment_ParticipationId_From",
                table: "ProgramProgramStudentStaffAssignment",
                columns: new[] { "ParticipationId", "From" });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramStudentStaffAssignment_StaffId_From",
                table: "ProgramProgramStudentStaffAssignment",
                columns: new[] { "StaffId", "From" });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramStudentUnitAssignment_ParticipationId_Kind_From",
                table: "ProgramProgramStudentUnitAssignment",
                columns: new[] { "ParticipationId", "Kind", "From" });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramStudentUnitAssignment_UnitId",
                table: "ProgramProgramStudentUnitAssignment",
                column: "UnitId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramUnitStaffAssignment_StaffId_From",
                table: "ProgramProgramUnitStaffAssignment",
                columns: new[] { "StaffId", "From" });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramUnitStaffAssignment_UnitId_Period_Role_From",
                table: "ProgramProgramUnitStaffAssignment",
                columns: new[] { "UnitId", "Period", "Role", "From" });

            migrationBuilder.AddForeignKey(
                name: "FK_ProgramProgramWorkUnit_ProgramProgramDepartment_AcademicDepartmentId",
                table: "ProgramProgramWorkUnit",
                column: "AcademicDepartmentId",
                principalTable: "ProgramProgramDepartment",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProgramProgramWorkUnit_ProgramProgramWorkUnit_ParentUnitId",
                table: "ProgramProgramWorkUnit",
                column: "ParentUnitId",
                principalTable: "ProgramProgramWorkUnit",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProgramQrWindow_ProgramProgramWorkUnit_UnitId",
                table: "ProgramQrWindow",
                column: "UnitId",
                principalTable: "ProgramProgramWorkUnit",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProgramProgramWorkUnit_ProgramProgramDepartment_AcademicDepartmentId",
                table: "ProgramProgramWorkUnit");

            migrationBuilder.DropForeignKey(
                name: "FK_ProgramProgramWorkUnit_ProgramProgramWorkUnit_ParentUnitId",
                table: "ProgramProgramWorkUnit");

            migrationBuilder.DropForeignKey(
                name: "FK_ProgramQrWindow_ProgramProgramWorkUnit_UnitId",
                table: "ProgramQrWindow");

            migrationBuilder.DropTable(
                name: "ProgramProgramStudentStaffAssignment");

            migrationBuilder.DropTable(
                name: "ProgramProgramStudentUnitAssignment");

            migrationBuilder.DropTable(
                name: "ProgramProgramUnitStaffAssignment");

            migrationBuilder.DropIndex(
                name: "IX_ProgramQrWindow_UnitId_Start",
                table: "ProgramQrWindow");

            migrationBuilder.DropIndex(
                name: "IX_ProgramProgramWorkUnit_AcademicDepartmentId",
                table: "ProgramProgramWorkUnit");

            migrationBuilder.DropIndex(
                name: "IX_ProgramProgramWorkUnit_Code",
                table: "ProgramProgramWorkUnit");

            migrationBuilder.DropIndex(
                name: "IX_ProgramProgramWorkUnit_ParentUnitId",
                table: "ProgramProgramWorkUnit");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ProgramUnitAttendance",
                table: "ProgramProgramWorkUnit");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AttendanceLifecycle",
                table: "ProgramProgramAttendance");

            migrationBuilder.DropColumn(
                name: "UnitId",
                table: "ProgramQrWindow");

            migrationBuilder.DropColumn(
                name: "AcademicDepartmentId",
                table: "ProgramProgramWorkUnit");

            migrationBuilder.DropColumn(
                name: "AttendanceMethod",
                table: "ProgramProgramWorkUnit");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "ProgramProgramWorkUnit");

            migrationBuilder.DropColumn(
                name: "LocationType",
                table: "ProgramProgramWorkUnit");

            migrationBuilder.DropColumn(
                name: "OutsideFaculty",
                table: "ProgramProgramWorkUnit");

            migrationBuilder.DropColumn(
                name: "ParentUnitId",
                table: "ProgramProgramWorkUnit");

            migrationBuilder.DropColumn(
                name: "LeaveEntitlement",
                table: "ProgramParticipation");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AttendanceLifecycle",
                table: "ProgramProgramAttendance",
                sql: "[State] IN ('Legacy','Open','Complete','Corrected') AND ([State] <> 'Open' OR ([CheckoutAt] IS NULL AND CAST([Hours] AS decimal(9,2)) = 0)) AND ([State] <> 'Complete' OR [CheckoutAt] IS NOT NULL) AND ([CheckoutAt] IS NULL OR [CheckoutAt] > [At])");
        }
    }
}
