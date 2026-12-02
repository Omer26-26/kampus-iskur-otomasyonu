using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

public sealed class ArsivController(
    ProgramDbContext db, IDbContextFactory<LegacyDbContext> legacyFactory,
    ProgramAccess access, TimeProvider clock) : Controller
{
    [HttpGet("/Arsiv")]
    public async Task<IActionResult> Index(int? year)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";

        if (!await access.Load(HttpContext.Session))
            return RedirectToAction("Index", "Iskur", new
            {
                tab = "login", redirect = Request.Path + Request.QueryString
            });
        if (access.Role is not (ProgramRoles.Secretary or ProgramRoles.UnitResponsible) ||
            access.Faculty != ProgramRoles.ProgramFaculty)
            return StatusCode(403);
        if (year is < 2000 or > 2100) return BadRequest("Geçersiz yıl.");

        var model = await new ProgramArchiveYearService(db, legacyFactory, access, clock)
            .ReadAsync(year, HttpContext.RequestAborted);
        return View(model);
    }
}
