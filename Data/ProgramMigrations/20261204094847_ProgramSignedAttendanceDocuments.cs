using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class ProgramSignedAttendanceDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProgramImzaliDevamBelgeleri",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BirimId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Yil = table.Column<int>(type: "int", nullable: false),
                    Ay = table.Column<int>(type: "int", nullable: false),
                    Surum = table.Column<int>(type: "int", nullable: false),
                    Durum = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DosyaAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Icerik = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    GonderenId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GonderildiZaman = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    InceleyenId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IncelendiZaman = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    IncelemeGerekce = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramImzaliDevamBelgeleri", x => x.Id);
                    table.CheckConstraint("CK_SignedAttendanceDocumentMonth", "[Yil] BETWEEN 2000 AND 2100 AND [Ay] BETWEEN 1 AND 12 AND [Surum] > 0");
                    table.CheckConstraint("CK_SignedAttendanceDocumentState", "[Durum] IN ('Pending','Approved','NeedsCorrection')");
                    table.ForeignKey(
                        name: "FK_ProgramImzaliDevamBelgeleri_ProgramCalismaBirimleri_BirimId",
                        column: x => x.BirimId,
                        principalTable: "ProgramCalismaBirimleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramImzaliDevamBelgeleri_BirimId_Yil_Ay_Surum",
                table: "ProgramImzaliDevamBelgeleri",
                columns: new[] { "BirimId", "Yil", "Ay", "Surum" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProgramImzaliDevamBelgeleri");
        }
    }
}
