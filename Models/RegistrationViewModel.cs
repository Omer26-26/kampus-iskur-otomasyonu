namespace IskurOtomasyonu.Models;

public class RegistrationViewModel
{
    public bool ManualMode { get; set; }
    public ManualRegistrationReview? ManualReview { get; set; }
    public bool HasParticipation { get; set; }
    public List<DocumentReview> Reviews { get; set; } = new();
    public EnrollmentOverride? Override { get; set; }
    public AttendanceProfile? ParticipationProfile { get; set; }
    public MemberViewModel? Member { get; set; }
    public ApplicationEntity? Application { get; set; }
    public List<ApplicationDocumentEntity> Documents { get; set; } = new();
    public Dictionary<string, string> RequiredDocuments { get; set; } = new();
    public ApplicationSubmitViewModel Form { get; set; } = new();
    public string State { get; set; } = "BASLAMADI";
    public string StateLabel => State switch
    {
        "MANUEL_BEKLIYOR" => "Manuel kontrol onayı bekleniyor",
        "MANUEL_TAMAMLANDI" => "Manuel kontrol tamamlandı",
        "BELGESIZ_BASLADI" => "Yetkili kararıyla belge beklemeden başlatıldı",
        "BASLAMADI" => "Kayıt başlatılmadı",
        "EKSIK" => "Evraklar eksik · Kayıt tamamlanmadı",
        "INCELEME" => "Yetkili incelemesi bekleniyor",
        "ONAYLANDI" => "Kayıt tamamlandı",
        "REDDEDILDI" => "Kayıt onaylanmadı",
        "KAPATILDI" => "Tamamlanmamış kayıt kapatıldı",
        _ => "Kayıt hakkı bulunamadı"
    };
}

