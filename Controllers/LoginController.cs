using Microsoft.AspNetCore.Mvc;
using IskurOtomasyonu.Services;

namespace IskurOtomasyonu.Controllers
{
    public class LoginController(StaffService staffService, DemoLoginService demoLogin,
        HostedDemoLoginService hostedDemoLogin,
        IWebHostEnvironment environment, IConfiguration configuration, ILogger<LoginController> logger) : Controller
    {
        public const string AdminSessionKey = "IsAdminLoggedIn";
        public const string AdminRoleKey = "AdminRole";
        public const string AdminFacultyKey = "AdminFaculty";

        [HttpGet]
        public IActionResult Index(string? returnUrl = null)
        {
            if (IsAdminLoggedIn(HttpContext.Session)) return RedirectToAction("Index", "Program");
            return RedirectToAction("Index", "Home", new { login = "staff", staffReturnUrl = returnUrl });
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
                    SetStaffSession(HttpContext.Session, staff);
                    if (staff.Role is "HEAD" or "ADVISOR") return RedirectToAction("Index", "Program");
                    if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
                    return RedirectToAction("Index", "Program");
                }
                TempData["StaffLoginError"] = "Kullanıcı adı veya şifre hatalı.";
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Personel girişinde veritabanına erişilemedi.");
                TempData["StaffLoginError"] = "Personel veritabanına erişilemiyor. Lütfen daha sonra tekrar deneyiniz.";
            }
            TempData["StaffLoginUsername"] = username?.Split('@')[0];
            return RedirectToAction("Index", "Home", new { login = "staff", staffReturnUrl = returnUrl });
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("login")]
        public async Task<IActionResult> QuickDemoLogin(string? key, string? returnUrl = null)
        {
            if (!environment.IsDevelopment() || !configuration.GetValue<bool>("DemoLogin:Enabled"))
                return NotFound();
            var account = DemoLoginCatalog.Find(key);
            if (account == null) return BadRequest();
            try
            {
                if (account.Role == "STUDENT")
                {
                    var student = await demoLogin.GetStudentAsync(account);
                    if (student == null) return Conflict("Demo öğrenci hesabı başka bir kayıtla çakışıyor.");
                    IskurController.SetStudentSession(HttpContext.Session, student);
                    if (Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
                    return RedirectToAction("Index", "Program");
                }

                var staff = await demoLogin.GetStaffAsync(account);
                if (staff == null) return Conflict("Demo personel hesabı başka bir kayıtla çakışıyor.");
                SetStaffSession(HttpContext.Session, staff);
                if (staff.Role is "HEAD" or "ADVISOR") return RedirectToAction("Index", "Program");
                if (Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
                return RedirectToAction("Index", "Program");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Demo hesabı hazırlanamadı: {DemoKey}", account.Key);
                TempData["StaffLoginError"] = "Demo hesabı hazırlanamadı. Veritabanı bağlantısını kontrol edin.";
                return RedirectToAction("Index", "Home", new { login = "staff" });
            }
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("login")]
        public async Task<IActionResult> QuickHostedDemoLogin(string? key)
        {
            if (!HostedDemoLoginCatalog.Enabled(configuration, Request.Host.Host)) return NotFound();
            var account = HostedDemoLoginCatalog.Find(key);
            if (account == null) return BadRequest();
            try
            {
                if (account.Role == "STUDENT")
                {
                    var student = await hostedDemoLogin.GetStudentAsync(account);
                    if (student == null) return Conflict("Test öğrenci hesabı bulunamadı.");
                    IskurController.SetStudentSession(HttpContext.Session, student);
                }
                else
                {
                    var staff = await hostedDemoLogin.GetStaffAsync(account);
                    if (staff == null) return Conflict("Test personel hesabı bulunamadı.");
                    SetStaffSession(HttpContext.Session, staff);
                }
                return RedirectToAction("Index", "Program");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Barındırılan demo hesabı açılamadı: {DemoKey}", account.Key);
                TempData["StaffLoginError"] = "Test hesabı açılamadı. Lütfen daha sonra tekrar deneyiniz.";
                return RedirectToAction("Index", "Home", new { login = "staff" });
            }
        }

        private static void SetStaffSession(ISession session, IskurOtomasyonu.Models.Sql.SqlStaffEntity staff)
        {
            IskurController.ClearStudentSession(session);
            session.SetString(AdminSessionKey, "true");
            session.SetString(AdminRoleKey, staff.Role);
            session.SetString(AdminFacultyKey, staff.Role == "SUPER" ? "ALL" : staff.Faculty);
            session.SetString("StaffId", staff.Id.ToString());
            session.SetString("StaffFullName", staff.FullName);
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
