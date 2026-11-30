using Microsoft.EntityFrameworkCore;
using IskurOtomasyonu.Models.Sql;

namespace IskurOtomasyonu.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<SqlApplicationEntity> Applications { get; set; }
        public DbSet<SqlApplicationDocumentEntity> ApplicationDocuments { get; set; }
        public DbSet<SqlUnitEntity> Units { get; set; }
        public DbSet<SqlStudentEntity> Students { get; set; }
        public DbSet<SqlStaffEntity> Staff { get; set; }
        public DbSet<StudentAccountLink> AccountLinks => Set<StudentAccountLink>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<StudentAccountLink>().ToTable("StudentAccountLink",t=>t.ExcludeFromMigrations()).HasKey(x=>x.AccountId);
            modelBuilder.Entity<StudentAccountLink>().HasOne<SqlStudentEntity>().WithMany().HasForeignKey(x=>x.AccountId).OnDelete(DeleteBehavior.Restrict);
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<SqlStaffEntity>(entity =>
            {
                entity.ToTable("Staff");
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => e.Username).IsUnique();
                entity.HasIndex(e => e.PersonnelNumber).IsUnique().HasFilter(TurkishDatabaseNames.TranslateSqlIdentifiers("[PersonnelNumber] IS NOT NULL"));
            });

            modelBuilder.Entity<SqlApplicationEntity>(entity =>
            {
                entity.ToTable("Applications");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                entity.Property(e => e.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");
                entity.Property(e => e.Status).HasDefaultValue("BEKLEMEDE");
                entity.Property(e => e.TcNo).HasMaxLength(11).IsRequired();
                entity.Property(e => e.FirstName).HasMaxLength(100).IsRequired();
                entity.Property(e => e.LastName).HasMaxLength(100).IsRequired();
                entity.Property(e => e.Phone).HasMaxLength(20).IsRequired();
                entity.Property(e => e.Email).HasMaxLength(150).IsRequired();
                entity.Property(e => e.StudentNo).HasMaxLength(30).IsRequired();
                entity.Property(e => e.Faculty).HasMaxLength(150).IsRequired();
                entity.Property(e => e.Department).HasMaxLength(150).IsRequired();
                entity.Property(e => e.Iban).HasMaxLength(34).IsRequired();
                entity.Property(e => e.ApplicationType).HasMaxLength(50).IsRequired();
                entity.Property(e => e.Status).HasMaxLength(30).IsRequired();
                entity.Property(e => e.TrackingCode).HasMaxLength(30).IsRequired();
                entity.HasIndex(e => e.TrackingCode).IsUnique();
                entity.HasIndex(e => e.TcNo);
                entity.HasIndex(e => e.Status);
                entity.HasIndex(e => e.Faculty);
                entity.HasMany(e => e.Documents)
                    .WithOne(d => d.Application)
                    .HasForeignKey(d => d.ApplicationId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<SqlApplicationDocumentEntity>(entity =>
            {
                entity.ToTable("ApplicationDocuments");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                entity.Property(e => e.DocumentCategory).HasMaxLength(100).IsRequired();
                entity.Property(e => e.DocumentName).HasMaxLength(255).IsRequired();
                entity.Property(e => e.FileName).HasMaxLength(255).IsRequired();
                entity.Property(e => e.ContentType).HasMaxLength(100);
            });

            modelBuilder.Entity<SqlUnitEntity>(entity =>
            {
                entity.ToTable("Units");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                entity.Property(e => e.Name).HasMaxLength(200).IsRequired();
                entity.Property(e => e.Code).HasMaxLength(50).IsRequired();
                entity.Property(e => e.Category).HasMaxLength(100).IsRequired();
                entity.Property(e => e.FacultyScope).HasMaxLength(200).HasDefaultValue("GENEL");
                entity.Property(e => e.SupervisorName).HasMaxLength(150).IsRequired();
                entity.Property(e => e.SupervisorTitle).HasMaxLength(100).IsRequired();
                entity.Property(e => e.SupervisorEmail).HasMaxLength(150).IsRequired();
                entity.Property(e => e.SupervisorPhone).HasMaxLength(30).IsRequired();
                entity.Property(e => e.WorkLocation).HasMaxLength(300).IsRequired();
                entity.Property(e => e.IsActive).HasDefaultValue(true);
                entity.Property(e => e.TotalQuota).HasDefaultValue(10);
                entity.HasIndex(e => e.Code).IsUnique();
                entity.HasIndex(e => e.IsActive);
                entity.HasIndex(e => e.FacultyScope);
            });

            modelBuilder.Entity<SqlStudentEntity>(entity =>
            {
                entity.ToTable("Students");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                entity.Property(e => e.StudentEmail).HasMaxLength(150).IsRequired();
                entity.Property(e => e.Password).HasMaxLength(255).IsRequired();
                entity.Property(e => e.FirstName).HasMaxLength(100).IsRequired();
                entity.Property(e => e.LastName).HasMaxLength(100).IsRequired();
                entity.Property(e => e.TcNo).HasMaxLength(11).IsRequired();
                entity.Property(e => e.StudentNo).HasMaxLength(30).IsRequired();
                entity.Property(e => e.Faculty).HasMaxLength(150).IsRequired();
                entity.Property(e => e.Department).HasMaxLength(150).IsRequired();
                entity.Property(e => e.Grade).HasMaxLength(50).HasDefaultValue("1. Sinif");
                entity.Property(e => e.Phone).HasMaxLength(30).IsRequired();
                entity.HasIndex(e => e.StudentEmail).IsUnique();
                entity.HasIndex(e => e.TcNo).IsUnique();
                entity.HasIndex(e => e.StudentNo).IsUnique();
            });
            TurkishDatabaseNames.Apply(modelBuilder);
        }
    }
}
