namespace IskurOtomasyonu.Services;

public enum StaffDirectoryStatus { Found, NotFound, Unavailable, InvalidEmail }

public sealed record InstitutionalStaffProfile(string Email, string FullName, bool Active, string? SicilNo);
public sealed record StaffDirectoryResult(StaffDirectoryStatus Status, InstitutionalStaffProfile? Profile = null);

// Boundary for the future university personnel API. Passwords and SSO tokens are
// deliberately outside this contract: a personnel lookup cannot authenticate a user.
public interface IInstitutionalStaffDirectory
{
    Task<StaffDirectoryResult> FindByEmailAsync(string email, CancellationToken cancellationToken = default);
}

// Deterministic preview adapter; callers can distinguish a missing person from an
// unavailable institutional service before deciding whether to use manual verification.
public sealed class PreviewInstitutionalStaffDirectory(
    IEnumerable<InstitutionalStaffProfile> profiles,
    bool available = true) : IInstitutionalStaffDirectory
{
    private readonly IReadOnlyDictionary<string, InstitutionalStaffProfile> profilesByEmail = profiles
        .ToDictionary(p => p.Email.Trim().ToLowerInvariant(), StringComparer.Ordinal);

    public Task<StaffDirectoryResult> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var normalized = email?.Trim().ToLowerInvariant() ?? "";
        const string domain = "@selcuk.edu.tr";
        if (!normalized.EndsWith(domain, StringComparison.Ordinal) ||
            normalized.Length == domain.Length ||
            normalized[..^domain.Length].Contains('@') || normalized.Any(char.IsWhiteSpace))
            return Task.FromResult(new StaffDirectoryResult(StaffDirectoryStatus.InvalidEmail));
        if (!available) return Task.FromResult(new StaffDirectoryResult(StaffDirectoryStatus.Unavailable));
        return Task.FromResult(profilesByEmail.TryGetValue(normalized, out var profile)
            ? new StaffDirectoryResult(StaffDirectoryStatus.Found, profile)
            : new StaffDirectoryResult(StaffDirectoryStatus.NotFound));
    }
}
