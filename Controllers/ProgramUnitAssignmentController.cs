using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;

namespace IskurOtomasyonu.Controllers;

public sealed class ProgramUnitAssignmentController(ProgramAccess access) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        Response.Headers.CacheControl = "no-store, private";
        if (!await access.Load(HttpContext.Session)) return Unauthorized();
        if (access.Role != ProgramRoles.Secretary ||
            access.Faculty != ProgramRoles.ProgramFaculty) return StatusCode(403);

        return View();
    }
}
