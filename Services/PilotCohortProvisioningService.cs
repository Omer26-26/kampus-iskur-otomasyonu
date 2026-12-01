using System.Data;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace IskurOtomasyonu.Services;

/// <summary>
/// Turns explicitly selected placement rows into usable pilot accounts.
/// Source identity and placement fields are never represented as verified
/// institutional data, including when the operational database is shared.
/// </summary>
public sealed class PilotCohortProvisioningService(
    ApplicationDbContext accounts, IConfiguration configuration, TimeProvider clock)
{
    private const string PilotNumberPrefix = "269901";
    private const string EmptyIban = "TR000000000000000000000000";

    public static string LoginForSourceNumber(int sourceNumber)
    {
        if (sourceNumber is < 1 or > 150)
            throw new InvalidDataException("Pilot sıra numarası 1–150 aralığında olmalıdır.");
        return PilotNumberPrefix + sourceNumber.ToString("000", System.Globalization.CultureInfo.InvariantCulture);
    }

    public static bool IsPilotLogin(string? studentNo) =>
        studentNo is { Length: 9 } && studentNo.StartsWith(PilotNumberPrefix, StringComparison.Ordinal)
        && int.TryParse(studentNo.AsSpan(6), out var number) && number is >= 1 and <= 150;

    public static bool IsReadyForProvision(PlacementCohortRow row) =>
        row.Selected && row.IsPilot && row.PilotFacultyConfirmed &&
        row.SelectedAt.HasValue && row.SelectedBy.HasValue &&
        row.PilotFacultyConfirmedAt.HasValue && row.PilotFacultyConfirmedBy.HasValue &&
        row.PilotFacultyEvidence.Trim().Length is >= 10 and <= 500 &&
        row.ReviewNote.Length == 0 &&
        row.SourceNumber is >= 1 and <= 150 &&
        row.PilotLoginId == LoginForSourceNumber(row.SourceNumber) &&
        ValidHash(row.PilotPasswordHash) &&
        row.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length >= 2 &&
        !string.IsNullOrWhiteSpace(row.Department);

    public async Task<int> ProvisionSelectedAsync(Guid batchId, Guid actorId,
        CancellationToken cancellationToken = default, int? expectedSelectedCount = null)
    {
        PilotEnvironmentGuard.EnsureProvisioningAllowed(configuration, accounts);
        if (batchId == Guid.Empty || actorId == Guid.Empty)
            throw new InvalidDataException("Pilot parti ve işlem yapan yönetici belirtilmelidir.");
        if (!await accounts.Staff.AsNoTracking().AnyAsync(staff => staff.Id == actorId && staff.IsActive &&
                (staff.Role == ProgramRoles.TechnicalAdmin || staff.Role == ProgramRoles.Secretary &&
                    staff.Faculty == ProgramRoles.ProgramFaculty), cancellationToken))
            throw new UnauthorizedAccessException("Pilot hesaplarını yalnız yetkili personel açabilir.");

        await using var transaction = await accounts.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var programOptions = new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlServer(accounts.Database.GetDbConnection()).Options;
        await using var program = new ProgramDbContext(programOptions);
        await program.Database.UseTransactionAsync(transaction.GetDbTransaction(), cancellationToken);

        var batch = await program.PlacementCohortBatches.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == batchId, cancellationToken)
            ?? throw new InvalidDataException("Pilot yerleştirme partisi bulunamadı.");
        PilotEnvironmentGuard.EnsureProvisioningBatchAllowed(configuration, batch);
        var rows = await program.PlacementCohortRows
            .Where(row => row.BatchId == batchId && row.Selected)
            .OrderBy(row => row.SourceNumber).ToListAsync(cancellationToken);
        if (rows.Count == 0)
            throw new InvalidDataException("Hesabı açılacak seçili öğrenci bulunmuyor.");
        if (configuration.GetValue<bool>("PlacementCohort:SharedDatabaseStagingEnabled") &&
            (expectedSelectedCount is < 1 or > PlacementCohortImportService.MaximumRows ||
             rows.Count != expectedSelectedCount))
            throw new InvalidDataException("Seçili öğrenci sayısı doğrulanmadı veya işlem sırasında değişti.");

        var now = clock.GetUtcNow().UtcDateTime;
        var today = ProgramRules.Today(clock.GetUtcNow());
        var provisioned = 0;
        foreach (var row in rows)
        {
            if (!IsReadyForProvision(row))
                throw new InvalidDataException($"{row.SourceNumber}. sıra için pilot giriş hazırlığı eksik veya tutarsız.");

            var login = row.PilotLoginId!;
            var tcNo = "89900000" + row.SourceNumber.ToString("000", System.Globalization.CultureInfo.InvariantCulture);
            var email = $"pilot.{login}@example.invalid";
            var phone = "+90000000" + row.SourceNumber.ToString("000", System.Globalization.CultureInfo.InvariantCulture);
            var (firstName, lastName) = SplitName(row.FullName);
            if (row.PilotActive)
            {
                var existingAccount = await accounts.Students.AsNoTracking()
                    .SingleOrDefaultAsync(item => item.StudentNo == login, cancellationToken);
                var existingProfile = await program.Students.AsNoTracking()
                    .SingleOrDefaultAsync(item => item.StudentNo == login, cancellationToken);
                var existingLink = existingAccount is null || existingProfile is null ? null :
                    await accounts.AccountLinks.AsNoTracking().SingleOrDefaultAsync(link =>
                        link.AccountId == existingAccount.Id &&
                        link.ProgramStudentId == existingProfile.Id, cancellationToken);
                if (existingAccount is null || existingProfile is null ||
                    existingAccount.TcNo != tcNo || existingProfile.TcNo != tcNo ||
                    existingAccount.Password != row.PilotPasswordHash ||
                    existingLink is null ||
                    !await program.LegacyMembers.AnyAsync(member => member.Id == existingLink.MemberId &&
                        member.StudentNo == login && member.TcNo == tcNo, cancellationToken) ||
                    !await program.Participations.AnyAsync(period => period.StudentId == existingProfile.Id,
                        cancellationToken))
                    throw new InvalidDataException($"{row.SourceNumber}. sıra için oluşturulmuş hesap eksik veya kimliği değişmiş.");
                continue;
            }

            if (await accounts.Students.AnyAsync(item => item.StudentNo == login || item.TcNo == tcNo ||
                    item.StudentEmail == email, cancellationToken) ||
                await program.Students.AnyAsync(item => item.StudentNo == login || item.TcNo == tcNo ||
                    item.Email == email, cancellationToken) ||
                await program.LegacyMembers.AnyAsync(item => item.StudentNo == login || item.TcNo == tcNo ||
                    item.Email == email, cancellationToken))
                throw new InvalidDataException($"{row.SourceNumber}. sıra için ayrılmış geçici kimlik başka bir kayıtta kullanılıyor.");

            var memberId = Guid.NewGuid();
            var profileId = Guid.NewGuid();
            var accountId = Guid.NewGuid();
            program.LegacyMembers.Add(new MemberViewModel
            {
                Id = memberId, FirstName = firstName, LastName = lastName,
                TcNo = tcNo, StudentNo = login, Faculty = ProgramRoles.ProgramFaculty,
                Department = row.Department, Email = email, Phone = phone,
                CreatedAt = now, IsActive = true
            });
            program.Students.Add(new ProgramStudent
            {
                Id = profileId, TcNo = tcNo, StudentNo = login,
                Name = row.FullName, Faculty = ProgramRoles.ProgramFaculty,
                Department = row.Department, Email = email, Phone = phone,
                Iban = EmptyIban, IbanOwnerName = row.FullName,
                IbanVerificationStatus = "Unverified", IbanVerificationSource = "SENTETIK_PILOT",
                RegistrationYear = today.Year, Active = true
            });
            var participation = new Participation
            {
                StudentId = profileId, Start = today,
                Unit = "Pilot test birimi - doğrulanmadı",
                Decision = $"SENTETİK PİLOT — resmî katılım ve ödeme kaydı değildir; parti {batch.Id}, sıra {row.SourceNumber}."
            };
            program.Participations.Add(participation);
            AddSampleAcademicEvents(program, participation.Id, today);
            accounts.Students.Add(new SqlStudentEntity
            {
                Id = accountId, StudentNo = login, TcNo = tcNo,
                FirstName = firstName, LastName = lastName,
                StudentEmail = email, Faculty = ProgramRoles.ProgramFaculty,
                Department = row.Department, Phone = phone,
                Password = row.PilotPasswordHash!, CreatedAt = now
            });
            accounts.AccountLinks.Add(new StudentAccountLink
            {
                AccountId = accountId, ProgramStudentId = profileId, MemberId = memberId
            });
            row.PilotActive = true;
            row.PilotActivatedAt = now;
            row.PilotActivatedBy = actorId;
            provisioned++;
        }

        if (provisioned > 0)
        {
            program.Audits.Add(new ProgramAudit
            {
                At = now, Actor = actorId.ToString(), Faculty = ProgramRoles.ProgramFaculty,
                Action = "Pilot yerleştirme hesapları açıldı", Record = batchId.ToString(),
                RequestId = "pilot-cohort", Detail = $"Sentetik pilot; parti {batch.Id}; kaynak SHA-256 {batch.FileSha256}; {provisioned} hesap. Resmî kayıtlardan ayrıdır."
            });
            await program.SaveChangesAsync(cancellationToken);
            await accounts.SaveChangesAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return provisioned;
    }

    private static bool ValidHash(string? value)
    {
        if (value is null || !StudentPassword.IsHash(value)) return false;
        var parts = value.Split('$');
        if (parts.Length != 3) return false;
        try
        {
            return Convert.FromBase64String(parts[1]).Length == 16 &&
                   Convert.FromBase64String(parts[2]).Length == 32;
        }
        catch (FormatException) { return false; }
    }

    private static (string FirstName, string LastName) SplitName(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2) throw new InvalidDataException("Pilot öğrenci adı ve soyadı ayrı olmalıdır.");
        return (string.Join(' ', parts[..^1]), parts[^1]);
    }

    private static void AddSampleAcademicEvents(ProgramDbContext program, Guid participationId,
        DateOnly from)
    {
        for (var offset = 0; offset <= 34; offset++)
        {
            var date = from.AddDays(offset);
            if (date.DayOfWeek == DayOfWeek.Monday)
                program.AcademicEvents.Add(SampleEvent(participationId, date, "Class",
                    "Örnek ders 1 · SÜMOB verisi değil", new TimeOnly(9, 0), new TimeOnly(11, 0)));
            if (date.DayOfWeek == DayOfWeek.Wednesday)
                program.AcademicEvents.Add(SampleEvent(participationId, date, "Class",
                    "Örnek ders 2 · SÜMOB verisi değil", new TimeOnly(13, 0), new TimeOnly(15, 0)));
        }
        var exam = from.AddDays(7);
        while (exam.DayOfWeek != DayOfWeek.Friday) exam = exam.AddDays(1);
        program.AcademicEvents.Add(SampleEvent(participationId, exam, "Exam",
            "Örnek sınav · SÜMOB verisi değil", new TimeOnly(10, 0), new TimeOnly(11, 0)));
    }

    private static AcademicEvent SampleEvent(Guid participationId, DateOnly date,
        string kind, string title, TimeOnly start, TimeOnly end) => new()
    {
        ParticipationId = participationId, Date = date, Kind = kind, Title = title,
        StartTime = start, EndTime = end, Source = "SyntheticPilot"
    };
}
