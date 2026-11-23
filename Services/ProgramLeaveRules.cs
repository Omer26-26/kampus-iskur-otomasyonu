using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

// Yeni katılımlarda varsayılan hak 10 gündür. Eski dönem hakları kişi bazında korunur.
public static class ProgramLeaveRules
{
    public const decimal DefaultEntitlement = 10m;

    // Geriye dönük çağrı imzası: yedek/asıl ayrımı yeni izin hakkını değiştirmez.
    public static decimal Entitlement(bool isReserve) => DefaultEntitlement;
    public static decimal Entitlement(Participation participation) => Entitlement(participation.LeaveEntitlement);
    public static decimal Entitlement(decimal? individualEntitlement) => individualEntitlement is >= 0m
        ? individualEntitlement.Value
        : individualEntitlement is null ? DefaultEntitlement : throw new ArgumentOutOfRangeException(nameof(individualEntitlement));
    public static bool IsWorkingDay(DateOnly date, IReadOnlySet<DateOnly> holidays) => date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !holidays.Contains(date);
    public static decimal CountDays(IEnumerable<PlannedDay> days, IReadOnlySet<DateOnly> holidays) => days
        .Where(d => IsWorkingDay(d.Date, holidays)).GroupBy(d => d.Date)
        .Count();
    public static string? ValidateReason(string? reason) => string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 10
        ? "Gerekçeyi en az 10 karakterle açıklayın. Sağlık tanısı veya hassas bilgi yazmayın."
        : reason.Trim().Length > 500 ? "Gerekçe en fazla 500 karakter olabilir." : null;

    // Bekleyen eski talepler de ayrılmış hak sayılır; yeni izinler doğrudan Onaylandı olur.
    public static decimal Available(decimal entitlement, IEnumerable<ProgramLeave> leaves) => Math.Max(0m, entitlement
        - leaves.Where(l => l.Type == "İzin" && l.State is "Bekliyor" or "Onaylandı").Sum(l => l.Days));

    // Hak defterinde kullanım negatif, iade pozitif harekettir.
    public static decimal AvailableFromMovements(decimal entitlement, IEnumerable<decimal> signedMovements)
        => Math.Max(0m, entitlement + signedMovements.Sum());

    public static bool CanUseInFinalMonth(DateOnly date, DateOnly? participationEnd, decimal balanceAfterUse, decimal? minimumRemainingBalance = null)
    {
        if (minimumRemainingBalance is < 0m) throw new ArgumentOutOfRangeException(nameof(minimumRemainingBalance));
        if (participationEnd is not DateOnly end || date.Year != end.Year || date.Month != end.Month) return true;
        return balanceAfterUse > 0m && (minimumRemainingBalance is null || balanceAfterUse >= minimumRemainingBalance.Value);
    }

    public static ThreeLeaveWeekResolution? ResolveThreeLeaveWeek(
        IEnumerable<DateOnly> plannedDates, IEnumerable<DateOnly> activeLeaveDates, DateOnly keepDate)
    {
        var monday = keepDate.AddDays(-(((int)keepDate.DayOfWeek + 6) % 7));
        var planned = plannedDates.Distinct().Where(d => d >= monday && d < monday.AddDays(7)).Order().ToArray();
        if (planned.Length != 3 || !planned.Contains(keepDate)) return null;
        var leaves = activeLeaveDates.ToHashSet();
        return planned.All(leaves.Contains)
            ? new ThreeLeaveWeekResolution(keepDate, planned.Where(d => d != keepDate).ToArray())
            : null;
    }

    public static bool CanRequest(decimal entitlement, IEnumerable<ProgramLeave> leaves, decimal days)
        => days > 0 && Available(entitlement, leaves) >= days;
}

public sealed record ThreeLeaveWeekResolution(DateOnly KeptDate, IReadOnlyList<DateOnly> RemovedDates);
