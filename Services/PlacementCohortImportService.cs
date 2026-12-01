using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace IskurOtomasyonu.Services;

public sealed record PlacementSourceRow(int SourceRow, int SourceNumber, string FullName,
    string Gender, string SourcePlace, string Department, string ReviewNote);

public sealed record PlacementImportPreview(string FileSha256,
    IReadOnlyList<PlacementSourceRow> Rows);

public static class PlacementCohortImportService
{
    public const int MaximumFileBytes = 5 * 1024 * 1024;
    public const int MaximumRows = 500;
    private const int MaximumColumns = 32;
    private static readonly string[] Headers =
        ["Sıra", "ADI SOYADI", "CİNSİYET", "ÇALIŞACAĞI BİRİM", "BÖLÜM"];

    // Informational hint only; the workbook has no faculty field. Every row
    // still needs a separate institutional confirmation before provisioning.
    public static bool PossibleOutsideFaculty(string department)
    {
        var value = Normalize(department);
        return value.StartsWith("saglikbil", StringComparison.Ordinal) ||
               value.StartsWith("saglikhiz", StringComparison.Ordinal) ||
               value.StartsWith("turizm", StringComparison.Ordinal) ||
               value.StartsWith("iibf", StringComparison.Ordinal) ||
               value.StartsWith("sosyalbilimler", StringComparison.Ordinal);
    }

