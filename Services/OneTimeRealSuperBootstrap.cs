using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace IskurOtomasyonu.Services;

// A marker can be placed only by an operator with write access to App_Data. It
// contains a password verifier, never the initial password. There is no HTTP route.
public static class OneTimeRealSuperBootstrap
{
    public const string MarkerFileName = "create-real-super-233301066.once.json";
    public const string Username = "233301066";
    public const string FullName = "Ömer Atıcı";
    public const string DatabaseName = "softetro_iskur";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = false,
        WriteIndented = true
    };

    public static (RealSuperMarker Marker, string Password) NewMarker(string expectedServer)
    {
        if (string.IsNullOrWhiteSpace(expectedServer) || expectedServer != expectedServer.Trim())
            throw new ArgumentException("Beklenen SQL sunucusu açıkça belirtilmelidir.", nameof(expectedServer));
        var password = AccountConventions.NewTechnicalAdminPassword();
        var salt = RandomNumberGenerator.GetBytes(16);
        var marker = new RealSuperMarker(
            1, Guid.NewGuid(), Username, FullName, expectedServer, DatabaseName,
            Convert.ToBase64String(salt),
            Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(
                password, salt, 100_000, HashAlgorithmName.SHA256, 32)));
        return (marker, password);
    }

    public static string SerializeMarker(RealSuperMarker marker)
    {
        ValidateMarker(marker);
        return JsonSerializer.Serialize(marker, JsonOptions) + Environment.NewLine;
    }

    public static RealSuperMarker ParseMarker(string json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > 8192)
            throw new InvalidOperationException("Yönetici işaretçisi geçersiz boyutta.");
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            document.RootElement.EnumerateObject().Select(p => p.Name).Order()
                .SequenceEqual(new[]
                {
                    "AccountId", "ExpectedDatabase", "ExpectedServer", "FullName",
                    "PasswordHash", "PasswordSalt", "Username", "Version"
                }.Order()) == false)
            throw new InvalidOperationException("Yönetici işaretçisi yalnız beklenen alanları içermelidir.");
        var marker = JsonSerializer.Deserialize<RealSuperMarker>(json, JsonOptions)
            ?? throw new InvalidOperationException("Yönetici işaretçisi okunamadı.");
        ValidateMarker(marker);
        return marker;
    }

    public static void ValidateMarker(RealSuperMarker marker)
    {
        if (marker.Version != 1 || marker.AccountId == Guid.Empty ||
            marker.Username != Username || marker.FullName != FullName ||
            marker.ExpectedDatabase != DatabaseName ||
            string.IsNullOrWhiteSpace(marker.ExpectedServer) ||
            marker.ExpectedServer != marker.ExpectedServer.Trim() ||
            marker.ExpectedServer.Length > 256)
            throw new InvalidOperationException("Yönetici işaretçisindeki kimlik veya SQL hedefi geçersiz.");
        try
        {
            if (Convert.FromBase64String(marker.PasswordSalt).Length != 16 ||
                Convert.FromBase64String(marker.PasswordHash).Length != 32)
                throw new InvalidOperationException("Yönetici parola doğrulayıcısı geçersiz.");
        }
        catch (FormatException ex)
        {
            throw new InvalidOperationException("Yönetici parola doğrulayıcısı geçersiz.", ex);
        }
    }

    public static async Task ApplyIfRequestedAsync(WebApplication app)
    {
        var markerPath = Path.Combine(app.Environment.ContentRootPath, "App_Data", MarkerFileName);
        if (!File.Exists(markerPath)) return;

        string markerJson;
        try { markerJson = await File.ReadAllTextAsync(markerPath); }
        catch (FileNotFoundException) { return; } // Another worker completed startup first.
        var marker = ParseMarker(markerJson);
        var connectionString = app.Configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Yönetici işaretçisi için SQL bağlantısı bulunamadı.");
        var target = new SqlConnectionStringBuilder(connectionString);
        if (!string.Equals(target.DataSource, marker.ExpectedServer, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(target.InitialCatalog, marker.ExpectedDatabase, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Yönetici işaretçisindeki sunucu/veritabanı canlı bağlantıyla eşleşmiyor.");

        using var scope = app.Services.CreateScope();
        var accounts = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (!accounts.Database.IsSqlServer())
            throw new InvalidOperationException("Yönetici işaretçisi yalnız SQL Server'da kullanılabilir.");
        var hostedIds = HostedDemoAccountCatalog.Accounts
            .Where(a => a.Role != ProgramRoles.Student).Select(a => a.Id).ToArray();

        await using var transaction = await accounts.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var existingRealSuper = await accounts.Staff.AsNoTracking().AnyAsync(row =>
            row.Role == ProgramRoles.TechnicalAdmin && !hostedIds.Contains(row.Id));
        if (existingRealSuper)
        {
            // A marker left after a successful commit is harmless on the next start.
            var alreadyCreated = await accounts.Staff.AsNoTracking().AnyAsync(row =>
                row.Id == marker.AccountId && row.Username == Username &&
                row.Role == ProgramRoles.TechnicalAdmin);
            if (!alreadyCreated)
                throw new InvalidOperationException("Gerçek teknik yönetici zaten var; yeni hesap açılmadı.");
            await transaction.CommitAsync();
            RemoveMarker(app, markerPath);
            return;
        }
        if (await accounts.Staff.AsNoTracking().AnyAsync(row =>
                row.Username == Username || row.Id == marker.AccountId))
            throw new InvalidOperationException("Yönetici giriş adı veya kimliği zaten kayıtlı.");

        var staff = new SqlStaffEntity
        {
            Id = marker.AccountId, Username = Username, FullName = FullName,
            Role = ProgramRoles.TechnicalAdmin, Title = "Teknik yönetici",
            Faculty = ProgramRoles.ProgramFaculty, IsActive = true,
            PasswordSalt = marker.PasswordSalt, PasswordHash = marker.PasswordHash
        };
        accounts.Staff.Add(staff);
        await accounts.SaveChangesAsync();
        var auditOptions = new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlServer(accounts.Database.GetDbConnection()).Options;
        await using var audit = new ProgramDbContext(auditOptions);
        await audit.Database.UseTransactionAsync(transaction.GetDbTransaction());
        audit.Audits.Add(new ProgramAudit
        {
            At = DateTime.UtcNow, Actor = "Tek kullanımlık canlı kurulum",
            Faculty = ProgramRoles.ProgramFaculty,
            RequestId = "bootstrap-" + marker.AccountId.ToString("N"),
            Action = "İlk gerçek teknik yönetici oluşturuldu",
            Record = staff.Id.ToString(), Detail = $"Giriş adı: {Username}"
        });
        await audit.SaveChangesAsync();
        await transaction.CommitAsync();
        RemoveMarker(app, markerPath);
        app.Logger.LogInformation("İlk gerçek teknik yönetici hesabı oluşturuldu: {StaffId}", staff.Id);
    }

    private static void RemoveMarker(WebApplication app, string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            app.Logger.LogWarning(ex, "Yönetici işaretçisi silinemedi; hesap tekrar oluşturulmayacak.");
        }
    }
}

public sealed record RealSuperMarker(int Version, Guid AccountId, string Username,
    string FullName, string ExpectedServer, string ExpectedDatabase,
    string PasswordSalt, string PasswordHash);
