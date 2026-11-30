using System.Data;
using System.Security.Cryptography;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

// This is a local administrator-console command, never an HTTP endpoint. It is
// intentionally separate from demo provisioning and refuses a second real SUPER.
internal static class RealSuperBootstrap
{
    public static async Task Run(string[] args)
    {
        var connectionFile = Required(args, "--connection-file");
        var expectedServer = Required(args, "--expect-server");
        var expectedDatabase = Required(args, "--expect-database");
        var emailInput = Optional(args, "--email");
        var numberInput = Optional(args, "--username");
        var fullName = Required(args, "--name").Trim();
        var confirmation = Required(args, "--confirm");
        var personnelInput = Optional(args, "--personnel-number");
        var personnelNumber = string.IsNullOrWhiteSpace(personnelInput)
            ? null : personnelInput.Trim();
        if (confirmation != "CREATE-REAL-SUPER")
            throw new InvalidOperationException("Açık bootstrap onayı eksik.");
        if (!Path.IsPathFullyQualified(connectionFile) || !File.Exists(connectionFile))
            throw new InvalidOperationException("Bağlantı dosyasının tam yerel yolu gerekli.");
        if (fullName.Length is < 3 or > 200 || personnelNumber?.Length > 30)
            throw new InvalidOperationException("Ad soyad veya sicil numarası geçersiz.");
        if ((emailInput is null) == (numberInput is null))
            throw new InvalidOperationException("Yalnız bir yönetici girişi belirtin: --email veya --username.");
        var username = numberInput is not null
            ? AccountConventions.NormalizeNumberedTechnicalAdminUsername(numberInput)
            : AccountConventions.NormalizeStaffUsername(emailInput);
        if (username == null ||
            numberInput is not null && username != numberInput.Trim() ||
            emailInput is not null && (!emailInput.Contains('@') ||
                !string.Equals(username, emailInput.Trim(), StringComparison.Ordinal)))
            throw new InvalidOperationException("Geçerli öğrenci numarası veya küçük harfli kurumsal @selcuk.edu.tr e-postası gerekli.");

        var connectionString = (await File.ReadAllTextAsync(connectionFile)).Trim();
        var target = new SqlConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(target.DataSource) ||
            string.IsNullOrWhiteSpace(target.InitialCatalog) ||
            !string.Equals(target.DataSource, expectedServer, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(target.InitialCatalog, expectedDatabase, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Bağlantı dosyasındaki SQL hedefi açıkça belirtilen sunucu/veritabanı ile eşleşmiyor.");

        var hostedIds = HostedDemoAccountCatalog.Accounts
            .Where(a => a.Role != ProgramRoles.Student).Select(a => a.Id).ToArray();
        var password = AccountConventions.NewTechnicalAdminPassword();
        var salt = RandomNumberGenerator.GetBytes(16);
        var staff = new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = username, FullName = fullName,
            Role = ProgramRoles.TechnicalAdmin, Title = "Teknik yönetici",
            Faculty = ProgramRoles.ProgramFaculty, PersonnelNumber = personnelNumber,
            IsActive = true,
            PasswordSalt = Convert.ToBase64String(salt),
            PasswordHash = Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(
                password, salt, 100_000, HashAlgorithmName.SHA256, 32))
        };

        Console.WriteLine($"Hedef SQL Server: {target.DataSource} / {target.InitialCatalog}");
        await using var accounts = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlServer(connectionString).Options);
        await using var transaction = await accounts.Database.BeginTransactionAsync(
            IsolationLevel.Serializable);
        if (await accounts.Staff.AsNoTracking().AnyAsync(row =>
                row.Role == ProgramRoles.TechnicalAdmin && !hostedIds.Contains(row.Id)))
            throw new InvalidOperationException("Gerçek teknik yönetici zaten var; bootstrap yeniden çalıştırılamaz.");
        if (await accounts.Staff.AsNoTracking().AnyAsync(row =>
                row.Username == username ||
                personnelNumber != null && row.PersonnelNumber == personnelNumber))
            throw new InvalidOperationException("Giriş adı veya sicil numarası zaten kayıtlı.");

        accounts.Staff.Add(staff);
        await accounts.SaveChangesAsync();
        var auditOptions = new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlServer(accounts.Database.GetDbConnection()).Options;
        await using var audit = new ProgramDbContext(auditOptions);
        await audit.Database.UseTransactionAsync(transaction.GetDbTransaction());
        audit.Audits.Add(new ProgramAudit
        {
            At = DateTime.UtcNow, Actor = "Yerel yönetici konsolu",
            Faculty = ProgramRoles.ProgramFaculty,
            RequestId = "bootstrap-" + Guid.NewGuid().ToString("N"),
            Action = "İlk gerçek teknik yönetici oluşturuldu",
            Record = staff.Id.ToString(), Detail = $"Giriş adı: {username}"
        });
        await audit.SaveChangesAsync();
        await transaction.CommitAsync();

        Console.WriteLine("İlk gerçek teknik yönetici hesabı oluşturuldu. Bu parola yalnız şimdi gösterilir.");
        Console.WriteLine($"Giriş: {username}");
        Console.WriteLine($"İlk parola: {password}");
    }

    private static string Required(string[] args, string name) =>
        Optional(args, name) is { Length: > 0 } value ? value :
            throw new ArgumentException($"{name} parametresi tam bir kez verilmelidir.");

    private static string? Optional(string[] args, string name)
    {
        var positions = Enumerable.Range(0, args.Length)
            .Where(index => args[index] == name).ToArray();
        if (positions.Length > 1 || positions.Length == 1 &&
            (positions[0] + 1 >= args.Length || args[positions[0] + 1].StartsWith("--")))
            throw new ArgumentException($"{name} parametresi geçersiz.");
        return positions.Length == 0 ? null : args[positions[0] + 1];
    }
}
