using IskurOtomasyonu.Models;
using IskurOtomasyonu.Security;
using IskurOtomasyonu.Services;
using Xunit;

namespace IskurOtomasyonu.Tests;

public sealed class LeavePolicyTests
{
    private readonly LeavePolicy policy = new();

    [Fact]
    public void OnlyApprovedUsageReducesBalance()
    {
        Assert.Equal(10, policy.Remaining(10, [])); // Bekleyen ve reddedilen talepler hareket yaratmaz.
        Assert.Equal(9, policy.Remaining(10, [-1]));
        Assert.Equal(8, policy.Remaining(10, [-1, -1]));
    }

    [Fact]
    public void PendingRequestsReserveAvailabilityWithoutDebitingLedger()
    {
        Assert.True(policy.CanRequest(10, 9));
        Assert.False(policy.CanRequest(10, 10));
        Assert.False(policy.CanRequest(0, 0));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("kısa", false)]
    [InlineData("Ders dışı kişisel işim var.", true)]
    public void ReasonLengthIsValidated(string? reason, bool valid) =>
        Assert.Equal(valid, policy.ValidateReason(reason) is null);

    [Theory]
    [InlineData(LeaveStatus.Pending, "Karar bekliyor")]
    [InlineData(LeaveStatus.Approved, "Onaylandı")]
    [InlineData(LeaveStatus.Rejected, "Reddedildi")]
    public void StatusLabelsAreReadable(string status, string expected) =>
        Assert.Equal(expected, LeaveStatus.Label(status));

    [Fact]
    public void LeaveDecisionUsesFacultyManagementRoles()
    {
        Assert.False(MonthlyPlanStatus.IsReviewer(RoleNames.Student));
        Assert.False(MonthlyPlanStatus.IsReviewer(RoleNames.Advisor));
        Assert.False(MonthlyPlanStatus.IsReviewer(RoleNames.DepartmentHead));
        Assert.True(MonthlyPlanStatus.IsReviewer(RoleNames.FacultySecretary));
        Assert.True(MonthlyPlanStatus.IsReviewer(RoleNames.DeanOffice));
        Assert.True(MonthlyPlanStatus.IsReviewer(RoleNames.Coordinator));
    }
}
