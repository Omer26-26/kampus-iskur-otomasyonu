using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

public class RegistrationService(MemberService members, ISupabaseService storage)
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, SemaphoreSlim> Gates = new();
    public async Task<IDisposable> LockAsync(string tcNo)
    {
        var gate = Gates.GetOrAdd(tcNo, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync();
        return new GateLease(gate);
    }
    private sealed class GateLease(SemaphoreSlim gate) : IDisposable
    {
        public void Dispose() => gate.Release();
    }
    public static Dictionary<string, string> Required(string type)
    {
        var required = new Dictionary<string, string>
        {
            ["ogrenci_belgesi"] = "Öğrenci Belgesi", ["kimlik_fotokopisi"] = "Kimlik Fotokopisi",
            ["adli_sicil"] = "Adli Sicil Kaydı", ["iban_belgesi"] = "Banka IBAN Belgesi",
            ["yerlesim_yeri"] = "Yerleşim Yeri Belgesi", ["sgk_dokumu"] = "SGK Hizmet Dökümü",
            ["saglik_raporu"] = "Sağlık Raporu", ["taahhutname"] = "İmzalı Katılımcı Taahhütnamesi"
        };
        if (type == "YURTTA_KALMAYAN")
        {
            // Mevcut evrak formunda katılımcının SGK dökümü hane belgeleriyle birlikte istenir.
            required.Remove("sgk_dokumu");
            required.Remove("saglik_raporu");
            required["nufus_kayit"] = "Nüfus Kayıt Örneği";
            required["ayni_hanede_ikamet"] = "Aynı Hanede İkamet Eden Kişi Belgesi";
            required["sgk_dokumu_hane"] = "Hane Bireyleri SGK Dökümleri";
            required["hane_gelir_beyani"] = "Hane Gelir Beyanı Belgeleri";
        }
        return required;
    }
    public static bool Complete(ApplicationEntity app, IEnumerable<ApplicationDocumentEntity> documents)
        => Required(app.ApplicationType).Keys.All(key => documents.Any(d => d.DocumentCategory == key && d.FileSize > 0));
    public static string? ValidateFile(IFormFile file)
    {
        if (file.Length == 0 || file.Length > 10 * 1024 * 1024) return "Her dosya 10 MB veya daha küçük ve boş olmayan bir dosya olmalıdır.";
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!new[] { ".pdf", ".jpg", ".jpeg", ".png" }.Contains(extension)) return "Yalnızca PDF, JPG ve PNG dosyaları yüklenebilir.";
        using var stream = file.OpenReadStream();
        Span<byte> bytes = stackalloc byte[8];
        var count = stream.Read(bytes);
        var valid = extension == ".pdf" ? count >= 5 && bytes[..5].SequenceEqual("%PDF-"u8)
            : extension == ".png" ? count >= 8 && bytes.SequenceEqual(new byte[] {137,80,78,71,13,10,26,10})
            : count >= 3 && bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255;
        return valid ? null : "Dosyanın içeriği seçilen dosya türüyle eşleşmiyor.";
    }
    public async Task<MemberViewModel?> FindMemberAsync(string tcNo, string studentNo)
        => (await members.GetAllAsync()).FirstOrDefault(m => m.TcNo == tcNo && m.StudentNo == studentNo);
    public async Task<RegistrationViewModel> ForMemberAsync(MemberViewModel member, List<ApplicationEntity>? applications = null)
    {
        applications ??= await storage.GetAllApplicationsAsync();
        var app = applications.Where(a => a.TcNo == member.TcNo && a.StudentNo == member.StudentNo && a.Faculty == member.Faculty).OrderByDescending(a => a.CreatedAt).FirstOrDefault();
        var docs = app == null ? new List<ApplicationDocumentEntity>() : await storage.GetApplicationDocumentsAsync(app.Id);
        var state = !member.IsActive ? "KAPATILDI" : app == null ? "BASLAMADI" : app.Status == "REDDEDILDI" ? "REDDEDILDI"
            : !Complete(app, docs) || app.Status == "EKSIK_BELGE" ? "EKSIK" : app.Status == "ONAYLANDI" ? "ONAYLANDI" : "INCELEME";
        return new RegistrationViewModel
        {
            Member = member, Application = app, Documents = docs, State = state,
            RequiredDocuments = Required(app?.ApplicationType ?? "YURTTA_KALAN"),
            Form = new ApplicationSubmitViewModel { TcNo = member.TcNo, StudentNo = member.StudentNo, FirstName = member.FirstName, LastName = member.LastName,
                Faculty = member.Faculty, Department = member.Department, Email = member.Email, Phone = member.Phone }
        };
    }
}
