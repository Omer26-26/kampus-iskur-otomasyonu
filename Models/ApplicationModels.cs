namespace IskurOtomasyonu.Models;

public static class ApplicationDocuments
{
    public static readonly IReadOnlyList<DocumentRequirement> Requirements =
    [
        new("application-form", "Başvuru formu", "Dönemin resmî duyurusundaki form"),
        new("identity", "Kimlik fotokopisi", "Ön ve arka yüzün okunaklı kopyası"),
        new("family-record", "Nüfus kayıt örneği", "Aile üyelerini gösteren belge", true),
        new("student-certificate", "Öğrenci belgesi", "Güncel öğrenci belgesi"),
        new("residence", "Yerleşim yeri belgesi", "Güncel ikamet bilgisi"),
        new("household-members", "Aynı hanede ikamet edenler", "Hanede yaşayan kişileri gösteren belge", true),
        new("sgk", "SGK hizmet dökümü", "Güncel sigortalılık kaydı"),
        new("criminal-record", "Adli sicil kaydı", "Güncel adli sicil belgesi"),
        new("health", "Sağlık raporu", "Çalışmaya uygunluk raporu"),
        new("commitment", "Taahhütname", "Dönemin duyurusundaki imzalı metin"),
        new("income", "Hane gelir belgesi", "Yurtta kalmayan öğrenciler için", true),
        new("monthly-declaration", "Aylık beyan formu", "Planlanan çalışma günlerini gösteren form")
    ];

    public static DocumentRequirement? Find(string key) =>
        Requirements.FirstOrDefault(item => item.Key == key);

    public static bool IsRequired(DocumentRequirement item, string residenceType) =>
        !item.Conditional || residenceType != "Dorm";
}

public record DocumentRequirement(string Key, string Title, string Hint, bool Conditional = false);

public class UploadedApplicationDocument
{
    public string Kind { get; set; } = "";
    public string OriginalName { get; set; } = "";
    public string StoredName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long Size { get; set; }
    public DateTimeOffset UploadedAt { get; set; }
    public string ReviewStatus { get; set; } = "Pending";
    public string? ReviewNote { get; set; }
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
}

public class StudentApplication
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string StudentEmail { get; set; } = "";
    public string StudentName { get; set; } = "";
    public string ResidenceType { get; set; } = "Other";
    public string Status { get; set; } = "Draft";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public string? DecisionNote { get; set; }
    public List<UploadedApplicationDocument> Documents { get; set; } = [];
    public List<UploadedApplicationDocument> DocumentHistory { get; set; } = [];

    public int RequiredCount => ApplicationDocuments.Requirements.Count(item => ApplicationDocuments.IsRequired(item, ResidenceType));
    public int UploadedCount => ApplicationDocuments.Requirements.Count(item =>
        ApplicationDocuments.IsRequired(item, ResidenceType) && Documents.Any(document => document.Kind == item.Key && document.ReviewStatus != "Rejected"));
    public bool IsComplete => UploadedCount == RequiredCount;
}
