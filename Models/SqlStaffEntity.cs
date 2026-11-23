using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models.Sql;

public class SqlStaffEntity
{
    public Guid Id { get; set; }
    [MaxLength(150)] public string Username { get; set; } = "";
    [MaxLength(200)] public string FullName { get; set; } = "";
    [MaxLength(100)] public string PasswordHash { get; set; } = "";
    [MaxLength(100)] public string PasswordSalt { get; set; } = "";
    [MaxLength(20)] public string Role { get; set; } = "RESPONSIBLE_STAFF";
    [MaxLength(30)] public string? PersonnelNumber { get; set; }
    [MaxLength(40)] public string Title { get; set; } = "";
    [MaxLength(200)] public string Faculty { get; set; } = "";
    [MaxLength(150)] public string Department { get; set; } = "";
    public bool IsActive { get; set; } = true;
}
