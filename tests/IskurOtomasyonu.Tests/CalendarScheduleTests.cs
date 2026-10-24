using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Xunit;

namespace IskurOtomasyonu.Tests;

public sealed class CalendarScheduleTests
{
    [Fact]
    public void TwoCoursesSuggestAConflictFreeHalfDay()
    {
        var monday = new DateOnly(2026, 10, 26);
        var calendar = Calendar(monday,
        [
            new("Veri Yapıları", "D-204", new(9, 0), new(11, 0), "course"),
            new("Yazılım Mühendisliği", "B-112", new(13, 0), new(15, 0), "course")
        ]);

        var suggestion = calendar.SuggestedShift();
        Assert.NotNull(suggestion);
        Assert.Equal("Half", suggestion.Value.DayPart);
        Assert.Equal(new TimeOnly(15, 0), suggestion.Value.Start);
        Assert.Equal(new TimeOnly(18, 45), suggestion.Value.End);
    }

    [Fact]
    public void EmptyDaySuggestsFullDayStartingAtNine()
    {
        var calendar = Calendar(new DateOnly(2026, 10, 27), []);
        var suggestion = calendar.SuggestedShift();
        Assert.NotNull(suggestion);
        Assert.Equal("Full", suggestion.Value.DayPart);
        Assert.Equal(new TimeOnly(9, 0), suggestion.Value.Start);
        Assert.Equal(new TimeOnly(16, 30), suggestion.Value.End);
    }

    private static CalendarScheduleViewModel Calendar(DateOnly date, IReadOnlyList<ScheduleEvent> events) => new()
    {
        SelectedDate = date,
        ViewMode = "week",
        RangeStart = date,
        RangeEnd = date,
        Days = [new ScheduleDay(date, "", events)],
        Shifts = [],
        Policy = new WorkPlanPolicy()
    };
}
