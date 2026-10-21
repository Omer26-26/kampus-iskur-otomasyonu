using IskurOtomasyonu.Models;
using Microsoft.Extensions.Options;

namespace IskurOtomasyonu.Services;

// Plan verilerinden yalnızca tahmin üretir; puantaj, onay ve banka ödemesi entegrasyonu değildir.
public sealed class PaymentEstimateService(DemoScheduleService scheduleService, IOptions<PaymentSettings> options)
{
    public StudentPaymentViewModel GetCurrentMonth(string studentEmail, DateOnly today)
    {
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        // Yalnızca mevcut planları say; ödeme ekranını açmak gelecekteki haftalara otomatik vardiya eklemesin.
        scheduleService.GetWeek(studentEmail, today);
        var shifts = scheduleService.GetPlannedShifts(studentEmail, monthStart, monthEnd);

        var settings = options.Value;
        DateOnly? paymentDate = null;
        if (settings.AnnouncedPaymentDates.TryGetValue(monthStart.ToString("yyyy-MM"), out var announced) &&
            DateOnly.TryParseExact(announced, "yyyy-MM-dd", out var parsed))
        {
            paymentDate = parsed;
        }

        return new StudentPaymentViewModel
        {
            MonthStart = monthStart,
            PlannedShifts = shifts,
            NetMonthlyMinimumWage = settings.NetMonthlyMinimumWage,
            ProgramDailyAllowance = settings.ProgramDailyAllowance,
            RateYear = settings.RateYear,
            AnnouncedPaymentDate = paymentDate
        };
    }
}
