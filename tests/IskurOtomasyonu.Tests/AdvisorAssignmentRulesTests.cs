using IskurOtomasyonu.Data;
using IskurOtomasyonu.Security;
using IskurOtomasyonu.Services;
using Xunit;

namespace IskurOtomasyonu.Tests;

public sealed class AdvisorAssignmentRulesTests
{
    private static readonly Guid DepartmentId = Guid.NewGuid();

    [Fact]
    public void DepartmentHeadCanAssignActiveAdvisorWithinDepartment()
    {
        Assert.Null(AdvisorAssignmentRules.Validate(Head(), Student(), Participation(), Advisor()));
    }

    [Fact]
    public void OtherDepartmentCannotAssignAdvisor()
    {
        var actor = Head();
        actor.DepartmentId = Guid.NewGuid();

        Assert.NotNull(AdvisorAssignmentRules.Validate(actor, Student(), Participation(), Advisor()));
    }

    [Fact]
    public void InactiveOrOtherDepartmentAdvisorIsRejected()
    {
        var inactiveAdvisor = Advisor();
        inactiveAdvisor.IsActive = false;
        var otherAdvisor = Advisor();
        otherAdvisor.DepartmentId = Guid.NewGuid();

        Assert.NotNull(AdvisorAssignmentRules.Validate(Head(), Student(), Participation(), inactiveAdvisor));
        Assert.NotNull(AdvisorAssignmentRules.Validate(Head(), Student(), Participation(), otherAdvisor));
    }

    [Fact]
    public void InactiveParticipationIsRejected()
    {
        var participation = Participation();
        participation.Status = "Completed";

        Assert.NotNull(AdvisorAssignmentRules.Validate(Head(), Student(), participation, Advisor()));
    }

    [Fact]
    public void EndedParticipationIsRejected()
    {
        var participation = Participation();
        participation.EndDate = DateOnly.FromDateTime(DateTime.Today.AddDays(-1));

        Assert.NotNull(AdvisorAssignmentRules.Validate(Head(), Student(), participation, Advisor()));
    }

    private static AppUser Head() => new()
    {
        Role = RoleNames.DepartmentHead, DepartmentId = DepartmentId, IsActive = true
    };

    private static AppUser Advisor() => new()
    {
        Role = RoleNames.Advisor, DepartmentId = DepartmentId, IsActive = true
    };

    private static StudentProfile Student() => new() { DepartmentId = DepartmentId };
    private static ProgramParticipation Participation() => new()
    {
        Status = "Active", StartDate = DateOnly.FromDateTime(DateTime.Today.AddDays(-1))
    };
}
