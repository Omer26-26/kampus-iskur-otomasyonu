namespace IskurOtomasyonu.Models;

public sealed class ProgramStaffMonitorPage
{
    public string Role { get; init; } = "";
    public string Period { get; init; } = "";
    public DateOnly Date { get; init; }
    public bool PeriodEndingSoon { get; init; }
    public Guid? UnitId { get; init; }
    public Guid? StaffId { get; init; }
    public string? Department { get; init; }
    public string Status { get; init; } = "all";
    public string ParticipationStatus { get; init; } = "all";
    public IReadOnlyList<ProgramStaffMonitorUnit> Units { get; init; } = [];
    public IReadOnlyList<ProgramStaffMonitorPerson> Staff { get; init; } = [];
    public IReadOnlyList<string> Departments { get; init; } = [];
    public IReadOnlyList<ProgramStaffMonitorRow> Rows { get; init; } = [];
    public int Total { get; init; }
    public int PilotTests { get; init; }
    public int Unassigned { get; init; }
    public int Conflicts { get; init; }
    public int EndingSoon { get; init; }
}

public sealed record ProgramStaffMonitorUnit(Guid Id, string Name);
public sealed record ProgramStaffMonitorPerson(Guid Id, string Name);
public sealed record ProgramStaffMonitorHistory(string Source, string StaffName,
    DateOnly From, DateOnly? Until, string AssignedBy, DateTime AssignedAt);
public sealed class ProgramStaffMonitorRow
{
    public Guid ParticipationId { get; init; }
    public string StudentName { get; init; } = "";
    public string StudentNo { get; init; } = "";
    public string Department { get; init; } = "";
    public bool ParticipationActive { get; init; }
    public Guid? UnitId { get; init; }
    public string UnitName { get; init; } = "Atanmamış";
    public Guid? EffectiveStaffId { get; init; }
    public string EffectiveStaffName { get; init; } = "Atanmamış";
    public string PersonalStaffName { get; init; } = "Yok";
    public string UnitStaffName { get; init; } = "Yok";
    public string Source { get; init; } = "Atama yok";
    public DateOnly? From { get; init; }
    public DateOnly? Until { get; init; }
    public string State { get; init; } = "unassigned";
    public IReadOnlyList<Guid> CandidateStaffIds { get; init; } = [];
    public IReadOnlyList<ProgramStaffMonitorHistory> History { get; init; } = [];
}
