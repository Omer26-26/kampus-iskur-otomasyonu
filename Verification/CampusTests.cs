using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;

internal static class CampusTests
{
    public static void Run()
    {
        var count=0;void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);count++;}
        var now=DateTimeOffset.UtcNow;
        var main=AttendanceCampusSeed.Campuses().Single(c=>c.IsMainCampus);
        string? Validate(AttendanceCampus campus,double? lat,double? lon,double? accuracy=5,long? at=null) => CampusLocation.Validate(campus,lat,lon,accuracy,at??now.ToUnixTimeMilliseconds(),now);
        Check(Validate(main,38.02365,32.50537)==null,"Ana kampüs merkezinde kabul");
        Check(Validate(main,38.02074,32.51203)==null,"Ana kampüs hastane alanında kabul");
        Check(Validate(main,38.035,32.508)==null,"Ana kampüs kuzeyinde kabul");
        Check(Validate(main,37.99,32.5)!=null,"Ana kampüs dışında ret");
        Check(Validate(main,null,32.5)!=null,"Konumsuz ret");
        Check(Validate(main,double.NaN,32.5)!=null,"NaN ret");
        Check(Validate(main,38.02365,32.50537,51)!=null,"Hassas olmayan konum ret");
        Check(Validate(main,38.02365,32.50537,5,now.AddMinutes(-2).ToUnixTimeMilliseconds())!=null,"Eski konum ret");
        Check(Validate(main,38.02365,32.50537,5,now.AddMinutes(1).ToUnixTimeMilliseconds())!=null,"İleri zamanlı konum ret");
        var external=new AttendanceCampus{Latitude=39,Longitude=33,RadiusMeters=100};
        Check(Validate(external,39,33)==null,"Dış yerleşke kendi merkezinde kabul");
        Check(Validate(external,38.02365,32.50537)!=null,"Dış yerleşke öğrencisi ana kampüste kabul edilmez");
        Check(Validate(main,39,33)!=null,"Ana kampüs öğrencisi dış yerleşkede kabul edilmez");
        Check(!CampusLocation.Configured(new()),"Koordinatsız alan kapalı");
        Check(CampusLocation.Boundary("[null,[38,32],[39,33]]")==null,"Bozuk alan ret");
        Check(CampusLocation.Boundary("[[38,32],[38,32],[38,32]]")==null,"Tek noktadan alan oluşmaz");
        var mappings=AttendanceCampusSeed.Mappings();
        Check(mappings.Select(m=>m.Faculty).Distinct().Count()==mappings.Count,"Her okul tek yerleşkeye bağlı");
        Check(mappings.Single(m=>m.Faculty=="Teknoloji Fakültesi").CampusId==main.Id,"Teknoloji ana kampüse bağlı");
        Check(FacultyConstants.Faculties.Count==24&&mappings.Count==24,"Kapsam yalnız kullanıcının 24 fakültesi");
        Check(!mappings.Any(m=>m.Faculty.Contains("Yüksekokul")),"MYO eşleştirmeleri kaldırıldı");
        Check(mappings.Single(m=>m.Faculty=="Eğitim Fakültesi").CampusId==main.Id&&mappings.Single(m=>m.Faculty=="İlahiyat Fakültesi").CampusId==main.Id,"Eğitim ve İlahiyat ana kampüse bağlı");
        Check(mappings.Single(m=>m.Faculty=="Kulu Sağlık Bilimleri Fakültesi").CampusId!=main.Id,"Kulu fakültesi ana kampüse atanmaz");
        var kulu=AttendanceCampusSeed.Campuses().Single(c=>c.Id==AttendanceCampusSeed.Id("Kulu Sağlık Bilimleri Fakültesi"));
        var bozkir=AttendanceCampusSeed.Campuses().Single(c=>c.Id==AttendanceCampusSeed.Id("Bozkır Meslek Yüksekokulu"));
        Check(Validate(kulu,39.0654094,33.0568616)==null,"Kullanıcı isteğiyle Kulu fakültesinde verilen konum kabul edilir");
        Check(Validate(bozkir,37.194036,32.227371)!=null&&!bozkir.Active,"Bozkır arşiv alanı pasif ve yoklamaya kapalı");
        Check(Validate(kulu,39.0655952,33.0540874)!=null,"Kulu harita görünüm merkezi okul koordinatı sayılmaz");
        Check(Validate(bozkir,37.194036,32.2247961)!=null,"Bozkır harita görünüm merkezi okul koordinatı sayılmaz");
        Check(Validate(kulu,38.02365,32.50537)!=null&&Validate(bozkir,38.02365,32.50537)!=null,"Kulu ve Bozkır için ana kampüste ret");
        Check(Validate(kulu,37.194036,32.227371)!=null&&Validate(bozkir,39.0654094,33.0568616)!=null,"Kulu ve Bozkır birbirlerinin alanında kabul edilmez");
        var aksehir=AttendanceCampusSeed.Campuses().Single(c=>c.Id==AttendanceCampusSeed.Id("Akşehir Mühendislik ve Mimarlık Fakültesi"));
        Check(Validate(aksehir,38.3752359,31.4213265)==null,"Akşehir mühendislik okul işaretinde kabul");
        Check(Validate(aksehir,38.3752359,31.4187516)!=null,"Akşehir harita görünüm merkezi okul işareti değildir");
        Check(mappings.All(m=>CampusLocation.Configured(AttendanceCampusSeed.Campuses().Single(c=>c.Id==m.CampusId))),"24 fakültenin tamamının konum alanı hazır");
        Check(AttendanceCampusSeed.Campuses().Where(c=>c.Active).Count()==6,"Bir ana kampüs ve beş dış fakülte alanı aktif");
        var window=new QrWindow{Start=now.AddMinutes(-1),End=now.AddMinutes(1),Secret=Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))};
        var token=ProgramRules.Token(window,now);window.Operation="Exit";
        Check(!ProgramRules.ValidToken(window,token,now),"Giriş QR imzası çıkışa dönüştürülemez");
        Console.WriteLine($"{count} kampüs/işlem kontrolü başarılı.");
    }
}
