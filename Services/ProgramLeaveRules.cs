using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

// main/LeaveService davranışını mevcut katılım ve yarım gün modeline uyarlar.
public static class ProgramLeaveRules
{
    public static string? ValidateReason(string? reason) => string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 10
        ? "Gerekçeyi en az 10 karakterle açıklayın. Sağlık tanısı veya hassas bilgi yazmayın."
        : reason.Trim().Length > 500 ? "Gerekçe en fazla 500 karakter olabilir." : null;

    public static decimal Available(decimal entitlement, IEnumerable<ProgramLeave> leaves) => entitlement
        - leaves.Where(l => l.Type == "İzin" && l.State is "Bekliyor" or "Onaylandı").Sum(l => l.Days);

    public static bool CanRequest(decimal entitlement, IEnumerable<ProgramLeave> leaves, decimal days)
        => days > 0 && Available(entitlement, leaves) >= days;
}
