namespace IskurOtomasyonu.Models;

public class AttendanceData
{
    public int Version { get; set; }
    public List<AttendanceProfile> Profiles { get; set; } = new();
    public List<TrainingDay> Trainings { get; set; } = new();
    public List<AttendanceEntry> Entries { get; set; } = new();
    public List<AttendanceCompletion> Completions { get; set; } = new();
    public List<AttendanceMonth> Months { get; set; } = new();
    public List<AttendanceChange> Changes { get; set; } = new();
    public List<AttendanceCorrection> Corrections { get; set; } = new();
    public List<WorkdayChangeRequest> WorkdayChanges { get; set; } = new();
}
public class AttendanceProfile
{
    public Guid MemberId { get; set; }
    public bool IsReserve { get; set; }
    public string? Grade { get; set; }
    public string? ScheduleFile { get; set; }
    public string? ScheduleName { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public List<int> Days { get; set; } = new();
    public Dictionary<string, List<int>> Weeks { get; set; } = new();
}
public class TrainingDay
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateOnly Date { get; set; }
    public string Title { get; set; } = "";
    public string? Faculty { get; set; }
}
public class AttendanceEntry
{
    public Guid MemberId { get; set; }
    public DateOnly Date { get; set; }
    public string Status { get; set; } = "";
    public DateTime? LeaveReceivedAt { get; set; }
    public string? LeaveReceivedBy { get; set; }
}
public class AttendanceCompletion
{
    public DateOnly Date { get; set; }
    public string Faculty { get; set; } = "";
    public DateTime At { get; set; }
    public string By { get; set; } = "";
}
public class AttendanceMonth
{
    public string Month { get; set; } = "";
    public string Faculty { get; set; } = "";
    public bool Locked { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string ApprovedBy { get; set; } = "";
    public List<AttendanceSnapshot> Rows { get; set; } = new();
}
public class AttendanceSnapshot
{
    public MemberViewModel Member { get; set; } = new();
    public string Unit { get; set; } = "";
    public Dictionary<string, string> Cells { get; set; } = new();
}
public class AttendanceChange
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string By { get; set; } = "";
    public string Faculty { get; set; } = "";
    public Guid? MemberId { get; set; }
    public DateOnly Date { get; set; }
    public string Action { get; set; } = "";
    public string Before { get; set; } = "";
    public string After { get; set; } = "";
    public string Reason { get; set; } = "";
}
public class AttendanceCorrection
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MemberId { get; set; }
    public DateOnly Date { get; set; }
    public string RequestedStatus { get; set; } = "";
    public string Reason { get; set; } = "";
    public string State { get; set; } = "BEKLIYOR";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string ReviewNote { get; set; } = "";
    public string ReviewedBy { get; set; } = "";
    public DateTime? ReviewedAt { get; set; }
}
public class AttendancePage
{
    public DateOnly Week { get; set; }
    public bool IsAdmin { get; set; }
    public Dictionary<Guid, string> Units { get; set; } = new();
    public List<MemberViewModel> Members { get; set; } = new();
    public AttendanceData Data { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}
public class TrainingPrintPage
{
    public TrainingDay Training { get; set; } = new();
    public List<MemberViewModel> Members { get; set; } = new();
    public Dictionary<Guid, string> Units { get; set; } = new();
}

public class WorkdayChangeRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MemberId { get; set; }
    public DateOnly Date { get; set; }
    public bool MorningClass { get; set; }
    public bool AfternoonClass { get; set; }
    public string Reason { get; set; } = "";
    public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string State { get; set; } = "BEKLIYOR";
    public DateTime? ResolvedAt { get; set; }
    public string NewDays { get; set; } = "";
}
