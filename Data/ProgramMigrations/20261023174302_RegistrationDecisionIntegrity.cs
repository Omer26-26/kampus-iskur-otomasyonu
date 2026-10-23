using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.ProgramMigrations
{
    /// <inheritdoc />
    public partial class RegistrationDecisionIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_ProgramEnrollmentOverride_ParticipationId",
                table: "ProgramEnrollmentOverride",
                column: "ParticipationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramDocumentReview_ApplicationId",
                table: "ProgramDocumentReview",
                column: "ApplicationId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProgramEnrollmentOverride_LegacyMember_MemberId",
                table: "ProgramEnrollmentOverride",
                column: "MemberId",
                principalTable: "LegacyMember",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProgramEnrollmentOverride_ProgramParticipation_ParticipationId",
                table: "ProgramEnrollmentOverride",
                column: "ParticipationId",
                principalTable: "ProgramParticipation",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProgramEnrollmentOverride_LegacyMember_MemberId",
                table: "ProgramEnrollmentOverride");

            migrationBuilder.DropForeignKey(
                name: "FK_ProgramEnrollmentOverride_ProgramParticipation_ParticipationId",
                table: "ProgramEnrollmentOverride");

            migrationBuilder.DropIndex(
                name: "IX_ProgramEnrollmentOverride_ParticipationId",
                table: "ProgramEnrollmentOverride");

            migrationBuilder.DropIndex(
                name: "IX_ProgramDocumentReview_ApplicationId",
                table: "ProgramDocumentReview");
        }
    }
}
