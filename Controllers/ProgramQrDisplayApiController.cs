using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace IskurOtomasyonu.Controllers;

[ApiController]
[Route("api/v1/karekod-ekranlari")]
public sealed class ProgramQrDisplayApiController(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock) : Controller
{
    public override async Task OnActionExecutionAsync(
        ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session))
        { context.Result = Unauthorized(); return; }
        if (access.Faculty != ProgramRoles.ProgramFaculty ||
            access.Role is not (ProgramRoles.Secretary or ProgramRoles.UnitResponsible or
                ProgramRoles.ResponsibleStaff))
        { context.Result = StatusCode(403); return; }
        await next();
    }

    [HttpGet("{id:guid}/guncel-kod")]
    public async Task<IActionResult> CurrentCode(Guid id)
    {
        try
        {
            var code = await new ProgramQrDisplayService(db, access, clock)
                .GetCurrentAsync(id, HttpContext.RequestAborted);
            var url = Url.Action(nameof(ProgramController.Index), "Program",
                new { token = code.Token, view = "attendance" }, Request.Scheme)!;
            return Ok(ProgramQrDisplayService.BuildResponse(code, url));
        }
        catch (ProgramQrDisplayFailure error)
        {
            return error.StatusCode == 403
                ? StatusCode(403)
                : BadRequest(error.Message);
        }
    }
}
