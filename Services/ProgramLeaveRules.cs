using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

// main/LeaveService davranışını mevcut katılım ve yarım gün modeline uyarlar.
public static class ProgramLeaveRules
{
    public static decimal Entitlement(bool isReserve) => isReserve ? 7m : 10m;
    public static decimal Entitlement(Participation participation) => Entitlement(participation.IsReserve);
    public static bool IsWorkingDay(DateOnly date, IReadOnlySet<DateOnly> holidays) => date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !holidays.Contains(date);
    public static decimal CountDays(IEnumerable<PlannedDay> days, IReadOnlySet<DateOnly> holidays) => days
        .Where(d => IsWorkingDay(d.Date, holidays)).GroupBy(d => d.Date)
        .Count();
    public static string? ValidateReason(string? reason) => string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 10
        ? "Gerekçeyi en az 10 karakterle açıklayın. Sağlık tanısı veya hassas bilgi yazmayın."
        : reason.Trim().Length > 500 ? "Gerekçe en fazla 500 karakter olabilir." : null;

    public static decimal Available(decimal entitlement, IEnumerable<ProgramLeave> leaves) => entitlement
        - leaves.Where(l => l.Type == "İzin" && l.State is "Bekliyor" or "Onaylandı").Sum(l => l.Days);

    public static bool CanRequest(decimal entitlement, IEnumerable<ProgramLeave> leaves, decimal days)
        => days > 0 && Available(entitlement, leaves) >= days;
}
