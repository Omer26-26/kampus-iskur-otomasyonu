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

// The operator places a hash-only marker in App_Data. There is no HTTP endpoint
// for account creation and no plaintext password in the deployed application.
public static class OneTimeSyntheticAccountsBootstrap
{
    public const string MarkerFileName = "create-synthetic-accounts.once.json";
    public const string DatabaseName = "softetro_iskur";
    private const string SecretaryUsername = "demo.fakulte.sekreteri@selcuk.edu.tr";
    private const string Faculty = ProgramRoles.ProgramFaculty;
    private const string Department = "Bilgisayar Mühendisliği";
    private const string EmptyIban = "TR000000000000000000000000";

    private sealed record StudentIdentity(string Key, string FirstName, string LastName,
        string TcNo, string Email, string Phone, Guid ProfileId, Guid MemberId);

    private static readonly StudentIdentity[] Students =
    [
        new("atakan", "Atakan", "Arslan", "99999999993",
            "atakan.990101903@example.invalid", "+900000000003",
            SyntheticAccountCatalog.ProgramStudentIds[0], SyntheticAccountCatalog.MemberIds[0]),
        new("husnu", "Hüsnü Caner", "Eyüpoğlu", "99999999994",
            "husnu.990101904@example.invalid", "+900000000004",
            SyntheticAccountCatalog.ProgramStudentIds[1], SyntheticAccountCatalog.MemberIds[1])
    ];

