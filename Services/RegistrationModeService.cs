using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;
namespace IskurOtomasyonu.Services;

public class RegistrationModeService(ProgramDbContext db, TimeProvider clock)
{
    private RegistrationPeriod? current;
    public static string PeriodFor(DateTimeOffset instant)
    {
        var date = instant.ToOffset(TimeSpan.FromHours(3));
        var year = date.Month >= 9 ? date.Year : date.Year - 1;
        return $"{year}-{year + 1}";
    }
    public async Task<RegistrationPeriod> CurrentAsync()
    {
        if (current != null) return current;
        var period = PeriodFor(clock.GetUtcNow());
        return current = await db.RegistrationPeriods.AsNoTracking().SingleOrDefaultAsync(p => p.Period == period)
            ?? new RegistrationPeriod { Period = period, Manual = period == "2026-2027" };
    }
}
