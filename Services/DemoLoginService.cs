using System.Security.Cryptography;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public sealed record DemoLoginAccount(string Key, string Label, string Detail, Guid Id,
    string Role, string? Title = null);

// Demo kimlikleri sabittir: aynı adla gerçek bir hesap varsa onun oturumunu açmayız.
public static class DemoLoginCatalog
{
    public static readonly IReadOnlyList<DemoLoginAccount> Accounts =
    [
        new("student", "Öğrenci", "260101001@ogr.selcuk.edu.tr", Guid.Parse("df1ec769-7bda-4ad7-a77e-5d39c3910001"), "STUDENT"),
        new("working-student", "Çalışan öğrenci · Aslı", "demo.student1@example.invalid", Guid.Parse("a1000000-0000-0000-0000-000000000001"), "STUDENT"),
        new("awaiting-student", "Başlangıç bekleyen · Ece", "demo.student3@example.invalid", Guid.Parse("a1000000-0000-0000-0000-000000000003"), "STUDENT"),
        new("documents-student", "Eksik belgeli · Selin", "demo.student5@example.invalid", Guid.Parse("a1000000-0000-0000-0000-000000000005"), "STUDENT"),
        new("rejected-student", "Reddedilen başvuru · Cem", "demo.student6@example.invalid", Guid.Parse("a1000000-0000-0000-0000-000000000006"), "STUDENT"),
        new("manager", "Yönetici", "demo_yonetici@selcuk.edu.tr", Guid.Parse("df1ec769-7bda-4ad7-a77e-5d39c3910002"), "SUPER"),
        new("advisor", "Danışman", "demo_danisman@selcuk.edu.tr", Guid.Parse("df1ec769-7bda-4ad7-a77e-5d39c3910003"), "ADVISOR"),
        new("head", "Bölüm başkanı", "demo_bolum@selcuk.edu.tr", Guid.Parse("df1ec769-7bda-4ad7-a77e-5d39c3910004"), "HEAD"),
        new("secretary", "Fakülte sekreterliği", "demo_sekreter@selcuk.edu.tr", Guid.Parse("df1ec769-7bda-4ad7-a77e-5d39c3910005"), "FACULTY", "Fakülte sekreteri"),
        new("dean", "Dekanlık", "demo_dekan@selcuk.edu.tr", Guid.Parse("df1ec769-7bda-4ad7-a77e-5d39c3910006"), "FACULTY", "Dekan")
    ];

    public static DemoLoginAccount? Find(string? key) => Accounts.FirstOrDefault(a =>
        string.Equals(a.Key, key, StringComparison.Ordinal));
}

public sealed class DemoLoginService(ApplicationDbContext db, ProgramIdentityService identity)
{
    public async Task<StudentEntity?> GetStudentAsync(DemoLoginAccount account)
    {
        if (account.Role != "STUDENT") return null;
        var row = await db.Students.SingleOrDefaultAsync(s => s.Id == account.Id);
        if (row == null && account.Key == "student")
        {
            if (await db.Students.AnyAsync(s => s.StudentEmail == account.Detail ||
                s.StudentNo == "260101001" || s.TcNo == "10000000000")) return null;
            row = new SqlStudentEntity
            {
                Id = account.Id, StudentEmail = account.Detail, StudentNo = "260101001",
                TcNo = "10000000000", FirstName = "Demo", LastName = "Öğrenci",
                Faculty = "Teknoloji Fakültesi", Department = "Bilgisayar Mühendisliği",
                Grade = "1. Sınıf", Phone = "00000000000",
                Password = StudentPassword.Hash(Convert.ToHexString(RandomNumberGenerator.GetBytes(24)))
            };
            db.Students.Add(row);
            await db.SaveChangesAsync();
        }
        if (row == null || row.StudentEmail != account.Detail) return null;
        if (account.Key == "student" && (row.StudentNo != "260101001" ||
            row.TcNo != "10000000000")) return null;
        await identity.EnsureAsync(row);
        return new StudentEntity
        {
            Id = row.Id, StudentEmail = row.StudentEmail, StudentNo = row.StudentNo,
            TcNo = row.TcNo, FirstName = row.FirstName, LastName = row.LastName,
            Faculty = row.Faculty, Department = row.Department, Grade = row.Grade,
            Phone = row.Phone
        };
    }

    public async Task<SqlStaffEntity?> GetStaffAsync(DemoLoginAccount account)
    {
        if (account.Role == "STUDENT") return null;
        var row = await db.Staff.SingleOrDefaultAsync(s => s.Id == account.Id);
        if (row == null)
        {
            if (await db.Staff.AnyAsync(s => s.Username == account.Detail)) return null;
            var salt = RandomNumberGenerator.GetBytes(16);
            row = new SqlStaffEntity
            {
                Id = account.Id, Username = account.Detail, FullName = "Demo " + account.Label,
                Role = account.Role, Title = account.Title ?? account.Label,
                Faculty = account.Role == "SUPER" ? "ALL" : "Teknoloji Fakültesi",
                Department = account.Role is "HEAD" or "ADVISOR" ? "Bilgisayar Mühendisliği" : "",
                PasswordSalt = Convert.ToBase64String(salt),
                PasswordHash = Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(
                    RandomNumberGenerator.GetBytes(24), salt, 100_000, HashAlgorithmName.SHA256, 32))
            };
            db.Staff.Add(row);
            await db.SaveChangesAsync();
        }
        return row.IsActive && row.Username == account.Detail && row.Role == account.Role &&
            row.Title == (account.Title ?? account.Label) ? row : null;
    }
}
