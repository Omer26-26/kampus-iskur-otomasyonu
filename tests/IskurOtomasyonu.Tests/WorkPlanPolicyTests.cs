using IskurOtomasyonu.Services;
using Xunit;

namespace IskurOtomasyonu.Tests;

public sealed class WorkPlanPolicyTests
{
    private static readonly DateOnly Today = new(2026, 10, 22);
    private readonly WorkPlanPolicy policy = new();

    [Theory]
    [InlineData("Full", "09:00", "16:30")]
    [InlineData("Half", "09:00", "12:45")]
    public void ExactFullAndHalfDayAreAccepted(string part, string start, string end) =>
        Assert.Null(policy.ValidateShift(new DateOnly(2026, 10, 23), TimeOnly.Parse(start), TimeOnly.Parse(end), part, Today));

    [Fact]
    public void WrongHalfDayLengthIsRejected() =>
        Assert.NotNull(policy.ValidateShift(new DateOnly(2026, 10, 23), new(9, 0), new(16, 30), "Half", Today));

    [Theory]
    [InlineData(2026, 10, 24)] // Cumartesi
    [InlineData(2026, 9, 18)]  // Geçmiş ay
    [InlineData(2026, 12, 18)] // İki ay ileri
    public void ClosedDatesAreRejected(int year, int month, int day) =>
        Assert.NotNull(policy.ValidateShift(new DateOnly(year, month, day), new(9, 0), new(16, 30), "Full", Today));

    [Fact]
    public void ConfiguredBlockedDateIsRejected() =>
        Assert.NotNull((policy with { BlockedDates = "2026-10-23" })
            .ValidateShift(new DateOnly(2026, 10, 23), new(9, 0), new(16, 30), "Full", Today));

    [Fact]
    public void DateAvailabilityCanBeCheckedBeforeShowingWorkForm()
    {
        Assert.Null(policy.ValidateDate(new DateOnly(2026, 10, 23), Today));
        Assert.NotNull(policy.ValidateDate(new DateOnly(2026, 10, 24), Today));
    }

    [Fact]
    public void FourthDayIsRejectedEvenWhenHoursRemain() =>
        Assert.NotNull(policy.ValidateWeek(new (DateOnly, int)[]
        {
            (new(2026, 10, 26), 225), (new(2026, 10, 27), 225),
            (new(2026, 10, 28), 225), (new(2026, 10, 29), 225)
        }));

    [Fact]
    public void ActiveWeekNeedsMinimumButBlankWeeksAreNotRequired()
    {
        Assert.Null(policy.ValidateActiveWeeks([]));
        Assert.NotNull(policy.ValidateActiveWeeks([(new DateOnly(2026, 10, 23), 225)]));
        Assert.Null(policy.ValidateActiveWeeks([(new DateOnly(2026, 10, 23), 450)]));
        Assert.Null(policy.ValidateActiveWeeks([
            (new DateOnly(2026, 10, 26), 225), (new DateOnly(2026, 10, 27), 225)]));
    }
}
