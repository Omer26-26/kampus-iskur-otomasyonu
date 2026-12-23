using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;

namespace IskurOtomasyonu.Controllers
{
    public class LoginController(StaffService staffService, DemoLoginService demoLogin,
        ApplicationDbContext accounts, ProgramDbContext programDb, ProgramAccess access,
        IWebHostEnvironment environment, IConfiguration configuration, ILogger<LoginController> logger) : Controller
    {
        public const string AdminSessionKey = "IsAdminLoggedIn";
        public const string AdminRoleKey = "AdminRole";
        public const string AdminFacultyKey = "AdminFaculty";

        [HttpGet]
        public IActionResult Index(string? returnUrl = null)
        {
            if (IsAdminLoggedIn(HttpContext.Session))
                return RedirectToAction("Index", ProgramRoles.IsAcademicRole(GetAdminRole(HttpContext.Session)) ? "Academic" : "Program");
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
                    if (staff.Role == ProgramRoles.AcademicStaff) return RedirectToAction("Index", "Academic");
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

        // Only a current, database-verified technical administrator can open a
        // synthetic account for role preview. No password or one-click access is
        // published on the anonymous login page.
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> PreviewSyntheticAccount(string? key)
        {
            if (!await access.Load(HttpContext.Session) ||
                access.Role != ProgramRoles.TechnicalAdmin ||
                HostedDemoAccountCatalog.IsHostedStaff(access.ActorId))
                return StatusCode(403);

            var account = SyntheticAccountCatalog.Find(key);
            if (account == null) return BadRequest();

            StudentEntity? student = null;
            IskurOtomasyonu.Models.Sql.SqlStaffEntity? staff = null;
            if (account.Role == ProgramRoles.Student)
            {
                var identity = SyntheticAccountCatalog.StudentIdentity(account.Id);
                if (identity == null) return BadRequest();
                var programStudentId = identity.Value.ProgramStudentId;
                var memberId = identity.Value.MemberId;
                var participationId = identity.Value.ParticipationId;
                var today = ProgramRules.Today(TimeProvider.System.GetUtcNow());
                var row = await accounts.Students.AsNoTracking().SingleOrDefaultAsync(s =>
                    s.Id == account.Id && s.StudentNo == account.Login &&
                    s.Faculty == ProgramRoles.ProgramFaculty);
                if (row == null || HostedDemoAccountCatalog.IsHostedStudent(row.Id) ||
                    !await accounts.AccountLinks.AsNoTracking().AnyAsync(l =>
                        l.AccountId == row.Id && l.ProgramStudentId == programStudentId &&
                        l.MemberId == memberId) ||
                    !await programDb.Students.AsNoTracking().AnyAsync(s =>
                        s.Id == programStudentId && s.Active && s.StudentNo == row.StudentNo &&
                        s.TcNo == row.TcNo && s.Email == row.StudentEmail &&
                        s.Faculty == ProgramRoles.ProgramFaculty) ||
                    !await programDb.Participations.AsNoTracking().AnyAsync(p =>
                        p.Id == participationId && p.StudentId == programStudentId &&
                        !p.IsReserve && p.Start <= today &&
                        (p.End == null || p.End >= today)))
                    return Conflict("Sentetik öğrenci hesabı henüz hazır değil.");
                student = new StudentEntity
                {
                    Id = row.Id, StudentEmail = row.StudentEmail, StudentNo = row.StudentNo,
                    TcNo = row.TcNo, FirstName = row.FirstName, LastName = row.LastName,
                    Faculty = row.Faculty, Department = row.Department, Grade = row.Grade,
                    Phone = row.Phone
                };
            }
            else if (account.Role == ProgramRoles.Secretary)
            {
                staff = await accounts.Staff.AsNoTracking().SingleOrDefaultAsync(s =>
                    s.Id == account.Id && s.Username == account.Login && s.IsActive &&
                    s.Role == ProgramRoles.Secretary && s.Faculty == ProgramRoles.ProgramFaculty);
                if (staff == null || HostedDemoAccountCatalog.IsHostedStaff(staff.Id))
                    return Conflict("Sentetik sekreter hesabı henüz hazır değil.");
            }
            else return BadRequest();

            programDb.Audits.Add(new()
            {
                At = DateTime.UtcNow, Actor = access.ActorId.ToString(),
                Faculty = ProgramRoles.ProgramFaculty,
                Action = "Sentetik hesap önizlemesi", Record = account.Id.ToString(),
                RequestId = HttpContext.TraceIdentifier,
                Detail = $"Rol: {account.Role}; giriş: {account.Login}"
            });
            await programDb.SaveChangesAsync();

            // Ending the administrator session avoids carrying privileged state
            // into the lower-privilege preview. Returning requires a fresh login.
            HttpContext.Session.Clear();
            if (student != null) IskurController.SetStudentSession(HttpContext.Session, student);
            else SetStaffSession(HttpContext.Session, staff!);
            return RedirectToAction("Index", "Program");
        }

        private static void SetStaffSession(ISession session, IskurOtomasyonu.Models.Sql.SqlStaffEntity staff)
        {
            IskurController.ClearStudentSession(session);
            session.Remove(ProgramAccess.AcademicRoleSessionKey);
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
