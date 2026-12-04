using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Controllers;

public sealed class ProgramStudentRegistrationController(
    ProgramDbContext db, ProgramAccess access, IDistributedCache cache, TimeProvider clock) : Controller
{
    private const int PageSize = 50;
    private const string PreviewPrefix = "program-student-import:";
    private const string Faculty = ProgramRoles.ProgramFaculty;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store, private";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (!await access.Load(HttpContext.Session))
        {
            context.Result = HttpMethods.IsGet(Request.Method)
                ? RedirectToAction("Index", "Iskur", new { tab = "login", redirect = Request.Path + Request.QueryString })
                : StatusCode(401);
            return;
        }
        if (access.Role != ProgramRoles.Secretary || access.Faculty != Faculty)
        {
            context.Result = StatusCode(403);
            return;
        }
        await next();
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? q, string? state, int year = 0, int page = 1)
    {
        if (q?.Length > 100 || year is < 0 or > 2100 || page is < 1 or > 10000) return BadRequest();
        q = q?.Trim() ?? "";
        state = state is "Pending" or "Inactive" or "ExistingStudent" or "AlreadyPending" ? state : "";
        var query = db.StudentRegistrationRows.AsNoTracking().Include(row => row.Batch)
            .Where(row => row.Batch.Faculty == Faculty);
        if (q.Length > 0) query = query.Where(row => row.FullName.Contains(q) || row.TcNo.Contains(q));
        if (state.Length > 0) query = query.Where(row => row.State == state);
        if (year > 0) query = query.Where(row => row.Start.Year == year);
        var total = await query.CountAsync(HttpContext.RequestAborted);
        var rows = await query.OrderByDescending(row => row.Batch.UploadedAt).ThenBy(row => row.SourceRow)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync(HttpContext.RequestAborted);
        var batches = await db.StudentRegistrationBatches.AsNoTracking()
            .Where(batch => batch.Faculty == Faculty)
            .OrderByDescending(batch => batch.UploadedAt).Take(20).ToListAsync(HttpContext.RequestAborted);
        var links = await ParticipationIds(rows);
        return View(new StudentRegistrationIndexPage(batches, rows, q, state, year, page, total, links));
    }

    [HttpGet]
    public IActionResult Template() => File(StudentRegistrationImportService.Template(),
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "ogrenci-kayit-sablonu.xlsx");

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateManual(StudentRegistrationManualInput input)
    {
        var row = StudentRegistrationImportService.ManualRow(input.FullName, input.TcNo,
            input.Department, input.Participation, input.Start);
        foreach (var error in row.Errors) ModelState.AddModelError(string.Empty, error);
        if (input.State is not ("Pending" or "Inactive"))
            ModelState.AddModelError(nameof(input.State), "Kimlik tamamlanacak veya Pasif durumunu seçiniz.");
        if (!ModelState.IsValid) return ManualError(input, 400);

        var cancellation = HttpContext.RequestAborted;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellation);
        var status = (await Statuses([row])).Single();
        if (status.State != "Pending")
        {
            ModelState.AddModelError(string.Empty, status.Message);
            return ManualError(input, 409);
        }

        var batch = new StudentRegistrationBatch
        {
            Faculty = Faculty, SourceFileName = StudentRegistrationBatch.ManualSource,
            UploadedBy = access.ActorId, UploadedAt = clock.GetUtcNow().UtcDateTime, RowCount = 1
        };
        batch.FileSha256 = Convert.ToHexString(SHA256.HashData(batch.Id.ToByteArray()));
        batch.Rows.Add(new StudentRegistrationRow
        {
            SourceRow = row.SourceRow, FullName = row.FullName, TcNo = row.TcNo,
            Department = row.Department, IsReserve = row.IsReserve, Start = row.Start!.Value,
            State = input.State!, ActiveKey = Key(row)
        });
        db.StudentRegistrationBatches.Add(batch);
        db.Audits.Add(new ProgramAudit
        {
            Faculty = Faculty, RequestId = HttpContext.TraceIdentifier, Actor = access.ActorId.ToString(),
            At = batch.UploadedAt, Action = "Manuel öğrenci kaydı eklendi", Record = batch.Id.ToString(),
            Detail = $"Durum={input.State}"
        });
        try
        {
            await db.SaveChangesAsync(cancellation);
            await tx.CommitAsync(cancellation);
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError(string.Empty, "Kayıt bu sırada başka bir işlemle değişti. Öğrenci kayıtlarını kontrol ediniz.");
            return ManualError(input, 409);
        }
        TempData["ProgramMessage"] = "Manuel öğrenci kaydı eklendi.";
        return RedirectToAction("Index", "Program", new { view = "registration" });
    }

    private ViewResult ManualError(StudentRegistrationManualInput input, int statusCode)
    {
        var result = View("Manual", input);
        result.StatusCode = statusCode;
        return result;
    }

    [HttpGet]
    public async Task<IActionResult> Detail(Guid id)
    {
        var batch = await db.StudentRegistrationBatches.AsNoTracking().Include(item => item.Rows)
            .SingleOrDefaultAsync(item => item.Id == id && item.Faculty == Faculty, HttpContext.RequestAborted);
        if (batch == null) return NotFound();
        batch.Rows = batch.Rows.OrderBy(row => row.SourceRow).ToList();
        return View(new StudentRegistrationDetailPage(batch, await ParticipationIds(batch.Rows)));
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> Preview(IFormFile? file)
    {
        if (file == null || Path.GetExtension(file.FileName).ToLowerInvariant() != ".xlsx" ||
            file.Length is < 1 or > StudentRegistrationImportService.MaximumFileBytes)
            return BadRequest("En fazla 2 MB boyutunda bir .xlsx dosyası seçiniz.");
        StudentRegistrationImportPreview parsed;
        try
        {
            using var stream = new MemoryStream();
            await file.CopyToAsync(stream, HttpContext.RequestAborted);
            parsed = StudentRegistrationImportService.Parse(stream.ToArray());
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or FormatException or OverflowException or
            ArgumentException or System.Xml.XmlException or DocumentFormat.OpenXml.Packaging.OpenXmlPackageException)
        {
            return BadRequest(ex is InvalidDataException ? ex.Message : "Excel dosyası okunamadı.");
        }
        var fileName = SafeFileName(file.FileName);
        var duplicate = await db.StudentRegistrationBatches.AsNoTracking()
            .Where(batch => batch.Faculty == Faculty && batch.FileSha256 == parsed.FileSha256)
            .Select(batch => (Guid?)batch.Id).SingleOrDefaultAsync(HttpContext.RequestAborted);
        var statuses = await Statuses(parsed.Rows);
        string? token = null;
        if (!parsed.HasErrors && duplicate == null)
        {
            token = Guid.NewGuid().ToString("N");
            var envelope = new CachedPreview(access.ActorId, Faculty, fileName, parsed, statuses);
            await cache.SetAsync(PreviewPrefix + token, JsonSerializer.SerializeToUtf8Bytes(envelope),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15) },
                HttpContext.RequestAborted);
        }
        return View(new StudentRegistrationPreviewPage(fileName, parsed.FileSha256, token,
            parsed.Rows.Zip(statuses, (row, status) => new StudentRegistrationPreviewLine(row, status)).ToArray(), duplicate));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Apply(string? token)
    {
        if (token == null || !Regex.IsMatch(token, "^[0-9a-f]{32}$", RegexOptions.CultureInvariant))
            return BadRequest("Önizleme süresi doldu. Dosyayı yeniden seçiniz.");
        var payload = await cache.GetAsync(PreviewPrefix + token, HttpContext.RequestAborted);
        if (payload == null) return BadRequest("Önizleme süresi doldu. Dosyayı yeniden seçiniz.");
        CachedPreview? preview;
        try { preview = JsonSerializer.Deserialize<CachedPreview>(payload); }
        catch (JsonException) { return BadRequest("Önizleme okunamadı. Dosyayı yeniden seçiniz."); }
        if (preview == null || preview.ActorId != access.ActorId || preview.Faculty != Faculty ||
            preview.Parsed.HasErrors || preview.Parsed.Rows.Count is < 1 or > StudentRegistrationImportService.MaximumRows ||
            preview.Statuses.Count != preview.Parsed.Rows.Count) return StatusCode(403);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, HttpContext.RequestAborted);
        var prior = await db.StudentRegistrationBatches.AsNoTracking()
            .Where(batch => batch.Faculty == Faculty && batch.FileSha256 == preview.Parsed.FileSha256)
            .Select(batch => (Guid?)batch.Id).SingleOrDefaultAsync(HttpContext.RequestAborted);
        if (prior != null) return Conflict("Bu dosya daha önce aktarıldı. Önceki aktarımı inceleyiniz.");
        var current = await Statuses(preview.Parsed.Rows);
        if (!current.Zip(preview.Statuses).All(pair => pair.First.State == pair.Second.State &&
                                                   pair.First.StudentId == pair.Second.StudentId))
            return Conflict("Önizlemeden sonra kayıtlar değişti. Dosyayı yeniden yükleyip durumu kontrol ediniz.");

        var batch = new StudentRegistrationBatch
        {
            Faculty = Faculty, SourceFileName = preview.FileName,
            FileSha256 = preview.Parsed.FileSha256, UploadedBy = access.ActorId,
            UploadedAt = clock.GetUtcNow().UtcDateTime, RowCount = preview.Parsed.Rows.Count
        };
        for (var i = 0; i < preview.Parsed.Rows.Count; i++)
        {
            var row = preview.Parsed.Rows[i];
            var status = current[i];
            batch.Rows.Add(new StudentRegistrationRow
            {
                SourceRow = row.SourceRow, FullName = row.FullName, TcNo = row.TcNo,
                Department = row.Department, Phone = row.Phone, IsReserve = row.IsReserve,
                Start = row.Start!.Value, Iban = row.Iban, State = status.State,
                StudentId = status.StudentId,
                ActiveKey = status.State == "Pending" ? Key(row) : null
            });
        }
        db.StudentRegistrationBatches.Add(batch);
        db.Audits.Add(new ProgramAudit
        {
            Faculty = Faculty, RequestId = HttpContext.TraceIdentifier, Actor = access.ActorId.ToString(),
            At = clock.GetUtcNow().UtcDateTime, Action = "Excel öğrenci kayıtları içe aktarıldı",
            Record = batch.Id.ToString(),
            Detail = $"Satır={batch.RowCount}; yeni={batch.Rows.Count(row => row.State == "Pending")}; mevcut={batch.Rows.Count(row => row.State == "ExistingStudent")}; tekrarlanan={batch.Rows.Count(row => row.State == "AlreadyPending")}; SHA256={batch.FileSha256}"
        });
        try
        {
            await db.SaveChangesAsync(HttpContext.RequestAborted);
            await tx.CommitAsync(HttpContext.RequestAborted);
        }
        catch (DbUpdateException)
        {
            return Conflict("Aktarım sırasında kayıt değişti veya dosya daha önce işlendi. Dosyayı yeniden kontrol ediniz.");
        }
        await cache.RemoveAsync(PreviewPrefix + token, HttpContext.RequestAborted);
        return RedirectToAction(nameof(Detail), new { id = batch.Id });
    }

    private async Task<List<StudentRegistrationRowStatus>> Statuses(IReadOnlyList<StudentRegistrationImportRow> rows)
    {
        var tcNumbers = rows.Where(row => row.Errors.Count == 0).Select(row => row.TcNo).Distinct().ToArray();
        var keys = rows.Where(row => row.Errors.Count == 0).Select(Key).Distinct().ToArray();
        var students = await db.Students.AsNoTracking().Where(student => tcNumbers.Contains(student.TcNo))
            .Select(student => new { student.Id, student.TcNo, student.Faculty, student.Name })
            .ToDictionaryAsync(student => student.TcNo, HttpContext.RequestAborted);
        var pending = await db.StudentRegistrationRows.AsNoTracking()
            .Where(row => row.ActiveKey != null && keys.Contains(row.ActiveKey))
            .Select(row => row.ActiveKey!).ToListAsync(HttpContext.RequestAborted);
        var pendingKeys = pending.ToHashSet(StringComparer.Ordinal);
        return rows.Select(row =>
        {
            if (row.Errors.Count > 0) return new StudentRegistrationRowStatus("Invalid", null, string.Join(" ", row.Errors));
            if (students.TryGetValue(row.TcNo, out var student))
                return new StudentRegistrationRowStatus("ExistingStudent",
                    student.Faculty == Faculty ? student.Id : null,
                    student.Faculty != Faculty ? "T.C. başka fakültede kayıtlı; kopya oluşturulmayacak." :
                    string.Equals(student.Name.Trim(), row.FullName, StringComparison.CurrentCultureIgnoreCase)
                        ? "Öğrenci sistemde kayıtlı; kopya oluşturulmayacak."
                        : "T.C. sistemde kayıtlı fakat ad soyad farklı; kopya oluşturulmayacak.");
            if (pendingKeys.Contains(Key(row)))
                return new StudentRegistrationRowStatus("AlreadyPending", null,
                    "Bu T.C. ve başlangıç yılı için bir hazırlık kaydı zaten var.");
            return new StudentRegistrationRowStatus("Pending", null,
                "Kimlik bilgileri tamamlanana kadar yalnız hazırlık listesinde tutulacak.");
        }).ToList();
    }

    private static string Key(StudentRegistrationImportRow row) => $"{row.Start!.Value.Year}:{row.TcNo}";

    private async Task<IReadOnlyDictionary<Guid, Guid>> ParticipationIds(IEnumerable<StudentRegistrationRow> rows)
    {
        var ids = rows.Where(row => row.StudentId != null).Select(row => row.StudentId!.Value)
            .Distinct().ToArray();
        if (ids.Length == 0) return new Dictionary<Guid, Guid>();
        var links = await db.Participations.AsNoTracking().Where(p => ids.Contains(p.StudentId))
            .Select(p => new { p.StudentId, p.Id, p.Start }).ToListAsync(HttpContext.RequestAborted);
        return links.GroupBy(p => p.StudentId).ToDictionary(group => group.Key,
            group => group.OrderByDescending(p => p.Start).First().Id);
    }

    private static string SafeFileName(string name)
    {
        var safe = Path.GetFileName(name).Trim();
        safe = new string(safe.Where(c => !char.IsControl(c)).ToArray());
        return safe.Length > 255 ? safe[..255] : safe;
    }

    private sealed record CachedPreview(Guid ActorId, string Faculty, string FileName,
        StudentRegistrationImportPreview Parsed, List<StudentRegistrationRowStatus> Statuses);
}
