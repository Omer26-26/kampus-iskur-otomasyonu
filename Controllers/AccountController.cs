using System.Security.Claims;
using IskurOtomasyonu.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

namespace IskurOtomasyonu.Controllers;

public class AccountController(IWebHostEnvironment environment) : Controller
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
        var isStudent = model.Role == "Student" &&
                        email.Equals("elif.yilmaz@ogr.selcuk.edu.tr", StringComparison.OrdinalIgnoreCase);
        var isCoordinator = model.Role == "Coordinator" &&
                            email.Equals("yonetici@selcuk.edu.tr", StringComparison.OrdinalIgnoreCase);
        if (!environment.IsDevelopment() || model.Password != "Deneme2026!" || (!isStudent && !isCoordinator))
        {
            ModelState.AddModelError(string.Empty, "Demo hesabı veya şifresi hatalı. Gerçek üniversite hesabı bu prototipte bağlı değildir.");
            return View(model);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, email.ToLowerInvariant()),
            new(ClaimTypes.Email, email),
            new(ClaimTypes.Name, isStudent ? "Elif Yılmaz" : "Murat Akın"),
            new(ClaimTypes.Role, model.Role)
        };
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
            new AuthenticationProperties { IsPersistent = model.RememberMe });

        if (Url.IsLocalUrl(model.ReturnUrl)) return LocalRedirect(model.ReturnUrl);
        return RedirectToAction("Dashboard", isStudent ? "Student" : "Coordinator");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }
}
