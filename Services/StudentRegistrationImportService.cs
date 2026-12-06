using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

public sealed record StudentRegistrationImportRow(
    int SourceRow, string FullName, string TcNo, string Department, string Phone,
    bool IsReserve, DateOnly? Start, string Iban, List<string> Errors);

public sealed record StudentRegistrationImportPreview(
    string FileSha256, List<StudentRegistrationImportRow> Rows)
{
    public bool HasErrors => Rows.Any(row => row.Errors.Count > 0);
}

public static class StudentRegistrationImportService
{
    public const int MaximumFileBytes = 2 * 1024 * 1024;
    public const int MaximumRows = 500;
    private const int MaximumColumns = 16;
    private static readonly string[][] HeaderAliases =
    [
        ["Öğrenci Adı Soyadı", "Ad Soyad", "Adı Soyadı"],
        ["TC No", "T.C. Kimlik No", "TC Kimlik No", "T.C. No"],
        ["Bölüm"], ["Telefon", "Telefon Numarası"],
        ["Katılım Türü", "Asil/Yedek"],
        ["Program Başlangıç Tarihi", "Başlangıç Tarihi"], ["IBAN"]
    ];
    public static readonly string[] TemplateHeaders =
        ["Öğrenci Adı Soyadı", "TC No", "Bölüm", "Telefon", "Katılım Türü", "Program Başlangıç Tarihi", "IBAN"];

    public static StudentRegistrationImportPreview Parse(byte[] bytes)
    {
        if (bytes.Length is < 1 or > MaximumFileBytes)
            throw new InvalidDataException("Excel dosyası boş olamaz ve 2 MB'ı aşamaz.");
        using (var zipStream = new MemoryStream(bytes, writable: false))
        using (var zip = new ZipArchive(zipStream, ZipArchiveMode.Read))
        {
            if (zip.Entries.Count is < 1 or > 200 || zip.Entries.Any(e => e.Length > 8 * 1024 * 1024) ||
                zip.Entries.Sum(e => e.Length) > 25 * 1024 * 1024)
                throw new InvalidDataException("Excel dosyasının açılmış boyutu çok büyük.");
            if (zip.Entries.Any(e => e.FullName.Contains("vbaProject", StringComparison.OrdinalIgnoreCase) ||
                                     e.FullName.Contains("externalLinks/", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Makro veya dış bağlantı içeren Excel dosyası kabul edilmez.");
        }

        using var stream = new MemoryStream(bytes, writable: false);
        using var document = SpreadsheetDocument.Open(stream, false);
        var book = document.WorkbookPart ?? throw new InvalidDataException("Excel çalışma kitabı bulunamadı.");
        var sheet = book.Workbook?.Sheets?.Elements<Sheet>().FirstOrDefault()
            ?? throw new InvalidDataException("Excel çalışma sayfası bulunamadı.");
        if (sheet.Id?.Value is not string sheetId || book.GetPartById(sheetId) is not WorksheetPart part)
            throw new InvalidDataException("Excel çalışma sayfası okunamadı.");
        var shared = book.SharedStringTablePart?.SharedStringTable?.Elements<SharedStringItem>()
            .Select(item => item.InnerText).ToArray() ?? [];
        if (shared.Length > (MaximumRows + 21) * MaximumColumns)
            throw new InvalidDataException("Excel metin tablosu çok büyük.");
        var rows = new List<(int Number, string[] Values)>();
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
                        throw new InvalidDataException("Excel dosyası en fazla 16 sütun içerebilir.");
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
            if (rows.Count > MaximumRows + 20)
                throw new InvalidDataException("Dosyada çok fazla satır var.");
            rows.Add((checked((int)(row.RowIndex?.Value ?? (uint)(rows.Count + 1))), values));
        }

        var headerIndex = rows.FindIndex(row => HeaderIndexes(row.Values) != null);
        if (headerIndex is < 0 or > 19)
            throw new InvalidDataException("Gerekli sütun başlıkları bulunamadı. Şablondaki yedi başlığı kullanınız.");
        var columns = HeaderIndexes(rows[headerIndex].Values)!;
        var sourceRows = rows.Skip(headerIndex + 1).ToArray();
        if (sourceRows.Length is < 1 or > MaximumRows)
            throw new InvalidDataException($"Dosya 1–{MaximumRows} öğrenci satırı içermelidir.");
        var duplicateTc = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<StudentRegistrationImportRow>(sourceRows.Length);
        var date1904 = book.Workbook?.WorkbookProperties?.Date1904?.Value == true;
        foreach (var (rowNumber, values) in sourceRows)
        {
            string Value(int i) => values[columns[i]].Trim();
            var name = Value(0);
            var tc = NumericText(Value(1));
            var department = Value(2);
            var phone = NumericText(Value(3));
            var type = Normalize(Value(4));
            var start = ParseDate(Value(5), date1904);
            var iban = TurkishIban.Normalize(Value(6));
            var errors = ValidateFields(name, type, start);
            if (!ValidTcNo(tc)) errors.Add("T.C. kimlik numarası ve kontrol basamakları geçerli olmalıdır.");
            else if (!duplicateTc.Add(tc)) errors.Add("T.C. kimlik numarası dosyada tekrar ediyor.");
            if (department.Length is < 2 or > 150 || department.Any(char.IsControl))
                errors.Add("Bölüm 2–150 karakter olmalıdır.");
            var phoneDigits = phone.Count(char.IsDigit);
            if (phone.Length is < 10 or > 30 || phoneDigits is < 10 or > 13 ||
                phone.Any(c => !char.IsDigit(c) && c is not (' ' or '+' or '-' or '(' or ')')))
                errors.Add("Telefon numarası biçimi geçersiz.");
            if (!TurkishIban.IsValid(iban)) errors.Add("TR IBAN kontrol basamakları geçersiz.");
            result.Add(new(rowNumber, name, tc, department, phone, type == "yedek", start, iban, errors));
        }
        return new(Convert.ToHexString(SHA256.HashData(bytes)), result);
    }

    public static StudentRegistrationImportRow ManualRow(string? fullName, string? tcNo,
        string? departmentName, string? participation, DateOnly? start)
    {
        var name = fullName?.Trim() ?? "";
        var tc = tcNo?.Trim() ?? "";
        var department = departmentName?.Trim() ?? "";
        var type = Normalize(participation?.Trim() ?? "");
        var errors = ValidateFields(name, type, start);
        if (tc.Length != 11 || tc.Any(c => !char.IsAsciiDigit(c)))
            errors.Add("T.C. kimlik numarası 11 rakamdan oluşmalıdır.");
        if (!StudentRegistrationManualInput.Departments.Contains(department, StringComparer.Ordinal))
            errors.Add("Listeden bir bölüm seçiniz.");
        return new(1, name, tc, department, "", type == "yedek", start, "", errors);
    }

    private static List<string> ValidateFields(string name, string type, DateOnly? start)
    {
        var errors = new List<string>();
        if (name.Length is < 3 or > 200 || name.Any(char.IsControl))
            errors.Add("Ad soyad 3–200 karakter olmalıdır.");
        if (type is not ("asil" or "asiladay" or "yedek"))
            errors.Add("Katılım türü Asil veya Yedek olmalıdır.");
        if (start is null || start.Value.Year is < 2000 or > 2100)
            errors.Add("Başlangıç tarihi geçersiz; 2000–2100 arasında bir tarih seçiniz.");
        return errors;
    }

    public static byte[] Template()
    {
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook, true))
        {
            var workbookPart = document.AddWorkbookPart();
            workbookPart.Workbook = new Workbook();
            var worksheetPart = workbookPart.AddNewPart<WorksheetPart>();
            var data = new SheetData();
            var header = new Row { RowIndex = 1 };
            foreach (var title in TemplateHeaders)
                header.AppendChild(new Cell { DataType = CellValues.InlineString, InlineString = new InlineString(new Text(title)) });
            data.Append(header);
            worksheetPart.Worksheet = new Worksheet(data);
            worksheetPart.Worksheet.Save();
            var sheets = workbookPart.Workbook.AppendChild(new Sheets());
            sheets.Append(new Sheet { Id = workbookPart.GetIdOfPart(worksheetPart), SheetId = 1, Name = "Öğrenci Kayıtları" });
            workbookPart.Workbook.Save();
        }
        return stream.ToArray();
    }

