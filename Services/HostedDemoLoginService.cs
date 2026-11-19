using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public sealed record HostedDemoAccount(string Key, string Label, string Login, Guid Id,
    string Role, string IdentityMarker);

public static class HostedDemoLoginCatalog
{
    public static readonly IReadOnlyList<HostedDemoAccount> Accounts =
    [
        new("manager", "Yönetici", "test_yonetici@selcuk.edu.tr",
            Guid.Parse("f1900000-0000-4000-8000-000000000101"), "SUPER", "Test Yönetici"),
        new("dean", "Dekan", "test_dekan@selcuk.edu.tr",
            Guid.Parse("f1900000-0000-4000-8000-000000000105"), "FACULTY", "Test Dekan"),
        new("secretary", "Fakülte sekreteri", "test_sekreter@selcuk.edu.tr",
            Guid.Parse("f1900000-0000-4000-8000-000000000104"), "FACULTY", "Test Fakülte Sekreteri"),
        new("head", "Bölüm başkanı", "test_bolum@selcuk.edu.tr",
            Guid.Parse("f1900000-0000-4000-8000-000000000103"), "HEAD", "Test Bölüm Başkanı"),
        new("advisor", "Danışman", "test_danisman@selcuk.edu.tr",
            Guid.Parse("f1900000-0000-4000-8000-000000000102"), "ADVISOR", "Test Danışman"),
        new("student-one", "Öğrenci 1", "990101901",
            Guid.Parse("f1900000-0000-4000-8000-000000000001"), "STUDENT", "test.ogrenci1@example.invalid"),
        new("student-two", "Öğrenci 2", "990101902",
            Guid.Parse("f1900000-0000-4000-8000-000000000002"), "STUDENT", "test.ogrenci2@example.invalid")
    ];

    public static HostedDemoAccount? Find(string? key) => Accounts.FirstOrDefault(a =>
        string.Equals(a.Key, key, StringComparison.Ordinal));

    public static bool Enabled(IConfiguration configuration, string host) =>
        configuration.GetValue<bool>("HostedDemoLogin:Enabled") &&
        string.Equals(host, configuration["HostedDemoLogin:Host"], StringComparison.OrdinalIgnoreCase);
}

// Canlı demo, mevcut sentetik hesapları açar; hesap, parola veya program kaydı üretmez.
public sealed class HostedDemoLoginService(ApplicationDbContext db, ProgramDbContext programDb)
{
    public async Task<StudentEntity?> GetStudentAsync(HostedDemoAccount account)
    {
        if (account.Role != "STUDENT") return null;
        var row = await db.Students.AsNoTracking().SingleOrDefaultAsync(s =>
            s.Id == account.Id && s.StudentNo == account.Login &&
            s.StudentEmail == account.IdentityMarker && s.FirstName == "Test");
        if (row == null || !await programDb.AccountLinks.AsNoTracking()
                .AnyAsync(l => l.AccountId == row.Id)) return null;
        return new StudentEntity
        {
            Id = row.Id, StudentEmail = row.StudentEmail, StudentNo = row.StudentNo,
            TcNo = row.TcNo, FirstName = row.FirstName, LastName = row.LastName,
            Faculty = row.Faculty, Department = row.Department, Grade = row.Grade,
            Phone = row.Phone
        };
    }

    public async Task<SqlStaffEntity?> GetStaffAsync(HostedDemoAccount account)
    {
        if (account.Role == "STUDENT") return null;
        return await db.Staff.AsNoTracking().SingleOrDefaultAsync(s =>
            s.Id == account.Id && s.Username == account.Login &&
            s.FullName == account.IdentityMarker && s.Role == account.Role && s.IsActive);
    }
}
