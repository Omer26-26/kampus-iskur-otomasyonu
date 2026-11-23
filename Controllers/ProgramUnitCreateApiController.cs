using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace IskurOtomasyonu.Controllers;

public sealed record UpperUnitCreateRequest(string? Ad, string? BirimKodu,
    string? KonumAciklamasi, string? KonumTuru, string? DevamYontemi,
    Guid? BolumKimligi, Guid SorumluPersonelKimligi, string? Donem,
    DateOnly BaslangicTarihi, DateOnly? BitisTarihi);

public sealed record ChildUnitCreateRequest(string? Ad, string? BirimKodu,
    string? KonumAciklamasi, string? Donem,
    string? KonumTuru, string? DevamYontemi,
    Guid SorumluPersonelKimligi, DateOnly BaslangicTarihi,
    DateOnly? BitisTarihi);

public sealed record UnitCreateResponse(Guid BirimKimligi, Guid? UstBirimKimligi,
    string Ad, string BirimKodu, string Donem, DateOnly? BaslangicTarihi,
    DateOnly? BitisTarihi, string KonumTuru, string DevamYontemi,
    Guid? SorumluPersonelKimligi, Guid? SorumluAtamaKimligi,
    int BolumKapsamindakiOgrenciSayisi);

[ApiController]
[Route("api/v1/birimler")]
public sealed class ProgramUnitCreateApiController(
    ProgramDbContext db, ApplicationDbContext accounts,
    ProgramAccess access, TimeProvider clock) : Controller
{
    public override async Task OnActionExecutionAsync(
        ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session))
        { context.Result = Unauthorized(); return; }
        if (access.Faculty != ProgramRoles.ProgramFaculty ||
            access.Role is not (ProgramRoles.Secretary or ProgramRoles.UnitResponsible))
        { context.Result = StatusCode(403); return; }
        await next();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUpper([FromBody] UpperUnitCreateRequest? request)
    {
        if (access.Role != ProgramRoles.Secretary) return StatusCode(403);
        if (request is null || request.KonumTuru is not ("FAKULTE_ICI" or "FAKULTE_DISI") ||
            request.DevamYontemi != (request.KonumTuru == "FAKULTE_DISI" ? "IMZA" : "KAREKOD"))
            return BadRequest("Konum türü ve devam yöntemi eşleşmelidir.");
        try
        {
            var unit = await new ProgramUnitCreateService(db, accounts, access, clock)
                .CreateUpperAsync(request.Ad, request.BirimKodu, request.KonumAciklamasi,
                    request.KonumTuru == "FAKULTE_DISI", request.BolumKimligi,
                    request.SorumluPersonelKimligi, request.Donem,
                    request.BaslangicTarihi, request.BitisTarihi,
                    HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            return Created($"/api/v1/birimler/{unit.UnitId}/agac", Body(unit));
        }
        catch (ProgramUnitCreateFailure error) { return Failure(error); }
    }

    [HttpPost("{id:guid}/alt-birimler"), ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateChild(Guid id, [FromBody] ChildUnitCreateRequest? request)
    {
        if (access.Role != ProgramRoles.UnitResponsible) return StatusCode(403);
        if (request is null || request.KonumTuru is not ("FAKULTE_ICI" or "FAKULTE_DISI") ||
            request.DevamYontemi != (request.KonumTuru == "FAKULTE_DISI" ? "IMZA" : "KAREKOD") ||
            request.SorumluPersonelKimligi == Guid.Empty)
            return BadRequest("Alt birim konumu, devam yöntemi ve ilk sorumlu personeli zorunludur.");
        try
        {
            var unit = await new ProgramUnitCreateService(db, accounts, access, clock)
                .CreateChildAsync(id, request.Ad, request.BirimKodu,
                    request.KonumAciklamasi, request.Donem,
                    HttpContext.TraceIdentifier, HttpContext.RequestAborted,
                    outsideFaculty: request.KonumTuru == "FAKULTE_DISI",
                    responsibleStaffId: request.SorumluPersonelKimligi,
                    from: request.BaslangicTarihi, until: request.BitisTarihi);
            return Created($"/api/v1/birimler/{unit.UnitId}/agac", Body(unit));
        }
        catch (ProgramUnitCreateFailure error) { return Failure(error); }
    }

    private static UnitCreateResponse Body(ProgramUnitCreateResult unit) => new(
        unit.UnitId, unit.ParentUnitId, unit.Name, unit.Code,
        unit.Period, unit.From, unit.Until,
        unit.OutsideFaculty ? "FAKULTE_DISI" : "FAKULTE_ICI",
        unit.AttendanceMethod == "Signature" ? "IMZA" : "KAREKOD",
        unit.ResponsibleStaffId, unit.ResponsibleAssignmentId,
        unit.DepartmentStudentCount);

    private IActionResult Failure(ProgramUnitCreateFailure error) =>
        StatusCode(error.StatusCode, new ProblemDetails
        { Status = error.StatusCode, Title = error.Message });
}
