namespace IskurOtomasyonu.Services;

public sealed class AttendanceLocation
{
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double RadiusMeters { get; set; } = 50;
    public double MaxAccuracyMeters => Math.Min(20, RadiusMeters / 2);

    public bool Configured => Latitude is double lat && Longitude is double lon &&
        double.IsFinite(lat) && double.IsFinite(lon) && Math.Abs(lat) <= 90 && Math.Abs(lon) <= 180 &&
        double.IsFinite(RadiusMeters) && RadiusMeters >= 10 && RadiusMeters <= 100 &&
        double.IsFinite(MaxAccuracyMeters) && MaxAccuracyMeters > 0 && MaxAccuracyMeters <= RadiusMeters;

    public string? Validate(double? latitude, double? longitude, double? accuracy, long? capturedAt, DateTimeOffset now)
    {
        if (!Configured) return "Atandığınız çalışma biriminin bina konumu henüz tanımlanmadı. Yetkili birimle iletişime geçiniz.";
        if (latitude is not double lat || longitude is not double lon || accuracy is not double acc || capturedAt is not long at ||
            !double.IsFinite(lat) || !double.IsFinite(lon) || !double.IsFinite(acc) || Math.Abs(lat) > 90 || Math.Abs(lon) > 180 || acc <= 0)
            return "Devam kaydı için geçerli konum bilgisi zorunludur. Konum iznini açıp tekrar deneyiniz.";
        var age = (double)now.ToUnixTimeMilliseconds() - at;
        if (age < -10000 || age > 60000) return "Konum ölçümü güncel değil. Telefonunuzun saatini kontrol edip yeniden deneyiniz.";
        if (acc > MaxAccuracyMeters) return "Konum yeterince hassas değil. Açık alanda veya pencere yakınında tekrar deneyiniz.";
        // Ölçüm belirsizliği alanı genişletmez: bildirilen doğruluk çemberi de okul alanı içinde olmalı.
        if (DistanceMeters(Latitude!.Value, Longitude!.Value, lat, lon) + acc > RadiusMeters)
            return "Okulun yoklama alanında olduğunuz doğrulanamadı. Okul alanında yeniden deneyiniz.";
        return null;
    }

    public static double DistanceMeters(double lat1, double lon1, double lat2, double lon2)
    {
        var radians = Math.PI / 180;
        var a = Math.Pow(Math.Sin((lat2-lat1)*radians/2), 2) +
            Math.Cos(lat1*radians)*Math.Cos(lat2*radians)*Math.Pow(Math.Sin((lon2-lon1)*radians/2), 2);
        return 6371000 * 2 * Math.Asin(Math.Sqrt(Math.Clamp(a, 0, 1)));
    }
}
