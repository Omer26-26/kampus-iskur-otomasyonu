using System.Text.Json;
using IskurOtomasyonu.Models;
namespace IskurOtomasyonu.Services;

public static class CampusLocation
{
    // BoundaryJson: [[enlem,boylam], ...]. Sınır içinde olma ve kenara mesafe birlikte kontrol edilir.
    public static double[][]? Boundary(string json)
    {
        try {
            var points = JsonSerializer.Deserialize<double[][]>(json);
            return points is {Length: >= 3 and <= 500} && points.All(p => p != null && p.Length == 2 && double.IsFinite(p[0]) && double.IsFinite(p[1]) && Math.Abs(p[0])<=90 && Math.Abs(p[1])<=180) &&
                points.Select(p => (p[0],p[1])).Distinct().Count() >= 3 ? points : null;
        } catch (JsonException) { return null; }
    }
    public static bool Configured(AttendanceCampus campus) => campus.Active &&
        (campus.BoundaryJson.Length > 0 ? Boundary(campus.BoundaryJson) != null :
        campus.Latitude is double lat && campus.Longitude is double lon && double.IsFinite(lat) && double.IsFinite(lon) &&
        Math.Abs(lat)<=90 && Math.Abs(lon)<=180 && double.IsFinite(campus.RadiusMeters) && campus.RadiusMeters is >= 10 and <= 2000);

    public static string? Validate(AttendanceCampus campus, double? latitude, double? longitude, double? accuracy, long? capturedAt, DateTimeOffset now)
    {
        if (!Configured(campus)) return "Fakültenizin veya MYO'nuzun yoklama alanı henüz tanımlanmadı ya da pasif. Yetkili birimle iletişime geçiniz.";
        if(latitude is not double lat || longitude is not double lon || accuracy is not double acc || capturedAt is not long at ||
            !double.IsFinite(lat) || !double.IsFinite(lon) || !double.IsFinite(acc) || Math.Abs(lat)>90 || Math.Abs(lon)>180 || acc<=0)
            return "Giriş ve çıkış için geçerli konum bilgisi zorunludur.";
        var age=(double)now.ToUnixTimeMilliseconds()-at;
        if(age < -10000 || age > 60000) return "Konum ölçümü güncel değil. Telefon saatini kontrol ederek yeniden deneyiniz.";
        if(acc>50) return "Konum yeterince hassas değil. Açık alanda veya pencere yakınında yeniden deneyiniz.";
        if(campus.BoundaryJson.Length==0) {
            if(AttendanceLocation.DistanceMeters(campus.Latitude!.Value,campus.Longitude!.Value,lat,lon)+acc<=campus.RadiusMeters)return null;
        } else {
            var points=Boundary(campus.BoundaryJson)!;
            var inside=false; var edge=double.MaxValue;
            var scale=Math.PI/180*6371000;var cos=Math.Cos(lat*Math.PI/180);
            for(int i=0,j=points.Length-1;i<points.Length;j=i++) {
                var a=points[i];var b=points[j];
                if((a[0]>lat)!=(b[0]>lat) && lon<(b[1]-a[1])*(lat-a[0])/(b[0]-a[0])+a[1])inside=!inside;
                var ax=(a[1]-lon)*scale*cos;var ay=(a[0]-lat)*scale;
                var bx=(b[1]-lon)*scale*cos;var by=(b[0]-lat)*scale;
                var dx=bx-ax;var dy=by-ay;var length=dx*dx+dy*dy;
                var t=length==0?0:Math.Clamp(-(ax*dx+ay*dy)/length,0,1);
                edge=Math.Min(edge,Math.Sqrt(Math.Pow(ax+t*dx,2)+Math.Pow(ay+t*dy,2)));
            }
            if(inside && edge>=acc)return null;
        }
        return "Fakültenize/MYO'nuza tanımlı yerleşke alanında olduğunuz doğrulanamadı. Alan içinde yeniden deneyiniz.";
    }
}
