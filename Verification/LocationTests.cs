using System.Globalization;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

internal static class LocationTests
{
    public static async Task Run()
    {
        var now = DateTimeOffset.UtcNow;
        var area = new AttendanceLocation { Latitude = 38, Longitude = 32, RadiusMeters = 50 };
        var count = 0;
        void Check(bool ok, string name) { if (!ok) throw new Exception(name); Console.WriteLine("PASS " + name); count++; }
        string? Validate(double? lat, double? lon, double? acc = 5, long? at = null) => area.Validate(lat, lon, acc, at ?? now.ToUnixTimeMilliseconds(), now);
        Check(Validate(38,32) == null,"Bina merkezinde kabul");
        Check(Validate(38.0001,32) == null,"Yakın konum kabul");
        Check(Validate(38.001,32) != null,"Alan dışı ret");
        Check(Validate(38.0004,32,10) != null,"Belirsizlik sınırı genişletmez");
        Check(Validate(null,32) != null,"Eksik koordinat ret");
        Check(Validate(double.NaN,32) != null,"NaN ret");
        Check(Validate(38,double.PositiveInfinity) != null,"Sonsuz koordinat ret");
        Check(Validate(91,32) != null,"Geçersiz enlem ret");
        Check(Validate(38,32,21) != null,"Hassas olmayan konum ret");
        Check(Validate(38,32,0) != null,"Sıfır doğruluk ret");
        Check(Validate(38,32,5,now.AddMinutes(-2).ToUnixTimeMilliseconds()) != null,"Eski konum ret");
        Check(Validate(38,32,5,now.AddMinutes(1).ToUnixTimeMilliseconds()) != null,"Gelecek zaman ret");
        Check(new AttendanceLocation().Validate(38,32,5,now.ToUnixTimeMilliseconds(),now) != null,"Tanımsız bina ret");
        Check(!new AttendanceLocation {Latitude=38,Longitude=32,RadiusMeters=150}.Configured,"Geniş alan ret");
        Check(Math.Abs(AttendanceLocation.DistanceMeters(38,32,38,32)) < .001,"Merkez mesafesi sıfır");
        var original = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            var context = new DefaultModelBindingContext {
                ModelName = "latitude", ModelState = new ModelStateDictionary(),
                ValueProvider = new SimpleValueProvider { { "latitude", "38.123456" } },
                ModelMetadata = new EmptyModelMetadataProvider().GetMetadataForType(typeof(double?))
            };
            await new InvariantDoubleBinder().BindModelAsync(context);
            Check(context.Result.Model is double value && Math.Abs(value-38.123456)<.0000001,"Türkçe kültürde koordinat doğru okunur");
        } finally { CultureInfo.CurrentCulture = original; }
        Console.WriteLine($"{count} konum kontrolü başarılı.");
    }

    private sealed class SimpleValueProvider : Dictionary<string,string>, IValueProvider
    {
        public bool ContainsPrefix(string prefix) => Keys.Any(k => k.StartsWith(prefix));
        public ValueProviderResult GetValue(string key) => TryGetValue(key,out var value) ? new ValueProviderResult(value) : ValueProviderResult.None;
    }
}
