using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;

internal static class SyntheticAccountsMarkerTests
{
    public static void Run()
    {
        var firstPassword = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");
        var secondPassword = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");
        var (marker, secretaryPassword) = OneTimeSyntheticAccountsBootstrap.NewMarker(
            @".\MSSQLSERVER2022", firstPassword, secondPassword);
        var json = OneTimeSyntheticAccountsBootstrap.SerializeMarker(marker);
        var parsed = OneTimeSyntheticAccountsBootstrap.ParseMarker(json);
        Check(parsed == marker, "Sentetik işaretçi okunup doğrulanır");
        Check(StudentPassword.Verify(marker.AtakanPasswordHash, firstPassword) &&
              StudentPassword.Verify(marker.HusnuPasswordHash, secondPassword) &&
              !json.Contains(firstPassword, StringComparison.Ordinal) &&
              !json.Contains(secondPassword, StringComparison.Ordinal) &&
              !json.Contains(secretaryPassword, StringComparison.Ordinal),
            "Öğrenci parolaları doğrulanır ve düz metin saklanmaz");
        Check(AccountConventions.ValidStaffPassword(secretaryPassword) &&
              CryptographicOperations.FixedTimeEquals(
                  Convert.FromBase64String(marker.SecretaryPasswordHash),
                  Rfc2898DeriveBytes.Pbkdf2(secretaryPassword,
                      Convert.FromBase64String(marker.SecretaryPasswordSalt), 100_000,
                      HashAlgorithmName.SHA256, 32)),
            "Sekreter parolası personel algoritmasıyla uyumludur");
        Check(Reject(JsonSerializer.Serialize(marker with { ExpectedDatabase = "other" })) &&
              Reject(JsonSerializer.Serialize(marker with { AtakanPasswordHash = "invalid" })) &&
              Reject(json.Replace("\"Version\": 1", "\"Version\": 2", StringComparison.Ordinal)) &&
              Reject(json.Replace("\"Version\":", "\"Extra\": true, \"Version\":", StringComparison.Ordinal)),
            "Yanlış hedef, parola doğrulayıcısı, sürüm ve fazla alan reddedilir");
        Check(SyntheticAccountCatalog.Accounts.Count == 3 &&
              SyntheticAccountCatalog.ProgramStudentIds.Length == 2 &&
              SyntheticAccountCatalog.MemberIds.Length == 2 &&
              SyntheticAccountCatalog.Accounts.Where(a => a.Role == ProgramRoles.Student)
                  .All(a => AccountConventions.TryParseStudentNumber(a.Login, out _)),
            "Sentetik kimlik kataloğu mevcut giriş biçimini kullanır");
        var lockedClose = new ProgramMonthlyClose
        {
            Faculty = ProgramRoles.ProgramFaculty, State = "Locked",
            Year = 2026, Month = 12, Version = 1,
            Rows =
            [
                new ProgramMonthlyCloseRow { StudentNo = "990101901", StudentName = "Eski Demo Öğrenci" },
                new ProgramMonthlyCloseRow { StudentNo = "990101902", StudentName = "Eski Demo Öğrenci" },
                new ProgramMonthlyCloseRow { StudentNo = "990101903", StudentName = "Atakan Arslan" },
                new ProgramMonthlyCloseRow { StudentNo = "990101904", StudentName = "Hüsnü Caner Eyüpoğlu" },
                new ProgramMonthlyCloseRow { StudentNo = "230101001", StudentName = "Gerçek Öğrenci" }
            ]
        };
        var export = Encoding.UTF8.GetString(ProgramAccountingSummaryExport.BuildCsv(lockedClose));
        Check(!export.Contains("990101901", StringComparison.Ordinal) &&
              !export.Contains("990101902", StringComparison.Ordinal) &&
              !export.Contains("990101903", StringComparison.Ordinal) &&
              !export.Contains("990101904", StringComparison.Ordinal) &&
              export.Contains("230101001", StringComparison.Ordinal),
            "Sentetik öğrenciler kilitli muhasebe dışa aktarımından çıkarılır");
        Console.WriteLine("Synthetic account marker checks passed.");
    }

    private static bool Reject(string json)
    {
        try { OneTimeSyntheticAccountsBootstrap.ParseMarker(json); return false; }
        catch (InvalidOperationException) { return true; }
    }

    private static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception("FAIL: " + description);
    }
}
