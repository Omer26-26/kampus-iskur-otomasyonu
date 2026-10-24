using System.Text.Json;
using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

// Yalnızca bitirme projesi demosu: resmî başvuru/üniversite sistemi değildir.
public class ApplicationService(IWebHostEnvironment environment)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _root = Path.Combine(environment.ContentRootPath, "App_Data", "DemoApplications");
    private const long MaxFileBytes = 5 * 1024 * 1024;

    private string IndexPath => Path.Combine(_root, "applications.json");
    private string FilesPath => Path.Combine(_root, "files");

    public async Task<StudentApplication> GetOrCreateAsync(string email, string name)
    {
        await _gate.WaitAsync();
        try
        {
            var all = await ReadAllAsync();
            var item = all.FirstOrDefault(x => x.StudentEmail.Equals(email, StringComparison.OrdinalIgnoreCase));
            if (item != null) return item;
            item = new StudentApplication { StudentEmail = email.ToLowerInvariant(), StudentName = name };
            all.Add(item);
            await SaveAllAsync(all);
            return item;
        }
        finally { _gate.Release(); }
    }

    public async Task<IReadOnlyList<StudentApplication>> ListAsync()
    {
        await _gate.WaitAsync();
        try { return (await ReadAllAsync()).OrderByDescending(x => x.SubmittedAt ?? x.CreatedAt).ToList(); }
        finally { _gate.Release(); }
    }

    public async Task<StudentApplication?> FindAsync(Guid id)
    {
        await _gate.WaitAsync();
        try { return (await ReadAllAsync()).FirstOrDefault(x => x.Id == id); }
        finally { _gate.Release(); }
    }

    public async Task<string?> SetResidenceAsync(string email, string residenceType)
    {
        if (residenceType is not ("Dorm" or "Other")) return "Geçerli bir barınma durumu seçin.";
        return await ChangeAsync(email, app =>
        {
            if (app.Status is "Pending" or "Approved") return "İncelemedeki başvuru değiştirilemez.";
            app.ResidenceType = residenceType;
            ResetRejected(app);
            return null;
        });
    }

    public async Task<string?> UploadAsync(string email, string kind, IFormFile? file)
    {
        var requirement = ApplicationDocuments.Find(kind);
        if (requirement is null) return "Geçersiz belge türü.";
        if (file is null || file.Length == 0) return "Yüklemek için bir dosya seçin.";
        if (file.Length > MaxFileBytes) return "Dosya boyutu 5 MB'ı aşamaz.";

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension is not (".pdf" or ".png" or ".jpg" or ".jpeg"))
            return "Yalnızca PDF, PNG veya JPG dosyası yüklenebilir.";
        if (!await HasValidSignatureAsync(file, extension)) return "Dosya içeriği seçilen biçimle uyuşmuyor.";

        await _gate.WaitAsync();
        try
        {
            var all = await ReadAllAsync();
            var app = all.FirstOrDefault(x => x.StudentEmail.Equals(email, StringComparison.OrdinalIgnoreCase));
            if (app is null) return "Başvuru bulunamadı.";
            if (app.Status is "Pending" or "Approved") return "İncelemedeki başvuru değiştirilemez.";

            Directory.CreateDirectory(FilesPath);
            var storedName = Guid.NewGuid().ToString("N") + extension;
            var destination = Path.Combine(FilesPath, storedName);
            try
            {
                await using (var stream = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    await file.CopyToAsync(stream);

                var previous = app.Documents.FirstOrDefault(x => x.Kind == kind);
                if (previous != null)
                {
                    app.Documents.Remove(previous);
                    app.DocumentHistory.Add(previous);
                }
                app.Documents.Add(new UploadedApplicationDocument
                {
                    Kind = kind,
                    OriginalName = Path.GetFileName(file.FileName),
                    StoredName = storedName,
                    ContentType = extension switch { ".pdf" => "application/pdf", ".png" => "image/png", _ => "image/jpeg" },
                    Size = file.Length,
                    UploadedAt = DateTimeOffset.UtcNow
                });
                ResetRejected(app);
                await SaveAllAsync(all);
                return null;
            }
            catch
            {
                if (System.IO.File.Exists(destination)) System.IO.File.Delete(destination);
                throw;
            }
        }
        finally { _gate.Release(); }
    }

    public Task<string?> SubmitAsync(string email) => ChangeAsync(email, app =>
    {
        if (app.Status is "Pending" or "Approved") return "Bu başvuru zaten incelemede veya onaylandı.";
        if (!app.IsComplete) return "Başvuruyu göndermeden önce gerekli belgeleri tamamlayın.";
        app.Status = "Pending";
        app.SubmittedAt = DateTimeOffset.UtcNow;
        app.DecisionNote = null;
        app.DecidedAt = null;
        return null;
    });

    public async Task<string?> DecideAsync(Guid id, string decision, string? note, string? reviewer = null)
    {
        await _gate.WaitAsync();
        try
        {
            var all = await ReadAllAsync();
            var app = all.FirstOrDefault(x => x.Id == id);
            if (app is null) return "Başvuru bulunamadı.";
            if (app.Status != "Pending") return "Yalnızca bekleyen başvurular değerlendirilebilir.";
            if (decision is not ("Approved" or "Rejected")) return "Geçersiz karar.";
            if (decision == "Approved" && !app.IsComplete) return "Eksik veya düzeltme bekleyen belgeli başvuru onaylanamaz.";
            if (decision == "Rejected" && string.IsNullOrWhiteSpace(note)) return "Ret gerekçesi yazın.";
            app.Status = decision;
            if (decision == "Approved")
            {
                foreach (var document in app.Documents.Where(document => document.ReviewStatus == "Pending"))
                {
                    document.ReviewStatus = "Accepted";
                    document.ReviewedAt = DateTimeOffset.UtcNow;
                    document.ReviewedBy = reviewer;
                }
            }
            app.DecisionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim()[..Math.Min(note.Trim().Length, 500)];
            app.DecidedAt = DateTimeOffset.UtcNow;
            await SaveAllAsync(all);
            return null;
        }
        finally { _gate.Release(); }
    }

    public async Task<string?> ReviewDocumentAsync(Guid id, string kind, string decision, string? note, string reviewer)
    {
        if (ApplicationDocuments.Find(kind) is null || decision is not ("Accepted" or "Rejected")) return "Geçersiz belge kararı.";
        if (decision == "Rejected" && string.IsNullOrWhiteSpace(note)) return "Belge için düzeltme gerekçesi yazın.";
        await _gate.WaitAsync();
        try
        {
            var all = await ReadAllAsync();
            var app = all.FirstOrDefault(x => x.Id == id);
            if (app is null) return "Başvuru bulunamadı.";
            if (app.Status != "Pending") return "Yalnızca incelemedeki belgeler değerlendirilebilir.";
            var document = app.Documents.FirstOrDefault(x => x.Kind == kind);
            if (document is null) return "Belge bulunamadı.";
            if (document.ReviewStatus != "Pending") return "Bu belge için karar zaten kaydedildi.";
            document.ReviewStatus = decision;
            document.ReviewNote = decision == "Rejected" ? note!.Trim()[..Math.Min(note.Trim().Length, 500)] : null;
            document.ReviewedBy = reviewer;
            document.ReviewedAt = DateTimeOffset.UtcNow;
            if (decision == "Rejected")
            {
                app.Status = "Rejected";
                app.DecisionNote = $"{ApplicationDocuments.Find(kind)!.Title}: {document.ReviewNote}";
                app.DecidedAt = DateTimeOffset.UtcNow;
            }
            await SaveAllAsync(all);
            return null;
        }
        finally { _gate.Release(); }
    }

    public string? ResolveFile(UploadedApplicationDocument document)
    {
        var path = Path.Combine(FilesPath, document.StoredName);
        return Path.GetFullPath(path).StartsWith(Path.GetFullPath(FilesPath) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            && System.IO.File.Exists(path) ? path : null;
    }

    private async Task<string?> ChangeAsync(string email, Func<StudentApplication, string?> change)
    {
        await _gate.WaitAsync();
        try
        {
            var all = await ReadAllAsync();
            var app = all.FirstOrDefault(x => x.StudentEmail.Equals(email, StringComparison.OrdinalIgnoreCase));
            if (app is null) return "Başvuru bulunamadı.";
            var error = change(app);
            if (error is null) await SaveAllAsync(all);
            return error;
        }
        finally { _gate.Release(); }
    }

    private async Task<List<StudentApplication>> ReadAllAsync()
    {
        if (!System.IO.File.Exists(IndexPath)) return [];
        await using var stream = System.IO.File.OpenRead(IndexPath);
        return await JsonSerializer.DeserializeAsync<List<StudentApplication>>(stream) ?? [];
    }

    private async Task SaveAllAsync(List<StudentApplication> all)
    {
        Directory.CreateDirectory(_root);
        var temp = IndexPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await JsonSerializer.SerializeAsync(stream, all);
            System.IO.File.Move(temp, IndexPath, true);
        }
        finally { if (System.IO.File.Exists(temp)) System.IO.File.Delete(temp); }
    }

    private static async Task<bool> HasValidSignatureAsync(IFormFile file, string extension)
    {
        var header = new byte[8];
        await using var stream = file.OpenReadStream();
        var read = 0;
        while (read < header.Length)
        {
            var count = await stream.ReadAsync(header.AsMemory(read));
            if (count == 0) break;
            read += count;
        }
        return extension switch
        {
            ".pdf" => read >= 5 && header.AsSpan(0, 5).SequenceEqual("%PDF-"u8),
            ".png" => read >= 8 && header.AsSpan().SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            _ => read >= 3 && header[0] == 255 && header[1] == 216 && header[2] == 255
        };
    }

    private static void ResetRejected(StudentApplication app)
    {
        if (app.Status != "Rejected") return;
        app.Status = "Draft";
        app.DecisionNote = null;
        app.DecidedAt = null;
    }
}
