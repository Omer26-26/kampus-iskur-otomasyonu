namespace IskurOtomasyonu.Models;

// Public page figures are provisional display settings until the program rules are confirmed.
public sealed class ProgramPublicInfoOptions
{
    public decimal DailySupportAmount { get; set; }
    public decimal MaximumWeeklyHours { get; set; }
    public int MaximumWeeklyDays { get; set; }
    public int MaximumDurationDays { get; set; }
    public bool IsProvisional { get; set; }
}
