using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;
namespace IskurOtomasyonu.Data;
public class ProgramDbContext(DbContextOptions<ProgramDbContext> options) : DbContext(options)
{
    public DbSet<ProgramStudent> Students => Set<ProgramStudent>();
    public DbSet<Participation> Participations => Set<Participation>();
    public DbSet<AdvisorAssignment> Assignments => Set<AdvisorAssignment>();
    public DbSet<MonthlyPlan> Plans => Set<MonthlyPlan>();
    public DbSet<PlannedDay> Days => Set<PlannedDay>();
    public DbSet<ProgramLeave> Leaves => Set<ProgramLeave>();
    public DbSet<QrWindow> Windows => Set<QrWindow>();
    public DbSet<ProgramAttendance> Attendance => Set<ProgramAttendance>();
    public DbSet<ProgramTask> Tasks => Set<ProgramTask>();
    public DbSet<TaskEvaluation> Evaluations => Set<TaskEvaluation>();
    public DbSet<ProgramNotice> Notices => Set<ProgramNotice>();
    public DbSet<ProgramAudit> Audits => Set<ProgramAudit>();
    public DbSet<ProgramPolicy> Policies => Set<ProgramPolicy>();
    public DbSet<ProgramHoliday> Holidays => Set<ProgramHoliday>();
    public DbSet<ProgramDepartment> Departments => Set<ProgramDepartment>();
    public DbSet<ProgramWorkUnit> Units => Set<ProgramWorkUnit>();
    public DbSet<PlanExcludedDay> Exclusions => Set<PlanExcludedDay>();
    public DbSet<StudentAccountLink> AccountLinks => Set<StudentAccountLink>();
    public DbSet<MemberViewModel> LegacyMembers => Set<MemberViewModel>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        foreach (var type in b.Model.GetEntityTypes()) type.SetTableName("Program" + type.ClrType.Name);
        b.Entity<StudentAccountLink>().ToTable("StudentAccountLink",t=>t.ExcludeFromMigrations()).HasKey(x=>x.AccountId);
        b.Entity<MemberViewModel>().ToTable("LegacyMember",t=>t.ExcludeFromMigrations()).HasKey(x=>x.Id);
        b.Entity<StudentAccountLink>().HasOne<ProgramStudent>().WithMany().HasForeignKey(x=>x.ProgramStudentId);
        b.Entity<StudentAccountLink>().HasOne<MemberViewModel>().WithMany().HasForeignKey(x=>x.MemberId);
        b.Entity<ProgramStudent>().HasIndex(x => x.TcNo).IsUnique();
        b.Entity<ProgramStudent>().HasIndex(x => x.StudentNo).IsUnique();
        b.Entity<ProgramStudent>().HasIndex(x => x.Email).IsUnique();
        b.Entity<MonthlyPlan>().HasIndex(x => new { x.ParticipationId, x.Year, x.Month }).IsUnique();
        b.Entity<PlannedDay>().HasIndex(x => new { x.PlanId, x.Date }).IsUnique();
        b.Entity<PlanExcludedDay>().HasIndex(x => new { x.PlanId, x.Date }).IsUnique();
        b.Entity<ProgramAttendance>().HasIndex(x => x.PlannedDayId).IsUnique();
        b.Entity<ProgramHoliday>().HasKey(x => x.Date);
        b.Entity<ProgramDepartment>().HasIndex(x=>new{x.Faculty,x.Name}).IsUnique();
        b.Entity<ProgramWorkUnit>().HasIndex(x=>new{x.Faculty,x.Name}).IsUnique();
        b.Entity<ProgramStudent>().HasOne(x=>x.AcademicDepartment).WithMany().HasForeignKey(x=>x.DepartmentId);
        b.Entity<Participation>().HasOne(x=>x.WorkUnit).WithMany().HasForeignKey(x=>x.UnitId);
        b.Entity<Participation>().ToTable("ProgramParticipation", t => t.HasCheckConstraint("CK_ProgramPeriod", "[End] IS NULL OR [End] >= [Start]"));
        b.Entity<MonthlyPlan>().ToTable("ProgramMonthlyPlan", t => t.HasCheckConstraint("CK_ProgramMonth", "[Month] BETWEEN 1 AND 12 AND [Year] BETWEEN 2000 AND 2100"));
        b.Entity<ProgramLeave>().ToTable("ProgramProgramLeave", t => t.HasCheckConstraint("CK_ProgramLeave", "[End] >= [Start] AND [Days] >= 0"));
        b.Entity<PlannedDay>().ToTable("ProgramPlannedDay", t => t.HasCheckConstraint("CK_ProgramHours", "CAST([Hours] AS decimal(9,2)) > 0 AND CAST([Hours] AS decimal(9,2)) <= 12"));
        b.Entity<ProgramAttendance>().ToTable("ProgramProgramAttendance", t => t.HasCheckConstraint("CK_ProgramActualHours", "CAST([Hours] AS decimal(9,2)) >= 0 AND CAST([Hours] AS decimal(9,2)) <= 12"));
        foreach (var fk in b.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys())) fk.DeleteBehavior = DeleteBehavior.Restrict;
        foreach (var p in b.Model.GetEntityTypes().SelectMany(t => t.GetProperties()).Where(p => p.ClrType == typeof(decimal))) { p.SetPrecision(9); p.SetScale(2); }
    }
}
