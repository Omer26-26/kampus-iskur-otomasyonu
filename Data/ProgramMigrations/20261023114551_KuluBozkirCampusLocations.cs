using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class KuluBozkirCampusLocations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF (SELECT COUNT(*) FROM ProgramAttendanceCampus WHERE Id IN ('a9fa85c1-503f-4e33-dfcc-fa7ad4a319fe','d42802c2-9bbf-1d2a-4d3d-6d82687e15e2')) <> 2
                    THROW 51000, N'Kulu ve Bozkır yerleşke kayıtları bulunamadı.', 1;
                IF EXISTS (SELECT 1 FROM ProgramAttendanceCampus WHERE Id IN ('a9fa85c1-503f-4e33-dfcc-fa7ad4a319fe','d42802c2-9bbf-1d2a-4d3d-6d82687e15e2') AND (Latitude IS NOT NULL OR Longitude IS NOT NULL OR BoundaryJson <> N'' OR Revision <> 1 OR RadiusMeters <> 100))
                    THROW 51000, N'Yerleşke ayarı daha önce düzenlenmiş; mevcut ayarı otomatik değiştirmek yerine yetkili incelemesi gerekir.', 1;
                """);
            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("a9fa85c1-503f-4e33-dfcc-fa7ad4a319fe"),
                columns: new[] { "Latitude", "Longitude", "Revision", "Source" },
                values: new object[] { 39.0654094, 33.056861599999998, 2, "Kullanıcının paylaştığı Google Maps okul işareti: https://www.google.com/maps/search/?api=1&query=39.0654094,33.0568616 ; 100 m başlangıç alanı" });

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("d42802c2-9bbf-1d2a-4d3d-6d82687e15e2"),
                columns: new[] { "Latitude", "Longitude", "Revision", "Source" },
                values: new object[] { 37.194035999999997, 32.227370999999998, 2, "Kullanıcının paylaştığı Google Maps okul işareti: https://www.google.com/maps/search/?api=1&query=37.194036,32.227371 ; 100 m başlangıç alanı" });
            migrationBuilder.Sql("""
                INSERT ProgramProgramAudit ([At], Actor, Faculty, RequestId, [Action], Record, Detail)
                SELECT SYSUTCDATETIME(), N'Kullanıcı talebiyle konum kurulumu', REPLACE(c.Name,N' yerleşkesi',N''),
                    N'20261023114551_KuluBozkirCampusLocations', N'Yerleşke alanı değişikliği', CONVERT(nvarchar(36),c.Id),
                    (SELECT N'Kullanıcının paylaştığı Google Maps okul işareti eklendi.' AS Reason,
                        CAST(NULL AS float) AS PreviousLatitude, CAST(NULL AS float) AS PreviousLongitude, 1 AS PreviousRevision,
                        c.Latitude, c.Longitude, c.RadiusMeters, c.Revision, c.Source FOR JSON PATH, INCLUDE_NULL_VALUES, WITHOUT_ARRAY_WRAPPER)
                FROM ProgramAttendanceCampus c WHERE c.Id IN ('a9fa85c1-503f-4e33-dfcc-fa7ad4a319fe','d42802c2-9bbf-1d2a-4d3d-6d82687e15e2');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM ProgramAttendanceCampus WHERE Id IN ('a9fa85c1-503f-4e33-dfcc-fa7ad4a319fe','d42802c2-9bbf-1d2a-4d3d-6d82687e15e2') AND Revision <> 2)
                    THROW 51000, N'Yerleşke ayarı sonradan düzenlenmiş; otomatik geri alınamaz.', 1;
                """);
            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("a9fa85c1-503f-4e33-dfcc-fa7ad4a319fe"),
                columns: new[] { "Latitude", "Longitude", "Revision", "Source" },
                values: new object[] { null, null, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" });

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("d42802c2-9bbf-1d2a-4d3d-6d82687e15e2"),
                columns: new[] { "Latitude", "Longitude", "Revision", "Source" },
                values: new object[] { null, null, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" });
        }
    }
}
