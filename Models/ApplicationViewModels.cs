using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace IskurOtomasyonu.Models
{
    public class ApplicationSubmitViewModel
    {
        [Required(ErrorMessage = "T.C. Kimlik Numarası zorunludur.")]
        [StringLength(11, MinimumLength = 11, ErrorMessage = "T.C. Kimlik Numarası 11 haneli olmalıdır.")]
        [RegularExpression(@"^[1-9][0-9]{10}$", ErrorMessage = "Geçerli bir T.C. Kimlik Numarası giriniz.")]
        [Display(Name = "T.C. Kimlik No")]
        public string TcNo { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ad zorunludur.")]
        [Display(Name = "Adınız")]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Soyad zorunludur.")]
        [Display(Name = "Soyadınız")]
        public string LastName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Telefon numarası zorunludur.")]
        [Phone(ErrorMessage = "Geçerli bir telefon numarası giriniz.")]
        [Display(Name = "Cep Telefonu")]
        public string Phone { get; set; } = string.Empty;

        [Required(ErrorMessage = "E-posta adresi zorunludur.")]
        [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
        [Display(Name = "E-Posta")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Öğrenci Numarası zorunludur.")]
        [Display(Name = "Öğrenci Numarası")]
        public string StudentNo { get; set; } = string.Empty;

        [Required(ErrorMessage = "Fakülte/Yüksekokul adı zorunludur.")]
        [Display(Name = "Fakülte / Yüksekokul")]
        public string Faculty { get; set; } = string.Empty;

        [Required(ErrorMessage = "Bölüm adı zorunludur.")]
        [Display(Name = "Bölüm")]
        public string Department { get; set; } = string.Empty;

        [Required(ErrorMessage = "IBAN numarası zorunludur.")]
        [Display(Name = "Banka IBAN")]
        public string Iban { get; set; } = string.Empty;

        [Required(ErrorMessage = "Lütfen başvuru türünü seçiniz.")]
        [Display(Name = "Başvuru Türü")]
        public string ApplicationType { get; set; } = "YURTTA_KALAN"; // "YURTTA_KALAN" veya "YURTTA_KALMAYAN"

        // Ortak ve Yurtta Kalan Belgeleri
        [Display(Name = "Öğrenci Belgesi")]
        public IFormFile? OgrenciBelgesi { get; set; }

        [Display(Name = "Kimlik Fotokopisi")]
        public IFormFile? KimlikFotokopisi { get; set; }

        [Display(Name = "Adli Sicil Belgesi (e-Devlet)")]
        public IFormFile? AdliSicil { get; set; }

        [Display(Name = "Banka Hesap IBAN Belgesi/Dekont")]
        public IFormFile? IbanBelgesi { get; set; }

        [Display(Name = "Tarihçeli Yerleşim Yeri ve Diğer Adres Belgesi")]
        public IFormFile? YerlesimYeri { get; set; }

        [Display(Name = "SGK Tescil ve Hizmet Dökümü")]
        public IFormFile? SgkDokumu { get; set; }

        [Display(Name = "Sağlık Raporu")]
        public IFormFile? SaglikRaporu { get; set; }

        [Display(Name = "İŞKUR Katılımcı Taahhütnamesi (Islak İmzalı)")]
        public IFormFile? Taahhutname { get; set; }

        // Yurtta Kalmayan Öğrenci Özel Belgeleri
        [Display(Name = "Nüfus Kayıt Örneği Belgesi")]
        public IFormFile? NufusKayit { get; set; }

        [Display(Name = "Aynı Hanede İkamet Eden Kişi Belgesi")]
        public IFormFile? AyniHanedeIkamet { get; set; }

        [Display(Name = "Hane Bireyleri SGK Tescil ve Hizmet Dökümleri")]
        public List<IFormFile>? SgkDokumuHane { get; set; }

        [Display(Name = "Hane Gelir Beyanı Belgeleri")]
        public List<IFormFile>? HaneGelirBeyani { get; set; }
    }

    public class ApplicationDetailViewModel
    {
        public List<DocumentReview> Reviews { get; set; } = new();
        public ApplicationEntity Application { get; set; } = new();
        public List<ApplicationDocumentEntity> Documents { get; set; } = new();
        public UnitEntity? AssignedUnit { get; set; }
        public List<UnitEntity> AvailableUnits { get; set; } = new();
    }

    public class ApplicationInquiryViewModel
    {
        [Required(ErrorMessage = "T.C. Kimlik Numarası gereklidir.")]
        [Display(Name = "T.C. Kimlik Numarası")]
        public string TcNo { get; set; } = string.Empty;

        [Required(ErrorMessage = "Başvuru Takip Kodu gereklidir.")]
        [Display(Name = "Başvuru Takip Kodu")]
        public string TrackingCode { get; set; } = string.Empty;
    }

    public class MissingDocumentUploadViewModel
    {
        [Required]
        public Guid ApplicationId { get; set; }

        [Required]
        public string TrackingCode { get; set; } = string.Empty;

        [Required(ErrorMessage = "Belge türü seçilmelidir.")]
        public string DocumentCategory { get; set; } = string.Empty;

        [Required(ErrorMessage = "Lütfen yüklenecek dosyayı seçiniz.")]
        public IFormFile? File { get; set; }
    }

    public class AdminStatusUpdateViewModel
    {
        [Required]
        public Guid Id { get; set; }

        [Required]
        public string Status { get; set; } = "BEKLEMEDE";

        public string? AdminNotes { get; set; }
    }

    public class SupabaseConfigViewModel
    {
        [Display(Name = "Supabase Project URL")]
        public string Url { get; set; } = string.Empty;

        [Display(Name = "Supabase Anon / Service Key")]
        public string Key { get; set; } = string.Empty;

        [Display(Name = "Bağlantı Durumu")]
        public bool IsConnected { get; set; }

        public string? Message { get; set; }
    }

    public class UnitAssignmentViewModel
    {
        [Required]
        public Guid ApplicationId { get; set; }

        [Required(ErrorMessage = "Lütfen bir birim seçiniz.")]
        public Guid UnitId { get; set; }

        public string? Notes { get; set; }

        [DataType(DataType.Date)]
        public DateTime? WorkStartDate { get; set; }
    }

    public class UnitViewModel
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required(ErrorMessage = "Birim adı zorunludur.")]
        [Display(Name = "Birim Adı")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Birim kodu zorunludur.")]
        [Display(Name = "Birim Kodu")]
        public string Code { get; set; } = string.Empty;

        [Required(ErrorMessage = "Kategori zorunludur.")]
        [Display(Name = "Kategori")]
        public string Category { get; set; } = "Daire Başkanlığı";

        [Display(Name = "Fakülte Kapsamı")]
        public string FacultyScope { get; set; } = "GENEL";

        [Required(ErrorMessage = "Toplam kontenjan zorunludur.")]
        [Range(1, 500, ErrorMessage = "Kontenjan 1 ile 500 arasında olmalıdır.")]
        [Display(Name = "Toplam Kontenjan")]
        public int TotalQuota { get; set; } = 10;

        [Display(Name = "Birim Sorumlusu")]
        public string SupervisorName { get; set; } = string.Empty;

        [Display(Name = "Sorumlu Unvanı")]
        public string SupervisorTitle { get; set; } = string.Empty;

        [Display(Name = "Sorumlu E-Posta")]
        public string SupervisorEmail { get; set; } = string.Empty;

        [Display(Name = "Sorumlu Telefon")]
        public string SupervisorPhone { get; set; } = string.Empty;

        [Display(Name = "Çalışma Yeri / Ofis")]
        public string WorkLocation { get; set; } = string.Empty;

        [Display(Name = "Açıklama / Görev Tanımı")]
        public string? Description { get; set; }

        [Display(Name = "Aktif mi?")]
        public bool IsActive { get; set; } = true;
    }

    public class StudentLoginViewModel
    {
        [Required(ErrorMessage = "Öğrenci numarası zorunludur.")]
        [RegularExpression(AccountConventions.StudentNumberPattern, ErrorMessage=AccountConventions.StudentNumberMessage)]
        [Display(Name = "Öğrenci numarası")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Şifre zorunludur.")]
        [DataType(DataType.Password)]
        [Display(Name = "Şifre")]
        public string Password { get; set; } = string.Empty;

        public string? ReturnUrl { get; set; }
    }

    public class StudentRegisterViewModel
    {
        [Required(ErrorMessage = "T.C. Kimlik No zorunludur.")]
        [StringLength(11, MinimumLength = 11, ErrorMessage = "T.C. Kimlik No 11 haneli olmalıdır.")]
        [RegularExpression(@"^[1-9][0-9]{10}$", ErrorMessage = "Geçerli bir T.C. Kimlik No giriniz.")]
        [Display(Name = "T.C. Kimlik No")]
        public string TcNo { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ad zorunludur.")]
        [Display(Name = "Adınız")]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Soyad zorunludur.")]
        [Display(Name = "Soyadınız")]
        public string LastName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Öğrenci Numarası zorunludur.")]
        [RegularExpression(AccountConventions.StudentNumberPattern, ErrorMessage=AccountConventions.StudentNumberMessage)]
        [Display(Name = "Öğrenci No")]
        public string StudentNo { get; set; } = string.Empty;

        [Required(ErrorMessage = "Kurumsal okul e-postası zorunludur.")]
        [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
        [Display(Name = "Okul E-Posta")]
        public string StudentEmail { get; set; } = string.Empty;

        [Required(ErrorMessage = "Şifre zorunludur.")]
        [RegularExpression(AccountConventions.StudentPasswordPattern, ErrorMessage = "Öğrenci şifresi tam 6 rakamdan oluşmalıdır.")]
        [DataType(DataType.Password)]
        [Display(Name = "Şifre")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Şifre tekrarı zorunludur.")]
        [Compare("Password", ErrorMessage = "Şifreler uyuşmuyor.")]
        [DataType(DataType.Password)]
        [Display(Name = "Şifre Tekrar")]
        public string ConfirmPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Fakülte seçimi zorunludur.")]
        [Display(Name = "Fakülte / Yüksekokul")]
        public string Faculty { get; set; } = string.Empty;

        [Required(ErrorMessage = "Bölüm adı zorunludur.")]
        [Display(Name = "Bölüm")]
        public string Department { get; set; } = string.Empty;

        [Required(ErrorMessage = "Sınıf seçimi zorunludur.")]
        [Display(Name = "Sınıf")]
        public string Grade { get; set; } = "1. Sınıf";

        [Required(ErrorMessage = "Telefon numarası zorunludur.")]
        [Phone(ErrorMessage = "Geçerli bir telefon numarası giriniz.")]
        [Display(Name = "Cep Telefonu")]
        public string Phone { get; set; } = string.Empty;
    }

    public class IskurPageViewModel
    {
        public StudentLoginViewModel LoginModel { get; set; } = new();
        public StudentRegisterViewModel RegisterModel { get; set; } = new();
        public StudentEntity? CurrentStudent { get; set; }
        public ApplicationEntity? ExistingApplication { get; set; }
        public string ActiveTab { get; set; } = "info"; // "info", "login", "register"
    }
}
