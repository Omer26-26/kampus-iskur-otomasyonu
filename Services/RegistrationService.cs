using IskurOtomasyonu.Data;
using Microsoft.EntityFrameworkCore;
using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

public class RegistrationService(MemberService members, ISupabaseService storage, ProgramDbContext? decisions = null, RegistrationModeService? mode = null)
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
    public static bool Complete(ApplicationEntity app, IEnumerable<ApplicationDocumentEntity> documents, IEnumerable<DocumentReview>? reviews = null)
        => Required(app.ApplicationType).Keys.All(key => documents.Any(d => d.DocumentCategory == key && d.FileSize > 0 && !(reviews ?? []).Any(r => r.DocumentId == d.Id && r.State == "Reddedildi")));
    public async Task<List<DocumentReview>> ReviewsAsync(Guid id) => decisions == null ? [] : await decisions.DocumentReviews.AsNoTracking().Where(r=>r.ApplicationId==id).ToListAsync();
    public async Task<bool> CompleteAsync(ApplicationEntity app) => Complete(app, await storage.GetApplicationDocumentsAsync(app.Id), await ReviewsAsync(app.Id));
    public static string? ValidateFile(IFormFile file)
    {
        if (file.Length == 0 || file.Length > 10 * 1024 * 1024) return "Her dosya 10 MB veya daha küçük ve boş olmayan bir dosya olmalıdır.";
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!new[] { ".pdf", ".jpg", ".jpeg", ".png", ".docx" }.Contains(extension)) return "Yalnızca PDF, JPG/JPEG, PNG ve DOCX dosyaları yüklenebilir.";
        // İçeriğin okunaklılığı ve belge uygunluğu yetkili tarafından değerlendirilir.
        return null;
    }
    public async Task<MemberViewModel?> FindMemberAsync(string tcNo, string studentNo)
        => (await members.GetAllAsync()).FirstOrDefault(m => m.TcNo == tcNo && m.StudentNo == studentNo);
    public async Task<RegistrationViewModel> ForMemberAsync(MemberViewModel member, List<ApplicationEntity>? applications = null)
    {
        applications ??= await storage.GetAllApplicationsAsync();
        var app = applications.Where(a => a.TcNo == member.TcNo && a.StudentNo == member.StudentNo && a.Faculty == member.Faculty).OrderByDescending(a => a.CreatedAt).FirstOrDefault();
        var docs = app == null ? new List<ApplicationDocumentEntity>() : await storage.GetApplicationDocumentsAsync(app.Id);
        var reviews = app == null ? new List<DocumentReview>() : await ReviewsAsync(app.Id);
        var bypass = decisions == null ? null : await decisions.EnrollmentOverrides.AsNoTracking().SingleOrDefaultAsync(o=>o.MemberId==member.Id);
        var period = mode == null ? null : await mode.CurrentAsync();
        var manualReview = period == null || decisions == null ? null : await decisions.ManualRegistrationReviews.AsNoTracking().SingleOrDefaultAsync(r => r.MemberId == member.Id && r.Period == period.Period);
        var state = !member.IsActive ? "KAPATILDI" : period?.Manual == true ? manualReview == null ? "MANUEL_BEKLIYOR" : "MANUEL_TAMAMLANDI" : bypass != null ? "BELGESIZ_BASLADI" : app == null ? "BASLAMADI" : app.Status == "REDDEDILDI" ? "REDDEDILDI"
            : !Complete(app, docs, reviews) || app.Status == "EKSIK_BELGE" ? "EKSIK" : app.Status == "ONAYLANDI" ? "ONAYLANDI" : "INCELEME";
        return new RegistrationViewModel
        {
            HasParticipation = decisions != null && await decisions.Participations.AnyAsync(p=>p.Student.TcNo==member.TcNo && p.Student.StudentNo==member.StudentNo),
            ManualMode = period?.Manual == true, ManualReview = manualReview,
            Member = member, Application = app, Documents = docs, Reviews = reviews, Override = bypass, State = state,
            RequiredDocuments = Required(app?.ApplicationType ?? "YURTTA_KALAN"),
            Form = new ApplicationSubmitViewModel { TcNo = member.TcNo, StudentNo = member.StudentNo, FirstName = member.FirstName, LastName = member.LastName,
                Faculty = member.Faculty, Department = member.Department, Email = member.Email, Phone = member.Phone }
        };
    }
}
