using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

// Explicit preview identities. These records must never be treated as real
// participants in accounting or payroll exports.
public sealed record SyntheticAccount(string Key, string Label, string Login, Guid Id, string Role);

public static class SyntheticAccountCatalog
{
    public static readonly IReadOnlyList<SyntheticAccount> Accounts =
    [
        new("atakan", "Atakan Arslan (demo)", "990101903",
            Guid.Parse("c3aa9898-8581-4d74-b315-ba7d44d39845"), ProgramRoles.Student),
        new("husnu", "Hüsnü Caner Eyüpoğlu (demo)", "990101904",
            Guid.Parse("14267276-f08e-4179-9daf-80651891ccfe"), ProgramRoles.Student),
        new("secretary", "Fakülte Sekreteri (demo)", "demo.fakulte.sekreteri@selcuk.edu.tr",
            Guid.Parse("bcde5df0-2b30-4864-9409-b6fd0fe7e381"), ProgramRoles.Secretary)
    ];

    public static readonly Guid[] ProgramStudentIds =
    [
        Guid.Parse("723c2f34-9ef9-459c-9b13-74e71538e143"),
        Guid.Parse("5bc1875e-0b07-4b6c-b150-fb396d38c4d9")
    ];

    public static readonly Guid[] MemberIds =
    [
        Guid.Parse("b85cf922-2503-4986-bfd0-eea626c3f90c"),
        Guid.Parse("ae4c097b-095e-42d1-a643-2a0a4e67eb58")
    ];

    public static readonly Guid[] ParticipationIds =
    [
        Guid.Parse("c575aca8-471b-4487-ac87-e674195ca97f"),
        Guid.Parse("7babe1d6-6e51-426e-b0b9-4e0bacbd2b9c")
    ];

    // The earlier hosted preview students still exist in some databases.
    // Their account IDs may have been retired while their program records remain.
    public static readonly string[] AllSyntheticStudentNumbers =
    [
        "990101901", "990101902", "990101903", "990101904"
    ];

    public static SyntheticAccount? Find(string? key) =>
        Accounts.FirstOrDefault(account => string.Equals(account.Key, key, StringComparison.Ordinal));

    public static (Guid ProgramStudentId, Guid MemberId, Guid ParticipationId)?
        StudentIdentity(Guid accountId)
    {
        var key = Accounts.FirstOrDefault(account => account.Id == accountId &&
            account.Role == ProgramRoles.Student)?.Key;
        var index = key switch { "atakan" => 0, "husnu" => 1, _ => -1 };
        return index < 0 ? null :
            (ProgramStudentIds[index], MemberIds[index], ParticipationIds[index]);
    }

    public static bool IsSyntheticStudentNo(string? studentNo) =>
        AllSyntheticStudentNumbers.Contains(studentNo) ||
        PilotCohortProvisioningService.IsPilotLogin(studentNo);

    public static bool IsSyntheticParticipation(Guid participationId) =>
        ParticipationIds.Contains(participationId);
}