    public static (SyntheticAccountsMarker Marker, string SecretaryPassword) NewMarker(
        string expectedServer, string atakanPassword, string husnuPassword)
    {
        if (string.IsNullOrWhiteSpace(expectedServer) || expectedServer != expectedServer.Trim())
            throw new ArgumentException("Beklenen SQL sunucusu açıkça belirtilmelidir.", nameof(expectedServer));
        if (!AccountConventions.ValidStudentPassword(atakanPassword) ||
            !AccountConventions.ValidStudentPassword(husnuPassword))
            throw new InvalidOperationException("Öğrenci parolaları altı rakam olmalıdır.");

        var secretaryPassword = new string(Enumerable.Range(0, 6)
            .Select(_ => (char)('a' + RandomNumberGenerator.GetInt32(26))).ToArray());
        var salt = RandomNumberGenerator.GetBytes(16);
        var marker = new SyntheticAccountsMarker(
            1, expectedServer, DatabaseName,
            StudentPassword.Hash(atakanPassword), StudentPassword.Hash(husnuPassword),
            Convert.ToBase64String(salt),
            Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(
                secretaryPassword, salt, 100_000, HashAlgorithmName.SHA256, 32)));
        return (marker, secretaryPassword);
    }

    public static string SerializeMarker(SyntheticAccountsMarker marker)
    {
        ValidateMarker(marker);
        return JsonSerializer.Serialize(marker, new JsonSerializerOptions { WriteIndented = true })
               + Environment.NewLine;
    }

    public static SyntheticAccountsMarker ParseMarker(string json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > 4096)
            throw new InvalidOperationException("Sentetik hesap işaretçisi geçersiz boyutta.");
        using var document = JsonDocument.Parse(json);
        var expectedFields = new[] { "Version", "ExpectedServer", "ExpectedDatabase",
            "AtakanPasswordHash", "HusnuPasswordHash", "SecretaryPasswordSalt", "SecretaryPasswordHash" };
        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !document.RootElement.EnumerateObject().Select(property => property.Name)
                .Order(StringComparer.Ordinal).SequenceEqual(expectedFields.Order(StringComparer.Ordinal)))
            throw new InvalidOperationException("Sentetik hesap işaretçisi yalnız beklenen alanları içermelidir.");
        var marker = JsonSerializer.Deserialize<SyntheticAccountsMarker>(json)
            ?? throw new InvalidOperationException("Sentetik hesap işaretçisi okunamadı.");
        ValidateMarker(marker);
        return marker;
    }

    public static void ValidateMarker(SyntheticAccountsMarker marker)
    {
        if (marker.Version != 1 || marker.ExpectedDatabase != DatabaseName ||
            string.IsNullOrWhiteSpace(marker.ExpectedServer) ||
            marker.ExpectedServer != marker.ExpectedServer.Trim() ||
            marker.ExpectedServer.Length > 256)
            throw new InvalidOperationException("Sentetik hesap işaretçisinin SQL hedefi geçersiz.");
        ValidateStudentHash(marker.AtakanPasswordHash);
        ValidateStudentHash(marker.HusnuPasswordHash);
        try
        {
            if (Convert.FromBase64String(marker.SecretaryPasswordSalt).Length != 16 ||
                Convert.FromBase64String(marker.SecretaryPasswordHash).Length != 32)
                throw new InvalidOperationException("Sekreter parola doğrulayıcısı geçersiz.");
        }
        catch (FormatException error)
        {
            throw new InvalidOperationException("Sekreter parola doğrulayıcısı geçersiz.", error);
        }
    }

    private static void ValidateStudentHash(string value)
    {
        var parts = value?.Split('$');
        if (parts is not { Length: 3 } || parts[0] != "PBKDF2")
            throw new InvalidOperationException("Öğrenci parola doğrulayıcısı geçersiz.");
        try
        {
            if (Convert.FromBase64String(parts[1]).Length != 16 ||
                Convert.FromBase64String(parts[2]).Length != 32)
                throw new InvalidOperationException("Öğrenci parola doğrulayıcısı geçersiz.");
        }
        catch (FormatException error)
        {
            throw new InvalidOperationException("Öğrenci parola doğrulayıcısı geçersiz.", error);
        }
    }

    public static async Task ApplyIfRequestedAsync(WebApplication app)
    {
        var markerPath = Path.Combine(app.Environment.ContentRootPath, "App_Data", MarkerFileName);
        if (!File.Exists(markerPath)) return;
        string json;
        try { json = await File.ReadAllTextAsync(markerPath); }
        catch (FileNotFoundException) { return; }
        var marker = ParseMarker(json);
        var connectionString = app.Configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Sentetik hesaplar için SQL bağlantısı bulunamadı.");
        var target = new SqlConnectionStringBuilder(connectionString);
        if (!string.Equals(target.DataSource, marker.ExpectedServer, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(target.InitialCatalog, marker.ExpectedDatabase, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Sentetik hesap işaretçisinin SQL hedefi bağlantıyla eşleşmiyor.");

        using var scope = app.Services.CreateScope();
        var accounts = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (!accounts.Database.IsSqlServer())
            throw new InvalidOperationException("Sentetik hesap işaretçisi yalnız SQL Server'da kullanılabilir.");
        await using var transaction = await accounts.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var programOptions = new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlServer(accounts.Database.GetDbConnection()).Options;
        await using var program = new ProgramDbContext(programOptions);
        await program.Database.UseTransactionAsync(transaction.GetDbTransaction());

        var studentAccounts = SyntheticAccountCatalog.Accounts
            .Where(account => account.Role == ProgramRoles.Student).ToArray();
        var secretary = SyntheticAccountCatalog.Find("secretary")!;
        var accountIds = studentAccounts.Select(account => account.Id).ToArray();
        var profileIds = SyntheticAccountCatalog.ProgramStudentIds;
        var memberIds = SyntheticAccountCatalog.MemberIds;
        var participationIds = SyntheticAccountCatalog.ParticipationIds;

        var existingAccounts = await accounts.Students.AsNoTracking()
            .Where(row => accountIds.Contains(row.Id)).ToListAsync();
        var existingSecretary = await accounts.Staff.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == secretary.Id);
        var existingProfiles = await program.Students.AsNoTracking()
            .Where(row => profileIds.Contains(row.Id)).ToListAsync();
        var existingMembers = await program.LegacyMembers.AsNoTracking()
            .Where(row => memberIds.Contains(row.Id)).ToListAsync();
        var existingLinks = await accounts.AccountLinks.AsNoTracking()
            .Where(row => accountIds.Contains(row.AccountId)).ToListAsync();
        var existingParticipations = await program.Participations.AsNoTracking()
            .Where(row => profileIds.Contains(row.StudentId) ||
                participationIds.Contains(row.Id)).ToListAsync();

        var existingCount = existingAccounts.Count + (existingSecretary is null ? 0 : 1)
            + existingProfiles.Count + existingMembers.Count + existingLinks.Count
            + existingParticipations.Count;
        if (existingCount > 0)
        {
            var complete = existingAccounts.Count == 2 && existingSecretary is not null &&
                existingSecretary.Username == SecretaryUsername &&
                existingSecretary.FullName == "Fakülte Sekreteri" &&
                existingSecretary.Role == ProgramRoles.Secretary && existingSecretary.IsActive &&
                existingProfiles.Count == 2 && existingMembers.Count == 2 &&
                existingLinks.Count == 2 && existingParticipations.Count == 2;
            for (var i = 0; complete && i < Students.Length; i++)
            {
                var identity = Students[i];
                var catalog = studentAccounts[i];
                complete = existingAccounts.Any(row => row.Id == catalog.Id &&
                        row.StudentNo == catalog.Login && row.TcNo == identity.TcNo &&
                        row.StudentEmail == identity.Email &&
                        row.FirstName == identity.FirstName && row.LastName == identity.LastName) &&
                    existingProfiles.Any(row => row.Id == identity.ProfileId &&
                        row.StudentNo == catalog.Login && row.TcNo == identity.TcNo &&
                        row.Email == identity.Email) &&
                    existingMembers.Any(row => row.Id == identity.MemberId &&
                        row.StudentNo == catalog.Login && row.TcNo == identity.TcNo &&
                        row.Email == identity.Email &&
                        row.FirstName == identity.FirstName && row.LastName == identity.LastName) &&
                    existingLinks.Any(row => row.AccountId == catalog.Id &&
                        row.ProgramStudentId == identity.ProfileId && row.MemberId == identity.MemberId) &&
                    existingParticipations.Count(row => row.StudentId == identity.ProfileId &&
                        row.Id == SyntheticAccountCatalog.ParticipationIds[i]) == 1;
            }
            if (!complete)
                throw new InvalidOperationException("Sentetik hesap kimliklerinden biri kısmen veya farklı verilerle kayıtlı.");
            await transaction.CommitAsync();
            RemoveMarker(app, markerPath);
            return;
        }

        var studentNumbers = studentAccounts.Select(account => account.Login).ToArray();
        var tcNumbers = Students.Select(identity => identity.TcNo).ToArray();
        var emails = Students.Select(identity => identity.Email).ToArray();
        if (await accounts.Students.AnyAsync(row => studentNumbers.Contains(row.StudentNo) ||
                tcNumbers.Contains(row.TcNo) || emails.Contains(row.StudentEmail)) ||
            await accounts.Staff.AnyAsync(row => row.Username == SecretaryUsername) ||
            await program.Students.AnyAsync(row => studentNumbers.Contains(row.StudentNo) ||
                tcNumbers.Contains(row.TcNo) || emails.Contains(row.Email)) ||
            await program.LegacyMembers.AnyAsync(row => studentNumbers.Contains(row.StudentNo) ||
                tcNumbers.Contains(row.TcNo) || emails.Contains(row.Email)))
            throw new InvalidOperationException("Sentetik kimliklerden biri mevcut kayıtla çakışıyor.");

        var now = DateTime.UtcNow;
        var today = ProgramRules.Today(DateTimeOffset.UtcNow);
        for (var i = 0; i < Students.Length; i++)
        {
            var identity = Students[i];
            var catalog = studentAccounts[i];
            var fullName = identity.FirstName + " " + identity.LastName;
            program.LegacyMembers.Add(new MemberViewModel
            {
                Id = identity.MemberId, FirstName = identity.FirstName,
                LastName = identity.LastName, TcNo = identity.TcNo,
                StudentNo = catalog.Login, Faculty = Faculty,
                Department = Department, Email = identity.Email,
                Phone = identity.Phone, CreatedAt = now, IsActive = true
            });
            program.Students.Add(new ProgramStudent
            {
                Id = identity.ProfileId, TcNo = identity.TcNo,
                StudentNo = catalog.Login, Name = fullName, Faculty = Faculty,
                Department = Department, Email = identity.Email,
                Phone = identity.Phone, Iban = EmptyIban,
                IbanOwnerName = fullName, IbanVerificationStatus = "Unverified",
                IbanVerificationSource = "SENTETIK_DEMO",
                RegistrationYear = today.Year, Active = true
            });
            program.Participations.Add(new Participation
            {
                Id = SyntheticAccountCatalog.ParticipationIds[i],
                StudentId = identity.ProfileId, Start = today,
                Decision = "Sentetik demo katılımı; gerçek ödeme ve raporlama dışı."
            });
            accounts.Students.Add(new SqlStudentEntity
            {
                Id = catalog.Id, FirstName = identity.FirstName,
                LastName = identity.LastName, StudentNo = catalog.Login,
                TcNo = identity.TcNo, StudentEmail = identity.Email,
                Faculty = Faculty, Department = Department, Phone = identity.Phone,
                Password = i == 0 ? marker.AtakanPasswordHash : marker.HusnuPasswordHash,
                CreatedAt = now
            });
        }

        program.Audits.Add(new ProgramAudit
        {
            At = now, Actor = "Tek kullanımlık sentetik hesap kurulumu",
            Faculty = Faculty, RequestId = "synthetic-accounts-2026",
            Action = "Sentetik öğrenci ve sekreter oluşturuldu",
            Record = secretary.Id.ToString(),
            Detail = "Atakan Arslan ve Hüsnü Caner Eyüpoğlu: demo kayıtları; ödeme dışı."
        });
        await program.SaveChangesAsync();

        accounts.Staff.Add(new SqlStaffEntity
        {
            Id = secretary.Id, Username = secretary.Login,
            FullName = "Fakülte Sekreteri", Role = ProgramRoles.Secretary,
            Faculty = Faculty, Title = "Demo fakülte sekreteri", IsActive = true,
            PasswordSalt = marker.SecretaryPasswordSalt,
            PasswordHash = marker.SecretaryPasswordHash
        });
        for (var i = 0; i < Students.Length; i++)
            accounts.AccountLinks.Add(new StudentAccountLink
            {
                AccountId = studentAccounts[i].Id,
                ProgramStudentId = Students[i].ProfileId,
                MemberId = Students[i].MemberId
            });
        await accounts.SaveChangesAsync();
        await transaction.CommitAsync();
        RemoveMarker(app, markerPath);
        app.Logger.LogInformation("İki sentetik öğrenci ve bir demo sekreter oluşturuldu.");
    }

    private static void RemoveMarker(WebApplication app, string path)
    {
        try { File.Delete(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            app.Logger.LogWarning(error, "Sentetik hesap işaretçisi silinemedi; kayıtlar tekrar oluşturulmayacak.");
        }
    }
}

public sealed record SyntheticAccountsMarker(int Version, string ExpectedServer,
    string ExpectedDatabase, string AtakanPasswordHash, string HusnuPasswordHash,
    string SecretaryPasswordSalt, string SecretaryPasswordHash);
