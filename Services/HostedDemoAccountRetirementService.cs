using System.Data;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace IskurOtomasyonu.Services;

public sealed record HostedDemoAccountRow(string Label, string Login, string State,
    string RelatedRecords);
public sealed record OtherHostedTestStaffRow(Guid Id, string Login, string Role,
    bool Active, bool HasCredentials);

public sealed record HostedDemoRetirementPreview(
    IReadOnlyList<HostedDemoAccountRow> Accounts,
    IReadOnlyList<string> Blockers,
    IReadOnlyList<OtherHostedTestStaffRow> OtherTestStaff,
    bool CanRetire);

// The four fixed preview accounts require immutable IDs and matching identity markers.
// Older test personnel are separate, individually confirmed operations. Staff history
// rows remain inactive and credential-free; student login rows and links are removed.
public sealed class HostedDemoAccountRetirementService(
    ApplicationDbContext accounts, TimeProvider clock)
{
    private static readonly Guid[] StaffIds = HostedDemoAccountCatalog.Accounts
        .Where(a => a.Role != ProgramRoles.Student).Select(a => a.Id).ToArray();
    private static readonly Guid[] StudentIds = HostedDemoAccountCatalog.Accounts
        .Where(a => a.Role == ProgramRoles.Student).Select(a => a.Id).ToArray();
    private static readonly IReadOnlyDictionary<string, string> OtherTestRoles =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["test_dekan@selcuk.edu.tr"] = "FACULTY",
            ["test_bolum@selcuk.edu.tr"] = "HEAD",
            ["test_danisman@selcuk.edu.tr"] = "ADVISOR"
        };

    public async Task<HostedDemoRetirementPreview> PreviewAsync(Guid actorId,
        CancellationToken cancellationToken = default)
    {
        await using var program = NewProgramContext();
        return await EvaluateAsync(program, actorId, cancellationToken);
    }

    public async Task<int> RetireAsync(Guid actorId, string requestId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await accounts.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await using var program = NewProgramContext();
        await program.Database.UseTransactionAsync(transaction.GetDbTransaction(), cancellationToken);
        var preview = await EvaluateAsync(program, actorId, cancellationToken);
        if (!preview.CanRetire)
            throw new InvalidOperationException(string.Join(" ", preview.Blockers));

        var staff = await accounts.Staff.Where(s => StaffIds.Contains(s.Id)).ToListAsync(cancellationToken);
        var students = await accounts.Students.Where(s => StudentIds.Contains(s.Id)).ToListAsync(cancellationToken);
        var links = await accounts.AccountLinks.Where(l => StudentIds.Contains(l.AccountId))
            .ToListAsync(cancellationToken);
        var staffChanges = staff.Count(row => row.IsActive ||
            !string.IsNullOrEmpty(row.PasswordHash) || !string.IsNullOrEmpty(row.PasswordSalt));
        foreach (var row in staff)
        {
            row.IsActive = false;
            row.PasswordHash = string.Empty;
            row.PasswordSalt = string.Empty;
        }
        accounts.AccountLinks.RemoveRange(links);
        accounts.Students.RemoveRange(students);
        await accounts.SaveChangesAsync(cancellationToken);

        var changed = staffChanges + students.Count;
        if (changed > 0)
        {
            program.Audits.Add(new ProgramAudit
            {
                At = clock.GetUtcNow().UtcDateTime, Actor = actorId.ToString(),
                Faculty = ProgramRoles.ProgramFaculty, RequestId = requestId,
                Action = "Barındırılan test giriş hesapları kaldırıldı", Record = "HostedDemo",
                Detail = $"Personel={staffChanges}; Ogrenci={students.Count}; PersonelKimlikleri={string.Join(",", staff.Select(s => s.Id))}; OgrenciKimlikleri={string.Join(",", students.Select(s => s.Id))}"
            });
            await program.SaveChangesAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return changed;
    }

    public async Task<bool> RetireOlderTestStaffAsync(Guid actorId, Guid staffId,
        string requestId, CancellationToken cancellationToken = default)
    {
        if (StaffIds.Contains(actorId))
            throw new InvalidOperationException("Test yönetici hesabı kendi temizliğini başlatamaz.");
        await using var transaction = await accounts.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        await using var program = NewProgramContext();
        await program.Database.UseTransactionAsync(transaction.GetDbTransaction(), cancellationToken);
        var row = await accounts.Staff.SingleOrDefaultAsync(s => s.Id == staffId, cancellationToken);
        if (row is null || !OtherTestRoles.TryGetValue(row.Username, out var expectedRole) ||
            row.Role != expectedRole)
            throw new InvalidOperationException("Kayıt doğrulanmış eski test personeli değil.");
        var today = ProgramRules.Today(clock.GetUtcNow());
        if (await program.UnitStaffAssignments.AnyAsync(a => a.StaffId == row.Id &&
                a.From <= today && (a.Until == null || a.Until >= today), cancellationToken) ||
            await program.StudentStaffAssignments.AnyAsync(a => a.StaffId == row.Id &&
                a.From <= today && (a.Until == null || a.Until >= today), cancellationToken))
            throw new InvalidOperationException("Etkin atamalar gerçek personele devredilmeden hesap kaldırılamaz.");
        var changed = row.IsActive || !string.IsNullOrEmpty(row.PasswordHash) ||
            !string.IsNullOrEmpty(row.PasswordSalt);
        row.IsActive = false;
        row.PasswordHash = string.Empty;
        row.PasswordSalt = string.Empty;
        if (changed)
        {
            await accounts.SaveChangesAsync(cancellationToken);
            program.Audits.Add(new ProgramAudit
            {
                At = clock.GetUtcNow().UtcDateTime, Actor = actorId.ToString(),
                Faculty = ProgramRoles.ProgramFaculty, RequestId = requestId,
                Action = "Eski test personeli girişi kaldırıldı", Record = row.Id.ToString(),
                Detail = $"Rol={expectedRole}; KullaniciAdi={row.Username}"
            });
            await program.SaveChangesAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return changed;
    }

    private ProgramDbContext NewProgramContext()
    {
        if (!accounts.Database.IsSqlServer())
            throw new InvalidOperationException("Test hesabı temizliği yalnız SQL Server üzerinde çalışır.");
        var options = new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlServer(accounts.Database.GetDbConnection()).Options;
        return new ProgramDbContext(options);
    }

    private async Task<HostedDemoRetirementPreview> EvaluateAsync(ProgramDbContext program,
        Guid actorId, CancellationToken cancellationToken)
    {
        var staff = await accounts.Staff.AsNoTracking()
            .Where(s => StaffIds.Contains(s.Id)).ToListAsync(cancellationToken);
        var students = await accounts.Students.AsNoTracking()
            .Where(s => StudentIds.Contains(s.Id)).ToListAsync(cancellationToken);
        var today = ProgramRules.Today(clock.GetUtcNow());
        var linked = await program.AccountLinks.AsNoTracking()
            .Where(l => StudentIds.Contains(l.AccountId))
            .ToListAsync(cancellationToken);
        var programStudentIds = linked.Select(l => l.ProgramStudentId).Distinct().ToList();
        var linkedMemberIds = linked.Select(l => l.MemberId).Distinct().ToList();
        var linkedStudents = await program.Students.AsNoTracking()
            .Where(s => programStudentIds.Contains(s.Id)).ToListAsync(cancellationToken);
        var linkedMembers = await program.LegacyMembers.AsNoTracking()
            .Where(m => linkedMemberIds.Contains(m.Id)).ToListAsync(cancellationToken);
        var blockers = new List<string>();
        var rows = new List<HostedDemoAccountRow>();
        foreach (var identity in HostedDemoAccountCatalog.Accounts)
        {
            if (identity.Role == ProgramRoles.Student)
            {
                var account = students.SingleOrDefault(s => s.Id == identity.Id);
                var valid = account is null || account.StudentNo == identity.Login &&
                    account.StudentEmail == identity.IdentityMarker && account.FirstName == "Test";
                if (!valid) blockers.Add($"{identity.Label} kimliği beklenen test kaydıyla eşleşmiyor.");
                var link = linked.SingleOrDefault(l => l.AccountId == identity.Id);
                var profileCount = link is null ? 0 :
                    linkedStudents.Count(s => s.Id == link.ProgramStudentId);
                var participationCount = link is null ? 0 : await program.Participations.AsNoTracking()
                    .CountAsync(p => p.StudentId == link.ProgramStudentId, cancellationToken);
                rows.Add(new(identity.Label, identity.Login, account is null ? "Hesap yok" :
                    valid ? "Kaldırılabilir test hesabı" : "Kimlik uyuşmazlığı",
                    $"Öğrenci profili: {profileCount}; katılım: {participationCount}"));
            }
            else
            {
                var account = staff.SingleOrDefault(s => s.Id == identity.Id);
                var valid = account is null || account.Username == identity.Login &&
                    account.FullName == identity.IdentityMarker && account.Role == identity.Role;
                if (!valid) blockers.Add($"{identity.Label} kimliği beklenen test kaydıyla eşleşmiyor.");
                var unitAssignments = await program.UnitStaffAssignments.AsNoTracking()
                    .CountAsync(a => a.StaffId == identity.Id && a.From <= today &&
                        (a.Until == null || a.Until >= today), cancellationToken);
                var studentAssignments = await program.StudentStaffAssignments.AsNoTracking()
                    .CountAsync(a => a.StaffId == identity.Id && a.From <= today &&
                        (a.Until == null || a.Until >= today), cancellationToken);
                rows.Add(new(identity.Label, identity.Login, account is null ? "Hesap yok" :
                    valid ? account.IsActive ? "Etkin test hesabı" : "Zaten pasif" : "Kimlik uyuşmazlığı",
                    $"Etkin atama: {unitAssignments + studentAssignments}"));
            }
        }

        if (StaffIds.Contains(actorId))
            blockers.Add("Test yönetici hesabı kendi temizliğini başlatamaz.");
        var realSuperCount = await accounts.Staff.AsNoTracking().CountAsync(s =>
            s.IsActive && s.Role == ProgramRoles.TechnicalAdmin && !StaffIds.Contains(s.Id), cancellationToken);
        var realSecretaryCount = await accounts.Staff.AsNoTracking().CountAsync(s =>
            s.IsActive && s.Role == ProgramRoles.Secretary && s.Faculty == ProgramRoles.ProgramFaculty &&
            !StaffIds.Contains(s.Id), cancellationToken);
        if (realSuperCount < 1 || realSecretaryCount < 1)
            blockers.Add("Önce test dışı bir teknik yönetici ve fakülte sekreteri hesabı açılmalıdır.");

        if (await program.UnitStaffAssignments.AsNoTracking().AnyAsync(a =>
                StaffIds.Contains(a.StaffId) && a.From <= today &&
                (a.Until == null || a.Until >= today), cancellationToken) ||
            await program.StudentStaffAssignments.AsNoTracking().AnyAsync(a =>
                StaffIds.Contains(a.StaffId) && a.From <= today &&
                (a.Until == null || a.Until >= today), cancellationToken))
            blockers.Add("Test personelinin etkin birim/öğrenci atamaları kapatılmalı veya gerçek personele devredilmelidir.");

        foreach (var identity in HostedDemoAccountCatalog.Accounts.Where(a => a.Role == ProgramRoles.Student))
        {
            var account = students.SingleOrDefault(s => s.Id == identity.Id);
            var link = linked.SingleOrDefault(l => l.AccountId == identity.Id);
            if (link is null) continue;
            var profile = linkedStudents.SingleOrDefault(s => s.Id == link.ProgramStudentId);
            var member = linkedMembers.SingleOrDefault(m => m.Id == link.MemberId);
            if (account is null || profile is null || member is null ||
                profile.StudentNo != identity.Login || member.StudentNo != identity.Login ||
                profile.TcNo != account.TcNo || member.TcNo != account.TcNo ||
                profile.Faculty != ProgramRoles.ProgramFaculty ||
                member.Faculty != ProgramRoles.ProgramFaculty)
                blockers.Add($"{identity.Label} bağlantısındaki öğrenci ve kayıt kimlikleri uyuşmuyor.");
        }
        if (programStudentIds.Count > 0 && await program.Participations.AsNoTracking().AnyAsync(p =>
                programStudentIds.Contains(p.StudentId) && p.Start <= today &&
                (p.End == null || p.End >= today), cancellationToken))
            blockers.Add("Test öğrencilerinin etkin katılım dönemleri önce kapatılmalıdır.");

        var otherCandidates = await accounts.Staff.AsNoTracking()
            .Where(s => s.Username == "test_dekan@selcuk.edu.tr" ||
                s.Username == "test_bolum@selcuk.edu.tr" ||
                s.Username == "test_danisman@selcuk.edu.tr")
            .Select(s => new OtherHostedTestStaffRow(s.Id, s.Username, s.Role, s.IsActive,
                s.PasswordHash != "" || s.PasswordSalt != ""))
            .ToListAsync(cancellationToken);
        var workRemaining = staff.Any(s => s.IsActive || !string.IsNullOrEmpty(s.PasswordHash) ||
            !string.IsNullOrEmpty(s.PasswordSalt)) || students.Count > 0;
        return new(rows, blockers, otherCandidates, blockers.Count == 0 && workRemaining);
    }
}
