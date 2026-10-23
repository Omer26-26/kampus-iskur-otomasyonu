using Microsoft.AspNetCore.Mvc;
using IskurOtomasyonu.Services;

namespace IskurOtomasyonu.Controllers
{
    public class LoginController(StaffService staffService, ILogger<LoginController> logger) : Controller
    {
        public const string AdminSessionKey = "IsAdminLoggedIn";
        public const string AdminRoleKey = "AdminRole";
        public const string AdminFacultyKey = "AdminFaculty";

        [HttpGet]
        public IActionResult Index(string? returnUrl = null)
        {
            if (IsAdminLoggedIn(HttpContext.Session)) return RedirectToAction("Index", "Admin");
            return RedirectToAction("Index", "Iskur", new { login = "staff", staffReturnUrl = returnUrl });
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("login")]
        public async Task<IActionResult> Index(string? username, string? password, string? returnUrl = null)
        {
            try
            {
                var staff = await staffService.AuthenticateAsync(username, password);
                if (staff != null)
                {
                    IskurController.ClearStudentSession(HttpContext.Session);
                    HttpContext.Session.SetString(AdminSessionKey, "true");
                    HttpContext.Session.SetString(AdminRoleKey, staff.Role);
                    HttpContext.Session.SetString(AdminFacultyKey, staff.Role == "SUPER" ? "ALL" : staff.Faculty);
                    HttpContext.Session.SetString("StaffId", staff.Id.ToString());
                    HttpContext.Session.SetString("StaffFullName", staff.FullName);
                    if (staff.Role is "HEAD" or "ADVISOR") return RedirectToAction("Index", "Program");
                    if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
                    return RedirectToAction("Index", "Admin");
                }
                TempData["StaffLoginError"] = "Kullanıcı adı veya şifre hatalı.";
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Personel girişinde veritabanına erişilemedi.");
                TempData["StaffLoginError"] = "Personel veritabanına erişilemiyor. Lütfen daha sonra tekrar deneyiniz.";
            }
            TempData["StaffLoginUsername"] = username?.Split('@')[0];
            return RedirectToAction("Index", "Iskur", new { login = "staff", staffReturnUrl = returnUrl });
        }

        [HttpGet]
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Index", "Home");
        }
        public static bool IsAdminLoggedIn(ISession session) => session.GetString(AdminSessionKey) == "true";
        public static bool IsSuperAdmin(ISession session) => IsAdminLoggedIn(session) && session.GetString(AdminRoleKey) == "SUPER";
        public static string GetAdminRole(ISession session) => session.GetString(AdminRoleKey) ?? "GUEST";
        public static string GetAdminFaculty(ISession session) => session.GetString(AdminFacultyKey) ?? "ALL";
    }
}
