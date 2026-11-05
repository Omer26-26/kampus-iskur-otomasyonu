using IskurOtomasyonu.Services;
using IskurOtomasyonu.Models;
using Microsoft.AspNetCore.Mvc;
namespace IskurOtomasyonu.Controllers;
public class OgrenciBelgeleriController(MemberService members, AttendanceService attendance, IWebHostEnvironment env) : Controller
{
    public static readonly string[] Grades = ["Hazırlık", "1. Sınıf", "2. Sınıf", "3. Sınıf", "4. Sınıf", "5. Sınıf", "6. Sınıf", "Yüksek Lisans", "Doktora"];
    private async Task<MemberViewModel?> Student() => IskurController.IsStudentLoggedIn(HttpContext.Session)
        ? (await members.GetAllAsync()).FirstOrDefault(m => m.IsActive && m.StudentNo == HttpContext.Session.GetString(IskurController.StudentNoKey) && m.TcNo == HttpContext.Session.GetString(IskurController.StudentTcNoKey)) : null;
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> Save(string grade, IFormFile? schedule)
    {
        var member = await Student(); if (member == null) return Unauthorized();
        if (!Grades.Contains(grade)) { TempData["ErrorMessage"] = "Geçerli bir sınıf seçiniz."; return RedirectToAction("Index", "Kayit"); }
        var error = schedule == null ? null : RegistrationService.ValidateFile(schedule);
        if (error != null) { TempData["ErrorMessage"] = error; return RedirectToAction("Index", "Kayit"); }
        string? fileName = null;
        if (schedule != null) {
            var folder = Path.Combine(env.ContentRootPath, "App_Data", "schedules"); Directory.CreateDirectory(folder);
            fileName = Guid.NewGuid().ToString("N") + Path.GetExtension(schedule.FileName).ToLowerInvariant();
            await using var output = new FileStream(Path.Combine(folder, fileName), FileMode.CreateNew);
            await schedule.CopyToAsync(output);
        }
        error = await attendance.UpdateAsync(data => {
            var profile = data.Profiles.FirstOrDefault(p => p.MemberId == member.Id);
            if (profile == null) { profile = new AttendanceProfile { MemberId = member.Id }; data.Profiles.Add(profile); }
            profile.Grade = grade;
            if (fileName != null) { profile.ScheduleFile = fileName; profile.ScheduleName = Path.GetFileName(schedule!.FileName); }
            return null;
        });
        HttpContext.Session.SetString(IskurController.StudentGradeKey, grade);
        TempData["SuccessMessage"] = "Sınıf bilgisi ve ders programı kaydedildi.";
        return RedirectToAction("Index", "Kayit");
    }
    [HttpGet]
    public async Task<IActionResult> Schedule(Guid memberId)
    {
        var member = (await members.GetAllAsync()).FirstOrDefault(m => m.Id == memberId); if (member == null) return NotFound();
        if (LoginController.IsAdminLoggedIn(HttpContext.Session)) {
            if (LoginController.GetAdminRole(HttpContext.Session) == "FACULTY" && member.Faculty != LoginController.GetAdminFaculty(HttpContext.Session)) return Forbid();
        } else if ((await Student())?.Id != memberId) return Unauthorized();
        var profile = (await attendance.ReadAsync()).Profiles.FirstOrDefault(p => p.MemberId == memberId);
        if (profile?.ScheduleFile == null || Path.GetFileName(profile.ScheduleFile) != profile.ScheduleFile) return NotFound();
        var path = Path.Combine(env.ContentRootPath, "App_Data", "schedules", profile.ScheduleFile);
        if (!System.IO.File.Exists(path)) return NotFound();
        var mime = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            _ => "application/octet-stream"
        };
        return File(await System.IO.File.ReadAllBytesAsync(path), mime, profile.ScheduleName ?? "Ders-programi" + Path.GetExtension(path));
    }
}
