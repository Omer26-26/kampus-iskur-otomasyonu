namespace IskurOtomasyonu.Models;

public sealed class PaymentSettings
{
    public int RateYear { get; set; } = 2026;
    public decimal NetMonthlyMinimumWage { get; set; } = 28075.50m;
    public decimal ProgramDailyAllowance { get; set; } = 1375m;
    public Dictionary<string, string> AnnouncedPaymentDates { get; set; } = new();
}

public sealed class StudentPaymentViewModel
{
    public required DateOnly MonthStart { get; init; }
    public required IReadOnlyList<WorkShift> PlannedShifts { get; init; }
    public required decimal NetMonthlyMinimumWage { get; init; }
    public required decimal ProgramDailyAllowance { get; init; }
    public required int RateYear { get; init; }
    public DateOnly? AnnouncedPaymentDate { get; init; }

    public int PlannedDays => PlannedShifts.Select(shift => shift.Date).Distinct().Count();
    public decimal PlannedHours => PlannedShifts.Sum(shift => shift.Minutes) / 60m;
    public decimal NetHourlyMinimumWage => Math.Round(NetMonthlyMinimumWage / 225m, 2, MidpointRounding.AwayFromZero);
    public decimal EstimatedProgramAllowance => PlannedDays * ProgramDailyAllowance;
    public decimal MinimumWageEquivalent => Math.Round(PlannedHours * NetMonthlyMinimumWage / 225m, 2, MidpointRounding.AwayFromZero);
    public decimal ComparisonPercent => EstimatedProgramAllowance == 0 ? 0 :
        Math.Min(100, Math.Round(MinimumWageEquivalent * 100 / EstimatedProgramAllowance, 0));
}
