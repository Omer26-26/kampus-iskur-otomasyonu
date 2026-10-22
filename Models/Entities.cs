using System.ComponentModel.DataAnnotations.Schema;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;
using ColumnAttribute = Supabase.Postgrest.Attributes.ColumnAttribute;
using TableAttribute = Supabase.Postgrest.Attributes.TableAttribute;

namespace IskurOtomasyonu.Models
{
    [Table("applications")]
    public class ApplicationEntity : BaseModel
    {
        [PrimaryKey("id", false)]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Column("created_at")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [Column("updated_at")]
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        [Column("tc_no")]
        public string TcNo { get; set; } = string.Empty;

        [Column("first_name")]
        public string FirstName { get; set; } = string.Empty;

        [Column("last_name")]
        public string LastName { get; set; } = string.Empty;

        [Column("phone")]
        public string Phone { get; set; } = string.Empty;

        [Column("email")]
        public string Email { get; set; } = string.Empty;

        [Column("student_no")]
        public string StudentNo { get; set; } = string.Empty;

        [Column("faculty")]
        public string Faculty { get; set; } = string.Empty;

        [Column("department")]
        public string Department { get; set; } = string.Empty;

        [Column("iban")]
        public string Iban { get; set; } = string.Empty;

        [Column("application_type")]
        public string ApplicationType { get; set; } = string.Empty; // "YURTTA_KALAN" veya "YURTTA_KALMAYAN"

        [Column("status")]
        public string Status { get; set; } = "BEKLEMEDE"; // "BEKLEMEDE", "ONAYLANDI", "REDDEDILDI", "EKSIK_BELGE"

        [Column("tracking_code")]
        public string TrackingCode { get; set; } = string.Empty;

        [Column("admin_notes")]
        public string? AdminNotes { get; set; }

        [Column("assigned_unit_id")]
        public Guid? AssignedUnitId { get; set; }

        [Column("assigned_unit_name")]
        public string? AssignedUnitName { get; set; }

        [Column("assignment_date")]
        public DateTime? AssignmentDate { get; set; }

        [Column("assignment_notes")]
        public string? AssignmentNotes { get; set; }

        [Column("work_start_date")]
        public DateTime? WorkStartDate { get; set; }
    }

    [Table("units")]
    public class UnitEntity : BaseModel
    {
        [PrimaryKey("id", false)]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Column("name")]
        public string Name { get; set; } = string.Empty;

        [Column("code")]
        public string Code { get; set; } = string.Empty;

        [Column("category")]
        public string Category { get; set; } = string.Empty; // "Daire Başkanlığı", "Fakülte Sekreterliği", "Kütüphane", "Laboratuvar / Araştırma Merkezi", "Rektörlük Birimi"

        [Column("faculty_scope")]
        public string FacultyScope { get; set; } = "GENEL"; // "GENEL" veya ilgili fakülte

        [Column("total_quota")]
        public int TotalQuota { get; set; } = 10;

        [Column("assigned_count")]
        public int AssignedCount { get; set; } = 0;

        [Column("supervisor_name")]
        public string SupervisorName { get; set; } = string.Empty;

        [Column("supervisor_title")]
        public string SupervisorTitle { get; set; } = string.Empty;

        [Column("supervisor_email")]
        public string SupervisorEmail { get; set; } = string.Empty;

        [Column("supervisor_phone")]
        public string SupervisorPhone { get; set; } = string.Empty;

        [Column("work_location")]
        public string WorkLocation { get; set; } = string.Empty;

        [Column("description")]
        public string? Description { get; set; }

        [Column("is_active")]
        public bool IsActive { get; set; } = true;

        [Column("created_at")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    [Table("application_documents")]
    public class ApplicationDocumentEntity : BaseModel
    {
        [PrimaryKey("id", false)]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Column("application_id")]
        public Guid ApplicationId { get; set; }

        [Column("document_category")]
        public string DocumentCategory { get; set; } = string.Empty;

        [Column("document_name")]
        public string DocumentName { get; set; } = string.Empty;

        [Column("file_name")]
        public string FileName { get; set; } = string.Empty;

        [Column("file_path")]
        public string FilePath { get; set; } = string.Empty;

        [Column("file_size")]
        public long FileSize { get; set; }

        [Column("content_type")]
        public string? ContentType { get; set; }

        [Column("created_at")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    [Table("students")]
    public class StudentEntity : BaseModel
    {
        [PrimaryKey("id", false)]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Column("student_email")]
        public string StudentEmail { get; set; } = string.Empty;

        [Column("password")]
        public string Password { get; set; } = string.Empty;

        [Column("first_name")]
        public string FirstName { get; set; } = string.Empty;

        [Column("last_name")]
        public string LastName { get; set; } = string.Empty;

        [Column("tc_no")]
        public string TcNo { get; set; } = string.Empty;

        [Column("student_no")]
        public string StudentNo { get; set; } = string.Empty;

        [Column("faculty")]
        public string Faculty { get; set; } = string.Empty;

        [Column("department")]
        public string Department { get; set; } = string.Empty;

        [Column("grade")]
        public string Grade { get; set; } = "1. Sınıf"; // Hazırlık, 1. Sınıf, 2. Sınıf, 3. Sınıf, 4. Sınıf, Yüksek Lisans

        [Column("phone")]
        public string Phone { get; set; } = string.Empty;

        [Column("created_at")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [Column("last_login")]
        public DateTime? LastLogin { get; set; }
    }
}
