using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;

static class LeaveRulesTests
{
    public static void Run()
    {
        var checks = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("FAIL " + name);
            Console.WriteLine("PASS " + name);
            checks++;
        }

        Check(ProgramLeaveRules.Entitlement(false) == 10m && ProgramLeaveRules.Entitlement(true) == 10m,
            "Asıl ve yedek için yeni varsayılan hak 10 gün");
        Check(ProgramLeaveRules.Entitlement((decimal?)null) == 10m
              && ProgramLeaveRules.Entitlement((decimal?)7m) == 7m,
            "Kişisel hak eski dönem değerini koruyabilir");
        Check(ProgramLeaveRules.Entitlement(new Participation { LeaveEntitlement = 7m }) == 7m
              && ProgramLeaveRules.Entitlement(new Participation()) == 10m,
            "Katılımın saklanan kişisel hakkı varsayılanı geçersiz kılar");
        var existing = new[]
        {
            new ProgramLeave { Type = "İzin", State = "Onaylandı", Days = 2m },
            new ProgramLeave { Type = "İzin", State = "Bekliyor", Days = 1m },
            new ProgramLeave { Type = "İzin", State = "İade", Days = 1m },
            new ProgramLeave { Type = "Sağlık raporu", State = "Onaylandı", Days = 1m }
        };
        Check(ProgramLeaveRules.Available(10m, existing) == 7m,
            "Yeni kesin izin ve eski bekleyen talep bakiyeden düşer");
        Check(ProgramLeaveRules.Available(1m, existing) == 0m,
            "Kota kullanımdan düşükse görünen bakiye sıfırdır");
        Check(ProgramLeaveRules.AvailableFromMovements(10m, [-1m, -1m, -1m, 1m, 1m]) == 9m,
            "Üç izin kullanımından ikisinin iadesi hak defterinde net bir gün bırakır");

        var end = new DateOnly(2027, 9, 30);
        Check(ProgramLeaveRules.CanUseInFinalMonth(new(2027, 8, 20), end, 0m)
              && ProgramLeaveRules.CanUseInFinalMonth(new(2027, 9, 20), null, 0m),
            "Son ay kuralı yalnız bilinen bitiş ayına uygulanır");
        Check(!ProgramLeaveRules.CanUseInFinalMonth(new(2027, 9, 20), end, 0m)
              && ProgramLeaveRules.CanUseInFinalMonth(new(2027, 9, 20), end, 1m),
            "Son ayda toplam hak tüketilemez");
        Check(!ProgramLeaveRules.CanUseInFinalMonth(new(2027, 9, 20), end, 1m, 2m)
              && ProgramLeaveRules.CanUseInFinalMonth(new(2027, 9, 20), end, 2m, 2m),
            "Son ay asgari bakiye dönem parametresiyle ayarlanabilir");
        var activeWithPlannedEnd = new Participation
        {
            Start = new DateOnly(2026, 10, 1), End = null, PlannedEnd = end
        };
        Check(!ProgramLeaveRules.CanUseInFinalMonth(new(2027, 9, 20),
                  activeWithPlannedEnd.PlannedEnd ?? activeWithPlannedEnd.End, 0m)
              && ProgramLeaveRules.CanUseInFinalMonth(new(2027, 8, 20),
                  activeWithPlannedEnd.PlannedEnd ?? activeWithPlannedEnd.End, 0m),
            "Katılım aktif ve fiilî bitiş boş olsa da planlı son ayda izin hakkı tamamen tüketilemez");
        var afterPlannedEnd = ProgramRules.ValidatePlan(activeWithPlannedEnd, 2027, 10,
            [new PlanSelection(new DateOnly(2027, 10, 4), "Tam", false)], [],
            new ProgramPolicy(), new DateTimeOffset(2027, 9, 1, 10, 0, 0, TimeSpan.FromHours(3)),
            manager: true, declaration: true, explanation: null);
        Check(afterPlannedEnd is not null && afterPlannedEnd.Contains("katılım dönemi"),
            "Fiilî bitiş boşken de planlı bitiş sonrasına çalışma günü eklenemez");

        var monday = new DateOnly(2026, 11, 16);
        var wednesday = new DateOnly(2026, 11, 18);
        var friday = new DateOnly(2026, 11, 20);
        var planned = new[] { monday, wednesday, friday };
        var resolution = ProgramLeaveRules.ResolveThreeLeaveWeek(planned, planned, wednesday);
        Check(resolution is { KeptDate: var kept } && kept == wednesday
              && resolution.RemovedDates.SequenceEqual(new[] { monday, friday }),
            "Üç izinli planda bir gün korunur ve iki gün çıkarılır");
        Check(ProgramLeaveRules.ResolveThreeLeaveWeek(planned, [monday, wednesday], wednesday) is null
              && ProgramLeaveRules.ResolveThreeLeaveWeek(planned, planned, new(2026, 11, 19)) is null,
            "Eksik izin veya seçili olmayan koruma günü düzeltilemez");
        Check(ProgramLeaveRules.ResolveThreeLeaveWeek(planned.Append(new DateOnly(2026, 11, 19)),
                  planned.Append(new DateOnly(2026, 11, 19)), wednesday) is null,
            "Haftada tam üç plan tarihi olmayan durum üç gün düzeltmesine girmez");

        Console.WriteLine($"RESULT: {checks} leave-rule checks passed.");
    }
}
