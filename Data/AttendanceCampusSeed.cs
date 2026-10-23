using System.Security.Cryptography;
using System.Text;
using IskurOtomasyonu.Models;
namespace IskurOtomasyonu.Data;

// Başlangıç verileri: kaynak ve alan sürümü korunur. Sonraki kullanıcı düzenlemeleri otomatik ezilmez.
public static class AttendanceCampusSeed
{
    public static readonly Guid MainId = Id("Alaeddin Keykubat Kampüsü");
    public const string MainBoundary = "[[38.009182,32.5170368],[38.008952,32.5138879],[38.0083714,32.5127789],[38.0075855,32.5113382],[38.0107435,32.5054449],[38.0114575,32.5043437],[38.0120574,32.5036283],[38.015951,32.4989847],[38.0172654,32.4963607],[38.0193134,32.4934479],[38.0210884,32.4935938],[38.0273253,32.4966681],[38.031307,32.4976969],[38.0335173,32.4989451],[38.0379837,32.499868],[38.039301,32.505344],[38.0393515,32.5084394],[38.0395701,32.5126942],[38.0397057,32.5163571],[38.0337817,32.5164133],[38.0277728,32.5162356],[38.0187633,32.5163466],[38.0169123,32.5161946],[38.0152091,32.5167203],[38.0136526,32.5157214],[38.010226,32.5159639],[38.009964,32.5161195],[38.0100781,32.5166827],[38.0097146,32.51679],[38.0097484,32.5172085],[38.0094314,32.5172836],[38.0094356,32.5170046],[38.009182,32.5170368]]";
    public static readonly string[] MainFaculties = [
        "Diş Hekimliği Fakültesi","Eczacılık Fakültesi","Edebiyat Fakültesi","Eğitim Fakültesi","İlahiyat Fakültesi","Fen Fakültesi","Güzel Sanatlar Fakültesi",
        "Hemşirelik Fakültesi","Hukuk Fakültesi","İktisadi ve İdari Bilimler Fakültesi","İletişim Fakültesi",
        "Mimarlık ve Tasarım Fakültesi","Sağlık Bilimleri Fakültesi","Spor Bilimleri Fakültesi","Teknoloji Fakültesi",
        "Tıp Fakültesi","Turizm Fakültesi","Veteriner Fakültesi","Ziraat Fakültesi"
    ];
    public static Guid Id(string name) => new(SHA256.HashData(Encoding.UTF8.GetBytes("iskur-campus-v1:"+name)).AsSpan(0,16));
    public static List<AttendanceCampus> Campuses() => [
        new(){Id=MainId,Name="Alaeddin Keykubat Kampüsü",IsMainCampus=true,BoundaryJson=MainBoundary,Source="OpenStreetMap way/127157586 v12 (2026-04-14), yaklaşık harita sınırı; © OpenStreetMap contributors, ODbL 1.0; https://www.openstreetmap.org/way/127157586"},
        ..FacultyConstants.Faculties.Where(f=>!MainFaculties.Contains(f)).Select(ExternalCampus),
        ..ArchivedCampusNames.All.Select(f=>{var campus=ExternalCampus(f);campus.Active=false;return campus;})
    ];
    private static AttendanceCampus ExternalCampus(string faculty)
    {
        var campus=new AttendanceCampus{Id=Id(faculty),Name=faculty+" yerleşkesi",Source="https://selcuk.edu.tr/anasayfa/akademik; konum doğrulaması bekleniyor"};
        if(KnownCampusBoundaries.Areas.TryGetValue(faculty,out var area)){campus.BoundaryJson=area.Boundary;campus.Source=area.Source;}
        if(faculty is "Akşehir İktisadi ve İdari Bilimler Fakültesi" or "Akşehir Meslek Yüksekokulu") {
            campus.Latitude=38.4021107;campus.Longitude=31.4271317;campus.RadiusMeters=100;
            campus.Source="https://www.openstreetmap.org/node/10297488309; Kozağaç Cad. 132/1 resmî okul adresiyle eşleştirme; yaklaşık 100 m alan. © OpenStreetMap contributors, ODbL 1.0";
        }
        if(faculty == "Kulu Meslek Yüksekokulu" || faculty == "Kulu Sağlık Bilimleri Fakültesi") {
            campus.Latitude=39.0654094;campus.Longitude=33.0568616;campus.RadiusMeters=100;campus.Revision=2;
            campus.Source="Kullanıcının paylaştığı Google Maps okul işareti: https://www.google.com/maps/search/?api=1&query=39.0654094,33.0568616 ; 100 m başlangıç alanı";
        }
        if(faculty == "Bozkır Meslek Yüksekokulu") {
            campus.Latitude=37.194036;campus.Longitude=32.227371;campus.RadiusMeters=100;campus.Revision=2;
            campus.Source="Kullanıcının paylaştığı Google Maps okul işareti: https://www.google.com/maps/search/?api=1&query=37.194036,32.227371 ; 100 m başlangıç alanı";
        }
        if(faculty == "Akşehir Mühendislik ve Mimarlık Fakültesi") {
            campus.Latitude=38.3752359;campus.Longitude=31.4213265;campus.RadiusMeters=100;campus.Revision=2;
            campus.Source="Kullanıcının paylaştığı Google Maps okul işareti: https://www.google.com/maps/search/?api=1&query=38.3752359,31.4213265 ; 100 m başlangıç alanı";
        }
        return campus;
    }
    public static List<FacultyCampus> Mappings() => FacultyConstants.Faculties.Select(f=>new FacultyCampus{Faculty=f,PosterId=Id("poster:"+f),CampusId=MainFaculties.Contains(f)?MainId:Id(f)}).ToList();
}
