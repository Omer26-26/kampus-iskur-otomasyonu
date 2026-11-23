using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

public sealed class ProgramIbanChange
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StudentId { get; set; }
    public ProgramStudent Student { get; set; } = null!;
    [MaxLength(26)] public string PreviousIban { get; set; } = "";
    [MaxLength(26)] public string CurrentIban { get; set; } = "";
    [MaxLength(200)] public string OwnerName { get; set; } = "";
    [MaxLength(20)] public string Status { get; set; } = "Unverified";
    [MaxLength(300)] public string Source { get; set; } = "";
    [MaxLength(500)] public string Reason { get; set; } = "";
    public Guid ActorId { get; set; }
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
}
