using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public static class PlacementCohortStageService
{
    public static async Task<(PlacementCohortBatch Batch, bool Created)> StageAsync(
        ProgramDbContext db, PlacementImportPreview preview, string period,
        string sourceFileName, Guid actorId, string requestId, DateTime uploadedAt,
        CancellationToken cancellationToken = default)
    {
        var existing = await db.PlacementCohortBatches.AsNoTracking()
            .SingleOrDefaultAsync(b => b.Period == period && b.FileSha256 == preview.FileSha256,
                cancellationToken);
        if (existing != null) return (existing, false);
        var safeName = Path.GetFileName(sourceFileName);
        var batch = new PlacementCohortBatch
        {
            Period = period,
            SourceFileName = safeName[..Math.Min(255, safeName.Length)],
            FileSha256 = preview.FileSha256,
            UploadedBy = actorId,
            UploadedAt = uploadedAt,
            RowCount = preview.Rows.Count,
            Rows = preview.Rows.Select(row => new PlacementCohortRow
            {
                SourceRow = row.SourceRow, SourceNumber = row.SourceNumber,
                FullName = row.FullName, Gender = row.Gender, SourcePlace = row.SourcePlace,
                Department = row.Department, ReviewNote = row.ReviewNote
            }).ToList()
        };
        db.PlacementCohortBatches.Add(batch);
        db.Audits.Add(new ProgramAudit
        {
            At = uploadedAt, Actor = actorId.ToString(), Faculty = ProgramRoles.ProgramFaculty,
            RequestId = requestId, Action = "Yerleştirme paketi yüklendi",
            Record = batch.Id.ToString(),
            Detail = $"Dönem={period}; SHA256={preview.FileSha256}; satır={batch.RowCount}"
        });
        await db.SaveChangesAsync(cancellationToken);
        return (batch, true);
    }
}
