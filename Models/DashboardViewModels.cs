namespace IskurOtomasyonu.Models;

public sealed class StudentDashboardViewModel
{
    public WeeklyScheduleViewModel Schedule { get; init; } = null!;
    public StudentPaymentViewModel Payment { get; init; } = null!;
    public string StudentName { get; init; } = string.Empty;
    public string WorkUnit { get; init; } = string.Empty;
}

public sealed record StudentListItem(
    int StudentNumber,
    string FullName,
    string Department,
    string WorkUnit,
    int AttendanceRate,
    string Status,
    string StatusTone);
