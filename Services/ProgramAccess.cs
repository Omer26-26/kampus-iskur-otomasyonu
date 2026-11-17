using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;
namespace IskurOtomasyonu.Services;
public class ProgramAccess(ApplicationDbContext accounts)
{
    public string Role { get; private set; } = "";
    public string Title { get; private set; } = "";
    public Guid ActorId { get; private set; }
    public string Faculty { get; private set; } = "";
    public string Department { get; private set; } = "";
    public string TcNo { get; private set; } = "";
    public string StudentNo { get; private set; } = "";
    public Guid? ProgramStudentId { get; private set; }
    public bool CanReviewLeave => Role == "SUPER" || Role == "FACULTY" && Title is "Dekan" or "Fakülte sekreteri";
    public bool Manager => Role is "SUPER" or "FACULTY";
    public async Task<bool> Load(ISession session)
    {
        if (Guid.TryParse(session.GetString("StaffId"), out var id) && LoginController.IsAdminLoggedIn(session))
        {
            var staff = await accounts.Staff.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id && s.IsActive);
            if (staff == null || staff.Role is not ("SUPER" or "FACULTY" or "HEAD" or "ADVISOR")) return false;
            Role = staff.Role; Title = staff.Title; ActorId = id; Faculty = staff.Faculty; Department = staff.Department;
            return Role is "SUPER" or "FACULTY" || !string.IsNullOrWhiteSpace(Department);
        }
        if (!IskurController.IsStudentLoggedIn(session) || !Guid.TryParse(session.GetString(IskurController.StudentIdKey), out id)) return false;
        var student=await accounts.Students.AsNoTracking().SingleOrDefaultAsync(s=>s.Id==id);
        if(student==null)return false;
        ProgramStudentId=await accounts.AccountLinks.Where(l=>l.AccountId==id).Select(l=>(Guid?)l.ProgramStudentId).SingleOrDefaultAsync();
        Role = "STUDENT"; ActorId = id; TcNo = student.TcNo; StudentNo = student.StudentNo; Faculty = student.Faculty; Department = student.Department;
        return ProgramStudentId!=null;
    }
    public IQueryable<Participation> Scope(IQueryable<Participation> query) => Role switch
    {
        "SUPER" => query,
        "FACULTY" => query.Where(p => p.Student.Faculty == Faculty),
        "HEAD" => query.Where(p => p.Student.Faculty == Faculty && p.Student.Department == Department),
        "ADVISOR" => query.Where(p => p.Student.Faculty == Faculty && p.AdvisorId == ActorId),
        "STUDENT" => query.Where(p => p.StudentId == ProgramStudentId),
        _ => query.Where(p => false)
    };
}