    private static int[]? HeaderIndexes(string[] values)
    {
        var normalized = values.Select(Normalize).ToArray();
        var columns = new int[HeaderAliases.Length];
        for (var i = 0; i < HeaderAliases.Length; i++)
        {
            var aliases = HeaderAliases[i].Select(Normalize).ToHashSet();
            var matches = Enumerable.Range(0, normalized.Length).Where(index => aliases.Contains(normalized[index])).ToArray();
            if (matches.Length != 1) return null;
            columns[i] = matches[0];
        }
        return columns.Distinct().Count() == columns.Length ? columns : null;
    }

    private static DateOnly? ParseDate(string raw, bool date1904)
    {
        var formats = new[] { "dd.MM.yyyy", "d.M.yyyy", "yyyy-MM-dd", "dd/MM/yyyy", "d/M/yyyy" };
        if (DateOnly.TryParseExact(raw, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date;
        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial) ||
            serial is < 1 or > 100000 || serial != Math.Truncate(serial)) return null;
        try { return DateOnly.FromDateTime(DateTime.FromOADate(serial + (date1904 ? 1462 : 0))); }
        catch (ArgumentException) { return null; }
    }

    private static string NumericText(string value)
    {
        if (!value.Contains('E', StringComparison.OrdinalIgnoreCase)) return value;
        return decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) &&
               number == decimal.Truncate(number) ? number.ToString("0", CultureInfo.InvariantCulture) : value;
    }

    private static bool ValidTcNo(string value)
    {
        if (!Regex.IsMatch(value, "^[1-9][0-9]{10}$", RegexOptions.CultureInvariant)) return false;
        var digits = value.Select(c => c - '0').ToArray();
        var odd = digits[0] + digits[2] + digits[4] + digits[6] + digits[8];
        var even = digits[1] + digits[3] + digits[5] + digits[7];
        return (odd * 7 - even) % 10 == digits[9] && digits.Take(10).Sum() % 10 == digits[10];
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
        .ToLower(CultureInfo.GetCultureInfo("tr-TR"))
        .Replace('ı', 'i').Replace('ö', 'o').Replace('ü', 'u')
        .Replace('ş', 's').Replace('ç', 'c').Replace('ğ', 'g')
        .Where(char.IsLetterOrDigit).ToArray());
}
