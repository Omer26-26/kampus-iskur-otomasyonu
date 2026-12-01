using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class PlacementCohortStaging : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProgramPilotAktarimPaketleri",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Donem = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    KaynakDosyaAd = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    DosyaSha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    YuklendiYapan = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    YuklendiZaman = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SatirSayisi = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramPilotAktarimPaketleri", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProgramPilotAktarimSatirlari",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaketId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KaynakSatir = table.Column<int>(type: "int", nullable: false),
                    KaynakNumara = table.Column<int>(type: "int", nullable: false),
                    AdSoyad = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Cinsiyet = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    KaynakYer = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Bolum = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    IncelemeNot = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Secildi = table.Column<bool>(type: "bit", nullable: false),
                    SecildiZaman = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SecildiYapan = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PilotFakulteDogrulandi = table.Column<bool>(type: "bit", nullable: false),
                    PilotFakulteDogrulandiZaman = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PilotFakulteDogrulandiYapan = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PilotFakulteDayanak = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    PilotGirisId = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: true),
                    PilotParolaOzet = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    PilotAktif = table.Column<bool>(type: "bit", nullable: false),
                    MiPilot = table.Column<bool>(type: "bit", nullable: false),
                    PilotEtkinlestirildiZaman = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PilotEtkinlestirildiYapan = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramPilotAktarimSatirlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProgramPilotAktarimSatirlari_ProgramPilotAktarimPaketleri_PaketId",
                        column: x => x.PaketId,
                        principalTable: "ProgramPilotAktarimPaketleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramPilotAktarimPaketleri_Donem_DosyaSha256",
                table: "ProgramPilotAktarimPaketleri",
                columns: new[] { "Donem", "DosyaSha256" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramPilotAktarimSatirlari_PaketId_KaynakNumara",
                table: "ProgramPilotAktarimSatirlari",
                columns: new[] { "PaketId", "KaynakNumara" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramPilotAktarimSatirlari_PaketId_KaynakSatir",
                table: "ProgramPilotAktarimSatirlari",
                columns: new[] { "PaketId", "KaynakSatir" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramPilotAktarimSatirlari_PilotGirisId",
                table: "ProgramPilotAktarimSatirlari",
                column: "PilotGirisId",
                unique: true,
                filter: "[PilotGirisId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProgramPilotAktarimSatirlari");

            migrationBuilder.DropTable(
                name: "ProgramPilotAktarimPaketleri");
        }
    }
}
