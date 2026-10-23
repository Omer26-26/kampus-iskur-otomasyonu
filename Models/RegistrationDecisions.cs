using System.ComponentModel.DataAnnotations;
namespace IskurOtomasyonu.Models;
public class DocumentReview
{
    [Key] public Guid DocumentId { get; set; }
    public Guid ApplicationId { get; set; }
    [MaxLength(20)] public string State { get; set; } = "Reddedildi";
    [MaxLength(2000)] public string Reason { get; set; } = "";
    public Guid ActorId { get; set; }
    public DateTime At { get; set; }
}
public class EnrollmentOverride
{
    [Key] public Guid MemberId { get; set; }
    public Guid ParticipationId { get; set; }
    public DateOnly Start { get; set; }
    [MaxLength(2000)] public string Reason { get; set; } = "";
    public Guid ActorId { get; set; }
    public DateTime At { get; set; }
}
