using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class StaticFacultyQrPosters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PosterId",
                table: "ProgramFacultyCampus",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Akşehir İktisadi ve İdari Bilimler Fakültesi",
                column: "PosterId",
                value: new Guid("fc3287ee-67c1-ec94-07f7-21002c9381f0"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Akşehir Mühendislik ve Mimarlık Fakültesi",
                column: "PosterId",
                value: new Guid("c73a0a50-6ac0-5823-0132-32519c2c28ca"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Beyşehir Ali Akkanat İşletme Fakültesi",
                column: "PosterId",
                value: new Guid("a2175510-a721-ff69-8336-473ebf4521d7"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Beyşehir Ali Akkanat Turizm Fakültesi",
                column: "PosterId",
                value: new Guid("04d5fbee-8216-82a5-b198-e297c3a2ec3a"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Diş Hekimliği Fakültesi",
                column: "PosterId",
                value: new Guid("e617b04c-40dd-2b79-0e1e-bf6d262f03d3"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Eczacılık Fakültesi",
                column: "PosterId",
                value: new Guid("3055e4c1-a7c6-6e3c-b77d-58a17251283e"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Edebiyat Fakültesi",
                column: "PosterId",
                value: new Guid("f4ba48a6-6380-41d5-e7d3-8cf769df5e22"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Eğitim Fakültesi",
                column: "PosterId",
                value: new Guid("3a820275-51c4-cf07-be67-ee31c6390768"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Fen Fakültesi",
                column: "PosterId",
                value: new Guid("9a85c316-ee91-4f91-8416-0f20b3399794"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Güzel Sanatlar Fakültesi",
                column: "PosterId",
                value: new Guid("bff7b4af-1032-49f9-904d-49857707a512"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Hemşirelik Fakültesi",
                column: "PosterId",
                value: new Guid("f322e643-2a80-35b6-6ca7-294b00d93333"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Hukuk Fakültesi",
                column: "PosterId",
                value: new Guid("53855962-f812-e9a8-583e-acffb1e7cdb1"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "İktisadi ve İdari Bilimler Fakültesi",
                column: "PosterId",
                value: new Guid("9ab5b372-cd64-a596-7536-6dea708850f7"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "İlahiyat Fakültesi",
                column: "PosterId",
                value: new Guid("c76f3592-3602-8d3f-e76b-9b568b44784a"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "İletişim Fakültesi",
                column: "PosterId",
                value: new Guid("17b4763e-5dbd-6ef4-608e-57240050ebc3"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Kulu Sağlık Bilimleri Fakültesi",
                column: "PosterId",
                value: new Guid("ca799a4e-fa99-5f88-3cf6-4864bf856a45"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Mimarlık ve Tasarım Fakültesi",
                column: "PosterId",
                value: new Guid("58d4225d-f2e1-22a9-fa21-58487e6e1440"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Sağlık Bilimleri Fakültesi",
                column: "PosterId",
                value: new Guid("2a37b53f-6860-3ccb-870e-1da542d8b9bb"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Spor Bilimleri Fakültesi",
                column: "PosterId",
                value: new Guid("2032ccc6-1a6f-8ce9-c970-316cab1f3bad"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Teknoloji Fakültesi",
                column: "PosterId",
                value: new Guid("4ee3cbec-75e9-9f01-17ee-2c3948132c3e"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Tıp Fakültesi",
                column: "PosterId",
                value: new Guid("d004b180-5ee9-46dc-61be-2b9c6ca9462a"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Turizm Fakültesi",
                column: "PosterId",
                value: new Guid("9de61890-e7e7-81c4-eaf2-2a5cf06aa87d"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Veteriner Fakültesi",
                column: "PosterId",
                value: new Guid("5be4c325-0466-bcce-b6b2-2120e9706f87"));

            migrationBuilder.UpdateData(
                table: "ProgramFacultyCampus",
                keyColumn: "Faculty",
                keyValue: "Ziraat Fakültesi",
                column: "PosterId",
                value: new Guid("a0e8ebc9-53cd-dc32-d173-59678784cbc2"));

            migrationBuilder.CreateIndex(
                name: "IX_ProgramFacultyCampus_PosterId",
                table: "ProgramFacultyCampus",
                column: "PosterId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProgramFacultyCampus_PosterId",
                table: "ProgramFacultyCampus");

            migrationBuilder.DropColumn(
                name: "PosterId",
                table: "ProgramFacultyCampus");
        }
    }
}
