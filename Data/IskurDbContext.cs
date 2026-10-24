using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Data;

public sealed class IskurDbContext(DbContextOptions<IskurDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<WorkUnit> WorkUnits => Set<WorkUnit>();
    public DbSet<StudentProfile> StudentProfiles => Set<StudentProfile>();
    public DbSet<ProgramParticipation> ProgramParticipations => Set<ProgramParticipation>();
    public DbSet<AdvisorAssignment> AdvisorAssignments => Set<AdvisorAssignment>();
    public DbSet<MonthlyWorkPlan> MonthlyWorkPlans => Set<MonthlyWorkPlan>();
    public DbSet<PlannedWorkDay> PlannedWorkDays => Set<PlannedWorkDay>();
    public DbSet<ProgramSetting> ProgramSettings => Set<ProgramSetting>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<LeaveBalanceMovement> LeaveBalanceMovements => Set<LeaveBalanceMovement>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<StudentTask> StudentTasks => Set<StudentTask>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Department>(entity =>
        {
            entity.Property(x => x.Code).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.HasIndex(x => x.Code).IsUnique();
        });

        modelBuilder.Entity<WorkUnit>(entity =>
        {
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
        });

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.Property(x => x.Email).HasMaxLength(254).IsRequired();
            entity.Property(x => x.DisplayName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Role).HasMaxLength(40).IsRequired();
            entity.HasIndex(x => x.Email).IsUnique();
            entity.HasOne(x => x.Department).WithMany(x => x.Users)
                .HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StudentProfile>(entity =>
        {
            entity.Property(x => x.StudentNumber).HasMaxLength(32).IsRequired();
            entity.Property(x => x.PhoneNumber).HasMaxLength(24);
            entity.HasIndex(x => x.UserId).IsUnique();
            entity.HasIndex(x => x.StudentNumber).IsUnique();
            entity.HasOne(x => x.User).WithOne().HasForeignKey<StudentProfile>(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Department).WithMany(x => x.Students)
                .HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProgramParticipation>(entity =>
        {
            entity.Property(x => x.TermCode).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(24).IsRequired();
            entity.HasIndex(x => new { x.StudentProfileId, x.TermCode }).IsUnique();
            entity.HasOne(x => x.StudentProfile).WithMany(x => x.Participations)
                .HasForeignKey(x => x.StudentProfileId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.WorkUnit).WithMany().HasForeignKey(x => x.WorkUnitId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AdvisorAssignment>(entity =>
        {
            entity.HasIndex(x => new { x.ProgramParticipationId, x.EndDate })
                .IsUnique().HasFilter("[EndDate] IS NULL");
            entity.HasOne(x => x.ProgramParticipation).WithMany(x => x.AdvisorAssignments)
                .HasForeignKey(x => x.ProgramParticipationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.AdvisorUser).WithMany().HasForeignKey(x => x.AdvisorUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.AssignedByUser).WithMany().HasForeignKey(x => x.AssignedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MonthlyWorkPlan>(entity =>
        {
            entity.Property(x => x.Status).HasMaxLength(24).IsRequired();
            entity.HasIndex(x => new { x.ProgramParticipationId, x.Year, x.Month }).IsUnique();
            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_MonthlyWorkPlans_Year", "[Year] BETWEEN 2000 AND 2100");
                t.HasCheckConstraint("CK_MonthlyWorkPlans_Month", "[Month] BETWEEN 1 AND 12");
            });
            entity.HasOne(x => x.ProgramParticipation).WithMany(x => x.MonthlyPlans)
                .HasForeignKey(x => x.ProgramParticipationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.ApprovedByUser).WithMany().HasForeignKey(x => x.ApprovedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PlannedWorkDay>(entity =>
        {
            entity.Property(x => x.DayPart).HasMaxLength(16).IsRequired();
            entity.Property(x => x.StudentNote).HasMaxLength(1000);
            entity.HasIndex(x => new { x.MonthlyWorkPlanId, x.Date }).IsUnique();
            entity.ToTable(t => t.HasCheckConstraint("CK_PlannedWorkDays_Time", "[StartTime] < [EndTime]"));
            entity.HasOne(x => x.MonthlyWorkPlan).WithMany(x => x.Days)
                .HasForeignKey(x => x.MonthlyWorkPlanId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProgramSetting>(entity =>
        {
            entity.Property(x => x.Key).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Value).HasMaxLength(1000).IsRequired();
            entity.HasIndex(x => new { x.Key, x.EffectiveFrom }).IsUnique();
        });

        modelBuilder.Entity<LeaveRequest>(entity =>
        {
            entity.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(24).IsRequired();
            entity.Property(x => x.DecisionNote).HasMaxLength(500);
            entity.Property(x => x.RowVersion).IsRowVersion();
            entity.HasIndex(x => new { x.ProgramParticipationId, x.Date }).IsUnique()
                .HasFilter("[Status] IN (N'Pending', N'Approved')");
            entity.HasOne(x => x.ProgramParticipation).WithMany(x => x.LeaveRequests)
                .HasForeignKey(x => x.ProgramParticipationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.DecidedByUser).WithMany().HasForeignKey(x => x.DecidedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<LeaveBalanceMovement>(entity =>
        {
            entity.Property(x => x.Kind).HasMaxLength(32).IsRequired();
            entity.HasIndex(x => x.LeaveRequestId).IsUnique().HasFilter("[LeaveRequestId] IS NOT NULL");
            entity.HasIndex(x => new { x.ProgramParticipationId, x.Kind }).IsUnique()
                .HasFilter("[Kind] = N'OpeningGrant'");
            entity.ToTable(t => t.HasCheckConstraint("CK_LeaveBalanceMovements_Days", "[Days] <> 0"));
            entity.HasOne(x => x.ProgramParticipation).WithMany(x => x.LeaveMovements)
                .HasForeignKey(x => x.ProgramParticipationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.LeaveRequest).WithMany().HasForeignKey(x => x.LeaveRequestId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.ActorUser).WithMany().HasForeignKey(x => x.ActorUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AuditEvent>(entity =>
        {
            entity.Property(x => x.Action).HasMaxLength(100).IsRequired();
            entity.Property(x => x.EntityType).HasMaxLength(80).IsRequired();
            entity.Property(x => x.EntityId).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(1000);
            entity.HasIndex(x => x.OccurredAt);
            entity.HasOne(x => x.ActorUser).WithMany().HasForeignKey(x => x.ActorUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StudentTask>(entity =>
        {
            entity.Property(x => x.Title).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(1500).IsRequired();
            entity.Property(x => x.Priority).HasMaxLength(16).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(24).IsRequired();
            entity.Property(x => x.RowVersion).IsRowVersion();
            entity.HasIndex(x => new { x.ProgramParticipationId, x.DueDate });
            entity.HasIndex(x => new { x.Status, x.DueDate });
            entity.HasOne(x => x.ProgramParticipation).WithMany(x => x.Tasks)
                .HasForeignKey(x => x.ProgramParticipationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.AssignedByUser).WithMany()
                .HasForeignKey(x => x.AssignedByUserId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
