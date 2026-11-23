using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace IskurOtomasyonu.Controllers;

public sealed record WeeklyLeaveCorrectionInput(DateOnly KorunacakTarih,
    string? Gerekce, IReadOnlyList<WeeklyLeavePlanVersion>? PlanSurumleri);

[ApiController]
[Route("api/v1/katilimlar")]
public sealed class ProgramWeeklyLeaveCorrectionApiController(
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
        { context.Result = StatusCode(StatusCodes.Status403Forbidden); return; }
        await next();
    }

    [HttpPost("{id:guid}/haftalik-izin-duzeltmeleri"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Resolve(Guid id,
        [FromBody] WeeklyLeaveCorrectionInput input,
        CancellationToken cancellationToken)
    {
        if (input.PlanSurumleri is null || input.PlanSurumleri.Count == 0)
            return Problem(statusCode: 428,
                detail: "Etkilenen planların kimliği ve güncel sürümü zorunludur.");
        try
        {
            var result = await new ProgramWeeklyLeaveCorrectionService(
                db, accounts, access, clock).ResolveAsync(id, input.KorunacakTarih,
                    input.Gerekce, input.PlanSurumleri,
                    HttpContext.TraceIdentifier, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, new
            {
                KatilimKimligi = result.ParticipationId,
                HaftaBaslangici = result.WeekStart,
                KorunanTarih = result.KeptDate,
                KaldirilanTarihler = result.RemovedDates,
                IadeEdilenIzinGunu = result.RefundedDays,
                OncekiIzinBakiyesi = result.PreviousBalance,
                YeniIzinBakiyesi = result.NewBalance,
                PlanSurumleri = result.PlanVersions,
                ProgramTarihiSayisiOnce = result.ProgramDatesBefore,
                ProgramTarihiSayisiSonra = result.ProgramDatesAfter
            });
        }
        catch (WeeklyLeaveCorrectionFailure error)
        { return Problem(statusCode: error.StatusCode, detail: error.Message); }
    }
}
