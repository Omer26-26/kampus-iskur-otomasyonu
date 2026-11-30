using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;
namespace IskurOtomasyonu.Data;

// Eski ekranların veri sözleşmesi korunur; koleksiyonlar ayrı ilişkisel satırlardır.
public class LegacyDbContext(DbContextOptions<LegacyDbContext> options) : DbContext(options)
{
    public DbSet<MemberViewModel> Members => Set<MemberViewModel>();
    public DbSet<AttendanceProfile> Profiles => Set<AttendanceProfile>();
    public DbSet<LegacyProfileDay> Days => Set<LegacyProfileDay>();
    public DbSet<LegacyWeek> Weeks => Set<LegacyWeek>();
    public DbSet<LegacyWeekDay> WeekDays => Set<LegacyWeekDay>();
    public DbSet<TrainingDay> Trainings => Set<TrainingDay>();
    public DbSet<AttendanceEntry> Entries => Set<AttendanceEntry>();
    public DbSet<AttendanceCompletion> Completions => Set<AttendanceCompletion>();
    public DbSet<LegacyMonth> Months => Set<LegacyMonth>();
    public DbSet<LegacySnapshot> Snapshots => Set<LegacySnapshot>();
    public DbSet<LegacyCell> Cells => Set<LegacyCell>();
    public DbSet<AttendanceChange> Changes => Set<AttendanceChange>();
    public DbSet<AttendanceCorrection> Corrections => Set<AttendanceCorrection>();
    public DbSet<WorkdayChangeRequest> WorkdayChanges => Set<WorkdayChangeRequest>();
    public DbSet<LegacyState> States => Set<LegacyState>();
    public DbSet<StudentAccountLink> AccountLinks => Set<StudentAccountLink>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<MemberViewModel>().ToTable("LegacyMember").HasKey(x=>x.Id);
        b.Entity<MemberViewModel>().HasIndex(x=>x.TcNo).IsUnique();
        b.Entity<MemberViewModel>().HasIndex(x=>x.StudentNo).IsUnique();
        b.Entity<AttendanceProfile>().ToTable("LegacyProfile").HasKey(x=>x.MemberId);
        b.Entity<AttendanceProfile>().Ignore(x=>x.Days).Ignore(x=>x.Weeks);
        b.Entity<LegacyProfileDay>().ToTable("LegacyProfileDay").HasKey(x=>new{x.MemberId,x.Day});
        b.Entity<LegacyWeek>().ToTable("LegacyWeek").HasKey(x=>new{x.MemberId,x.Week});
        b.Entity<LegacyWeekDay>().ToTable("LegacyWeekDay").HasKey(x=>new{x.MemberId,x.Week,x.Day});
        b.Entity<LegacyProfileDay>().HasOne<AttendanceProfile>().WithMany().HasForeignKey(x=>x.MemberId);
        b.Entity<LegacyWeek>().HasOne<AttendanceProfile>().WithMany().HasForeignKey(x=>x.MemberId);
        b.Entity<LegacyWeekDay>().HasOne<LegacyWeek>().WithMany().HasForeignKey(x=>new{x.MemberId,x.Week});
        b.Entity<TrainingDay>().ToTable("LegacyTraining").HasKey(x=>x.Id);
        b.Entity<AttendanceEntry>().ToTable("LegacyEntry").HasKey(x=>new{x.MemberId,x.Date});
        b.Entity<AttendanceCompletion>().ToTable("LegacyCompletion").HasKey(x=>new{x.Date,x.Faculty});
        b.Entity<AttendanceCompletion>().Property(x=>x.Faculty).HasMaxLength(200);
        b.Entity<LegacyMonth>().ToTable("LegacyMonth").HasKey(x=>x.Id);
        b.Entity<LegacyMonth>().Property(x=>x.Month).HasMaxLength(7);
        b.Entity<LegacyMonth>().Property(x=>x.Faculty).HasMaxLength(200);
        b.Entity<LegacyMonth>().HasIndex(x=>new{x.Month,x.Faculty}).IsUnique();
        b.Entity<LegacySnapshot>().ToTable("LegacySnapshot").HasKey(x=>x.Id);
        b.Entity<LegacySnapshot>().HasIndex(x=>new{x.MonthId,x.MemberId}).IsUnique();
        b.Entity<LegacySnapshot>().HasOne<LegacyMonth>().WithMany().HasForeignKey(x=>x.MonthId);
        b.Entity<LegacySnapshot>().OwnsOne(x=>x.Member, owned=>
        {
            owned.Property<Guid>("LegacySnapshotId").HasColumnName("Id");
            owned.Property(x=>x.Id).HasColumnName("SnapshotMemberId");
        });
        b.Entity<LegacyCell>().ToTable("LegacyCell").HasKey(x=>new{x.SnapshotId,x.Date});
        b.Entity<LegacyCell>().HasOne<LegacySnapshot>().WithMany().HasForeignKey(x=>x.SnapshotId);
        b.Entity<AttendanceChange>().ToTable("LegacyChange").HasKey(x=>x.Id);
        b.Entity<AttendanceCorrection>().ToTable("LegacyCorrection").HasKey(x=>x.Id);
        b.Entity<WorkdayChangeRequest>().ToTable("LegacyWorkdayChange").HasKey(x=>x.Id);
        b.Entity<LegacyState>().ToTable("LegacyState").HasKey(x=>x.Id);
        b.Entity<LegacyState>().Property(x=>x.Id).ValueGeneratedNever();
        b.Entity<AttendanceProfile>().HasOne<MemberViewModel>().WithMany().HasForeignKey(x=>x.MemberId);
        b.Entity<AttendanceEntry>().HasOne<MemberViewModel>().WithMany().HasForeignKey(x=>x.MemberId);
        b.Entity<AttendanceCorrection>().HasOne<MemberViewModel>().WithMany().HasForeignKey(x=>x.MemberId);
        b.Entity<AttendanceChange>().HasOne<MemberViewModel>().WithMany().HasForeignKey(x=>x.MemberId);
        b.Entity<WorkdayChangeRequest>().HasOne<MemberViewModel>().WithMany().HasForeignKey(x=>x.MemberId);
        b.Entity<StudentAccountLink>().ToTable("StudentAccountLink").HasKey(x=>x.AccountId);
        b.Entity<StudentAccountLink>().HasIndex(x=>x.ProgramStudentId).IsUnique();
        b.Entity<StudentAccountLink>().HasIndex(x=>x.MemberId).IsUnique();
        b.Entity<StudentAccountLink>().HasOne<MemberViewModel>().WithMany().HasForeignKey(x=>x.MemberId);
        b.Entity<AccountKey>().ToTable("Students",t=>t.ExcludeFromMigrations()).HasKey(x=>x.Id);
        b.Entity<ProgramStudentKey>().ToTable("ProgramProgramStudent",t=>t.ExcludeFromMigrations()).HasKey(x=>x.Id);
        b.Entity<StudentAccountLink>().HasOne<AccountKey>().WithMany().HasForeignKey(x=>x.AccountId);
        b.Entity<StudentAccountLink>().HasOne<ProgramStudentKey>().WithMany().HasForeignKey(x=>x.ProgramStudentId);
        foreach(var fk in b.Model.GetEntityTypes().SelectMany(t=>t.GetForeignKeys()).Where(f=>!f.IsOwnership))fk.DeleteBehavior=DeleteBehavior.Restrict;
        var utc=new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime,DateTime>(v=>v,v=>DateTime.SpecifyKind(v,DateTimeKind.Utc));
        foreach(var property in b.Model.GetEntityTypes().SelectMany(t=>t.GetProperties()).Where(p=>p.ClrType==typeof(DateTime)||p.ClrType==typeof(DateTime?)))property.SetValueConverter(utc);
        TurkishDatabaseNames.Apply(b);
        // The snapshot member shares its owner's table. Its persisted columns
        // retain the Member_ prefix after the Turkish physical-name migration.
        b.Entity<LegacySnapshot>().OwnsOne(x=>x.Member, owned=>
        {
            owned.Property(x=>x.ClosureReason).HasColumnName("UyeKapanmaGerekce");
            owned.Property(x=>x.CreatedAt).HasColumnName("UyeOlusturulduZaman");
            owned.Property(x=>x.Department).HasColumnName("UyeBolum");
            owned.Property(x=>x.Email).HasColumnName("UyeEposta");
            owned.Property(x=>x.Faculty).HasColumnName("UyeFakulte");
            owned.Property(x=>x.FirstName).HasColumnName("UyeIlkAd");
            owned.Property(x=>x.IsActive).HasColumnName("UyeMiAktif");
            owned.Property(x=>x.LastName).HasColumnName("UyeSonAd");
            owned.Property(x=>x.Phone).HasColumnName("UyeTelefon");
            owned.Property(x=>x.StudentNo).HasColumnName("UyeOgrenciNo");
            owned.Property(x=>x.TcNo).HasColumnName("UyeTcNo");
        });
    }
}
public class LegacyProfileDay { public Guid MemberId{get;set;} public int Day{get;set;} }
public class LegacyWeek { public Guid MemberId{get;set;} public DateOnly Week{get;set;} }
public class LegacyWeekDay { public Guid MemberId{get;set;} public DateOnly Week{get;set;} public int Day{get;set;} }
public class LegacyMonth { public Guid Id{get;set;}=Guid.NewGuid(); public string Month{get;set;}=""; public string Faculty{get;set;}=""; public bool Locked{get;set;} public DateTime? ApprovedAt{get;set;} public string ApprovedBy{get;set;}=""; }
public class LegacySnapshot { public Guid Id{get;set;}=Guid.NewGuid(); public Guid MonthId{get;set;} public Guid MemberId{get;set;} public LegacySnapshotMember Member{get;set;}=new(); public string Unit{get;set;}=""; }
public class LegacySnapshotMember
{
    public Guid Id{get;set;} public string FirstName{get;set;}="";public string LastName{get;set;}="";public string TcNo{get;set;}="";public string StudentNo{get;set;}="";
    public string Faculty{get;set;}="";public string Department{get;set;}="";public string Email{get;set;}="";public string Phone{get;set;}="";public DateTime CreatedAt{get;set;}public bool IsActive{get;set;}public string? ClosureReason{get;set;}
}
public class LegacyCell { public Guid SnapshotId{get;set;} public DateOnly Date{get;set;} public string Status{get;set;}=""; }
public class LegacyState { public int Id{get;set;}=1; public int Version{get;set;}=2; public string? SourceFingerprint{get;set;} public DateTime? ImportedAt{get;set;} }
public class StudentAccountLink { public Guid AccountId{get;set;} public Guid ProgramStudentId{get;set;} public Guid MemberId{get;set;} }
public class AccountKey { public Guid Id{get;set;} }
public class ProgramStudentKey { public Guid Id{get;set;} }

