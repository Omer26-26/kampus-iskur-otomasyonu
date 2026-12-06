using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

// Exact identities of the hosted preview accounts, used only to deny their
// authentication and to scope their explicit, audited retirement.
public sealed record HostedDemoAccount(string Key, string Label, string Login, Guid Id,
    string Role, string IdentityMarker);

public static class HostedDemoAccountCatalog
{
    public const string StudentOneNumber = "990101901";
    public static readonly Guid StudentOneDemoUnitId = new("f1910000-0000-4000-8000-000000000002");

    public static readonly IReadOnlyList<HostedDemoAccount> Accounts =
    [
        new("manager", "Yönetici", "test_yonetici@selcuk.edu.tr",
            Guid.Parse("f1900000-0000-4000-8000-000000000101"), ProgramRoles.TechnicalAdmin, "Test Yönetici"),
        new("secretary", "Fakülte sekreteri", "test_sekreter@selcuk.edu.tr",
            Guid.Parse("f1900000-0000-4000-8000-000000000104"), ProgramRoles.Secretary, "Test Fakülte Sekreteri"),
        new("student-one", "Öğrenci 1", StudentOneNumber,
            Guid.Parse("f1900000-0000-4000-8000-000000000001"), ProgramRoles.Student, "test.ogrenci1@example.invalid"),
        new("student-two", "Öğrenci 2", "990101902",
            Guid.Parse("f1900000-0000-4000-8000-000000000002"), ProgramRoles.Student, "test.ogrenci2@example.invalid")
    ];

    public static bool IsHostedStaff(Guid id) => Accounts.Any(account =>
        account.Id == id && account.Role != ProgramRoles.Student);

    public static bool IsHostedStudent(Guid id) => Accounts.Any(account =>
        account.Id == id && account.Role == ProgramRoles.Student);

}
