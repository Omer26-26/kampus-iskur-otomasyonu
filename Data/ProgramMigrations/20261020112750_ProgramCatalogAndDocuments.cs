using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class ProgramCatalogAndDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DepartmentId",
                table: "ProgramProgramStudent",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DocumentName",
                table: "ProgramProgramLeave",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DocumentPath",
                table: "ProgramProgramLeave",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "UnitId",
                table: "ProgramParticipation",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProgramProgramDepartment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Faculty = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Active = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramProgramDepartment", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProgramProgramWorkUnit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Faculty = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Active = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramProgramWorkUnit", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramStudent_DepartmentId",
                table: "ProgramProgramStudent",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramParticipation_UnitId",
                table: "ProgramParticipation",
                column: "UnitId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramDepartment_Faculty_Name",
                table: "ProgramProgramDepartment",
                columns: new[] { "Faculty", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramWorkUnit_Faculty_Name",
                table: "ProgramProgramWorkUnit",
                columns: new[] { "Faculty", "Name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ProgramParticipation_ProgramProgramWorkUnit_UnitId",
                table: "ProgramParticipation",
                column: "UnitId",
                principalTable: "ProgramProgramWorkUnit",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProgramProgramStudent_ProgramProgramDepartment_DepartmentId",
                table: "ProgramProgramStudent",
                column: "DepartmentId",
                principalTable: "ProgramProgramDepartment",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProgramParticipation_ProgramProgramWorkUnit_UnitId",
                table: "ProgramParticipation");

            migrationBuilder.DropForeignKey(
                name: "FK_ProgramProgramStudent_ProgramProgramDepartment_DepartmentId",
                table: "ProgramProgramStudent");

            migrationBuilder.DropTable(
                name: "ProgramProgramDepartment");

            migrationBuilder.DropTable(
                name: "ProgramProgramWorkUnit");

            migrationBuilder.DropIndex(
                name: "IX_ProgramProgramStudent_DepartmentId",
                table: "ProgramProgramStudent");

            migrationBuilder.DropIndex(
                name: "IX_ProgramParticipation_UnitId",
                table: "ProgramParticipation");

            migrationBuilder.DropColumn(
                name: "DepartmentId",
                table: "ProgramProgramStudent");

            migrationBuilder.DropColumn(
                name: "DocumentName",
                table: "ProgramProgramLeave");

            migrationBuilder.DropColumn(
                name: "DocumentPath",
                table: "ProgramProgramLeave");

            migrationBuilder.DropColumn(
                name: "UnitId",
                table: "ProgramParticipation");
        }
    }
}
