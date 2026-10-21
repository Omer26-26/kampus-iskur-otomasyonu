using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

public sealed class LoginViewModel
{
    [Required(ErrorMessage = "E-posta adresinizi yazın.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi yazın.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifrenizi yazın.")]
    public string Password { get; set; } = string.Empty;

    [Required]
    [RegularExpression("Student|Coordinator", ErrorMessage = "Giriş türü seçin.")]
    public string Role { get; set; } = "Student";

    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}
