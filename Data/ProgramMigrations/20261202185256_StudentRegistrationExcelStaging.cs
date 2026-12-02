using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class StudentRegistrationExcelStaging : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProgramOgrenciKayitPaketleri",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Fakulte = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    KaynakDosyaAd = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    DosyaSha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    YuklendiYapan = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    YuklendiZaman = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SatirSayisi = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramOgrenciKayitPaketleri", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProgramOgrenciKayitSatirlari",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaketId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KaynakSatir = table.Column<int>(type: "int", nullable: false),
                    AdSoyad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TcNo = table.Column<string>(type: "nvarchar(11)", maxLength: 11, nullable: false),
                    Bolum = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Telefon = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    YedekMi = table.Column<bool>(type: "bit", nullable: false),
                    Baslangic = table.Column<DateOnly>(type: "date", nullable: false),
                    Iban = table.Column<string>(type: "nvarchar(26)", maxLength: 26, nullable: false),
                    Durum = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    AktifAnahtar = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    OgrenciId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramOgrenciKayitSatirlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramOgrenciKayitSatirlari_ProgramOgrenciKayitPaketleri_PaketId",
                        column: x => x.PaketId,
                        principalTable: "ProgramOgrenciKayitPaketleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProgramOgrenciKayitSatirlari_ProgramOgrenciler_OgrenciId",
                        column: x => x.OgrenciId,
                        principalTable: "ProgramOgrenciler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramOgrenciKayitPaketleri_Fakulte_DosyaSha256",
                table: "ProgramOgrenciKayitPaketleri",
                columns: new[] { "Fakulte", "DosyaSha256" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramOgrenciKayitSatirlari_AktifAnahtar",
                table: "ProgramOgrenciKayitSatirlari",
                column: "AktifAnahtar",
                unique: true,
                filter: "[AktifAnahtar] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramOgrenciKayitSatirlari_OgrenciId",
                table: "ProgramOgrenciKayitSatirlari",
                column: "OgrenciId");

            migrationBuilder.CreateIndex(
                name: "IX_ProgramOgrenciKayitSatirlari_PaketId_KaynakSatir",
                table: "ProgramOgrenciKayitSatirlari",
                columns: new[] { "PaketId", "KaynakSatir" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProgramOgrenciKayitSatirlari");

            migrationBuilder.DropTable(
                name: "ProgramOgrenciKayitPaketleri");
        }
    }
}
