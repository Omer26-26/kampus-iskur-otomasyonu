using IskurOtomasyonu.Security;
using IskurOtomasyonu.Services;
using Xunit;

namespace IskurOtomasyonu.Tests;

public sealed class MonthlyPlanStatusTests
{
    [Theory]
    [InlineData(MonthlyPlanStatus.Draft, true)]
    [InlineData(MonthlyPlanStatus.NeedsRevision, true)]
    [InlineData(MonthlyPlanStatus.Submitted, false)]
    [InlineData(MonthlyPlanStatus.Approved, false)]
    public void EditingIsRestrictedByStatus(string status, bool allowed) =>
        Assert.Equal(allowed, MonthlyPlanStatus.CanEdit(status));

    [Fact]
    public void EmptyDraftCannotBeSubmitted() =>
        Assert.False(MonthlyPlanStatus.CanSubmit(MonthlyPlanStatus.Draft, 0));

    [Theory]
    [InlineData(MonthlyPlanStatus.Draft, false)]
    [InlineData(MonthlyPlanStatus.Submitted, true)]
    [InlineData(MonthlyPlanStatus.Approved, false)]
    [InlineData(MonthlyPlanStatus.NeedsRevision, false)]
    public void OnlySubmittedPlansCanBeReviewed(string status, bool allowed) =>
        Assert.Equal(allowed, MonthlyPlanStatus.CanReview(status));

    [Fact]
    public void StudentAdvisorAndDepartmentHeadCannotDecide() 
    {
        Assert.False(MonthlyPlanStatus.IsReviewer(RoleNames.Student));
        Assert.False(MonthlyPlanStatus.IsReviewer(RoleNames.Advisor));
        Assert.False(MonthlyPlanStatus.IsReviewer(RoleNames.DepartmentHead));
        Assert.True(MonthlyPlanStatus.IsReviewer(RoleNames.FacultySecretary));
    }
}
