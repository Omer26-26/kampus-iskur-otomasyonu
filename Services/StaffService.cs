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
        var numberedAdmin = AccountConventions.NormalizeNumberedTechnicalAdminUsername(username);
        var normalized = numberedAdmin ?? AccountConventions.NormalizeStaffUsername(username);
        if(normalized==null)return null;
        var staff = await database.Staff.AsNoTracking().SingleOrDefaultAsync(s => s.Username == normalized && s.IsActive);
        if (staff == null) return null;
        if (HostedDemoAccountCatalog.IsHostedStaff(staff.Id)) return null;
        if (numberedAdmin != null && staff.Role != ProgramRoles.TechnicalAdmin) return null;
        if (staff.Role != ProgramRoles.TechnicalAdmin &&
            (!ProgramRoles.IsProgramStaff(staff.Role) || staff.Faculty != ProgramRoles.ProgramFaculty)) return null;
        var validPassword = numberedAdmin != null
            ? AccountConventions.ValidTechnicalAdminPassword(password)
            : AccountConventions.ValidStaffPassword(password) ||
                staff.Role == ProgramRoles.TechnicalAdmin && AccountConventions.ValidTechnicalAdminPassword(password);
        if (!validPassword) return null;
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
