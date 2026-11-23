using System.Globalization;
using System.IO.Compression;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace IskurOtomasyonu.Services;

internal sealed record ArchiveWorkbookRow(int SourceRow, string[] Values);

internal static class ProgramArchiveWorkbook
{
    private const int MaximumColumns = 32;
    private const int MaximumCells = (ProgramArchiveImportService.MaximumRows + 1) * MaximumColumns;

    public static byte[] Template()
    {
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook))
        {
            var workbook = document.AddWorkbookPart();
            workbook.Workbook = new Workbook();
            var worksheet = workbook.AddNewPart<WorksheetPart>();
            var data = new SheetData();
            var example = new[]
            {
                "YYYY-AA-GG", "OGRENCI_NO", "TC_KIMLIK_NO", "AD SOYAD", "AKADEMIK BOLUM",
                "FIILI BIRIM", "BIRIM SORUMLUSU", "SORUMLU PERSONEL", "", "", "KAYNAK REFERANSI"
            };
            void AddRow(uint index, IReadOnlyList<string> values)
            {
                var row = new Row { RowIndex = index };
                for (var column = 0; column < values.Count; column++)
                    row.Append(new Cell
                    {
                        CellReference = $"{(char)('A' + column)}{index}",
                        DataType = CellValues.InlineString,
                        InlineString = new InlineString(new Text(values[column]))
                    });
                data.Append(row);
            }
            AddRow(1, ProgramArchiveImportService.CsvHeaders);
            AddRow(2, example);
            worksheet.Worksheet = new Worksheet(data);
            workbook.Workbook.Append(new Sheets(new Sheet
            {
                Id = workbook.GetIdOfPart(worksheet), SheetId = 1, Name = "Geçmiş Yıl Arşivi"
            }));
            worksheet.Worksheet.Save();
            workbook.Workbook.Save();
        }
        return stream.ToArray();
    }

    public static IReadOnlyList<ArchiveWorkbookRow> Read(byte[] bytes)
    {
        using (var compressed = new MemoryStream(bytes, writable: false))
        using (var zip = new ZipArchive(compressed, ZipArchiveMode.Read))
        {
            if (zip.Entries.Count is < 1 or > 200 || zip.Entries.Any(entry => entry.Length > 8 * 1024 * 1024)
                || zip.Entries.Sum(entry => entry.Length) > 25 * 1024 * 1024)
                throw new InvalidDataException("Excel dosyasının açılmış boyutu çok büyük.");
            if (zip.Entries.Any(entry => entry.FullName.Contains("vbaProject", StringComparison.OrdinalIgnoreCase)
                || entry.FullName.Contains("externalLinks/", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Makro veya dış bağlantı içeren Excel dosyası kabul edilmez.");
        }

        using var stream = new MemoryStream(bytes, writable: false);
        using var document = SpreadsheetDocument.Open(stream, false);
        var workbook = document.WorkbookPart ?? throw new InvalidDataException("Excel çalışma kitabı bulunamadı.");
        var sheets = workbook.Workbook?.Sheets?.Elements<Sheet>().ToArray() ?? [];
        if (sheets.Length != 1 || sheets[0].Id?.Value is not string sheetId)
            throw new InvalidDataException("Arşiv Excel dosyası tek çalışma sayfası içermelidir.");
        if (workbook.GetPartById(sheetId) is not WorksheetPart part)
            throw new InvalidDataException("Excel çalışma sayfası okunamadı.");
        var shared = workbook.SharedStringTablePart?.SharedStringTable?.Elements<SharedStringItem>()
            .Select(item => item.InnerText).ToArray() ?? [];
        if (shared.Length > MaximumCells) throw new InvalidDataException("Excel metin tablosu çok büyük.");
        var date1904 = workbook.Workbook?.WorkbookProperties?.Date1904?.Value == true;
        var output = new List<ArchiveWorkbookRow>();
        var cellCount = 0;
        foreach (var row in (part.Worksheet ?? throw new InvalidDataException("Excel çalışma sayfası boş.")).Descendants<Row>())
        {
            var values = new string[MaximumColumns];
            var nextColumn = 1;
            foreach (var cell in row.Elements<Cell>())
            {
                if (++cellCount > MaximumCells) throw new InvalidDataException("Excel dosyasında çok fazla hücre var.");
                if (cell.CellFormula != null) throw new InvalidDataException("Formül içeren hücreleri sabit değere çeviriniz.");
                var column = Column(cell.CellReference?.Value, nextColumn);
                nextColumn = column + 1;
                if (column is < 1 or > MaximumColumns)
                {
                    if (!string.IsNullOrWhiteSpace(cell.InnerText))
                        throw new InvalidDataException("Excel dosyası en fazla 32 sütun içerebilir.");
                    continue;
                }
                var value = Value(cell, shared);
                if (column == 1 && output.Count > 0 && cell.DataType == null &&
                    double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial) &&
                    serial is >= 1 and < 100000 && serial == Math.Truncate(serial))
                    value = DateTime.FromOADate(serial + (date1904 ? 1462 : 0)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                if (value.Contains('\r') || value.Contains('\n'))
                    throw new InvalidDataException("Excel hücresinde satır sonu bulunamaz; metni tek satıra indiriniz.");
                if (value.Length > 2000) throw new InvalidDataException("Excel hücresi 2000 karakteri aşamaz.");
                values[column - 1] = value;
            }
            if (values.All(string.IsNullOrWhiteSpace)) continue;
            if (output.Count > ProgramArchiveImportService.MaximumRows)
                throw new InvalidDataException($"Bir dosyada en fazla {ProgramArchiveImportService.MaximumRows} kayıt olabilir.");
            var rowNumber = checked((int)(row.RowIndex?.Value ?? (uint)(output.Count + 1)));
            output.Add(new ArchiveWorkbookRow(rowNumber, values));
        }
        if (output.Count == 0) throw new InvalidDataException("Excel dosyasında başlık satırı bulunamadı.");
        return output;
    }

    private static int Column(string? reference, int fallback)
    {
        if (string.IsNullOrEmpty(reference)) return fallback;
        var column = 0;
        foreach (var c in reference)
        {
            if (!char.IsLetter(c)) break;
            column = checked(column * 26 + char.ToUpperInvariant(c) - 'A' + 1);
        }
        return column == 0 ? fallback : column;
    }

    private static string Value(Cell cell, string[] shared)
    {
        if (cell.DataType?.Value == CellValues.Error)
            throw new InvalidDataException("Hata değeri içeren Excel hücresi kabul edilmez.");
        if (cell.DataType?.Value == CellValues.InlineString) return cell.InlineString?.InnerText ?? "";
        var value = cell.CellValue?.Text ?? "";
        if (cell.DataType?.Value != CellValues.SharedString) return value;
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var index)
            || index < 0 || index >= shared.Length)
            throw new InvalidDataException("Excel metin hücresi okunamadı.");
        return shared[index];
    }
}
