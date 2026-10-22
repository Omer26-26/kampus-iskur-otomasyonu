using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IskurOtomasyonu.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLeaveWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LeaveRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProgramParticipationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DecidedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecidedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecisionNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeaveRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LeaveRequests_ProgramParticipations_ProgramParticipationId",
                        column: x => x.ProgramParticipationId,
                        principalTable: "ProgramParticipations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LeaveRequests_Users_DecidedByUserId",
                        column: x => x.DecidedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LeaveBalanceMovements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProgramParticipationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LeaveRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Days = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeaveBalanceMovements", x => x.Id);
                    table.CheckConstraint("CK_LeaveBalanceMovements_Days", "[Days] <> 0");
                    table.ForeignKey(
                        name: "FK_LeaveBalanceMovements_LeaveRequests_LeaveRequestId",
                        column: x => x.LeaveRequestId,
                        principalTable: "LeaveRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LeaveBalanceMovements_ProgramParticipations_ProgramParticipationId",
                        column: x => x.ProgramParticipationId,
                        principalTable: "ProgramParticipations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LeaveBalanceMovements_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LeaveBalanceMovements_ActorUserId",
                table: "LeaveBalanceMovements",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_LeaveBalanceMovements_LeaveRequestId",
                table: "LeaveBalanceMovements",
                column: "LeaveRequestId",
                unique: true,
                filter: "[LeaveRequestId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LeaveBalanceMovements_ProgramParticipationId_Kind",
                table: "LeaveBalanceMovements",
                columns: new[] { "ProgramParticipationId", "Kind" },
                unique: true,
                filter: "[Kind] = N'OpeningGrant'");

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_DecidedByUserId",
                table: "LeaveRequests",
                column: "DecidedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_LeaveRequests_ProgramParticipationId_Date",
                table: "LeaveRequests",
                columns: new[] { "ProgramParticipationId", "Date" },
                unique: true,
                filter: "[Status] IN (N'Pending', N'Approved')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LeaveBalanceMovements");

            migrationBuilder.DropTable(
                name: "LeaveRequests");
        }
    }
}
