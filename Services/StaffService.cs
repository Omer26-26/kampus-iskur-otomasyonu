using System.Security.Cryptography;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public class StaffService(ApplicationDbContext database, ILogger<StaffService> logger)
{
    public async Task<SqlStaffEntity?> AuthenticateAsync(string? username, string? password)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password)) return null;
        var normalized = AccountConventions.NormalizeStaffUsername(username);
        if(normalized==null||!AccountConventions.ValidStaffPassword(password))return null;
        var staff = await database.Staff.AsNoTracking().SingleOrDefaultAsync(s => s.Username == normalized && s.IsActive);
        if (staff == null) return null;
        if (staff.Role != "SUPER" && (!new[] { "FACULTY", "HEAD", "ADVISOR" }.Contains(staff.Role) || !FacultyConstants.Faculties.Contains(staff.Faculty))) return null;
        if (staff.Role is "HEAD" or "ADVISOR" && string.IsNullOrWhiteSpace(staff.Department)) return null;
        try
        {
            var salt = Convert.FromBase64String(staff.PasswordSalt);
            var expected = Convert.FromBase64String(staff.PasswordHash);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
            return CryptographicOperations.FixedTimeEquals(actual, expected) ? staff : null;
        }
        catch (FormatException)
        {
            logger.LogWarning("Personel şifre kaydı geçersiz: {StaffId}", staff.Id);
            return null;
        }
    }
}
