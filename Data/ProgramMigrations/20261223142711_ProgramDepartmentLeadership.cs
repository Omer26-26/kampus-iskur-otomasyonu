using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class ProgramDepartmentLeadership : Migration
    {
        private const string PreviousStaffRoles =
            "'SUPER','SECRETARY','UNIT_RESPONSIBLE','RESPONSIBLE_STAFF','FACULTY','HEAD','ADVISOR','DEAN'";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Staff_ProgramRoles",
                schema: "dbo",
                table: "Personeller");
            migrationBuilder.AddCheckConstraint(
                name: "CK_Staff_ProgramRoles",
                schema: "dbo",
                table: "Personeller",
                sql: $"[Rol] IN ({PreviousStaffRoles},'ACADEMIC_STAFF')");

            migrationBuilder.CreateTable(
                name: "ProgramBolumYonetimleri",
                columns: table => new
                {
                    BolumId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonelId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Rol = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramBolumYonetimleri", x => new { x.BolumId, x.PersonelId });
                    table.CheckConstraint("CK_DepartmentLeadership_Role", "[Rol] IN ('DEPARTMENT_HEAD','DEPARTMENT_DEPUTY')");
                    table.ForeignKey(
                        name: "FK_ProgramBolumYonetimleri_ProgramBolumler_BolumId",
                        column: x => x.BolumId,
                        principalTable: "ProgramBolumler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramBolumYonetimleri_BolumId",
                table: "ProgramBolumYonetimleri",
                column: "BolumId",
                unique: true,
                filter: "[Rol] = 'DEPARTMENT_HEAD'");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramBolumYonetimleri_PersonelId",
                table: "ProgramBolumYonetimleri",
                column: "PersonelId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Staff_ProgramRoles",
                schema: "dbo",
                table: "Personeller");
            migrationBuilder.AddCheckConstraint(
                name: "CK_Staff_ProgramRoles",
                schema: "dbo",
                table: "Personeller",
                sql: $"[Rol] IN ({PreviousStaffRoles})");

            migrationBuilder.DropTable(
                name: "ProgramBolumYonetimleri");
        }
    }
}
