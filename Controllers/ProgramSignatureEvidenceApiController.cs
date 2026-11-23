using IskurOtomasyonu.Data;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace IskurOtomasyonu.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class ProgramSignatureEvidenceApiController(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock,
    ILogger<ProgramSignatureEvidenceApiController> logger) : Controller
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

    [HttpGet("birimler/{id:guid}/imza-foyu")]
    public async Task<IActionResult> Print(Guid id,
        [FromQuery(Name = "tarih")] DateOnly? tarih)
    {
        if (tarih is null) return BadRequest("İmza föyü için tarih gereklidir.");
        try
        {
            var document = await new ProgramSignatureEvidenceService(db, access, clock, logger)
                .PrintAsync(id, tarih.Value, HttpContext.RequestAborted);
            return File(document.Bytes, SignatureSheetDocument.ContentType,
                document.FileName);
        }
        catch (SignatureEvidenceFailure error)
        {
            return Error(error);
        }
    }

    [HttpPost("plan-gunleri/{id:guid}/imza-olaylari")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Record(Guid id,
        [FromBody] ProgramSignatureEvidenceRequest? request)
    {
        if (request is null) return BadRequest("İmza bilgileri gereklidir.");
        try
        {
            var result = await new ProgramSignatureEvidenceService(db, access, clock, logger)
                .RecordAsync(id, request.BirimKimligi, request.Tur,
                    request.ImzaSaati, request.Not, HttpContext.TraceIdentifier,
                    HttpContext.RequestAborted);
            return StatusCode(201, new ProgramSignatureEvidenceResponse(
                result.EventId, result.PlannedDayId, result.UnitId,
                result.Date, result.Kind, result.SignedAt, result.RecordedBy,
                result.SheetReference, result.EvidenceStatus, false));
        }
        catch (SignatureEvidenceFailure error)
        {
            return Error(error);
        }
    }

    private IActionResult Error(SignatureEvidenceFailure error) =>
        StatusCode(error.StatusCode, new ProblemDetails
        {
            Status = error.StatusCode,
            Title = error.Message
        });
}

public sealed class ProgramSignatureEvidenceRequest
{
    public Guid BirimKimligi { get; set; }
    public string? Tur { get; set; }
    public TimeOnly ImzaSaati { get; set; }
    public string? Not { get; set; }
}

public sealed record ProgramSignatureEvidenceResponse(Guid ImzaOlayiKimligi,
    Guid PlanGunuKimligi, Guid BirimKimligi, DateOnly Tarih, string Tur,
    DateTimeOffset ImzaZamani, Guid KaydedenKimligi, string FoyReferansi,
    string ImzaDurumu, bool NihaiDevamKarari);
