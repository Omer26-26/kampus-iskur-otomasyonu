using System.Security.Claims;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Security;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

namespace IskurOtomasyonu.Controllers;

public class AccountController(IWebHostEnvironment environment, VizeStudentService students) : Controller
{
    [HttpGet]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View("~/Views/Home/StatusCode.cshtml", StatusCodes.Status403Forbidden);
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null) => View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        // Gerçek üniversite parolaları yalnızca resmî SSO ile doğrulanabilir.
        // Demo hesapları yalnızca geliştirme ortamında etkindir.
        var email = model.Email.Trim();
        var user = environment.IsDevelopment() ? await students.FindDemoUserAsync(email.ToLowerInvariant()) : null;
        var isStudent = user?.Role == RoleNames.Student;
        if (model.Password != "Deneme2026!" || user is null ||
            (model.Role == "Student") != isStudent)
        {
            ModelState.AddModelError(string.Empty, "Demo hesabı veya şifresi hatalı. Gerçek üniversite hesabı bu prototipte bağlı değildir.");
            return View(model);
        }

        return await SignInDemoUserAsync(user, model.ReturnUrl, model.RememberMe);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QuickDemoLogin(string? email, string? returnUrl)
    {
        if (!environment.IsDevelopment()) return NotFound();
        var account = DemoAccountCatalog.Find(email);
        if (account is null) return BadRequest();
        var user = await students.FindDemoUserAsync(account.Email);
        if (user is null || user.Role != account.Role) return NotFound();
        return await SignInDemoUserAsync(user, returnUrl, false);
    }

    private async Task<IActionResult> SignInDemoUserAsync(AppUser user, string? returnUrl, bool rememberMe)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Role, user.Role)
        };
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
            new AuthenticationProperties { IsPersistent = rememberMe });

        if (Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        var isStudent = user.Role == RoleNames.Student;
        return isStudent ? RedirectToAction("Dashboard", "Student") :
            user.Role is RoleNames.Advisor or RoleNames.DepartmentHead
                ? RedirectToAction("Students", "Coordinator")
                : RedirectToAction("Dashboard", "Coordinator");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }
}
