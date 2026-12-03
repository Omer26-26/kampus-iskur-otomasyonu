using IskurOtomasyonu.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
namespace IskurOtomasyonu.Services;
// Eski yönetim uçları yeni kısıtlı personel rollerine açılmaz.
public class LegacyRoleFilter(IskurOtomasyonu.Data.ApplicationDbContext accounts,IskurOtomasyonu.Data.ProgramDbContext auditDb) : IAsyncActionFilter
{
    // New program controllers authorize actions themselves. Keep this list shared by
    // the legacy access gate and its write-audit rule so a new route cannot be
    // blocked by one list while appearing as a modern route in the other.
    private static readonly HashSet<string> ProgramControllers = new(StringComparer.Ordinal)
    {
        "Program", "UnitHierarchy", "ProgramStaffMonitor", "ProgramAccountRetirement",
        "ProgramReadApi", "ProgramContractRead", "ProgramDirectLeaveApi",
        "ProgramLeaveEntitlementApi", "ProgramCalendarRead", "ProgramCourseSelectionApi",
        "ProgramCourseSectionsApi", "ProgramNotificationsApi", "ProgramTrainingAnnouncementApi",
        "ProgramTrainingVerificationApi", "ProgramPlanDraftApi", "ProgramWeeklyLeaveCorrectionApi",
        "ProgramQrScanApi", "ProgramQrDisplayApi", "ProgramAttendanceDecisionApi",
        "ProgramAbsenceNoticeApi", "ProgramSignatureEvidenceApi", "ProgramTasksApi",
        "ProgramAccountingLockApi", "ProgramUnitCreateApi", "ProgramUnitStaffAssignmentApi",
        "ProgramStudentUnitAssignmentApi", "ProgramStudentsApi", "Training", "Arsiv",
        "ProgramMessages", "ProgramIban", "ProgramSignature", "ProgramCourses",
        "ProgramAccounting", "ProgramUnitAssignment", "ProgramBulkLeave",
        "ProgramStudentRegistration", "ProgramStudentLookup", "PlacementCohort"
    };

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var session=context.HttpContext.Session;
        if(LoginController.IsAdminLoggedIn(session)){
            if(!Guid.TryParse(session.GetString("StaffId"),out var id)){context.Result=new StatusCodeResult(401);return;}
            var staff=await accounts.Staff.FindAsync(id);
            if(staff==null||!staff.IsActive||HostedDemoAccountCatalog.IsHostedStaff(id)||
                (IskurOtomasyonu.Models.AccountConventions.NormalizeNumberedTechnicalAdminUsername(staff.Username)!=null &&
                 staff.Role!=IskurOtomasyonu.Models.ProgramRoles.TechnicalAdmin)||
                (staff.Role != IskurOtomasyonu.Models.ProgramRoles.TechnicalAdmin &&
                 (!IskurOtomasyonu.Models.ProgramRoles.IsProgramStaff(staff.Role) ||
                  staff.Faculty != IskurOtomasyonu.Models.ProgramRoles.ProgramFaculty))){session.Clear();context.Result=new StatusCodeResult(401);return;}
            session.SetString(LoginController.AdminRoleKey,staff.Role);session.SetString(LoginController.AdminFacultyKey,staff.Faculty);
        }
        else if(IskurController.IsStudentLoggedIn(session)){
            if(!Guid.TryParse(session.GetString(IskurController.StudentIdKey),out var studentId)
                || HostedDemoAccountCatalog.IsHostedStudent(studentId)
                || !await accounts.Students.AnyAsync(s=>s.Id==studentId)){
                IskurController.ClearStudentSession(session);context.Result=new StatusCodeResult(401);return;
            }
        }
        var role = LoginController.GetAdminRole(context.HttpContext.Session);
        var controller = context.RouteData.Values["controller"]?.ToString();
        if (role is "SECRETARY" or "UNIT_RESPONSIBLE" or "RESPONSIBLE_STAFF" &&
            controller is not ("Login" or "Home") &&
            !ProgramControllers.Contains(controller ?? string.Empty))
            context.Result = new StatusCodeResult(403);
        if(controller=="Ayarlar"&&role!="SUPER")context.Result=new StatusCodeResult(403);
        if(context.Result==null){
            var result=await next();
            var actor=session.GetString("StaffId")??session.GetString(IskurController.StudentIdKey);
            if(!ProgramControllers.Contains(controller ?? string.Empty) &&
                actor!=null && result.Exception==null &&
                !HttpMethods.IsGet(context.HttpContext.Request.Method) && !HttpMethods.IsHead(context.HttpContext.Request.Method))
            {auditDb.Audits.Add(new(){Actor=actor,Action="Eski modül işlemi",Record=$"{controller}/{context.RouteData.Values["action"]}",Detail=context.HttpContext.Request.Method});await auditDb.SaveChangesAsync();}
        }
    }
}
