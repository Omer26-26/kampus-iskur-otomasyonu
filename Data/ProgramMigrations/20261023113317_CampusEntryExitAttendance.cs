using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class CampusEntryExitAttendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "GroupId",
                table: "ProgramQrWindow",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Operation",
                table: "ProgramQrWindow",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "Entry");

            migrationBuilder.AddColumn<string>(
                name: "Faculty",
                table: "ProgramProgramAudit",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequestId",
                table: "ProgramProgramAudit",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "CampusId",
                table: "ProgramProgramAttendance",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CheckoutAt",
                table: "ProgramProgramAttendance",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CheckoutWindowId",
                table: "ProgramProgramAttendance",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "State",
                table: "ProgramProgramAttendance",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Legacy");

            migrationBuilder.CreateTable(
                name: "ProgramAttendanceCampus",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsMainCampus = table.Column<bool>(type: "bit", nullable: false),
                    Active = table.Column<bool>(type: "bit", nullable: false),
                    Latitude = table.Column<double>(type: "float", nullable: true),
                    Longitude = table.Column<double>(type: "float", nullable: true),
                    RadiusMeters = table.Column<double>(type: "float", nullable: false),
                    BoundaryJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramAttendanceCampus", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProgramFacultyCampus",
                columns: table => new
                {
                    Faculty = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CampusId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramFacultyCampus", x => x.Faculty);
                    table.ForeignKey(
                        name: "FK_ProgramFacultyCampus_ProgramAttendanceCampus_CampusId",
                        column: x => x.CampusId,
                        principalTable: "ProgramAttendanceCampus",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "ProgramAttendanceCampus",
                columns: new[] { "Id", "Active", "BoundaryJson", "IsMainCampus", "Latitude", "Longitude", "Name", "RadiusMeters", "Revision", "Source" },
                values: new object[,]
                {
                    { new Guid("123f0802-59a8-2f89-763a-1422fdff3fa9"), true, "[[36.3276902,33.8768532],[36.3273785,33.8762479],[36.3272226,33.876367],[36.3270507,33.8760197],[36.3275943,33.8755335],[36.3281259,33.8764117],[36.3276902,33.8768532]]", false, null, null, "Silifke Taşucu Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://www.openstreetmap.org/way/371448946 v1; © OpenStreetMap contributors, ODbL 1.0; yaklaşık harita sınırı" },
                    { new Guid("17512606-8a16-9e94-31d3-4eb6a9329578"), true, "", false, null, null, "Kulu Sağlık Bilimleri Fakültesi yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" },
                    { new Guid("20d23ab6-9d23-db61-845e-2f8fcff972a7"), true, "[[37.6525231,31.7031348],[37.6532424,31.7033367],[37.6536721,31.7035333],[37.65422,31.7038794],[37.6547306,31.7040446],[37.6549921,31.7040524],[37.6548801,31.7031716],[37.654961,31.7030851],[37.654494,31.7022907],[37.6546372,31.701984],[37.6544629,31.7015199],[37.6541951,31.7011424],[37.6541328,31.7011188],[37.6537474,31.7015308],[37.6532486,31.7019289],[37.6526408,31.7027607],[37.6525231,31.7031348]]", false, null, null, "Beyşehir Ali Akkanat Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://www.openstreetmap.org/way/852065324 v1; © OpenStreetMap contributors, ODbL 1.0; yaklaşık harita sınırı" },
                    { new Guid("21812b14-12f6-935f-359d-fd84549ab892"), true, "", false, null, null, "İlahiyat Fakültesi yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" },
                    { new Guid("25b1a6e2-4de3-ff0b-7bd4-0e7ed056cee9"), true, "[[38.645274,32.9229114],[38.6445919,32.9234391],[38.6444925,32.924134],[38.6452768,32.9243524],[38.6457713,32.924003],[38.6457855,32.9239157],[38.645274,32.9229114]]", false, null, null, "Cihanbeyli Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://www.openstreetmap.org/way/291290098 v1; © OpenStreetMap contributors, ODbL 1.0; yaklaşık harita sınırı" },
                    { new Guid("366c5480-b899-ec32-7e3f-78adaf23b1b4"), true, "", false, null, null, "Yunak Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" },
                    { new Guid("4fa424a2-7f59-792a-1a30-0d923b27a235"), true, "", false, null, null, "Kadınhanı Faik İçil Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" },
                    { new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9"), true, "[[38.009182,32.5170368],[38.008952,32.5138879],[38.0083714,32.5127789],[38.0075855,32.5113382],[38.0107435,32.5054449],[38.0114575,32.5043437],[38.0120574,32.5036283],[38.015951,32.4989847],[38.0172654,32.4963607],[38.0193134,32.4934479],[38.0210884,32.4935938],[38.0273253,32.4966681],[38.031307,32.4976969],[38.0335173,32.4989451],[38.0379837,32.499868],[38.039301,32.505344],[38.0393515,32.5084394],[38.0395701,32.5126942],[38.0397057,32.5163571],[38.0337817,32.5164133],[38.0277728,32.5162356],[38.0187633,32.5163466],[38.0169123,32.5161946],[38.0152091,32.5167203],[38.0136526,32.5157214],[38.010226,32.5159639],[38.009964,32.5161195],[38.0100781,32.5166827],[38.0097146,32.51679],[38.0097484,32.5172085],[38.0094314,32.5172836],[38.0094356,32.5170046],[38.009182,32.5170368]]", true, null, null, "Alaeddin Keykubat Kampüsü", 100.0, 1, "OpenStreetMap way/127157586 v12 (2026-04-14), yaklaşık harita sınırı; © OpenStreetMap contributors, ODbL 1.0; https://www.openstreetmap.org/way/127157586" },
                    { new Guid("61dbd75b-add0-17af-5174-b4dd060557b8"), true, "", false, 38.402110700000001, 31.4271317, "Akşehir Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://www.openstreetmap.org/node/10297488309; Kozağaç Cad. 132/1 resmî okul adresiyle eşleştirme; yaklaşık 100 m alan. © OpenStreetMap contributors, ODbL 1.0" },
                    { new Guid("67d673e6-ad2c-5bde-4f60-0ab84152c561"), true, "", false, null, null, "Hadim Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" },
                    { new Guid("6bbe88c3-ef45-5aba-4ebb-61542835d0b1"), true, "", false, null, null, "Eğitim Fakültesi yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" },
                    { new Guid("799d7c7d-8e30-57fd-8f7c-c5f7e3a64466"), true, "", false, null, null, "Ilgın Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" },
                    { new Guid("7a751803-0c60-336b-9ae5-66c3afe623de"), true, "", false, null, null, "Çumra Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" },
                    { new Guid("801fffb8-e0a5-3724-183d-d8a761498c4e"), true, "[[37.7104107,33.5417379],[37.7103882,33.5417853],[37.7103545,33.5418205],[37.7103261,33.5418357],[37.7102956,33.5418418],[37.7102695,33.5418397],[37.7102443,33.541831],[37.7096829,33.5416022],[37.7102227,33.540141],[37.7102719,33.5400865],[37.7103316,33.540053],[37.7103657,33.5400447],[37.7104042,33.5400437],[37.7104414,33.540051],[37.7104759,33.5400657],[37.7105077,33.5400871],[37.7105339,33.5401123],[37.7105569,33.5401422],[37.7108235,33.540707],[37.7108292,33.5407219],[37.7108315,33.5407382],[37.7108304,33.5407547],[37.710826,33.5407703],[37.7108177,33.540785],[37.7107196,33.5409499],[37.7106615,33.5410474],[37.7106027,33.5411872],[37.7105104,33.5414278],[37.7104107,33.5417379]]", false, null, null, "Karapınar Aydoğanlar Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://www.openstreetmap.org/way/1372156876 v2; © OpenStreetMap contributors, ODbL 1.0; yaklaşık harita sınırı" },
                    { new Guid("8dd41b07-42f5-0575-98b5-54934d8bbdf5"), true, "", false, null, null, "Atçılık Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" },
                    { new Guid("a7fccf76-2078-8943-b074-393d317b2941"), true, "", false, 38.402110700000001, 31.4271317, "Akşehir İktisadi ve İdari Bilimler Fakültesi yerleşkesi", 100.0, 1, "https://www.openstreetmap.org/node/10297488309; Kozağaç Cad. 132/1 resmî okul adresiyle eşleştirme; yaklaşık 100 m alan. © OpenStreetMap contributors, ODbL 1.0" },
                    { new Guid("a9fa85c1-503f-4e33-dfcc-fa7ad4a319fe"), true, "", false, null, null, "Kulu Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" },
                    { new Guid("b749400d-dbcc-febd-28ce-8b136af44804"), true, "[[37.6525231,31.7031348],[37.6532424,31.7033367],[37.6536721,31.7035333],[37.65422,31.7038794],[37.6547306,31.7040446],[37.6549921,31.7040524],[37.6548801,31.7031716],[37.654961,31.7030851],[37.654494,31.7022907],[37.6546372,31.701984],[37.6544629,31.7015199],[37.6541951,31.7011424],[37.6541328,31.7011188],[37.6537474,31.7015308],[37.6532486,31.7019289],[37.6526408,31.7027607],[37.6525231,31.7031348]]", false, null, null, "Beyşehir Ali Akkanat Turizm Fakültesi yerleşkesi", 100.0, 1, "https://www.openstreetmap.org/way/852065324 v1; © OpenStreetMap contributors, ODbL 1.0; yaklaşık harita sınırı" },
                    { new Guid("bdacd6ef-8410-3bc5-caee-5c6522b94537"), true, "", false, null, null, "Güneysınır Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" },
                    { new Guid("c8dfb2fc-7dd7-05c3-91aa-fbeeb3f0bb0a"), true, "", false, null, null, "Taşkent Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" },
                    { new Guid("ca3ad080-9d7d-ce34-c746-1f99504eb9b1"), true, "", false, null, null, "Lisansüstü Eğitim Enstitüsü / Diğer yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" },
                    { new Guid("ccfd4144-9206-cb84-c182-407e0292a8f1"), true, "[[37.6525231,31.7031348],[37.6532424,31.7033367],[37.6536721,31.7035333],[37.65422,31.7038794],[37.6547306,31.7040446],[37.6549921,31.7040524],[37.6548801,31.7031716],[37.654961,31.7030851],[37.654494,31.7022907],[37.6546372,31.701984],[37.6544629,31.7015199],[37.6541951,31.7011424],[37.6541328,31.7011188],[37.6537474,31.7015308],[37.6532486,31.7019289],[37.6526408,31.7027607],[37.6525231,31.7031348]]", false, null, null, "Beyşehir Ali Akkanat İşletme Fakültesi yerleşkesi", 100.0, 1, "https://www.openstreetmap.org/way/852065324 v1; © OpenStreetMap contributors, ODbL 1.0; yaklaşık harita sınırı" },
                    { new Guid("cd743b88-9eff-b08b-ca68-c2ed2ceddf2a"), true, "", false, null, null, "Doğanhisar Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" },
                    { new Guid("d2b2580f-1228-194a-13f7-0024dad8f996"), true, "", false, null, null, "Sarayönü Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" },
                    { new Guid("d42802c2-9bbf-1d2a-4d3d-6d82687e15e2"), true, "", false, null, null, "Bozkır Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" },
                    { new Guid("d8ec6f16-7c4f-32ea-0cab-cc949b76c261"), true, "[[37.4576949,32.3615384],[37.4583847,32.3629734],[37.459709,32.3619112],[37.4592641,32.3605245],[37.4594748,32.3604253],[37.4593428,32.3601678],[37.4588957,32.3603502],[37.4585934,32.3593122],[37.4570178,32.3600256],[37.4576949,32.3615384]]", false, null, null, "Akören Ali Rıza Ercan Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://www.openstreetmap.org/way/739659087 v1; © OpenStreetMap contributors, ODbL 1.0; yaklaşık harita sınırı" },
                    { new Guid("f84aee2d-1271-ea99-789d-2920ccbc1f03"), true, "", false, null, null, "Teknik Bilimler Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" },
                    { new Guid("fbc27b84-48b3-1340-cda5-a81a36e26019"), true, "", false, null, null, "Huğlu Meslek Yüksekokulu yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" },
                    { new Guid("fdf5a6c2-7a89-b2e2-8db6-22552894b0e5"), true, "", false, null, null, "Akşehir Mühendislik ve Mimarlık Fakültesi yerleşkesi", 100.0, 1, "https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor" }
                });

            migrationBuilder.InsertData(
                table: "ProgramFacultyCampus",
                columns: new[] { "Faculty", "CampusId" },
                values: new object[,]
                {
                    { "Adalet Meslek Yüksekokulu", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Akören Ali Rıza Ercan Meslek Yüksekokulu", new Guid("d8ec6f16-7c4f-32ea-0cab-cc949b76c261") },
                    { "Akşehir İktisadi ve İdari Bilimler Fakültesi", new Guid("a7fccf76-2078-8943-b074-393d317b2941") },
                    { "Akşehir Meslek Yüksekokulu", new Guid("61dbd75b-add0-17af-5174-b4dd060557b8") },
                    { "Akşehir Mühendislik ve Mimarlık Fakültesi", new Guid("fdf5a6c2-7a89-b2e2-8db6-22552894b0e5") },
                    { "Atçılık Meslek Yüksekokulu", new Guid("8dd41b07-42f5-0575-98b5-54934d8bbdf5") },
                    { "Beyşehir Ali Akkanat İşletme Fakültesi", new Guid("ccfd4144-9206-cb84-c182-407e0292a8f1") },
                    { "Beyşehir Ali Akkanat Meslek Yüksekokulu", new Guid("20d23ab6-9d23-db61-845e-2f8fcff972a7") },
                    { "Beyşehir Ali Akkanat Turizm Fakültesi", new Guid("b749400d-dbcc-febd-28ce-8b136af44804") },
                    { "Bozkır Meslek Yüksekokulu", new Guid("d42802c2-9bbf-1d2a-4d3d-6d82687e15e2") },
                    { "Cihanbeyli Meslek Yüksekokulu", new Guid("25b1a6e2-4de3-ff0b-7bd4-0e7ed056cee9") },
                    { "Çumra Meslek Yüksekokulu", new Guid("7a751803-0c60-336b-9ae5-66c3afe623de") },
                    { "Diş Hekimliği Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Doğanhisar Meslek Yüksekokulu", new Guid("cd743b88-9eff-b08b-ca68-c2ed2ceddf2a") },
                    { "Eczacılık Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Edebiyat Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Eğitim Fakültesi", new Guid("6bbe88c3-ef45-5aba-4ebb-61542835d0b1") },
                    { "Fen Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Güneysınır Meslek Yüksekokulu", new Guid("bdacd6ef-8410-3bc5-caee-5c6522b94537") },
                    { "Güzel Sanatlar Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Hadim Meslek Yüksekokulu", new Guid("67d673e6-ad2c-5bde-4f60-0ab84152c561") },
                    { "Hemşirelik Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Huğlu Meslek Yüksekokulu", new Guid("fbc27b84-48b3-1340-cda5-a81a36e26019") },
                    { "Hukuk Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Ilgın Meslek Yüksekokulu", new Guid("799d7c7d-8e30-57fd-8f7c-c5f7e3a64466") },
                    { "İktisadi ve İdari Bilimler Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "İlahiyat Fakültesi", new Guid("21812b14-12f6-935f-359d-fd84549ab892") },
                    { "İletişim Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Kadınhanı Faik İçil Meslek Yüksekokulu", new Guid("4fa424a2-7f59-792a-1a30-0d923b27a235") },
                    { "Karapınar Aydoğanlar Meslek Yüksekokulu", new Guid("801fffb8-e0a5-3724-183d-d8a761498c4e") },
                    { "Kulu Meslek Yüksekokulu", new Guid("a9fa85c1-503f-4e33-dfcc-fa7ad4a319fe") },
                    { "Kulu Sağlık Bilimleri Fakültesi", new Guid("17512606-8a16-9e94-31d3-4eb6a9329578") },
                    { "Lisansüstü Eğitim Enstitüsü / Diğer", new Guid("ca3ad080-9d7d-ce34-c746-1f99504eb9b1") },
                    { "Mimarlık ve Tasarım Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Sağlık Bilimleri Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Sağlık Hizmetleri Meslek Yüksekokulu", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Sarayönü Meslek Yüksekokulu", new Guid("d2b2580f-1228-194a-13f7-0024dad8f996") },
                    { "Silifke Taşucu Meslek Yüksekokulu", new Guid("123f0802-59a8-2f89-763a-1422fdff3fa9") },
                    { "Sosyal Bilimler Meslek Yüksekokulu", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Spor Bilimleri Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Tasarım Meslek Yüksekokulu", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Taşkent Meslek Yüksekokulu", new Guid("c8dfb2fc-7dd7-05c3-91aa-fbeeb3f0bb0a") },
                    { "Teknik Bilimler Meslek Yüksekokulu", new Guid("f84aee2d-1271-ea99-789d-2920ccbc1f03") },
                    { "Teknoloji Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Tıp Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Turizm Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Veteriner Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") },
                    { "Yunak Meslek Yüksekokulu", new Guid("366c5480-b899-ec32-7e3f-78adaf23b1b4") },
                    { "Ziraat Fakültesi", new Guid("5d3c6813-aae4-7918-ad3a-e27d6012e7d9") }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_QrOperation",
                table: "ProgramQrWindow",
                sql: "[Operation] IN ('Entry','Exit')");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramAttendance_CampusId",
                table: "ProgramProgramAttendance",
                column: "CampusId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProgramAttendance_CheckoutWindowId",
                table: "ProgramProgramAttendance",
                column: "CheckoutWindowId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AttendanceLifecycle",
                table: "ProgramProgramAttendance",
                sql: "[State] IN ('Legacy','Open','Complete','Corrected') AND ([State] <> 'Open' OR ([CheckoutAt] IS NULL AND CAST([Hours] AS decimal(9,2)) = 0)) AND ([State] <> 'Complete' OR [CheckoutAt] IS NOT NULL) AND ([CheckoutAt] IS NULL OR [CheckoutAt] > [At])");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramAttendanceCampus_Name",
                table: "ProgramAttendanceCampus",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramFacultyCampus_CampusId",
                table: "ProgramFacultyCampus",
                column: "CampusId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProgramProgramAttendance_ProgramAttendanceCampus_CampusId",
                table: "ProgramProgramAttendance",
                column: "CampusId",
                principalTable: "ProgramAttendanceCampus",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProgramProgramAttendance_ProgramQrWindow_CheckoutWindowId",
                table: "ProgramProgramAttendance",
                column: "CheckoutWindowId",
                principalTable: "ProgramQrWindow",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProgramProgramAttendance_ProgramAttendanceCampus_CampusId",
                table: "ProgramProgramAttendance");

            migrationBuilder.DropForeignKey(
                name: "FK_ProgramProgramAttendance_ProgramQrWindow_CheckoutWindowId",
                table: "ProgramProgramAttendance");

            migrationBuilder.DropTable(
                name: "ProgramFacultyCampus");

            migrationBuilder.DropTable(
                name: "ProgramAttendanceCampus");

            migrationBuilder.DropCheckConstraint(
                name: "CK_QrOperation",
                table: "ProgramQrWindow");

            migrationBuilder.DropIndex(
                name: "IX_ProgramProgramAttendance_CampusId",
                table: "ProgramProgramAttendance");

            migrationBuilder.DropIndex(
                name: "IX_ProgramProgramAttendance_CheckoutWindowId",
                table: "ProgramProgramAttendance");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AttendanceLifecycle",
                table: "ProgramProgramAttendance");

            migrationBuilder.DropColumn(
                name: "GroupId",
                table: "ProgramQrWindow");

            migrationBuilder.DropColumn(
                name: "Operation",
                table: "ProgramQrWindow");

            migrationBuilder.DropColumn(
                name: "Faculty",
                table: "ProgramProgramAudit");

            migrationBuilder.DropColumn(
                name: "RequestId",
                table: "ProgramProgramAudit");

            migrationBuilder.DropColumn(
                name: "CampusId",
                table: "ProgramProgramAttendance");

            migrationBuilder.DropColumn(
                name: "CheckoutAt",
                table: "ProgramProgramAttendance");

            migrationBuilder.DropColumn(
                name: "CheckoutWindowId",
                table: "ProgramProgramAttendance");

            migrationBuilder.DropColumn(
                name: "State",
                table: "ProgramProgramAttendance");
        }
    }
}

