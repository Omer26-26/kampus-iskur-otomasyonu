using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class ProgramTasksApiController(
    ProgramDbContext db, ProgramAccess access, TimeProvider clock) : Controller
{
    private ProgramTaskService Tasks => new(db, access, clock);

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

    [HttpGet("katilimlar/{id:guid}/gorevler")]
    public async Task<IActionResult> List(Guid id)
    {
        try
        {
            var tasks = await Tasks.ListAsync(id, HttpContext.RequestAborted);
            return Ok(tasks.Select(MapTask).ToList());
        }
        catch (ProgramTaskFailure error) { return Error(error); }
    }

    [HttpPost("katilimlar/{id:guid}/gorevler")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Guid id,
        [FromBody] ProgramTaskCreateRequest? request)
    {
        if (request is null) return BadRequest("Görev bilgileri gereklidir.");
        try
        {
            var task = await Tasks.CreateAsync(id, request.Aciklama,
                request.SonTarih, HttpContext.TraceIdentifier, HttpContext.RequestAborted);
            return StatusCode(201, MapTask(task));
        }
        catch (ProgramTaskFailure error) { return Error(error); }
    }

    [HttpPatch("gorevler/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(Guid id,
        [FromBody] ProgramTaskUpdateRequest? request)
    {
        if (request is null) return BadRequest("Güncelleme bilgileri gereklidir.");
        var updatesDetails = request.Aciklama is not null || request.SonTarih is not null;
        var updatesEvaluation = request.Tamamlandi is not null || request.Not is not null;
        if (updatesDetails && updatesEvaluation)
            return BadRequest("Açıklama/tarih ve değerlendirme tek istekte değiştirilemez.");
        if (!updatesDetails && !updatesEvaluation)
            return BadRequest("Değiştirilecek alan bulunamadı.");
        try
        {
            ProgramTask task;
            if (updatesEvaluation)
            {
                if (request.Gerekce is not null)
                    return BadRequest("Değerlendirme notunu not alanında gönderiniz.");
                await Tasks.EvaluateAsync(id, request.Not, request.Tamamlandi,
                    HttpContext.TraceIdentifier, HttpContext.RequestAborted);
                task = await db.Tasks.AsNoTracking().Include(t => t.Evaluations)
                    .SingleAsync(t => t.Id == id, HttpContext.RequestAborted);
            }
            else
            {
                task = await Tasks.UpdateAsync(id, request.Aciklama,
                    request.SonTarih, request.Gerekce, HttpContext.TraceIdentifier,
                    HttpContext.RequestAborted);
            }
            return Ok(MapTask(task));
        }
        catch (ProgramTaskFailure error) { return Error(error); }
    }

    [HttpPost("gorevler/{id:guid}/degerlendirmeler")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Evaluate(Guid id,
        [FromBody] ProgramTaskEvaluationRequest? request)
    {
        if (request is null) return BadRequest("Değerlendirme bilgileri gereklidir.");
        try
        {
            var evaluation = await Tasks.EvaluateAsync(id,
                request.Not, request.Tamamlandi, HttpContext.TraceIdentifier,
                HttpContext.RequestAborted);
            return StatusCode(201, new ProgramTaskEvaluationResponse(
                evaluation.Id, evaluation.TaskId, evaluation.By,
                evaluation.At, evaluation.Note, evaluation.Completed));
        }
        catch (ProgramTaskFailure error) { return Error(error); }
    }

    private static ProgramTaskResponse MapTask(ProgramTask task) => new(
        task.Id, task.ParticipationId, task.Description, task.Due,
        task.Completed, task.CompletedAt, task.AssignedBy, task.AssignedAt,
        task.Evaluations.OrderBy(e => e.At).ThenBy(e => e.Id)
            .Select(e => new ProgramTaskEvaluationResponse(
                e.Id, e.TaskId, e.By, e.At, e.Note, e.Completed)).ToList());

    private IActionResult Error(ProgramTaskFailure error) =>
        StatusCode(error.StatusCode, new ProblemDetails
        { Status = error.StatusCode, Title = error.Message });
}

public sealed class ProgramTaskCreateRequest
{
    public string? Aciklama { get; set; }
    public DateOnly SonTarih { get; set; }
}

public sealed class ProgramTaskUpdateRequest
{
    public string? Aciklama { get; set; }
    public DateOnly? SonTarih { get; set; }
    public string? Gerekce { get; set; }
    public bool? Tamamlandi { get; set; }
    public string? Not { get; set; }
}

public sealed class ProgramTaskEvaluationRequest
{
    public string? Not { get; set; }
    public bool? Tamamlandi { get; set; }
}

public sealed record ProgramTaskResponse(Guid GorevKimligi, Guid KatilimKimligi,
    string Aciklama, DateOnly SonTarih, bool Tamamlandi,
    DateTime? TamamlanmaZamani, Guid AtayanKimligi, DateTime AtanmaZamani,
    IReadOnlyList<ProgramTaskEvaluationResponse> Degerlendirmeler);

public sealed record ProgramTaskEvaluationResponse(Guid DegerlendirmeKimligi,
    Guid GorevKimligi, Guid DegerlendirenKimligi, DateTime Zaman,
    string Not, bool Tamamlandi);
