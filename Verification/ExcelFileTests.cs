using System.Text;
using System.Text.Json;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;

static class ExcelFileTests
{
    private sealed record Fixture(string Name, string Mime, byte[] Bytes);

    public static async Task Run()
    {
        var output = Path.GetFullPath("outputs/test-run-20261031");
        using var source = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(output, "cases.json")));
        var rows = source.RootElement.EnumerateArray()
            .SelectMany(book => book.GetProperty("sheets").EnumerateArray())
            .SelectMany(sheet => sheet.GetProperty("rows").EnumerateArray())
            .Where(row => row.GetArrayLength() >= 18 && row[1].ValueKind == JsonValueKind.String && row[1].GetString() == "M21")
            .ToList();
        if (rows.Count != 42 || rows.Select(row => row[0].GetString()).Distinct().Count() != 42)
            throw new InvalidDataException("Expected 42 distinct M21 case rows.");
        var results = new List<object>();
        var mismatchCount = 0;
        var calls = 0;
        foreach (var row in rows)
        {
            var id = row[0].GetString()!;
            var title = row[3].GetString()!;
            var variant = title[(title.IndexOf(':') + 1)..].Trim();
            var expectedAccept = row[5].GetString() == "Olumlu";
            var actual = new List<object>();
            var matches = true;
            foreach (var fixture in Fixtures(variant))
            {
                using var stream = new MemoryStream(fixture.Bytes, writable: false);
                var file = new FormFile(stream, 0, stream.Length, "File", fixture.Name)
                { Headers = new HeaderDictionary(), ContentType = fixture.Mime };
                var error = RegistrationService.ValidateFile(file);
                var accepted = error == null;
                matches &= accepted == expectedAccept;
                calls++;
                actual.Add(new { filename = fixture.Name, mime = fixture.Mime, length = stream.Length,
                    prefixHex = Convert.ToHexString(fixture.Bytes.AsSpan(0, Math.Min(8, fixture.Bytes.Length))),
                    accepted, validationError = error });
            }
            if (!matches) mismatchCount++;
            results.Add(new
            {
                id, module = "M21", title, sourceTarget = row[2].GetString(), sourceData = row[8].GetString(),
                sourceExpected = row[9].GetString(), expectedValidation = expectedAccept ? "Kabul" : "Ret",
                executionStatus = "Kısmi", validationMatchesExpected = matches,
                validationResult = matches ? "Beklentiyle uyumlu" : "Beklentiyle uyumsuz",
                method = "RegistrationService.ValidateFile doğrudan çağrısı; gerçek uzunlukta bellek akışı",
                fixtures = actual,
                verified = "Dosya adı, uzantı, MIME, bayt uzunluğu ve imza örneği hazırlanıp doğrulayıcının gerçek kabul/ret sonucu ölçüldü.",
                notExecuted = new[] { "HTTP yükleme, oturum ve hedef sahipliği", "Veritabanında belge referansı ve önceki belgenin korunması", "Özel depolama ve dosya indirme", "Ekranı yeniden açma ve kullanıcı bildirimi" },
                note = matches ? "Yalnız doğrulayıcı beklentisi karşılandı; tam senaryo geçti sayılmaz."
                    : "Mevcut kasıtlı politika içerik imzası/MIME/okunaklılık kontrolü yapmıyor; yalnız uzantı ve boyut denetliyor. Politika değiştirilmedi."
            });
            Console.WriteLine($"PARTIAL {id}: validation {(matches ? "MATCH" : "MISMATCH")}: {variant}");
        }
        var report = new
        {
            generatedAtUtc = DateTimeOffset.UtcNow, source = "cases.json M21 scenario rows", caseCount = rows.Count,
            fullyPassedCases = 0, partiallyExecutedCases = rows.Count, validationMatches = rows.Count - mismatchCount,
            validationMismatches = mismatchCount, validatorCalls = calls,
            fixtureLimitation = "İmza ve belirtilen boyutları taşıyan sentetik bayt örnekleri kullanıldı; PDF/PNG/JPEG görüntüleyicide açılabilirlik testi yapılmadı.",
            untestedBoundaries = new[] { "Path traversal ve depolama kökü dışına yazma", "Depo/dosya yetkileri", "HTTP multipart limitleri ve antiforgery", "Sahiplik ve kayıt değişmezliği" },
            cases = results
        };
        await File.WriteAllTextAsync(Path.Combine(output, "file-case-results.json"), JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        Console.WriteLine($"RESULT: {rows.Count} partial scenarios, {rows.Count - mismatchCount} validation matches, {mismatchCount} mismatches, {calls} validator calls; 0 full passes.");
    }

    private static IEnumerable<Fixture> Fixtures(string variant)
    {
        byte[] pdf = Encoding.ASCII.GetBytes("%PDF-1.4\n");
        byte[] png = [137, 80, 78, 71, 13, 10, 26, 10];
        byte[] jpeg = [255, 216, 255];
        byte[] exe = Encoding.ASCII.GetBytes("MZ synthetic inert bytes");
        Fixture Sample(string name, string mime, byte[] prefix, int length)
        {
            var bytes = new byte[length];
            prefix.AsSpan(0, Math.Min(prefix.Length, length)).CopyTo(bytes);
            return new(name, mime, bytes);
        }
        return variant switch
        {
            "Geçerli PDF" => [Sample("belge.pdf", "application/pdf", pdf, 200 * 1024)],
            "Geçerli PNG" => [Sample("belge.png", "image/png", png, 300 * 1024)],
            "Geçerli JPG" => [Sample("belge.jpg", "image/jpeg", jpeg, 300 * 1024)],
            "Geçerli JPEG" => [Sample("belge.jpeg", "image/jpeg", jpeg, 300 * 1024)],
            "Tam üst boyut" => [Sample("belge.pdf", "application/pdf", pdf, 10 * 1024 * 1024)],
            "Üst boyutu bir bayt aşma" => [Sample("belge.pdf", "application/pdf", pdf, 10 * 1024 * 1024 + 1)],
            "Sıfır bayt dosya" => [Sample("belge.pdf", "application/pdf", [], 0)],
            "Uzantı içerik uyuşmazlığı" => [Sample("belge.pdf", "application/pdf", png, 300 * 1024)],
            "Sahte MIME bildirimi" => [new("belge.pdf", "application/pdf", Encoding.ASCII.GetBytes("<html>synthetic</html>")), new("belge.pdf", "application/pdf", exe)],
            "Çalıştırılabilir dosya" => [new("belge.exe", "application/octet-stream", exe), new("belge.js", "application/javascript", Encoding.ASCII.GetBytes("/* inert synthetic fixture */"))],
            "Çift uzantı" => [new("rapor.pdf.exe", "application/octet-stream", exe)],
            "Kısa veya kesik imza" => [Sample("belge.pdf", "application/pdf", pdf, 4), Sample("belge.png", "image/png", png, 7)],
            "Büyük harf uzantısı" => [Sample("RAPOR.PDF", "application/pdf", pdf, 200 * 1024)],
            "Türkçe ve uzun dosya adı" => [Sample("Öğrenci çalışma programı 2026.pdf", "application/pdf", pdf, 200 * 1024)],
            _ => throw new InvalidDataException("Unmapped file variant: " + variant)
        };
    }
}
