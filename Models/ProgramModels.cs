using System.ComponentModel.DataAnnotations;
namespace IskurOtomasyonu.Models;
public record StudentFilterOption(Guid Id,string Name,string StudentNo);

public class ProgramStudent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required, MaxLength(11)] public string TcNo { get; set; } = "";
    [Required, MaxLength(30), RegularExpression(AccountConventions.StudentNumberPattern, ErrorMessage=AccountConventions.StudentNumberMessage)] public string StudentNo { get; set; } = "";
    [Required, MaxLength(200)] public string Name { get; set; } = "";
    [Required, MaxLength(200)] public string Faculty { get; set; } = "";
    [Required, MaxLength(150)] public string Department { get; set; } = "";
    public Guid? DepartmentId { get; set; }
    public ProgramDepartment? AcademicDepartment { get; set; }
    [Required, EmailAddress, MaxLength(150)] public string Email { get; set; } = "";
    [Required, Phone, MaxLength(30)] public string Phone { get; set; } = "";
    [Required, RegularExpression(@"^TR[0-9]{8}[A-Z0-9]{16}$")] public string Iban { get; set; } = "";
    [MaxLength(200)] public string IbanOwnerName { get; set; } = "";
    [MaxLength(20)] public string IbanVerificationStatus { get; set; } = "Unverified";
    [MaxLength(300)] public string IbanVerificationSource { get; set; } = "";
    public DateTimeOffset? IbanVerifiedAt { get; set; }
    public Guid? IbanVerifiedBy { get; set; }
    public int RegistrationYear { get; set; }
    public bool Active { get; set; } = true;
}
public class WeeklyClassDay
{
    public Guid StudentId { get; set; }
    public ProgramStudent Student { get; set; } = null!;
    public int Weekday { get; set; } // 1 = Pazartesi, 5 = Cuma
    public bool MorningClass { get; set; }
    public bool AfternoonClass { get; set; }
}
public class Participation
{
    public bool IsReserve { get; set; }
    public decimal? LeaveEntitlement { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StudentId { get; set; }
    public ProgramStudent Student { get; set; } = null!;
    public DateOnly Start { get; set; }
    public DateOnly? PlannedEnd { get; set; }
    public DateOnly? End { get; set; }
    [MaxLength(200)] public string Unit { get; set; } = "Atanmadı";
    public Guid? UnitId { get; set; }
    public ProgramWorkUnit? WorkUnit { get; set; }
    public Guid? AdvisorId { get; set; }
    public string Decision { get; set; } = "";
}
public class AdvisorAssignment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ParticipationId { get; set; }
    public Participation Participation { get; set; } = null!;
    public Guid AdvisorId { get; set; }
    public DateTime From { get; set; } = DateTime.UtcNow;
    public DateTime? Until { get; set; }
}
public class MonthlyPlan
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int Version { get; set; } = 1;
    public Guid ParticipationId { get; set; }
    public Participation Participation { get; set; } = null!;
    public int Year { get; set; }
    public int Month { get; set; }
    public string State { get; set; } = "Bekliyor";
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
    public Guid? ApprovedBy { get; set; }
    public string Explanation { get; set; } = "";
    public string ProfileSnapshot { get; set; } = "";
    public List<PlannedDay> Days { get; set; } = [];
    public List<PlanExcludedDay> Exclusions { get; set; } = [];
}
public class PlanExcludedDay
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlanId { get; set; }
    public MonthlyPlan Plan { get; set; } = null!;
    public DateOnly Date { get; set; }
    public string Reason { get; set; } = "Sınav günü beyanı";
}
public class AcademicEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ParticipationId { get; set; }
    public Participation Participation { get; set; } = null!;
    public DateOnly Date { get; set; }
    [Required, MaxLength(20)] public string Kind { get; set; } = "Class";
    [Required, MaxLength(150)] public string Title { get; set; } = "";
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    [Required, MaxLength(20)] public string Source { get; set; } = "Declared";
}
public class PlannedDay
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlanId { get; set; }
    public MonthlyPlan Plan { get; set; } = null!;
    public DateOnly Date { get; set; }
    public string Slot { get; set; } = "Tam";
    public decimal Hours { get; set; }
    public bool HasClass { get; set; }
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
}
public class ProgramLeave
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ParticipationId { get; set; }
    public Participation Participation { get; set; } = null!;
    public DateOnly Start { get; set; }
    public DateOnly End { get; set; }
    public string Type { get; set; } = "İzin";
    public string Reason { get; set; } = "";
    public string State { get; set; } = "Bekliyor";
    public decimal Days { get; set; }
    public DateTime AppliedAt { get; set; } = DateTime.UtcNow;
    public Guid? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string ReviewNote { get; set; } = "";
    public string? DocumentPath { get; set; }
    public string? DocumentName { get; set; }
}
public class QrWindow
{
    public Guid? GroupId { get; set; }
    public Guid? UnitId { get; set; }
    public ProgramWorkUnit? WorkUnit { get; set; }
    [MaxLength(10)] public string Operation { get; set; } = "Entry";
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CreatedBy { get; set; }
    public string Faculty { get; set; } = "";
    public DateTimeOffset Start { get; set; }
    public DateTimeOffset End { get; set; }
    public string Secret { get; set; } = "";
}
public class ProgramAttendance
{
    public DateTimeOffset? CheckoutAt { get; set; }
    public Guid? CheckoutWindowId { get; set; }
    public QrWindow? CheckoutWindow { get; set; }
    [MaxLength(20)] public string State { get; set; } = "Legacy";
    public Guid? CampusId { get; set; }
    public AttendanceCampus? Campus { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlannedDayId { get; set; }
    public PlannedDay PlannedDay { get; set; } = null!;
    public Guid? WindowId { get; set; }
    public QrWindow? Window { get; set; }
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
    public decimal Hours { get; set; }
    public string Reason { get; set; } = "QR ile doğrulandı";
    public Guid? CorrectedBy { get; set; }
}
public class ProgramTask
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ParticipationId { get; set; }
    public Participation Participation { get; set; } = null!;
    public Guid AssignedBy { get; set; }
    public string Description { get; set; } = "";
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
    public DateOnly Due { get; set; }
    public bool Completed { get; set; }
    public DateTime? CompletedAt { get; set; }
    public List<TaskEvaluation> Evaluations { get; set; } = [];
}
public class TaskEvaluation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskId { get; set; }
    public ProgramTask Task { get; set; } = null!;
    public Guid By { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string Note { get; set; } = "";
    public bool Completed { get; set; }
}
public class ProgramNotice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ParticipationId { get; set; }
    public Participation Participation { get; set; } = null!;
    public Guid By { get; set; }
    public DateOnly Date { get; set; }
    public string Message { get; set; } = "";
    public string State { get; set; } = "Bölümde";
    public DateTime At { get; set; } = DateTime.UtcNow;
}
public class ProgramAudit
{
    [MaxLength(200)] public string? Faculty { get; set; }
    [MaxLength(128)] public string RequestId { get; set; } = "";
    public long Id { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string Actor { get; set; } = "";
    public string Action { get; set; } = "";
    public string Record { get; set; } = "";
    public string Detail { get; set; } = "";
}
public class ProgramPolicy
{
    public int Id { get; set; } = 1;
    public decimal LeaveDays { get; set; } = 10;
    public decimal WarningDays { get; set; } = 2;
    public int AbsenceLimit { get; set; } = 3;
    public decimal DailyHours { get; set; } = 7.5m;
    public int EditFromDay { get; set; } = 1;
    public int EditUntilDay { get; set; } = 31;
    public int MaxPlanningMonthsAhead { get; set; } = 1;
}
public class ProgramHoliday
{
    public DateOnly Date { get; set; }
    public string Name { get; set; } = "";
}
public class ProgramDepartment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(200)] public string Faculty { get; set; } = "";
    [MaxLength(150)] public string Name { get; set; } = "";
    public bool Active { get; set; } = true;
}
public class ProgramWorkUnit
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int? Capacity { get; set; }
    [MaxLength(200)] public string Faculty { get; set; } = "";
    [MaxLength(200)] public string Name { get; set; } = "";
    [MaxLength(50)] public string Code { get; set; } = "";
    public Guid? ParentUnitId { get; set; }
    public ProgramWorkUnit? ParentUnit { get; set; }
    public Guid? AcademicDepartmentId { get; set; }
    [MaxLength(20)] public string LocationType { get; set; } = "Inside";
    [MaxLength(20)] public string AttendanceMethod { get; set; } = "QR";
    public bool OutsideFaculty { get; set; }
    [MaxLength(300)] public string LocationDescription { get; set; } = "";
    public bool Active { get; set; } = true;
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double RadiusMeters { get; set; } = 50;
}
public record StaffOption(Guid Id,string Name,string Role,string Department,string Faculty);
public record PlanSelection(DateOnly Date, string Slot, bool HasClass);
public record PlanEditorViewModel(ProgramDashboard Dashboard, Participation Participation);
public record AdjacentWorkDay(Guid ParticipationId, DateOnly Date);
public sealed record UnitPendingPlanDay(DateOnly Date, TimeOnly? StartTime, TimeOnly? EndTime, string Slot);
public sealed record UnitPendingPlan(Guid PlanId, Guid ParticipationId, string StudentName, string StudentNo,
    int Year, int Month, bool IsChangeRequest, List<UnitPendingPlanDay> Days)
{
    public string Explanation { get; init; } = "";
    public string? ChangeReason { get; init; }
    public List<UnitPendingPlanDay> ProposedDays { get; init; } = [];
    public bool ProposalReadable { get; init; } = true;
}
public class ProgramDashboard
{
    public string StaffTitle { get; set; } = "";
    public DateOnly QrToday { get; set; }
    public List<AttendanceCampus> Campuses { get; set; } = [];
    public List<FacultyCampus> FacultyCampuses { get; set; } = [];
    public List<ProgramAudit> AttendanceAudits { get; set; } = [];
    public List<ProgramWorkUnit> WorkUnits { get; set; } = [];
    public string SelectedView { get; set; } = "overview";
    public List<AdvisorAssignment> Assignments { get; set; } = [];
    public ProgramStudent? AccountProfile { get; set; }
    public List<ProgramStudent> AwaitingParticipation { get; set; } = [];
    public string Role { get; set; } = "";
    public List<Participation> Students { get; set; } = [];
    public List<MonthlyPlan> Plans { get; set; } = [];
    public List<UnitPendingPlan> UnitPendingPlans { get; set; } = [];
    public List<ProgramPlanReviewNote> PlanReviewNotes { get; set; } = [];
    public List<ProgramPlanChangeRequest> PlanChangeRequests { get; set; } = [];
    public List<AcademicEvent> AcademicEvents { get; set; } = [];
    public List<ProgramCourseDeclaration> CourseDeclarations { get; set; } = [];
    public List<WeeklyClassDay> WeeklyClasses { get; set; } = [];
    public List<AdjacentWorkDay> AdjacentWorkDays { get; set; } = [];
    public List<ProgramLeave> Leaves { get; set; } = [];
    public List<ProgramTask> Tasks { get; set; } = [];
    public List<ProgramNotice> Notices { get; set; } = [];
    public List<ProgramAttendance> Attendance { get; set; } = [];
    public List<ProgramTraining> Trainings { get; set; } = [];
    public List<ProgramHoliday> Holidays { get; set; } = [];
    public ProgramPolicy Policy { get; set; } = new();
    public int Year { get; set; }
    public int Month { get; set; }
}

