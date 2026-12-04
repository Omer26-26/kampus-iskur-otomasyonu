using System.Data;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using PdfSharp.Pdf.IO;

namespace IskurOtomasyonu.Services;

public sealed class ProgramSignedAttendanceDocumentService(
    ProgramDbContext db, ApplicationDbContext accounts, ProgramAccess access, TimeProvider clock)
{
    public const int MaxPdfBytes = 10 * 1024 * 1024;
    private ProgramSignatureMonthService Sheets => new(db, accounts, access, clock);

    public async Task<ProgramSignatureMonthDocumentStatus?> GetStatusAsync(
        ProgramSignatureMonthPage sheet, CancellationToken cancellationToken)
    {
        if (!sheet.HasWholeMonthAuthority || sheet.SelectedUnit is null || !CanReadFullDocument)
            return null;

        var revisions = Revisions(sheet.SelectedUnit.Id, sheet.Year, sheet.Month).AsNoTracking();
        var current = await revisions.OrderByDescending(d => d.Revision)
            .Select(d => new ProgramSignatureMonthDocumentStatus(d.Id, d.FileName, d.State, d.Revision,
                d.SubmittedAt, d.ReviewedAt, d.ReviewReason, null) { SubmittedBy = d.SubmittedBy })
            .FirstOrDefaultAsync(cancellationToken);
        if (current is null || current.Revision == 1) return current;

        var priorReason = await revisions.Where(d => d.Revision < current.Revision &&
                d.State == ProgramSignedAttendanceDocument.NeedsCorrection)
            .OrderByDescending(d => d.Revision).Select(d => d.ReviewReason)
            .FirstOrDefaultAsync(cancellationToken);
        return current with { PreviousCorrectionReason = priorReason };
    }

    public async Task UploadAsync(Guid unitId, int year, int month, IFormFile? file,
        string requestId, CancellationToken cancellationToken)
    {
        if (access.Role != ProgramRoles.UnitResponsible || access.Faculty != ProgramRoles.ProgramFaculty)
            throw new SignatureEvidenceFailure(403, "Bu föye imzalı belge yükleme yetkiniz yok.");

        var currentDay = ProgramRules.Today(clock.GetUtcNow());
        if (new DateOnly(year, month, 1) > new DateOnly(currentDay.Year, currentDay.Month, 1))
            throw new SignatureEvidenceFailure(400, "Gelecek aylar için imzalı belge yüklenemez.");

        var content = await ReadPdfAsync(file, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var sheet = await Sheets.LoadAsync(year, month, unitId, cancellationToken);
        if (!sheet.HasWholeMonthAuthority || sheet.SelectedUnit?.Id != unitId)
            throw new SignatureEvidenceFailure(403, "Belge yüklemek için seçilen birimde ayın tamamını kapsayan yetki gerekir.");
        if (sheet.Rows.Count == 0)
            throw new SignatureEvidenceFailure(400, "Bu ay için imzalı belgeye alınacak onaylı çalışma günü bulunmuyor.");

        var current = await Revisions(unitId, year, month).AsNoTracking()
            .OrderByDescending(d => d.Revision).Select(d => new { d.State, d.Revision })
            .FirstOrDefaultAsync(cancellationToken);
        if (current is not null && current.State != ProgramSignedAttendanceDocument.NeedsCorrection)
            throw new SignatureEvidenceFailure(409, "Bu ayın belgesi zaten incelemeye gönderildi veya onaylandı.");

        var revision = (current?.Revision ?? 0) + 1;
        var document = new ProgramSignedAttendanceDocument
        {
            UnitId = unitId, Year = year, Month = month, Revision = revision,
            FileName = $"imzali-devam-{unitId:N}-{year:D4}-{month:D2}-v{revision}.pdf",
            Content = content, SubmittedBy = access.ActorId, SubmittedAt = clock.GetUtcNow()
        };
        db.SignedAttendanceDocuments.Add(document);
        AddAudit(document, "İmzalı devam belgesi incelemeye gönderildi", requestId);
        await SaveAsync(transaction, cancellationToken);
    }

    public async Task<SignedAttendancePeriod> ReviewAsync(Guid documentId, string? decision,
        string? reason, string requestId, CancellationToken cancellationToken)
    {
        if (access.Role != ProgramRoles.Secretary || access.Faculty != ProgramRoles.ProgramFaculty)
            throw new SignatureEvidenceFailure(403, "İmzalı devam belgesini inceleme yetkiniz yok.");
        if (decision is not ("approve" or "correct"))
            throw new SignatureEvidenceFailure(400, "Onay veya düzeltme kararı seçiniz.");
        reason = reason?.Trim();
        if (decision == "correct" && (string.IsNullOrWhiteSpace(reason) || reason.Length > 1000))
            throw new SignatureEvidenceFailure(400, "Düzeltme için en fazla 1000 karakterlik bir gerekçe giriniz.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var document = await db.SignedAttendanceDocuments.SingleOrDefaultAsync(d => d.Id == documentId &&
            d.Unit.Faculty == access.Faculty && d.Unit.OutsideFaculty &&
            d.Unit.AttendanceMethod == "Signature", cancellationToken);
        if (document is null) throw new SignatureEvidenceFailure(404, "İmzalı devam belgesi bulunamadı.");
        if (document.SubmittedBy == access.ActorId)
            throw new SignatureEvidenceFailure(403, "Kendi gönderdiğiniz belgeyi inceleyemezsiniz.");
        if (document.State != ProgramSignedAttendanceDocument.Pending ||
            await Revisions(document.UnitId, document.Year, document.Month)
                .AnyAsync(d => d.Revision > document.Revision, cancellationToken))
            throw new SignatureEvidenceFailure(409, "Belgenin durumu değişti. Güncel belgeyi yeniden inceleyiniz.");

        document.State = decision == "approve" ? ProgramSignedAttendanceDocument.Approved : ProgramSignedAttendanceDocument.NeedsCorrection;
        document.ReviewReason = decision == "correct" ? reason : null;
        document.ReviewedAt = clock.GetUtcNow();
        document.ReviewedBy = access.ActorId;
        AddAudit(document, decision == "approve" ? "İmzalı devam belgesi onaylandı" :
            "İmzalı devam belgesi için düzeltme istendi", requestId);
        await SaveAsync(transaction, cancellationToken);
        return new(document.UnitId, document.Year, document.Month);
    }

    public async Task<SignatureDocumentResult> DownloadAsync(Guid documentId, CancellationToken cancellationToken)
    {
        if (!CanReadFullDocument) throw new SignatureEvidenceFailure(403, "İmzalı belgeyi indirme yetkiniz yok.");
        var document = await db.SignedAttendanceDocuments.AsNoTracking()
            .Where(d => d.Id == documentId && d.Unit.Faculty == access.Faculty &&
                d.Unit.OutsideFaculty && d.Unit.AttendanceMethod == "Signature")
            .Select(d => new { d.UnitId, d.Year, d.Month }).SingleOrDefaultAsync(cancellationToken);
        if (document is null) throw new SignatureEvidenceFailure(404, "İmzalı devam belgesi bulunamadı.");

        if (access.Role == ProgramRoles.UnitResponsible)
        {
            var sheet = await Sheets.LoadAsync(document.Year, document.Month, document.UnitId, cancellationToken);
            if (!sheet.HasWholeMonthAuthority || sheet.SelectedUnit?.Id != document.UnitId)
                throw new SignatureEvidenceFailure(403, "İmzalı belge seçili ayda yetki alanınızın dışında.");
        }

        return await db.SignedAttendanceDocuments.AsNoTracking().Where(d => d.Id == documentId)
            .Select(d => new SignatureDocumentResult(d.Content, d.FileName))
            .SingleAsync(cancellationToken);
    }

    private bool CanReadFullDocument => (access.Role is ProgramRoles.UnitResponsible or ProgramRoles.Secretary) &&
        access.Faculty == ProgramRoles.ProgramFaculty;

    private IQueryable<ProgramSignedAttendanceDocument> Revisions(Guid unitId, int year, int month) =>
        db.SignedAttendanceDocuments.Where(d => d.UnitId == unitId && d.Year == year && d.Month == month);

    private static async Task<byte[]> ReadPdfAsync(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length is < 1 or > MaxPdfBytes ||
            !string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
            throw new SignatureEvidenceFailure(400, "En fazla 10 MB boyutunda bir PDF seçiniz.");

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();
        if (bytes.Length > MaxPdfBytes || !HasPdfEnvelope(bytes))
            throw new SignatureEvidenceFailure(400, "Dosyanın içeriği geçerli bir PDF ile uyuşmuyor.");
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            using var pdf = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
            if (pdf.PageCount == 0)
                throw new SignatureEvidenceFailure(400, "PDF en az bir sayfa içermelidir.");
        }
        catch (Exception error) when (error is PdfReaderException or IOException or FormatException or
            InvalidOperationException or ArgumentException or NotSupportedException or OverflowException)
        {
            throw new SignatureEvidenceFailure(400, "PDF okunamadı. Dosyayı yeniden dışa aktarın ve parola korumasını kaldırın.");
        }
        return bytes;
    }

    private static bool HasPdfEnvelope(byte[] bytes)
    {
        if (!bytes.AsSpan().StartsWith("%PDF-"u8)) return false;
        var tail = bytes.AsSpan(Math.Max(0, bytes.Length - 1024));
        var end = tail.LastIndexOf("%%EOF"u8);
        if (end < 0 || tail[..end].LastIndexOf("startxref"u8) < 0) return false;
        foreach (var remaining in tail[(end + 5)..])
            if (remaining is not (0 or 9 or 10 or 12 or 13 or 32)) return false;
        return true;
    }

    private async Task SaveAsync(IDbContextTransaction transaction, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception error) when (error is DbUpdateException || error is SqlException { Number: 1205 })
        {
            db.ChangeTracker.Clear();
            throw new SignatureEvidenceFailure(409, "Belge aynı anda değişti. Sayfayı yenileyip tekrar deneyiniz.");
        }
    }

    private void AddAudit(ProgramSignedAttendanceDocument document, string action, string requestId) =>
        db.Audits.Add(new ProgramAudit
        {
            At = clock.GetUtcNow().UtcDateTime, Actor = access.ActorId.ToString(),
            Faculty = ProgramRoles.ProgramFaculty, RequestId = requestId, Action = action,
            Record = document.Id.ToString(),
            Detail = $"Birim={document.UnitId}; Ay={document.Year:D4}-{document.Month:D2}; Sürüm={document.Revision}"
        });
}

public sealed record SignedAttendancePeriod(Guid UnitId, int Year, int Month);
