using IskurOtomasyonu.Data;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace IskurOtomasyonu.Controllers;

[ApiController]
[Route("api/v1/birimler/{id:guid}/personel-atamalari")]
public sealed class ProgramUnitStaffAssignmentApiController(
    ProgramDbContext db, ApplicationDbContext accounts,
    ProgramAccess access, TimeProvider clock) : Controller
{
    public override async Task OnActionExecutionAsync(ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session))
        {
            context.Result = Unauthorized();
            return;
        }
        await next();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Guid id,
        [FromBody] ProgramUnitStaffAssignmentRequest? request)
    {
        if (request is null) return BadRequest("Personel ataması bilgileri gereklidir.");
        try
        {
            var result = await new ProgramUnitStaffAssignmentService(db, accounts,
                access, clock).AssignAsync(id, request.PersonelKimligi,
                    request.Donem, request.Baslangic, request.Bitis,
                    HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            return StatusCode(201, new ProgramUnitStaffAssignmentResponse(
                result.AssignmentId, result.UnitId, result.StaffId,
                result.Role, result.Period, result.From, result.Until,
                result.AssignedBy));
        }
        catch (ProgramUnitStaffAssignmentFailure error)
        {
            return StatusCode(error.StatusCode, new ProblemDetails
            { Status = error.StatusCode, Title = error.Message });
        }
    }
}

public sealed class ProgramUnitStaffAssignmentRequest
{
    public Guid PersonelKimligi { get; set; }
    public string? Donem { get; set; }
    public DateOnly Baslangic { get; set; }
    public DateOnly? Bitis { get; set; }
}

public sealed record ProgramUnitStaffAssignmentResponse(Guid AtamaKimligi,
    Guid BirimKimligi, Guid PersonelKimligi, string Rol, string Donem,
    DateOnly Baslangic, DateOnly? Bitis, Guid AtayanKimligi);