public class QrSchedule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(200)] public string Scope { get; set; } = "ALL";
    [MaxLength(10)] public string DayKey { get; set; } = "default";
    public TimeOnly EntryTime { get; set; } = new(8,30);
    public TimeOnly ExitTime { get; set; } = new(16,30);
    public int WindowMinutes { get; set; } = 30;
}

public class AttendanceCampus
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(200)] public string Name { get; set; } = "";
    public bool IsMainCampus { get; set; }
    public bool Active { get; set; } = true;
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double RadiusMeters { get; set; } = 100;
    public string BoundaryJson { get; set; } = "";
    [MaxLength(1000)] public string Source { get; set; } = "";
    public int Revision { get; set; } = 1;
}

public class FacultyCampus
{
    public Guid PosterId { get; set; }
    [MaxLength(200)] public string Faculty { get; set; } = "";
    public Guid CampusId { get; set; }
    public AttendanceCampus Campus { get; set; } = null!;
}

public record AttendancePosterPage(string Faculty, string Svg, string Payload);

public static class ProgramWorkspace
{
    public static readonly IReadOnlyDictionary<string, (string Title, string Description)> Screens =
        new Dictionary<string, (string, string)>
        {
            ["overview"] = ("Genel bakış", "Döneminizi görün, bekleyen işlemlerinize tek yerden ulaşın."),
            ["profile"] = ("Profilim", "Öğrenci bilgilerinizi görüntüleyin ve ders bilgisi formuna ulaşın."),
            ["registration"] = ("Öğrenci kaydı", "Profil, belge ve katılım başlangıcını ayrı ayrı takip edin."),
            ["plan"] = ("Aylık çalışma planı", "Ders ve sınav beyanlarınıza göre çalışma günlerinizi seçin."),
            ["calendar"] = ("Takvimim", "Onaylı çalışma günlerinizi, ders ve sınav beyanlarınızı tek takvimde görün."),
            ["assignment"] = ("Önceki danışman atamaları", "Eski dönemlerdeki danışman atamalarını salt okunur olarak inceleyin."),
            ["unit-assignment"] = ("Birim ataması", "Öğrencileri çalışma birimlerine tarihli olarak atayın."),
            ["leave"] = ("İzin işlemleri", "İzin taleplerini, belgeleri ve değerlendirme durumlarını takip edin."),
            ["attendance"] = ("Devam takibi", "Onaylı çalışma planına bağlı devam kayıtlarını ve QR işlemlerini yönetin."),
            ["tasks"] = ("Görev ve işlem takibi", "Görevleri, değerlendirmeleri ve devamsızlık bildirimlerini izleyin."),
            ["reports"] = ("Dönem raporları", "Planlanan çalışma, gerçekleşen devam ve izin durumlarını birlikte inceleyin."),
            ["management"] = ("Program yönetimi", "Katalogları, kullanıcıları ve program parametrelerini yönetin.")
        };
    public static bool Allows(string role, string view) => Screens.ContainsKey(view) && (role switch
    {
        "SUPER" => view is not ("profile" or "plan"),
        "SECRETARY" => view is not ("profile" or "plan" or "assignment" or "unit-assignment" or "calendar"),
        "UNIT_RESPONSIBLE" or "RESPONSIBLE_STAFF" => view is "leave" or "overview" or "calendar" or "attendance" or "tasks" or "reports",
        "STUDENT" => view is "profile" or "overview" or "registration" or "calendar" or "plan" or "leave" or "attendance" or "tasks" or "reports",
        _ => false
    });
    public static bool CanViewStaffMonitor(string role) => role is
        ProgramRoles.TechnicalAdmin or ProgramRoles.Secretary or ProgramRoles.Student;
    public static bool CanAssignTask(string role) => role is "SUPER" or "SECRETARY" or "UNIT_RESPONSIBLE" or "RESPONSIBLE_STAFF";
    public static string HomeTitle(string role, string title) => role switch
    {
        "SUPER" => "Bilgi işlem yönetim paneli",
        "SECRETARY" => "Fakülte sekreterliği çalışma alanı",
        "UNIT_RESPONSIBLE" => "Birim sorumlusu çalışma alanı",
        "RESPONSIBLE_STAFF" => "Sorumlu personel çalışma alanı",
        "STUDENT" => "Öğrenci çalışma alanı",
        _ => "Çalışma alanı"
    };
    public static string ScopeDescription(string role) => role switch
    {
        "SUPER" => "Üniversite genelindeki kullanıcıları, birimleri ve program ayarlarını yönetin.",
        "SECRETARY" => "Teknoloji Fakültesi programındaki birimleri, atamaları ve kayıtları yönetin.",
        "UNIT_RESPONSIBLE" => "Tarihli birim atamanızın kapsamındaki öğrencileri ve işlemleri yönetin.",
        "RESPONSIBLE_STAFF" => "Size atanmış öğrencilerin devamını ve görevlerini takip edin.",
        _ => "Kendi profilinizi, belgelerinizi, çalışma planınızı ve QR yoklamanızı takip edin."
    };
    public static string Normalize(string? value) => value != null && Screens.ContainsKey(value) ? value : "overview";
}
