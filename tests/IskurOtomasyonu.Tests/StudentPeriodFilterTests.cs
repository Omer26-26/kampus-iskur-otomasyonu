using IskurOtomasyonu.Data;
using IskurOtomasyonu.Services;
using Xunit;

namespace IskurOtomasyonu.Tests;

public sealed class StudentPeriodFilterTests
{
    [Fact]
    public void SelectedMonthContainsOnlyStudentsWithAPlannedDay()
    {
        var october = StudentWithPlan(2026, 10, hasDay: true);
        var september = StudentWithPlan(2026, 9, hasDay: true);
        var emptyDraft = StudentWithPlan(2026, 10, hasDay: false);

        var result = StudentPeriodFilter.WithPlannedDays(
            new[] { october, september, emptyDraft }.AsQueryable(), 2026, 10).ToArray();

        Assert.Single(result);
        Assert.Same(october, result[0]);
    }

    [Fact]
    public void SameMonthInAnotherYearDoesNotMatch()
    {
        var previousYear = StudentWithPlan(2025, 10, hasDay: true);

        var result = StudentPeriodFilter.WithPlannedDays(
            new[] { previousYear }.AsQueryable(), 2026, 10).ToArray();

        Assert.Empty(result);
    }

    [Fact]
    public void HistoricalMonthUsesItsOwnParticipation()
    {
        var student = StudentWithPlan(2025, 10, hasDay: true);
        var historical = student.Participations.Single();
        historical.StartDate = new DateOnly(2025, 9, 1);
        student.Participations.Add(new ProgramParticipation
        {
            StartDate = new DateOnly(2026, 9, 1)
        });

        Assert.Same(historical, StudentPeriodFilter.SelectParticipation(student, 2025, 10, true));
        Assert.NotSame(historical, StudentPeriodFilter.SelectParticipation(student, 2025, 10, false));
    }

    private static StudentProfile StudentWithPlan(int year, int month, bool hasDay)
    {
        var plan = new MonthlyWorkPlan { Year = year, Month = month };
        if (hasDay) plan.Days.Add(new PlannedWorkDay { Date = new DateOnly(year, month, 1) });
        var participation = new ProgramParticipation();
        participation.MonthlyPlans.Add(plan);
        var student = new StudentProfile();
        student.Participations.Add(participation);
        return student;
    }
}
