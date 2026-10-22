using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace IskurOtomasyonu.Models.Sql
{
    // ============================================================
    // MSSQL / Entity Framework Core Varlık Modelleri
    // Supabase Postgrest ozelliklerinden bagimsiz, saf POCO siniflari
    // ============================================================

    [Table("Applications")]
    public class SqlApplicationEntity
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        [Required, MaxLength(11)]
        public string TcNo { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string LastName { get; set; } = string.Empty;

        [Required, MaxLength(20)]
        public string Phone { get; set; } = string.Empty;

        [Required, MaxLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required, MaxLength(30)]
        public string StudentNo { get; set; } = string.Empty;

        [Required, MaxLength(150)]
        public string Faculty { get; set; } = string.Empty;

        [Required, MaxLength(150)]
        public string Department { get; set; } = string.Empty;

        [Required, MaxLength(34)]
        public string Iban { get; set; } = string.Empty;

        [Required, MaxLength(50)]
        public string ApplicationType { get; set; } = string.Empty;

        [Required, MaxLength(30)]
        public string Status { get; set; } = "BEKLEMEDE";

        [Required, MaxLength(30)]
        public string TrackingCode { get; set; } = string.Empty;

        public string? AdminNotes { get; set; }

        public Guid? AssignedUnitId { get; set; }

        [MaxLength(300)]
        public string? AssignedUnitName { get; set; }

        public DateTime? AssignmentDate { get; set; }
        public string? AssignmentNotes { get; set; }
        public DateTime? WorkStartDate { get; set; }

        // Navigation property
        public ICollection<SqlApplicationDocumentEntity> Documents { get; set; } = new List<SqlApplicationDocumentEntity>();
    }

    [Table("ApplicationDocuments")]
    public class SqlApplicationDocumentEntity
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        public Guid ApplicationId { get; set; }

        [Required, MaxLength(100)]
        public string DocumentCategory { get; set; } = string.Empty;

        [Required, MaxLength(255)]
        public string DocumentName { get; set; } = string.Empty;

        [Required, MaxLength(255)]
        public string FileName { get; set; } = string.Empty;

        [Required]
        public string FilePath { get; set; } = string.Empty;

        public long FileSize { get; set; }

        [MaxLength(100)]
        public string? ContentType { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation property
        [ForeignKey("ApplicationId")]
        public SqlApplicationEntity? Application { get; set; }
    }

    [Table("Units")]
    public class SqlUnitEntity
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required, MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        [Required, MaxLength(50)]
        public string Code { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string Category { get; set; } = string.Empty;

        [MaxLength(200)]
        public string FacultyScope { get; set; } = "GENEL";

        public int TotalQuota { get; set; } = 10;
        public int AssignedCount { get; set; } = 0;

        [Required, MaxLength(150)]
        public string SupervisorName { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string SupervisorTitle { get; set; } = string.Empty;

        [Required, MaxLength(150)]
        public string SupervisorEmail { get; set; } = string.Empty;

        [Required, MaxLength(30)]
        public string SupervisorPhone { get; set; } = string.Empty;

        [Required, MaxLength(300)]
        public string WorkLocation { get; set; } = string.Empty;

        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    [Table("Students")]
    public class SqlStudentEntity
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required, MaxLength(150)]
        public string StudentEmail { get; set; } = string.Empty;

        [Required, MaxLength(255)]
        public string Password { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string LastName { get; set; } = string.Empty;

        [Required, MaxLength(11)]
        public string TcNo { get; set; } = string.Empty;

        [Required, MaxLength(30)]
        public string StudentNo { get; set; } = string.Empty;

        [Required, MaxLength(150)]
        public string Faculty { get; set; } = string.Empty;

        [Required, MaxLength(150)]
        public string Department { get; set; } = string.Empty;

        [MaxLength(50)]
        public string Grade { get; set; } = "1. Sinif";

        [Required, MaxLength(30)]
        public string Phone { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastLogin { get; set; }
    }
}
