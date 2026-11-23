using IskurOtomasyonu.Services;

internal static class StaffDirectoryTests
{
    public static async Task Run(Action<bool, string> check)
    {
        var profile = new InstitutionalStaffProfile("birim@selcuk.edu.tr", "Örnek Birim Sorumlusu", true, "S-123");
        var inactive = new InstitutionalStaffProfile("eski@selcuk.edu.tr", "Eski Personel", false, null);
        IInstitutionalStaffDirectory directory = new PreviewInstitutionalStaffDirectory([profile, inactive]);
        var found = await directory.FindByEmailAsync("  BIRIM@SELCUK.EDU.TR  ");
        check(found.Status == StaffDirectoryStatus.Found && found.Profile == profile,
            "Kurum personeli e-posta üzerinden bulunur ve sicil isteğe bağlı taşınır");
        var inactiveResult = await directory.FindByEmailAsync(inactive.Email);
        check(inactiveResult.Status == StaffDirectoryStatus.Found && inactiveResult.Profile is { Active: false, SicilNo: null },
            "Pasif personel ile boş sicil bilgisi korunur; otomatik hesap açma kararı verilmez");
        var missing = await directory.FindByEmailAsync("baska@selcuk.edu.tr");
        check(missing.Status == StaffDirectoryStatus.NotFound && missing.Profile is null,
            "Bulunamayan personel açık bir sonuçla döner");
        var unavailable = await new PreviewInstitutionalStaffDirectory([profile], available: false)
            .FindByEmailAsync(profile.Email);
        check(unavailable.Status == StaffDirectoryStatus.Unavailable && unavailable.Profile is null,
            "Kurum servisi yok sonucu personel bulunamadı sonucundan ayrılır");
        var invalid = await directory.FindByEmailAsync("someone@example.invalid");
        check(invalid.Status == StaffDirectoryStatus.InvalidEmail,
            "Kurum dışı adres personel sorgusuna alınmaz");
        check(typeof(InstitutionalStaffProfile).GetProperties().All(p =>
            !p.Name.Contains("Password", StringComparison.OrdinalIgnoreCase) &&
            !p.Name.Contains("Parola", StringComparison.OrdinalIgnoreCase)),
            "Personel API sözleşmesi parola taşımaz");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        try
        {
            await directory.FindByEmailAsync(profile.Email, cancellation.Token);
            check(false, "İptal edilen personel sorgusu durur");
        }
        catch (OperationCanceledException)
        {
            check(true, "İptal edilen personel sorgusu durur");
        }
    }
}
