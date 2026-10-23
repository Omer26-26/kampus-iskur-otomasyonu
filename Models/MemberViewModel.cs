using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

public class MemberViewModel
{
    public Guid Id { get; set; }
    [Required(ErrorMessage = "Ad zorunludur."), StringLength(100)]
    [Display(Name = "Ad")]
    public string FirstName { get; set; } = "";
    [Required(ErrorMessage = "Soyad zorunludur."), StringLength(100)]
    [Display(Name = "Soyad")]
    public string LastName { get; set; } = "";
    [Required, RegularExpression(@"^[1-9][0-9]{10}$", ErrorMessage = "T.C. kimlik numarası 11 haneli olmalıdır.")]
    [Display(Name = "T.C. Kimlik No")]
    public string TcNo { get; set; } = "";
    [Required(ErrorMessage = "Öğrenci numarası zorunludur."), RegularExpression(AccountConventions.StudentNumberPattern, ErrorMessage = AccountConventions.StudentNumberMessage)]
    [Display(Name = "Öğrenci Numarası")]
    public string StudentNo { get; set; } = "";
    [Required, StringLength(200)]
    [Display(Name = "Fakülte / Yüksekokul")]
    public string Faculty { get; set; } = "";
    [Required(ErrorMessage = "Bölüm zorunludur."), StringLength(150)]
    [Display(Name = "Bölüm")]
    public string Department { get; set; } = "";
    [Required, EmailAddress(ErrorMessage = "Geçerli bir e-posta giriniz."), StringLength(150)]
    [Display(Name = "E-posta")]
    public string Email { get; set; } = "";
    [Required, Phone(ErrorMessage = "Geçerli bir telefon giriniz."), StringLength(30)]
    [Display(Name = "Telefon")]
    public string Phone { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public bool IsActive { get; set; } = true;
    public string? ClosureReason { get; set; }
}
