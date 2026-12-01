using System.Data;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public sealed record PlacementPilotManifest(string FileSha256,
    List<PlacementPilotManifestAccount> Accounts);
public sealed record PlacementPilotManifestAccount(int SourceOrdinal,
    string StudentNo, string PasswordHash);

public static class PlacementPilotManifestService
{
    public const int MaximumManifestBytes = 1024 * 1024;

    public static PlacementPilotManifest Parse(byte[] bytes)
    {
        if (bytes.Length is < 1 or > MaximumManifestBytes)
            throw new InvalidDataException("Manifest dosyası boş olamaz ve 1 MB'ı aşamaz.");
        PlacementPilotManifest? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<PlacementPilotManifest>(bytes,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (JsonException) { throw new InvalidDataException("Manifest JSON okunamadı."); }
        if (parsed == null || !ValidHash(parsed.FileSha256) || parsed.Accounts == null ||
            parsed.Accounts.Count is < 1 or > PlacementCohortImportService.MaximumRows ||
            parsed.Accounts.Any(a => a == null) ||
            parsed.Accounts.Select(a => a.SourceOrdinal).Distinct().Count() != parsed.Accounts.Count ||
            parsed.Accounts.Select(a => a.StudentNo).Distinct().Count() != parsed.Accounts.Count ||
            parsed.Accounts.Any(a => !ValidPilotAccount(a)))
            throw new InvalidDataException("Manifest satırları, geçici numaralar veya parola özetleri geçersiz.");
        return parsed;
    }

    public static async Task<int> PrepareAsync(ProgramDbContext db, ApplicationDbContext accounts,
        IConfiguration configuration, Guid batchId, PlacementPilotManifest manifest,
        Guid actorId, string requestId, DateTime now, CancellationToken cancellationToken = default)
    {
        PilotEnvironmentGuard.EnsureAllowed(configuration, accounts);
        if (!db.Database.IsSqlServer() ||
            db.Database.GetConnectionString() is not string programConnection ||
            accounts.Database.GetConnectionString() is not string accountConnection)
            throw new InvalidOperationException("Pilot aktarımı yalnız aynı SQL test veritabanında yapılabilir.");
        var programTarget = new SqlConnectionStringBuilder(programConnection);
        var accountTarget = new SqlConnectionStringBuilder(accountConnection);
        if (!string.Equals(programTarget.InitialCatalog, accountTarget.InitialCatalog, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(programTarget.DataSource, accountTarget.DataSource, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Pilot aktarım ve hesap veritabanları aynı hedef olmalıdır.");
        // Startup import wraps the source rows and hash manifest in one transaction.
        // Interactive preparation still owns its own serializable transaction.
        await using var tx = db.Database.CurrentTransaction == null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            : null;
        var batch = await db.PlacementCohortBatches.Include(b => b.Rows)
            .SingleOrDefaultAsync(b => b.Id == batchId, cancellationToken)
            ?? throw new InvalidDataException("Yerleştirme paketi bulunamadı.");
        if (!string.Equals(batch.FileSha256, manifest.FileSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Manifest başka bir kaynak dosyaya ait.");
        var entries = manifest.Accounts.ToDictionary(a => a.SourceOrdinal);
        if (entries.Count != batch.Rows.Count || batch.Rows.Any(r => !entries.ContainsKey(r.SourceNumber)))
            throw new InvalidDataException("Manifest tüm kaynak Sıra değerlerini içermelidir.");

        var newRows = batch.Rows.Where(r => r.PilotLoginId == null).ToArray();
        var newNumbers = newRows.Select(r => entries[r.SourceNumber].StudentNo).ToArray();
        var usedRows = await db.PlacementCohortRows.AsNoTracking()
            .Where(r => r.PilotLoginId != null && newNumbers.Contains(r.PilotLoginId))
            .Select(r => r.PilotLoginId).ToListAsync(cancellationToken);
        var usedAccounts = await accounts.Students.AsNoTracking()
            .Where(s => newNumbers.Contains(s.StudentNo)).Select(s => s.StudentNo)
            .ToListAsync(cancellationToken);
        if (usedRows.Count > 0 || usedAccounts.Count > 0)
            throw new InvalidDataException("Bir veya daha fazla geçici öğrenci numarası zaten kullanılıyor.");
        foreach (var row in batch.Rows)
        {
            var entry = entries[row.SourceNumber];
            if (row.PilotLoginId != null &&
                (row.PilotLoginId != entry.StudentNo || row.PilotPasswordHash != entry.PasswordHash))
                throw new InvalidDataException("Önceden hazırlanmış pilot bilgisi manifest ile uyuşmuyor.");
            if (row.PilotLoginId != null) continue;
            row.PilotLoginId = entry.StudentNo;
            row.PilotPasswordHash = entry.PasswordHash;
            row.IsPilot = true;
            row.PilotActive = false;
        }
        if (newRows.Length > 0) db.Audits.Add(new ProgramAudit
        {
            At = now, Actor = actorId.ToString(), Faculty = ProgramRoles.ProgramFaculty,
            RequestId = requestId, Action = "Pilot bilgileri hazırlandı",
            Record = batchId.ToString(),
            Detail = $"Hazır inaktif satır={batch.RowCount}; SHA256={batch.FileSha256}"
        });
        if (newRows.Length > 0) await db.SaveChangesAsync(cancellationToken);
        if (tx != null) await tx.CommitAsync(cancellationToken);
        return batch.RowCount;
    }

    private static bool ValidHash(string? hash) => hash?.Length == 64 && hash.All(Uri.IsHexDigit);

    private static bool ValidPilotAccount(PlacementPilotManifestAccount entry)
    {
        if (entry.SourceOrdinal is < 1 or > 150 ||
            entry.StudentNo != $"269901{entry.SourceOrdinal:000}" ||
            entry.PasswordHash == null || entry.PasswordHash.Length is < 70 or > 255) return false;
        var parts = entry.PasswordHash.Split('$');
        if (parts.Length != 3 || parts[0] != "PBKDF2") return false;
        try { return Convert.FromBase64String(parts[1]).Length == 16 &&
                     Convert.FromBase64String(parts[2]).Length == 32; }
        catch (FormatException) { return false; }
    }
}
