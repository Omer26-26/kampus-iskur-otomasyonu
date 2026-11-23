using System.Text;
using System.Text.Json;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;

static class ExcelFileTests
{
    private sealed record Fixture(string Name, string Mime, byte[] Bytes);
    private sealed record CaseRow(string Id, string Function, string Title, string Type,
        string Data, string Expected);

    public static async Task Run()
    {
        var repository = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        var workbookPath = Path.Combine(repository, "docs", "testler", "Iskur_Tum_Moduller_Detayli_Test_Caseleri.xlsx");
        var output = Path.Combine(repository, "outputs", "file-validation-tests");
        Directory.CreateDirectory(output);
        var rows = ReadCases(workbookPath);
        if (rows.Count != 42 || rows.Select(row => row.Id).Distinct().Count() != 42)
            throw new InvalidDataException("Expected 42 distinct M21 case rows.");
        var results = new List<object>();
        var mismatchCount = 0;
        var calls = 0;
        foreach (var row in rows)
        {
            var id = row.Id;
            var title = row.Title;
            var variant = title[(title.IndexOf(':') + 1)..].Trim();
            var expectedAccept = row.Type == "Olumlu";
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
                id, module = "M21", title, sourceTarget = row.Function, sourceData = row.Data,
                sourceExpected = row.Expected, expectedValidation = expectedAccept ? "Kabul" : "Ret",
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
            generatedAtUtc = DateTimeOffset.UtcNow, source = "docs/testler/Iskur_Tum_Moduller_Detayli_Test_Caseleri.xlsx / Test senaryoları / M21", caseCount = rows.Count,
            fullyPassedCases = 0, partiallyExecutedCases = rows.Count, validationMatches = rows.Count - mismatchCount,
            validationMismatches = mismatchCount, validatorCalls = calls,
            fixtureLimitation = "İmza ve belirtilen boyutları taşıyan sentetik bayt örnekleri kullanıldı; PDF/PNG/JPEG görüntüleyicide açılabilirlik testi yapılmadı.",
            untestedBoundaries = new[] { "Path traversal ve depolama kökü dışına yazma", "Depo/dosya yetkileri", "HTTP multipart limitleri ve antiforgery", "Sahiplik ve kayıt değişmezliği" },
            cases = results
        };
        await File.WriteAllTextAsync(Path.Combine(output, "file-case-results.json"), JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        Console.WriteLine($"RESULT: {rows.Count} partial scenarios, {rows.Count - mismatchCount} validation matches, {mismatchCount} mismatches, {calls} validator calls; 0 full passes.");
    }

    private static List<CaseRow> ReadCases(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("Kaynak test senaryosu çalışma kitabı bulunamadı.", path);
        using var workbook = SpreadsheetDocument.Open(path, false);
        var part = workbook.WorkbookPart ?? throw new InvalidDataException("Çalışma kitabı geçersiz.");
        var workbookRoot = part.Workbook ?? throw new InvalidDataException("Çalışma kitabı kökü geçersiz.");
        var sheet = workbookRoot.Sheets?.Elements<Sheet>()
            .FirstOrDefault(s => s.Name?.Value?.StartsWith("Test senaryolar", StringComparison.OrdinalIgnoreCase) == true)
            ?? throw new InvalidDataException("Test senaryoları sayfası bulunamadı.");
        var worksheet = (WorksheetPart)part.GetPartById(sheet.Id!.Value!);
        var worksheetRoot = worksheet.Worksheet ?? throw new InvalidDataException("Test sayfası geçersiz.");
        var sharedStrings = part.SharedStringTablePart?.SharedStringTable?.Elements<SharedStringItem>()
            .Select(item => item.InnerText).ToArray() ?? [];
        string Value(Cell cell)
        {
            var value = cell.CellValue?.InnerText ?? cell.InlineString?.InnerText ?? "";
            return cell.DataType?.Value == CellValues.SharedString && int.TryParse(value, out var index)
                ? sharedStrings[index] : value;
        }
        var cases = new List<CaseRow>();
        foreach (var row in worksheetRoot.Descendants<Row>())
        {
            var values = row.Elements<Cell>().Where(c => c.CellReference?.Value is not null)
                .ToDictionary(c => new string(c.CellReference!.Value!.TakeWhile(char.IsLetter).ToArray()),
                    Value, StringComparer.OrdinalIgnoreCase);
            string Column(string name) => values.GetValueOrDefault(name) ?? "";
            if (Column("B") != "M21") continue;
            cases.Add(new CaseRow(Column("A"), Column("C"), Column("D"), Column("F"),
                Column("I"), Column("J")));
        }
        return cases;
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
