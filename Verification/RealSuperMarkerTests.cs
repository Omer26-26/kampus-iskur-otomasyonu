using System.Security.Cryptography;
using System.Text.Json;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;

internal static class RealSuperMarkerTests
{
    public static void Run()
    {
        var checks = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("FAIL: " + name);
            checks++;
        }
        bool Reject(string json)
        {
            try { OneTimeRealSuperBootstrap.ParseMarker(json); return false; }
            catch (InvalidOperationException) { return true; }
        }

        var (marker, password) = OneTimeRealSuperBootstrap.NewMarker(@".\MSSQLSERVER2022");
        var json = OneTimeRealSuperBootstrap.SerializeMarker(marker);
        var parsed = OneTimeRealSuperBootstrap.ParseMarker(json);
        Check(parsed == marker && marker.Username == "233301066" &&
            marker.FullName == "Ömer Atıcı" && marker.ExpectedDatabase == "softetro_iskur",
            "İşaretçi tek istenen yönetici ve veritabanı kimliğini taşır");
        Check(AccountConventions.ValidTechnicalAdminPassword(password) &&
            !json.Contains(password, StringComparison.Ordinal),
            "Rastgele güçlü parola işaretçi JSON içinde yer almaz");
        var salt = Convert.FromBase64String(marker.PasswordSalt);
        var expected = Convert.FromBase64String(marker.PasswordHash);
        Check(CryptographicOperations.FixedTimeEquals(expected,
            Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32)),
            "İşaretçi parola doğrulayıcısı giriş algoritmasıyla aynı sonucu verir");
        Check(Reject(JsonSerializer.Serialize(marker with { Username = "233301067" })) &&
            Reject(JsonSerializer.Serialize(marker with { ExpectedDatabase = "other_database" })) &&
            Reject(JsonSerializer.Serialize(marker with { FullName = "Başka Yönetici" })),
            "Farklı kullanıcı, ad veya veritabanı hedefi reddedilir");
        Check(Reject(json.Replace("\"Version\": 1", "\"Version\": 2", StringComparison.Ordinal)) &&
            Reject(json.Replace("\"PasswordSalt\":", "\"Unexpected\": 1, \"PasswordSalt\":", StringComparison.Ordinal)),
            "Eski sürüm ve beklenmeyen alan reddedilir");
        Check(Reject(JsonSerializer.Serialize(marker with { PasswordHash = "bad" })) &&
            Reject(JsonSerializer.Serialize(marker with { PasswordSalt = "bad" })),
            "Bozuk PBKDF2 doğrulayıcı reddedilir");
        Console.WriteLine($"RESULT: {checks} real SUPER marker checks passed.");
    }
}
