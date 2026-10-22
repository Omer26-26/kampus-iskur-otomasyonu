using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.LegacyMigrations
{
    /// <inheritdoc />
    public partial class LegacyIndexWidths : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider == "Microsoft.EntityFrameworkCore.SqlServer")
                migrationBuilder.Sql("IF EXISTS(SELECT 1 FROM LegacyMonth WHERE DATALENGTH([Month])>14 OR DATALENGTH(Faculty)>400) OR EXISTS(SELECT 1 FROM LegacyCompletion WHERE DATALENGTH(Faculty)>400) THROW 51000,'Archive values exceed the documented lengths; no truncation was applied.',1;");

            migrationBuilder.DropPrimaryKey(name: "PK_LegacyCompletion", table: "LegacyCompletion");

            migrationBuilder.AlterColumn<string>(
                name: "Month",
                table: "LegacyMonth",
                type: "nvarchar(7)",
                maxLength: 7,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AlterColumn<string>(
                name: "Faculty",
                table: "LegacyMonth",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AlterColumn<string>(
                name: "Faculty",
                table: "LegacyCompletion",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");
            migrationBuilder.AddPrimaryKey(name: "PK_LegacyCompletion", table: "LegacyCompletion", columns: new[] { "Date", "Faculty" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(name: "PK_LegacyCompletion", table: "LegacyCompletion");
            migrationBuilder.AlterColumn<string>(
                name: "Month",
                table: "LegacyMonth",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(7)",
                oldMaxLength: 7);

            migrationBuilder.AlterColumn<string>(
                name: "Faculty",
                table: "LegacyMonth",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);


            migrationBuilder.AlterColumn<string>(
                name: "Faculty",
                table: "LegacyCompletion",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);
            migrationBuilder.AddPrimaryKey(name: "PK_LegacyCompletion", table: "LegacyCompletion", columns: new[] { "Date", "Faculty" });
        }
    }
}

