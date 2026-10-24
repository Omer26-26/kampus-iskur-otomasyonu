namespace IskurOtomasyonu.Security;

public sealed record DemoAccount(string Label, string Email, string Role);

// Tek tık giriş yalnızca bu geliştirme ortamı hesaplarına açıktır.
public static class DemoAccountCatalog
{
    public static IReadOnlyList<DemoAccount> Accounts { get; } =
    [
        new("Öğrenci", "elif.yilmaz@ogr.selcuk.edu.tr", RoleNames.Student),
        new("Yönetici", "yonetici@selcuk.edu.tr", RoleNames.Coordinator),
        new("Danışman", "danisman@selcuk.edu.tr", RoleNames.Advisor),
        new("Bölüm başkanı", "bolumbaskani@selcuk.edu.tr", RoleNames.DepartmentHead),
        new("Fakülte sekreterliği", "sekreterlik@selcuk.edu.tr", RoleNames.FacultySecretary),
        new("Dekanlık", "dekanlik@selcuk.edu.tr", RoleNames.DeanOffice)
    ];

    public static DemoAccount? Find(string? email) => Accounts.FirstOrDefault(account =>
        string.Equals(account.Email, email, StringComparison.OrdinalIgnoreCase));
}
