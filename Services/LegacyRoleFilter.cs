using IskurOtomasyonu.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
namespace IskurOtomasyonu.Services;
// Eski yönetim uçları yeni kısıtlı personel rollerine açılmaz.
public class LegacyRoleFilter(IskurOtomasyonu.Data.ApplicationDbContext accounts,IskurOtomasyonu.Data.ProgramDbContext auditDb) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var session=context.HttpContext.Session;
        if(LoginController.IsAdminLoggedIn(session)){
            if(!Guid.TryParse(session.GetString("StaffId"),out var id)){context.Result=new StatusCodeResult(401);return;}
            var staff=await accounts.Staff.FindAsync(id);
            if(staff==null||!staff.IsActive||staff.Role is not ("SUPER" or "FACULTY" or "HEAD" or "ADVISOR")){session.Clear();context.Result=new StatusCodeResult(401);return;}
            session.SetString(LoginController.AdminRoleKey,staff.Role);session.SetString(LoginController.AdminFacultyKey,staff.Faculty);
        }
        else if(IskurController.IsStudentLoggedIn(session)){
            if(!Guid.TryParse(session.GetString(IskurController.StudentIdKey),out var studentId)
                || !await accounts.Students.AnyAsync(s=>s.Id==studentId)){
                IskurController.ClearStudentSession(session);context.Result=new StatusCodeResult(401);return;
            }
        }
        var role = LoginController.GetAdminRole(context.HttpContext.Session);
        var controller = context.RouteData.Values["controller"]?.ToString();
        if (role is "HEAD" or "ADVISOR" && controller is not ("Program" or "Login" or "Home")) context.Result = new StatusCodeResult(403);
        if(controller=="Ayarlar"&&role!="SUPER")context.Result=new StatusCodeResult(403);
        if(context.Result==null){
            var result=await next();
            var actor=session.GetString("StaffId")??session.GetString(IskurController.StudentIdKey);
            if(controller!="Program"&&actor!=null&&result.Exception==null){auditDb.Audits.Add(new(){Actor=actor,Action="Eski modül işlemi",Record=$"{controller}/{context.RouteData.Values["action"]}",Detail=context.HttpContext.Request.Method});await auditDb.SaveChangesAsync();}
        }
    }
}
