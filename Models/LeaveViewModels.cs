namespace IskurOtomasyonu.Models;

public static class LeaveStatus
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public static string Label(string status) => status switch
    {
        Pending => "Karar bekliyor", Approved => "Onaylandı", Rejected => "Reddedildi", _ => status
    };
}

public sealed record LeaveRequestRow(Guid Id, string StudentName, string StudentEmail, string TermCode,
    DateOnly Date, string Reason, string Status, DateTimeOffset RequestedAt,
    DateTimeOffset? DecidedAt, string? DecisionNote);

public sealed record LeaveMovementRow(DateTimeOffset At, string Kind, int Days, string? Note);

public sealed class StudentLeaveViewModel
{
    public string? TermCode { get; init; }
    public int EntitlementDays { get; init; }
    public int UsedDays { get; init; }
    public int RemainingDays { get; init; }
    public int PendingDays { get; init; }
    public int LowBalanceWarningDays { get; init; }
    public IReadOnlyList<DateOnly> EligibleDates { get; init; } = [];
    public IReadOnlyList<LeaveRequestRow> Requests { get; init; } = [];
    public IReadOnlyList<LeaveMovementRow> Movements { get; init; } = [];
    public bool HasParticipation => TermCode is not null;
}

public sealed class LeaveReviewViewModel
{
    public IReadOnlyList<LeaveRequestRow> Requests { get; init; } = [];
    public int PendingCount => Requests.Count(x => x.Status == LeaveStatus.Pending);
    public int ApprovedCount => Requests.Count(x => x.Status == LeaveStatus.Approved);
    public int RejectedCount => Requests.Count(x => x.Status == LeaveStatus.Rejected);
}
