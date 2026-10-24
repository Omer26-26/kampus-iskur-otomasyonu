using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Security;
using IskurOtomasyonu.Services;
using Xunit;

namespace IskurOtomasyonu.Tests;

public sealed class StudentTaskRulesTests
{
    [Fact]
    public void AdvisorCanAssignOnlyCurrentAssignedStudent()
    {
        var advisor = User(RoleNames.Advisor);
        var (student, participation) = Student();
        Assert.False(StudentTaskRules.CanAssign(advisor, student, participation));
        participation.AdvisorAssignments.Add(new AdvisorAssignment
        {
            AdvisorUserId = advisor.Id, ProgramParticipationId = participation.Id
        });
        Assert.True(StudentTaskRules.CanAssign(advisor, student, participation));
        participation.AdvisorAssignments.Single().EndDate = DateOnly.FromDateTime(DateTime.Today);
        Assert.False(StudentTaskRules.CanAssign(advisor, student, participation));
    }

    [Fact]
    public void DepartmentHeadCannotAssignOutsideOwnDepartment()
    {
        var head = User(RoleNames.DepartmentHead);
        head.DepartmentId = Guid.NewGuid();
        var (student, participation) = Student();
        Assert.False(StudentTaskRules.CanAssign(head, student, participation));
        head.DepartmentId = student.DepartmentId;
        Assert.True(StudentTaskRules.CanAssign(head, student, participation));
    }

    [Fact]
    public void FacultyRoleCanAssignButInactiveStudentCannotReceiveTask()
    {
        var actor = User(RoleNames.Coordinator);
        var (student, participation) = Student();
        Assert.True(StudentTaskRules.CanAssign(actor, student, participation));
        student.User.IsActive = false;
        Assert.False(StudentTaskRules.CanAssign(actor, student, participation));
    }

    [Fact]
    public void DueDateAndTextMustBeValidAndWithinParticipation()
    {
        var today = new DateOnly(2026, 10, 24);
        var (_, participation) = Student();
        participation.StartDate = today.AddDays(-10);
        participation.EndDate = today.AddDays(14);
        var input = new TaskCreateInput
        {
            Title = "Envanteri kontrol et", Description = "Çalışma birimindeki cihaz listesini güncelle.",
            DueDate = today.AddDays(7), Priority = "Normal"
        };
        Assert.Null(StudentTaskRules.Validate(input, participation, today));
        input.DueDate = today.AddDays(15);
        Assert.NotNull(StudentTaskRules.Validate(input, participation, today));
        input.DueDate = today.AddDays(7);
        input.Title = "Kısa";
        Assert.NotNull(StudentTaskRules.Validate(input, participation, today));
    }

    [Theory]
    [InlineData(StudentTaskStatus.Assigned, StudentTaskStatus.InProgress, true)]
    [InlineData(StudentTaskStatus.Assigned, StudentTaskStatus.Completed, true)]
    [InlineData(StudentTaskStatus.InProgress, StudentTaskStatus.Completed, true)]
    [InlineData(StudentTaskStatus.Completed, StudentTaskStatus.InProgress, false)]
    [InlineData(StudentTaskStatus.Cancelled, StudentTaskStatus.Completed, false)]
    public void StudentStatusTransitionsAreOneWay(string current, string next, bool expected) =>
        Assert.Equal(expected, StudentTaskStatus.CanStudentTransition(current, next));

    private static AppUser User(string role) => new()
    {
        Id = Guid.NewGuid(), Role = role, IsActive = true
    };

    private static (StudentProfile, ProgramParticipation) Student()
    {
        var student = new StudentProfile
        {
            Id = Guid.NewGuid(), DepartmentId = Guid.NewGuid(), User = User(RoleNames.Student)
        };
        var participation = new ProgramParticipation
        {
            Id = Guid.NewGuid(), StudentProfileId = student.Id, StudentProfile = student,
            StartDate = new DateOnly(2026, 9, 1), Status = "Active"
        };
        return (student, participation);
    }
}
