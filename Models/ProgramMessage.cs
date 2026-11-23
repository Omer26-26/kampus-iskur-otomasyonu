using System.ComponentModel.DataAnnotations;

namespace IskurOtomasyonu.Models;

// Sender and recipient refer to the signed-in account IDs (Staff or Students in
// ApplicationDbContext). These cross-context IDs are deliberately not EF navigations.
public sealed class ProgramMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required, MaxLength(200)] public string Faculty { get; set; } = ProgramRoles.ProgramFaculty;
    public Guid SenderId { get; set; }
    [Required, MaxLength(30)] public string SenderRole { get; set; } = "";
    public Guid RecipientId { get; set; }
    [Required, MaxLength(30)] public string RecipientRole { get; set; } = "";
    public Guid? ParticipationId { get; set; }
    public Guid? UnitId { get; set; }
    [MaxLength(30)] public string? RelatedKind { get; set; }
    public Guid? RelatedRecordId { get; set; }
    [Required, MaxLength(150)] public string Subject { get; set; } = "";
    [Required, MaxLength(4000)] public string Body { get; set; } = "";
    public DateTimeOffset SentAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReadAt { get; set; }
}

public sealed record ProgramMessageDestination(string Key, string Label, Guid RecipientId,
    string RecipientRole, Guid? ParticipationId, Guid? UnitId);

public sealed record ProgramMessageItem(ProgramMessage Message, string OtherParty, bool Incoming);

public sealed class ProgramMessagesPage
{
    public string Role { get; init; } = "";
    public IReadOnlyList<ProgramMessageDestination> Destinations { get; init; } = [];
    public IReadOnlyList<ProgramMessageItem> Items { get; init; } = [];
}
