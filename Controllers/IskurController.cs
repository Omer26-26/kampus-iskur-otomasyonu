using System;
using System.Linq;
using System.Threading.Tasks;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace IskurOtomasyonu.Controllers
{
    public class IskurController : Controller
    {
        private readonly ISupabaseService _supabaseService;
        private readonly MemberService _members;
        private readonly AttendanceService _attendance;

        public const string StudentIdKey = "StudentId";
        public const string StudentEmailKey = "StudentEmail";
        public const string StudentFullNameKey = "StudentFullName";
        public const string StudentFacultyKey = "StudentFaculty";
        public const string StudentDepartmentKey = "StudentDepartment";
        public const string StudentGradeKey = "StudentGrade";
        public const string StudentTcNoKey = "StudentTcNo";
        public const string StudentNoKey = "StudentNo";
        public const string StudentPhoneKey = "StudentPhone";

        public IskurController(ISupabaseService supabaseService, MemberService members, AttendanceService attendance)
        {
            _supabaseService = supabaseService;
            _members = members;
            _attendance = attendance;
        }

        // GET: /Iskur
        [HttpGet]
        public async Task<IActionResult> Index(string tab = "info", string? redirect = null, string? login = null, string? staffReturnUrl = null)
        {
            if (IsStudentLoggedIn(HttpContext.Session) && tab != "login" && login != "staff")
                return RedirectToAction("Index", "Program");
            var vm = new IskurPageViewModel
            {
                ActiveTab = tab
            };

            ViewBag.Faculties = FacultyConstants.Faculties;
            ViewBag.Redirect = redirect;
            ViewBag.OpenStaffLogin = login == "staff";
            ViewBag.OpenStudentLogin = tab == "login";
            ViewBag.StaffReturnUrl = !string.IsNullOrWhiteSpace(staffReturnUrl) && Url.IsLocalUrl(staffReturnUrl)
                ? staffReturnUrl : null;

            if (IsStudentLoggedIn(HttpContext.Session))
            {
                var email = HttpContext.Session.GetString(StudentEmailKey);
                if (!string.IsNullOrWhiteSpace(email))
                {
                    vm.CurrentStudent = await _supabaseService.GetStudentByEmailAsync(email);
                    if (vm.CurrentStudent != null && !string.IsNullOrWhiteSpace(vm.CurrentStudent.TcNo))
                    {
                        var participant = (await _members.GetAllAsync()).FirstOrDefault(m => m.StudentNo == vm.CurrentStudent.StudentNo && m.TcNo == vm.CurrentStudent.TcNo);
                        if (participant != null) {
                            var grade = (await _attendance.ReadAsync()).Profiles.FirstOrDefault(p => p.MemberId == participant.Id)?.Grade;
                            if (grade != null) vm.CurrentStudent.Grade = grade;
                        }
                        var apps = await _supabaseService.GetAllApplicationsAsync();
                        vm.ExistingApplication = apps.FirstOrDefault(a => a.TcNo == vm.CurrentStudent.TcNo);
                    }
                }
            }

            return View(vm);
        }

        // POST: /Iskur/Login
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("login")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(IskurPageViewModel model, string? redirect = null)
        {
            ViewBag.Faculties = FacultyConstants.Faculties;
            ViewBag.Redirect = redirect;
            ViewBag.OpenStudentLogin = true;
            ViewBag.StudentLoginEmail = model.LoginModel?.Email?.Trim().Split('@')[0];

            var email = model.LoginModel?.Email?.Trim();
            var password = model.LoginModel?.Password?.Trim();

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                model.ActiveTab = "login";
                ViewBag.LoginError = "Lütfen öğrenci numaranızı ve şifrenizi giriniz.";
                return View("Index", model);
            }

            var student = await _supabaseService.AuthenticateStudentAsync(email, password);
            if (student == null)
            {
                model.ActiveTab = "login";
                ViewBag.LoginError = "Öğrenci numarası veya şifre hatalı! Bilgilerinizi kontrol edip tekrar deneyiniz.";
                return View("Index", model);
            }

            // Set student session
            SetStudentSession(HttpContext.Session, student);

            if (!string.IsNullOrWhiteSpace(redirect) && Url.IsLocalUrl(redirect))
            {
                return Redirect(redirect);
            }

            return RedirectToAction("Index", "Program");
        }

        // POST: /Iskur/Register
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(IskurPageViewModel model, string? redirect = null)
        {
            ViewBag.Faculties = FacultyConstants.Faculties;
            ViewBag.Redirect = redirect;

            var reg = model.RegisterModel;
            if (reg == null)
            {
                model.ActiveTab = "register";
                ViewBag.RegisterError = "Kayıt formu verileri alınamadı.";
                return View("Index", model);
            }

            if (!FacultyConstants.Faculties.Contains(reg.Faculty ?? ""))
            {
                model.ActiveTab = "register";
                ViewBag.RegisterError = "Listede yer alan 24 fakülteden birini seçiniz.";
                return View("Index", model);
            }

            // Simple validation
            if(!AccountConventions.TryParseStudentNumber(reg.StudentNo,out _)||!AccountConventions.ValidStudentPassword(reg.Password))
            {
                model.ActiveTab="register";ViewBag.RegisterError=AccountConventions.StudentNumberMessage+" Öğrenci parolası tam 6 rakamdan oluşmalıdır.";return View("Index",model);
            }
            if (string.IsNullOrWhiteSpace(reg.TcNo) || reg.TcNo.Length != 11 ||
                string.IsNullOrWhiteSpace(reg.FirstName) || string.IsNullOrWhiteSpace(reg.LastName) ||
                string.IsNullOrWhiteSpace(reg.StudentNo) || string.IsNullOrWhiteSpace(reg.StudentEmail) ||
                string.IsNullOrWhiteSpace(reg.Password) || string.IsNullOrWhiteSpace(reg.Faculty) ||
                string.IsNullOrWhiteSpace(reg.Department))
            {
                model.ActiveTab = "register";
                ViewBag.RegisterError = "Lütfen tüm zorunlu alanları eksiksiz doldurunuz.";
                return View("Index", model);
            }

            if (reg.Password != reg.ConfirmPassword)
            {
                model.ActiveTab = "register";
                ViewBag.RegisterError = "Girilen şifreler birbiriyle eşleşmiyor.";
                return View("Index", model);
            }

            var student = new StudentEntity
            {
                Id = Guid.NewGuid(),
                TcNo = reg.TcNo.Trim(),
                FirstName = reg.FirstName.Trim(),
                LastName = reg.LastName.Trim(),
                StudentNo = reg.StudentNo.Trim(),
                StudentEmail = reg.StudentEmail.Trim().ToLowerInvariant(),
                Password = reg.Password.Trim(),
                Faculty = reg.Faculty.Trim(),
                Department = reg.Department.Trim(),
                Grade = reg.Grade?.Trim() ?? "1. Sınıf",
                Phone = reg.Phone.Trim(),
                CreatedAt = DateTime.UtcNow,
                LastLogin = DateTime.UtcNow
            };

            var success = await _supabaseService.RegisterStudentAsync(student);
            if (!success)
            {
                model.ActiveTab = "register";
                ViewBag.RegisterError = "Bu e-posta adresi, T.C. Kimlik veya Öğrenci Numarası ile daha önce kayıt yapılmış!";
                return View("Index", model);
            }

            // Set session directly
            SetStudentSession(HttpContext.Session, student);

            TempData["SuccessMessage"] = $"Tebrikler Sayın {student.FirstName} {student.LastName}, kaydınız tamamlandı ve oturumunuz açıldı!";

            if (!string.IsNullOrWhiteSpace(redirect) && Url.IsLocalUrl(redirect))
            {
                return Redirect(redirect);
            }

            return RedirectToAction("Index", new { tab = "info" });
        }

        // GET: /Iskur/Logout
        [HttpGet]
        public IActionResult Logout()
        {
            ClearStudentSession(HttpContext.Session);
            TempData["SuccessMessage"] = "Öğrenci oturumunuz güvenle kapatıldı.";
            return RedirectToAction("Index", "Home");
        }

        // Helpers
        public static bool IsStudentLoggedIn(ISession session)
        {
            return !string.IsNullOrWhiteSpace(session.GetString(StudentIdKey));
        }

        public static void SetStudentSession(ISession session, StudentEntity student)
        {
            session.Remove(LoginController.AdminSessionKey);
            session.Remove(LoginController.AdminRoleKey);
            session.Remove(LoginController.AdminFacultyKey);
            session.Remove("StaffId");
            session.Remove("StaffFullName");
            session.SetString(StudentIdKey, student.Id.ToString());
            session.SetString(StudentEmailKey, student.StudentEmail);
            session.SetString(StudentFullNameKey, $"{student.FirstName} {student.LastName}");
            session.SetString(StudentFacultyKey, student.Faculty);
            session.SetString(StudentDepartmentKey, student.Department);
            session.SetString(StudentGradeKey, student.Grade);
            session.SetString(StudentTcNoKey, student.TcNo);
            session.SetString(StudentNoKey, student.StudentNo);
            session.SetString(StudentPhoneKey, student.Phone);
        }

        public static void ClearStudentSession(ISession session)
        {
            session.Remove(StudentIdKey);
            session.Remove(StudentEmailKey);
            session.Remove(StudentFullNameKey);
            session.Remove(StudentFacultyKey);
            session.Remove(StudentDepartmentKey);
            session.Remove(StudentGradeKey);
            session.Remove(StudentTcNoKey);
            session.Remove(StudentNoKey);
            session.Remove(StudentPhoneKey);
        }
    }
}

