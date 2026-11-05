using System.ComponentModel.DataAnnotations;
namespace IskurOtomasyonu.Models;

public class RegistrationPeriod
{
    [Key, MaxLength(9)] public string Period { get; set; } = "";
    public bool Manual { get; set; }
}

public class ManualRegistrationReview
{
    public Guid MemberId { get; set; }
    [MaxLength(9)] public string Period { get; set; } = "";
    public Guid ActorId { get; set; }
    public DateTime At { get; set; }
}
