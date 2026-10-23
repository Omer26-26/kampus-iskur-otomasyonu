using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class LimitAttendanceTo24Faculties : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT ProgramProgramAudit ([At],Actor,Faculty,RequestId,[Action],Record,Detail)
                SELECT SYSUTCDATETIME(),N'Kullanıcı talebiyle fakülte kapsamı düzenlemesi',f.Faculty,
                    N'20261023135221_LimitAttendanceTo24Faculties',N'Yerleşke kapsamı önceki durum',f.Faculty,
                    (SELECT N'Kapsam kullanıcı tarafından verilen 24 fakülteyle sınırlandırılıyor; geçmiş devam kayıtları korunur.' AS Reason,
                        f.CampusId,c.Name,c.Active,c.Latitude,c.Longitude,c.RadiusMeters,c.Revision FOR JSON PATH,INCLUDE_NULL_VALUES,WITHOUT_ARRAY_WRAPPER)
                FROM ProgramFacultyCampus f JOIN ProgramAttendanceCampus c ON c.Id=f.CampusId;
                """);
            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Adalet Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Akören Ali Rıza Ercan Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Akşehir Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Atçılık Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Beyşehir Ali Akkanat Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Bozkır Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Cihanbeyli Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Çumra Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Doğanhisar Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Güneysınır Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Hadim Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Huğlu Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Ilgın Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Kadınhanı Faik İçil Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Karapınar Aydoğanlar Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Kulu Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Lisansüstü Eğitim Enstitüsü / Diğer");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Nezahat Keleşoğlu Diş Hekimliği Fakültesi");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Sağlık Hizmetleri Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Sarayönü Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Siber Güvenlik Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Silifke Taşucu Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Sosyal Bilimler Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Tasarım Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Taşkent Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Teknik Bilimler Meslek Yüksekokulu");

            migrationBuilder.DeleteData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Yunak Meslek Yüksekokulu");

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("123f0802-59a8-2f89-763a-1422fdff3fa9"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("17512606-8a16-9e94-31d3-4eb6a9329578"),
                columns: new[] { "Latitude", "Longitude", "Revision", "Source" },
                values: new object[] { 39.0654094, 33.056861599999998, 2, "Kullanıcının paylaştığı Google Maps okul işareti: https://www.google.com/maps/search/?api=1&query=39.0654094,33.0568616 ; 100 m başlangıç alanı" });

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("20d23ab6-9d23-db61-845e-2f8fcff972a7"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("21812b14-12f6-935f-359d-fd84549ab892"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("25b1a6e2-4de3-ff0b-7bd4-0e7ed056cee9"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("366c5480-b899-ec32-7e3f-78adaf23b1b4"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("4fa424a2-7f59-792a-1a30-0d923b27a235"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("61dbd75b-add0-17af-5174-b4dd060557b8"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("67d673e6-ad2c-5bde-4f60-0ab84152c561"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("6bbe88c3-ef45-5aba-4ebb-61542835d0b1"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("799d7c7d-8e30-57fd-8f7c-c5f7e3a64466"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("7a751803-0c60-336b-9ae5-66c3afe623de"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("801fffb8-e0a5-3724-183d-d8a761498c4e"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("881c42c3-b399-20d1-9e5f-9bc8015e1b27"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("8dd41b07-42f5-0575-98b5-54934d8bbdf5"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("a9fa85c1-503f-4e33-dfcc-fa7ad4a319fe"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("bdacd6ef-8410-3bc5-caee-5c6522b94537"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("c8dfb2fc-7dd7-05c3-91aa-fbeeb3f0bb0a"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("ca3ad080-9d7d-ce34-c746-1f99504eb9b1"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("cd743b88-9eff-b08b-ca68-c2ed2ceddf2a"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("d2b2580f-1228-194a-13f7-0024dad8f996"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("d42802c2-9bbf-1d2a-4d3d-6d82687e15e2"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("d8ec6f16-7c4f-32ea-0cab-cc949b76c261"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("f84aee2d-1271-ea99-789d-2920ccbc1f03"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("fbc27b84-48b3-1340-cda5-a81a36e26019"),
                column: "Active",
                value: false);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("fdf5a6c2-7a89-b2e2-8db6-22552894b0e5"),
                columns: new[] { "Latitude", "Longitude", "Revision", "Source" },
                values: new object[] { 38.3752359, 31.421326499999999, 2, "Kullanıcının paylaştığı Google Maps okul işareti: https://www.google.com/maps/search/?api=1&query=38.3752359,31.4213265 ; 100 m başlangıç alanı" });

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Eğitim Fakültesi",
                column: "CampusId",
                value: new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "İlahiyat Fakültesi",
                column: "CampusId",
                value: new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9"));
            migrationBuilder.Sql("""
                INSERT ProgramProgramAudit ([At],Actor,Faculty,RequestId,[Action],Record,Detail)
                SELECT SYSUTCDATETIME(),N'Kullanıcı talebiyle fakülte kapsamı düzenlemesi',f.Faculty,
                    N'20261023135221_LimitAttendanceTo24Faculties',N'Yerleşke kapsamı güncellendi',f.Faculty,
                    (SELECT N'Yalnız 24 fakülte. Eğitim ve İlahiyat ana kampüste; Kulu konumu kullanıcının isteğiyle fakülteye uygulandı. MYO alanları arşivde pasif.' AS Reason,
                        f.CampusId,c.Name,c.Active,c.Latitude,c.Longitude,c.RadiusMeters,c.Revision,c.Source FOR JSON PATH,INCLUDE_NULL_VALUES,WITHOUT_ARRAY_WRAPPER)
                FROM ProgramFacultyCampus f JOIN ProgramAttendanceCampus c ON c.Id=f.CampusId;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("123f0802-59a8-2f89-763a-1422fdff3fa9"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("17512606-8a16-9e94-31d3-4eb6a9329578"),
                columns: new[] { "Latitude", "Longitude", "Revision", "Source" },
                values: new object[] { null, null, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" });

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("20d23ab6-9d23-db61-845e-2f8fcff972a7"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("21812b14-12f6-935f-359d-fd84549ab892"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("25b1a6e2-4de3-ff0b-7bd4-0e7ed056cee9"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("366c5480-b899-ec32-7e3f-78adaf23b1b4"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("4fa424a2-7f59-792a-1a30-0d923b27a235"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("61dbd75b-add0-17af-5174-b4dd060557b8"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("67d673e6-ad2c-5bde-4f60-0ab84152c561"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("6bbe88c3-ef45-5aba-4ebb-61542835d0b1"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("799d7c7d-8e30-57fd-8f7c-c5f7e3a64466"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("7a751803-0c60-336b-9ae5-66c3afe623de"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("801fffb8-e0a5-3724-183d-d8a761498c4e"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("881c42c3-b399-20d1-9e5f-9bc8015e1b27"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("8dd41b07-42f5-0575-98b5-54934d8bbdf5"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("a9fa85c1-503f-4e33-dfcc-fa7ad4a319fe"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("bdacd6ef-8410-3bc5-caee-5c6522b94537"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("c8dfb2fc-7dd7-05c3-91aa-fbeeb3f0bb0a"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("ca3ad080-9d7d-ce34-c746-1f99504eb9b1"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("cd743b88-9eff-b08b-ca68-c2ed2ceddf2a"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("d2b2580f-1228-194a-13f7-0024dad8f996"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("d42802c2-9bbf-1d2a-4d3d-6d82687e15e2"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("d8ec6f16-7c4f-32ea-0cab-cc949b76c261"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("f84aee2d-1271-ea99-789d-2920ccbc1f03"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("fbc27b84-48b3-1340-cda5-a81a36e26019"),
                column: "Active",
                value: true);

            migrationBuilder.UpdateData(
                table: "ProgramAttendanceCampus",
                keyColumn: "Id",
                keyValue: new Guid("fdf5a6c2-7a89-b2e2-8db6-22552894b0e5"),
                columns: new[] { "Latitude", "Longitude", "Revision", "Source" },
                values: new object[] { null, null, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" });

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Eğitim Fakültesi",
                column: "CampusId",
                value: new Guid("6bbe88c3-ef45-5aba-4ebb-61542835d0b1"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "İlahiyat Fakültesi",
                column: "CampusId",
                value: new Guid("21812b14-12f6-935f-359d-fd84549ab892"));

            migrationBuilder.InsertData(
                table: "ProgramFacultyCampus",
                columns: new[] { "Faculty", "CampusId" },
                values: new object[,]
                {
                    { "Adalet Meslek Yüksekokulu", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Akören Ali Rıza Ercan Meslek Yüksekokulu", new Guid("d8ec6f16-7c4f-32ea-0cab-cc949b76c261") },
                    { "Akşehir Meslek Yüksekokulu", new Guid("61dbd75b-add0-17af-5174-b4dd060557b8") },
                    { "Atçılık Meslek Yüksekokulu", new Guid("8dd41b07-42f5-0575-98b5-54934d8bbdf5") },
                    { "Beyşehir Ali Akkanat Meslek Yüksekokulu", new Guid("20d23ab6-9d23-db61-845e-2f8fcff972a7") },
                    { "Bozkır Meslek Yüksekokulu", new Guid("d42802c2-9bbf-1d2a-4d3d-6d82687e15e2") },
                    { "Cihanbeyli Meslek Yüksekokulu", new Guid("25b1a6e2-4de3-ff0b-7bd4-0e7ed056cee9") },
                    { "Çumra Meslek Yüksekokulu", new Guid("7a751803-0c60-336b-9ae5-66c3afe623de") },
                    { "Doğanhisar Meslek Yüksekokulu", new Guid("cd743b88-9eff-b08b-ca68-c2ed2ceddf2a") },
                    { "Güneysınır Meslek Yüksekokulu", new Guid("bdacd6ef-8410-3bc5-caee-5c6522b94537") },
                    { "Hadim Meslek Yüksekokulu", new Guid("67d673e6-ad2c-5bde-4f60-0ab84152c561") },
                    { "Huğlu Meslek Yüksekokulu", new Guid("fbc27b84-48b3-1340-cda5-a81a36e26019") },
                    { "Ilgın Meslek Yüksekokulu", new Guid("799d7c7d-8e30-57fd-8f7c-c5f7e3a64466") },
                    { "Kadınhanı Faik İçil Meslek Yüksekokulu", new Guid("4fa424a2-7f59-792a-1a30-0d923b27a235") },
                    { "Karapınar Aydoğanlar Meslek Yüksekokulu", new Guid("801fffb8-e0a5-3724-183d-d8a761498c4e") },
                    { "Kulu Meslek Yüksekokulu", new Guid("a9fa85c1-503f-4e33-dfcc-fa7ad4a319fe") },
                    { "Lisansüstü Eğitim Enstitüsü / Diğer", new Guid("ca3ad080-9d7d-ce34-c746-1f99504eb9b1") },
                    { "Nezahat Keleşoğlu Diş Hekimliği Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Sağlık Hizmetleri Meslek Yüksekokulu", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Sarayönü Meslek Yüksekokulu", new Guid("d2b2580f-1228-194a-13f7-0024dad8f996") },
                    { "Siber Güvenlik Meslek Yüksekokulu", new Guid("881c42c3-b399-20d1-9e5f-9bc8015e1b27") },
                    { "Silifke Taşucu Meslek Yüksekokulu", new Guid("123f0802-59a8-2f89-763a-1422fdff3fa9") },
                    { "Sosyal Bilimler Meslek Yüksekokulu", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Tasarım Meslek Yüksekokulu", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Taşkent Meslek Yüksekokulu", new Guid("c8dfb2fc-7dd7-05c3-91aa-fbeeb3f0bb0a") },
                    { "Teknik Bilimler Meslek Yüksekokulu", new Guid("f84aee2d-1271-ea99-789d-2920ccbc1f03") },
                    { "Yunak Meslek Yüksekokulu", new Guid("366c5480-b899-ec32-7e3f-78adaf23b1b4") }
                });
        }
    }
}
