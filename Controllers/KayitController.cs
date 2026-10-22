using IskurOtomasyonu.Services;
using IskurOtomasyonu.Models;
using Microsoft.AspNetCore.Mvc;

namespace IskurOtomasyonu.Controllers;

public class KayitController(RegistrationService registration, AttendanceService attendance) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (!IskurController.IsStudentLoggedIn(HttpContext.Session)) return RedirectToAction("Index", "Iskur", new { tab = "login", redirect = "/Kayit" });
        var member = await registration.FindMemberAsync(HttpContext.Session.GetString(IskurController.StudentTcNoKey) ?? "", HttpContext.Session.GetString(IskurController.StudentNoKey) ?? "");
        var model = member == null ? new RegistrationViewModel { State = "YOK" } : await registration.ForMemberAsync(member);
        if (member != null) model.ParticipationProfile = (await attendance.ReadAsync()).Profiles.FirstOrDefault(p => p.MemberId == member.Id);
        ViewBag.IsPrefilled = true;
        return View(model);
    }
}

