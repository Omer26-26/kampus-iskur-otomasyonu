namespace IskurOtomasyonu.Models;

public class MemberImportViewModel
{
    public List<MemberImportResult> Results { get; set; } = new();
    public string? Error { get; set; }
}
public record MemberImportResult(int Row, string StudentNo, bool Success, string Message);
