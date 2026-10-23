using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class CurrentAcademicSchoolNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "ProgramAttendanceCampus",
                columns: new[] { "Id", "Active", "BoundaryJson", "IsMainCampus", "Latitude", "Longitude", "Name", "RadiusMeters", "Revision", "Source" },
                values: new object[] { new Guid("881c42c3-b399-20d1-9e5f-9bc8015e1b27"), true, "", false, null, null, "Siber Güvenlik Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" });

            migrationBuilder.InsertData(
                table: "ProgramFacultyCampus",
                columns: new[] { "Faculty", "CampusId" },
                values: new object[,]
                {
                    { "Nezahat Keleşoğlu Diş Hekimliği Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Siber Güvenlik Meslek Yüksekokulu", new Guid("881c42c3-b399-20d1-9e5f-9bc8015e1b27") }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Nezahat Keleşoğlu Diş Hekimliği Fakültesi");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Siber Güvenlik Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("881c42c3-b399-20d1-9e5f-9bc8015e1b27"));
        }
    }
}
