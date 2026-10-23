using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;

static class QrScheduleTests
{
    public static void Run()
    {
        var count=0;void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);count++;}
        Check(QrScheduleRules.Valid(new(9,0),new(17,0),15),"İki basit saat ve okutma süresi geçerli");
        Check(!QrScheduleRules.Valid(new(17,0),new(9,0),15),"Ters giriş/çıkış reddi");
        Check(!QrScheduleRules.Valid(new(9,0),new(9,10),15),"Çakışan aralık reddi");
        Check(!QrScheduleRules.Valid(new(9,0),new(23,55),15),"Ertesi güne taşan aralık reddi");
        Check(!QrScheduleRules.Valid(new(9,0),new(17,0),0),"Sıfır süre reddi");
        var date=new DateOnly(2026,10,23);
        var global=new QrSchedule{Scope="ALL",EntryTime=new(8,0)};
        var own=new QrSchedule{Scope="Teknoloji Fakültesi",EntryTime=new(9,0)};
        var daily=new QrSchedule{Scope="Teknoloji Fakültesi",DayKey="2026-10-23",EntryTime=new(10,0)};
        var generalDay=new QrSchedule{Scope="ALL",DayKey="2026-10-23",EntryTime=new(11,0)};
        Check(QrScheduleRules.Resolve([],"ALL",date).EntryTime==new TimeOnly(9,0),"İlk kullanımda 09:00 varsayılanı");
        Check(QrScheduleRules.Resolve([global],"Teknoloji Fakültesi",date)==global,"Fakülte ayarı yoksa genel varsayılan");
        Check(QrScheduleRules.Resolve([global,own],"Teknoloji Fakültesi",date)==own,"Fakülte varsayılanı genel ayardan öncelikli");
        Check(QrScheduleRules.Resolve([global,own,daily,generalDay],"Teknoloji Fakültesi",date)==daily,"Fakülteye özel gün en öncelikli");
        Check(QrScheduleRules.Resolve([global,own,generalDay],"Teknoloji Fakültesi",date)==generalDay,"Genel güne özel ayar varsayılandan öncelikli");
        Check(QrScheduleRules.Resolve([global,own,daily],"Teknoloji Fakültesi",date.AddDays(1))==own,"Gün ayarı ertesi güne taşınmaz");
        Check(QrScheduleRules.Resolve([global,own,daily],"Fen Fakültesi",date)==global,"Başka fakültenin ayarı kullanılmaz");
        Console.WriteLine($"{count} QR saat ayarı kontrolü başarılı.");
    }
}
