using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Controllers;

public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;

    public HomeController(ILogger<HomeController> logger)
    {
        _logger = logger;
    }

    public IActionResult Index(string? login = null, string? redirect = null, string? staffReturnUrl = null)
    {
        if (IskurController.IsStudentLoggedIn(HttpContext.Session) || LoginController.IsAdminLoggedIn(HttpContext.Session))
            return RedirectToAction("Index", "Program");
        ViewBag.OpenStudentLogin = login == "student";
        ViewBag.OpenStaffLogin = login == "staff";
        ViewBag.Redirect = Url.IsLocalUrl(redirect) ? redirect : null;
        ViewBag.StaffReturnUrl = Url.IsLocalUrl(staffReturnUrl) ? staffReturnUrl : null;
        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
