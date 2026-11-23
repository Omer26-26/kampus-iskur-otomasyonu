using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

// Signed balance movement: use is negative, refund is positive.
public class ProgramLeaveMovement
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ParticipationId { get; set; }
    public Participation Participation { get; set; } = null!;
    public Guid? LeaveId { get; set; }
    public ProgramLeave? Leave { get; set; }
    public decimal Delta { get; set; }
    [MaxLength(30)] public string Kind { get; set; } = "Use";
    [MaxLength(500)] public string Reason { get; set; } = "";
    public Guid ActorId { get; set; }
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
}
