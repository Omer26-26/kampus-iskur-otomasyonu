using Microsoft.AspNetCore.Http;

namespace IskurOtomasyonu.Services;

public static class TrainingDocumentFiles
{
    public const long MaximumBytes = 10 * 1024 * 1024;
    private static readonly byte[] Pdf = "%PDF-"u8.ToArray();
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static string? ValidateMetadata(IFormFile? file)
    {
        if (file is null) return null;
        if (file.Length is <= 0 or > MaximumBytes) return "Rapor dosyası boş olamaz ve 10 MB'ı aşamaz.";
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension is not (".pdf" or ".jpg" or ".jpeg" or ".png"))
            return "Rapor yalnız PDF, JPG veya PNG biçiminde yüklenebilir.";
        var name = SafeOriginalName(file.FileName);
        if (string.IsNullOrWhiteSpace(name) || name.Length > 200 || name.Any(char.IsControl))
            return "Rapor dosyasının adı geçersiz veya çok uzun.";
        return null;
    }

    public static async Task<bool> HasExpectedSignatureAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var header = new byte[8];
        await using var input = file.OpenReadStream();
        var count = 0;
        while (count < header.Length)
        {
            var read = await input.ReadAsync(header.AsMemory(count), cancellationToken);
            if (read == 0) break;
            count += read;
        }
        return extension switch
        {
            ".pdf" => count >= Pdf.Length && header.AsSpan(0, Pdf.Length).SequenceEqual(Pdf),
            ".png" => count >= Png.Length && header.SequenceEqual(Png),
            ".jpg" or ".jpeg" => count >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            _ => false
        };
    }

    public static string SafeOriginalName(string name) => Path.GetFileName(name.Replace('\\', '/'));

    public static string NewStoredName(string originalName)
        => Guid.NewGuid().ToString("N") + Path.GetExtension(originalName).ToLowerInvariant();

    public static bool IsSafeStoredName(string? name)
    {
        if (string.IsNullOrEmpty(name) || name.Length is < 36 or > 37) return false;
        var extension = Path.GetExtension(name);
        if (extension is not (".pdf" or ".jpg" or ".jpeg" or ".png")) return false;
        return name.AsSpan(0, 32).ToString().All(Uri.IsHexDigit)
               && name[32] == '.' && name == Path.GetFileName(name);
    }
}
