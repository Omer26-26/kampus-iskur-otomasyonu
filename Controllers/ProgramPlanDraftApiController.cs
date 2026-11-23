using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace IskurOtomasyonu.Controllers;

public sealed record PlanDraftDayInput(DateOnly Tarih, string Dilim,
    TimeOnly Baslangic, TimeOnly Bitis);
public sealed record PlanDraftPutInput(IReadOnlyList<PlanDraftDayInput>? Gunler,
    IReadOnlyList<DateOnly>? Sinavlar, bool DersSinavBeyani, string? Aciklama);
public sealed record PlanEditRequestInput(string? Not);
public sealed record PlanCorrectionRequestInput(Guid TaslakKimligi);

[ApiController]
[Route("api/v1")]
public sealed class ProgramPlanDraftApiController(
    ProgramDbContext db, ApplicationDbContext accounts,
    ProgramAccess access, TimeProvider clock) : Controller
{
    private ProgramPlanSubmissionService Service => new(db, accounts, access, clock);

    public override async Task OnActionExecutionAsync(
        ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session))
        { context.Result = Unauthorized(); return; }
        if (access.Faculty != ProgramRoles.ProgramFaculty ||
            access.Role is not (ProgramRoles.Student or ProgramRoles.Secretary))
        { context.Result = StatusCode(StatusCodes.Status403Forbidden); return; }
        await next();
    }

    [HttpGet("katilimlar/{id:guid}/planlar/{yil:int}/{ay:int}")]
    public async Task<IActionResult> Read(Guid id, int yil, int ay,
        CancellationToken cancellationToken)
    {
        try
        {
            var state = await Service.ReadDraftAsync(id, yil, ay, cancellationToken);
            Response.Headers.ETag = state.ETag;
            return Ok(new { PlanKimligi = state.DraftId ?? state.PublishedPlanId,
                Surum = state.DraftId is null ? state.PlanVersion : state.DraftRevision,
                Durum = state.DraftId is null ? state.PlanState : "Taslak",
                GonderilmisPlanSurumu = state.PlanVersion,
                GonderilmisPlanDurumu = state.PlanState,
                GonderilmisPlanKimligi = state.PublishedPlanId,
                SeciliGunSayisi = state.Snapshot?.Days.Count ?? state.PublishedDays.Count,
                Gunler = state.Snapshot?.Days as object ?? state.PublishedDays,
                Sinavlar = state.Snapshot?.Exams ?? state.PublishedExams,
                Aciklama = state.Snapshot?.Explanation,
                DersSinavBeyani = state.Snapshot?.Declaration });
        }
        catch (ProgramPlanFailure error) { return Failure(error); }
    }

    [HttpGet("planlar/{id:guid}")]
    public async Task<IActionResult> ReadPublished(Guid id,
        CancellationToken cancellationToken)
    {
        try
        {
            var plan = await Service.ReadPublishedPlanAsync(id, cancellationToken);
            Response.Headers.ETag = $"\"p{plan.Version}\"";
            return Ok(new { PlanKimligi = plan.Id,
                KatilimKimligi = plan.ParticipationId,
                Yil = plan.Year, Ay = plan.Month, Surum = plan.Version,
                Durum = plan.State, SeciliGunSayisi = plan.Days.Count,
                Gunler = plan.Days, Sinavlar = plan.Exams });
        }
        catch (ProgramPlanFailure error) { return Failure(error); }
    }

    [HttpPut("katilimlar/{id:guid}/planlar/{yil:int}/{ay:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(Guid id, int yil, int ay,
        [FromBody] PlanDraftPutInput input, CancellationToken cancellationToken)
    {
        if (input.Gunler is null || input.Sinavlar is null || input.Aciklama is null)
            return Problem(statusCode: 400, detail: "Taslak alanları eksik.");
        var tag = Request.Headers.IfMatch.ToString();
        if (string.IsNullOrWhiteSpace(tag))
            return Problem(statusCode: 428, detail: "If-Match plan sürümü zorunludur.");
        try
        {
            var snapshot = new ProgramPlanDraftSnapshot(input.Gunler.Select(d =>
                new ProgramPlanDraftDay(d.Tarih, d.Dilim, d.Baslangic,
                    d.Bitis)).ToArray(), input.Sinavlar, input.DersSinavBeyani,
                input.Aciklama);
            var previous = await Service.ReadDraftAsync(id, yil, ay, cancellationToken);
            var state = await Service.SaveDraftAsync(id, yil, ay, snapshot, tag,
                HttpContext.TraceIdentifier, cancellationToken);
            Response.Headers.ETag = state.ETag;
            var body = new { PlanKimligi = state.DraftId, Surum = state.DraftRevision,
                Durum = "Taslak", SeciliGunSayisi = state.Snapshot?.Days.Count ?? 0,
                GonderilmisPlanSurumu = state.PlanVersion };
            return previous.DraftId is null
                ? Created($"/api/v1/katilimlar/{id}/planlar/{yil}/{ay}", body)
                : Ok(body);
        }
        catch (ProgramPlanFailure error) { return Failure(error); }
    }

    [HttpPost("planlar/{draftId:guid}/gonderimler"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(Guid draftId, CancellationToken cancellationToken)
    {
        var tag = Request.Headers.IfMatch.ToString();
        if (string.IsNullOrWhiteSpace(tag))
            return Problem(statusCode: 428, detail: "If-Match taslak sürümü zorunludur.");
        try
        {
            var result = await Service.SubmitDraftAsync(draftId, tag,
                HttpContext.TraceIdentifier, cancellationToken: cancellationToken);
            return Submitted(result);
        }
        catch (ProgramPlanFailure error) { return Failure(error); }
    }

    // The published approved plan stays effective until the secretary reviews
    // this proposed correction through the existing plan decision flow.
    [HttpPost("planlar/{id:guid}/duzeltme-talepleri"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Correct(Guid id,
        [FromBody] PlanCorrectionRequestInput input, CancellationToken cancellationToken)
    {
        var tag = Request.Headers.IfMatch.ToString();
        if (string.IsNullOrWhiteSpace(tag))
            return Problem(statusCode: 428, detail: "If-Match taslak sürümü zorunludur.");
        try
        {
            var result = await Service.SubmitDraftAsync(input.TaslakKimligi, tag,
                HttpContext.TraceIdentifier, requireApprovedCorrection: true,
                expectedPlanId: id,
                cancellationToken: cancellationToken);
            return Submitted(result);
        }
        catch (ProgramPlanFailure error) { return Failure(error); }
    }

    [HttpPost("planlar/{id:guid}/duzenleme-talepleri"), ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestEdit(Guid id,
        [FromBody] PlanEditRequestInput input, CancellationToken cancellationToken)
    {
        try
        {
            var result = await Service.RequestEditAsync(id, input.Not,
                HttpContext.TraceIdentifier, cancellationToken);
            return Created($"/api/v1/planlar/{result.PlanId}",
                new { PlanKimligi = result.PlanId, Surum = result.Version,
                    Durum = "Düzenleme İstendi" });
        }
        catch (ProgramPlanFailure error) { return Failure(error); }
    }

    private IActionResult Submitted(ProgramPlanSubmissionResult result) =>
        Created($"/api/v1/planlar/{result.PlanId}", new
        {
            PlanKimligi = result.PlanId, Surum = result.Version,
            Durum = result.State, SeciliGunSayisi = result.SelectedDays,
            DuzeltmeTalebiKimligi = result.ChangeRequestId
        });

    private IActionResult Failure(ProgramPlanFailure error) =>
        Problem(statusCode: error.StatusCode, detail: error.Message);
}
