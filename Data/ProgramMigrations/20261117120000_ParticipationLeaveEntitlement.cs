using IskurOtomasyonu.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace IskurOtomasyonu.Data.ProgramMigrations;



public partial class ParticipationLeaveEntitlement : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(name: "IsReserve", table: "ProgramParticipation", type: "bit", nullable: false, defaultValue: false);
        if (ActiveProvider == "Microsoft.EntityFrameworkCore.SqlServer")
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'LegacyProfile', N'U') IS NOT NULL
                UPDATE p SET IsReserve = lp.IsReserve
                FROM ProgramParticipation p
                INNER JOIN ProgramProgramStudent s ON s.Id = p.StudentId
                INNER JOIN LegacyMember m ON m.TcNo = s.TcNo AND m.StudentNo = s.StudentNo
                INNER JOIN LegacyProfile lp ON lp.MemberId = m.Id
                WHERE lp.StartDate = p.Start;

                UPDATE l SET Days = CASE WHEN counted.Days > 0 THEN counted.Days ELSE CEILING(l.Days) END
                FROM ProgramProgramLeave l
                CROSS APPLY (
                    SELECT COUNT(DISTINCT d.Date) AS Days
                    FROM ProgramPlannedDay d
                    INNER JOIN ProgramMonthlyPlan mp ON mp.Id = d.PlanId
                    WHERE mp.ParticipationId = l.ParticipationId AND mp.State = N'Onaylandı'
                      AND d.Date BETWEEN l.Start AND l.[End]
                      AND ((DATEDIFF(day, '19000101', d.Date) % 7 + 7) % 7) < 5
                      AND NOT EXISTS (SELECT 1 FROM ProgramProgramHoliday h WHERE h.Date = d.Date)
                ) counted
                ;
                """);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropColumn(name: "IsReserve", table: "ProgramParticipation");
}
