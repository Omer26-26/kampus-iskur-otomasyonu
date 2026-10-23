using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
namespace IskurOtomasyonu.Services;

public static class StaticQrRules
{
    public static string Payload(Guid posterId)=>"ISKUR:1:"+posterId.ToString("N");
    public static bool TryParse(string? payload,out Guid posterId)
    {
        posterId=default;
        return payload is {Length:40}&&payload.StartsWith("ISKUR:1:",StringComparison.Ordinal)&&Guid.TryParseExact(payload[8..],"N",out posterId)&&posterId!=Guid.Empty;
    }
    public static Guid WindowId(Guid posterId,DateOnly date,string operation)=>AttendanceCampusSeed.Id($"static-window:{posterId:N}:{date:yyyy-MM-dd}:{operation}");
    public static Guid GroupId(Guid posterId,DateOnly date)=>AttendanceCampusSeed.Id($"static-group:{posterId:N}:{date:yyyy-MM-dd}");
    public static (DateTimeOffset EntryStart,DateTimeOffset EntryEnd,DateTimeOffset ExitStart,DateTimeOffset ExitEnd) Ranges(QrSchedule schedule,DateOnly date)
    {
        var entry=new DateTimeOffset(date.ToDateTime(schedule.EntryTime),TimeSpan.FromHours(3));
        var exit=new DateTimeOffset(date.ToDateTime(schedule.ExitTime),TimeSpan.FromHours(3));
        return(entry,entry.AddMinutes(schedule.WindowMinutes),exit,exit.AddMinutes(schedule.WindowMinutes));
    }
}
