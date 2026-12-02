namespace IskurOtomasyonu.Models;

public sealed record StudentQuickDetail(
    Guid ParticipationId,
    Guid StudentId,
    string Name,
    string StudentNo,
    string Faculty,
    string Department,
    string Unit,
    DateOnly Start,
    DateOnly? End,
    bool Active,
    string? LatestPlanState,
    int OpenTasks);

public sealed record StudentProfileQuickDetail(
    Guid StudentId,
    string Name,
    string StudentNo,
    string Faculty,
    string Department,
    bool Active);
