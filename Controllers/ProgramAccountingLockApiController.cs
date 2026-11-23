using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

public sealed record AccountingCloseCreateInput(int Yil, int Ay, string? Gerekce);

// The existing MVC close button and this route use the exact same snapshot
// builder and serializable lock transaction in ProgramAccountingService.
[ApiController]
[Route("api/v1/puantaj-surumleri")]
public sealed class ProgramAccountingLockApiController(
    ProgramDbContext db, ApplicationDbContext accounts,
    ProgramAccess access, TimeProvider clock) : Controller
{
    private bool Authorized => access.Role == ProgramRoles.Secretary &&
        access.Faculty == ProgramRoles.ProgramFaculty;

    public override async Task OnActionExecutionAsync(
        ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session))
        { context.Result = Unauthorized(); return; }
        if (!Authorized)
        { context.Result = StatusCode(StatusCodes.Status403Forbidden); return; }
        await next();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([FromBody] AccountingCloseCreateInput input,
        CancellationToken cancellationToken)
    {
        if (input.Yil is < 2000 or > 2100 || input.Ay is < 1 or > 12 ||
            string.IsNullOrWhiteSpace(input.Gerekce) ||
            input.Gerekce.Trim().Length is < 10 or > 1000)
            return Problem(statusCode: 400,
                detail: "Geçerli ay ve 10–1000 karakterlik kapanış gerekçesi giriniz.");
        try
        {
            var close = await new ProgramAccountingService(db, accounts, clock)
                .LockAsync(input.Yil, input.Ay, input.Gerekce, access.ActorId,
                    cancellationToken);
            return Created($"/api/v1/puantaj-surumleri/{close.Id}", Summary(close));
        }
        catch (AccountingValidationException error)
        {
            var problem = new ProblemDetails
            {
                Status = 409, Title = "Puantaj kilitlenemedi",
                Detail = error.Message
            };
            problem.Extensions["kontroller"] = error.Issues.Select(issue => new
            {
                KatilimKimligi = issue.ParticipationId,
                OgrenciAdi = issue.StudentName,
                Aciklama = issue.Message
            }).Take(100).ToArray();
            return new ObjectResult(problem) { StatusCode = 409,
                ContentTypes = { "application/problem+json" } };
        }
        catch (InvalidDataException error)
        { return Problem(statusCode: 409, detail: error.Message); }
        catch (DbUpdateException)
        { return Problem(statusCode: 409,
            detail: "Eşzamanlı ay kapanışı oluştu. Dönemi yenileyiniz."); }
        catch (SqlException error) when (error.Number == 1205)
        { return Problem(statusCode: 409,
            detail: "Eşzamanlı ay kapanışı oluştu. Dönemi yenileyiniz."); }
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Read(Guid id, CancellationToken cancellationToken)
    {
        var close = await db.MonthlyCloses.AsNoTracking()
            .Where(c => c.Id == id && c.Faculty == ProgramRoles.ProgramFaculty &&
                c.State == "Locked")
            .Select(c => new
            {
                c.Id, c.Year, c.Month, c.Version, c.PreviousVersionId,
                c.LockedAt, c.Reason, c.SourceSha256,
                RowCount = c.Rows.Count
            }).SingleOrDefaultAsync(cancellationToken);
        if (close is null) return NotFound();
        return Ok(new ProgramApiCloseVersion(close.Id, close.Year, close.Month,
            close.Version, close.PreviousVersionId, close.LockedAt,
            close.Reason, close.SourceSha256, close.RowCount));
    }

    private static ProgramApiCloseVersion Summary(ProgramMonthlyClose close) =>
        new(close.Id, close.Year, close.Month, close.Version,
            close.PreviousVersionId, close.LockedAt, close.Reason,
            close.SourceSha256, close.Rows.Count);
}
