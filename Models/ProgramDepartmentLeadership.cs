using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

public sealed class ProgramDepartmentLeadership
{
    public Guid DepartmentId { get; init; }
    public ProgramDepartment Department { get; set; } = null!;
    public Guid StaffId { get; init; }
    [MaxLength(20)] public string Role { get; set; } = "";
}