    public static PlacementImportPreview Parse(byte[] bytes)
    {
        if (bytes.Length is < 1 or > MaximumFileBytes)
            throw new InvalidDataException("Excel dosyası boş olamaz ve 5 MB'ı aşamaz.");
        using (var zipStream = new MemoryStream(bytes, writable: false))
        using (var zip = new ZipArchive(zipStream, ZipArchiveMode.Read))
        {
            if (zip.Entries.Count is < 1 or > 200 ||
                zip.Entries.Any(e => e.Length > 8 * 1024 * 1024) ||
                zip.Entries.Sum(e => e.Length) > 25 * 1024 * 1024)
                throw new InvalidDataException("Excel dosyasının açılmış boyutu çok büyük.");
            if (zip.Entries.Any(e => e.FullName.Contains("vbaProject", StringComparison.OrdinalIgnoreCase) ||
                                     e.FullName.Contains("externalLinks/", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Makro veya dış bağlantı içeren Excel dosyası kabul edilmez.");
        }

        using var stream = new MemoryStream(bytes, writable: false);
        using var document = SpreadsheetDocument.Open(stream, false);
        var workbook = document.WorkbookPart ?? throw new InvalidDataException("Excel çalışma kitabı bulunamadı.");
        var sheet = workbook.Workbook?.Sheets?.Elements<Sheet>().FirstOrDefault()
            ?? throw new InvalidDataException("Excel çalışma sayfası bulunamadı.");
        if (sheet.Id?.Value is not string sheetId || workbook.GetPartById(sheetId) is not WorksheetPart part)
            throw new InvalidDataException("Excel çalışma sayfası okunamadı.");
        var shared = workbook.SharedStringTablePart?.SharedStringTable?.Elements<SharedStringItem>()
            .Select(item => item.InnerText).ToArray() ?? [];
        if (shared.Length > (MaximumRows + 21) * MaximumColumns)
            throw new InvalidDataException("Excel metin tablosu çok büyük.");

        var sourceRows = new List<(int Row, string[] Values)>();
        var cellCount = 0;
        foreach (var row in (part.Worksheet ?? throw new InvalidDataException("Excel sayfası boş.")).Descendants<Row>())
        {
            var values = Enumerable.Repeat("", MaximumColumns).ToArray();
            var nextColumn = 1;
            foreach (var cell in row.Elements<Cell>())
            {
                if (++cellCount > (MaximumRows + 21) * MaximumColumns)
                    throw new InvalidDataException("Excel dosyasında çok fazla hücre var.");
                if (cell.CellFormula != null)
                    throw new InvalidDataException("Formül içeren hücreleri sabit değere çeviriniz.");
                var column = Column(cell.CellReference?.Value, nextColumn);
                nextColumn = column + 1;
                if (column is < 1 or > MaximumColumns)
                {
                    if (!string.IsNullOrWhiteSpace(cell.InnerText))
                        throw new InvalidDataException("Excel dosyası en fazla 32 sütun içerebilir.");
                    continue;
                }
                var value = cell.DataType?.Value == CellValues.SharedString
                    ? SharedValue(cell.CellValue?.Text, shared)
                    : cell.DataType?.Value == CellValues.InlineString
                        ? cell.InlineString?.InnerText ?? ""
                        : cell.CellValue?.Text ?? "";
                value = value.Trim();
                if (value.Length > 500 || value.Contains('\r') || value.Contains('\n'))
                    throw new InvalidDataException("Excel hücreleri tek satırda ve en fazla 500 karakter olmalıdır.");
                values[column - 1] = value;
            }
            if (values.All(string.IsNullOrWhiteSpace)) continue;
            if (sourceRows.Count > MaximumRows + 20)
                throw new InvalidDataException("Dosyada çok fazla satır var.");
            sourceRows.Add((checked((int)(row.RowIndex?.Value ?? (uint)(sourceRows.Count + 1))), values));
        }
        var expected = Headers.Select(Normalize).ToArray();
        var headerIndex = sourceRows.FindIndex(row => expected.All(h => row.Values.Count(v => Normalize(v) == h) == 1));
        if (headerIndex is < 0 or > 19)
            throw new InvalidDataException("Başlıklar bulunamadı: Sıra, ADI SOYADI, CİNSİYET, ÇALIŞACAĞI BİRİM, BÖLÜM.");
        var header = sourceRows[headerIndex].Values;
        var columns = expected.Select(h => Array.FindIndex(header, v => Normalize(v) == h)).ToArray();
        var data = sourceRows.Skip(headerIndex + 1).ToArray();
        if (data.Length is < 1 or > MaximumRows)
            throw new InvalidDataException($"Dosya 1–{MaximumRows} öğrenci satırı içermelidir.");
        var usedNumbers = new HashSet<int>();
        var parsed = new List<PlacementSourceRow>(data.Length);
        foreach (var (rowNumber, values) in data)
        {
            var notes = new List<string>();
            var rawNumber = values[columns[0]];
            var validNumber = int.TryParse(rawNumber, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > 0;
            if (!validNumber || !usedNumbers.Add(number))
            {
                notes.Add(validNumber ? "Tekrarlanan Sıra değeri." : "Sıra pozitif tam sayı olmalıdır.");
                number = -rowNumber;
            }
            var name = values[columns[1]];
            var gender = values[columns[2]];
            var place = values[columns[3]];
            var department = values[columns[4]];
            if (string.IsNullOrWhiteSpace(name)) notes.Add("Ad soyad boş.");
            if (string.IsNullOrWhiteSpace(place)) notes.Add("Çalışacağı birim boş.");
            if (string.IsNullOrWhiteSpace(department)) notes.Add("Bölüm boş.");
            if (name.Length > 200 || gender.Length > 40 || place.Length > 200 || department.Length > 200)
                notes.Add("Bir veya daha fazla alan izin verilen uzunluğu aşıyor.");
            parsed.Add(new PlacementSourceRow(rowNumber, number, name, gender, place,
                department, string.Join(" ", notes)));
        }
        return new PlacementImportPreview(Convert.ToHexString(SHA256.HashData(bytes)), parsed);
    }

    private static string SharedValue(string? raw, IReadOnlyList<string> shared)
    {
        if (!int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var index) ||
            index < 0 || index >= shared.Count)
            throw new InvalidDataException("Excel metin hücresi okunamadı.");
        return shared[index];
    }

    private static int Column(string? reference, int fallback)
    {
        if (string.IsNullOrEmpty(reference)) return fallback;
        var column = 0;
        foreach (var c in reference)
        {
            if (!char.IsLetter(c)) break;
            if (column > MaximumColumns) return MaximumColumns + 1;
            column = column * 26 + char.ToUpperInvariant(c) - 'A' + 1;
        }
        return column == 0 ? fallback : column;
    }

    private static string Normalize(string value) => new(value.Trim().TrimStart('\uFEFF')
        .ToLower(new CultureInfo("tr-TR"))
        .Replace('ı', 'i').Replace('ö', 'o').Replace('ü', 'u')
        .Replace('ş', 's').Replace('ç', 'c').Replace('ğ', 'g')
        .Where(char.IsLetterOrDigit).ToArray());
}
