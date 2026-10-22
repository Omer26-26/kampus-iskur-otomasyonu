using System.Globalization;
using System.IO.Compression;
using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using IskurOtomasyonu.Models;
using Microsoft.VisualBasic.FileIO;

namespace IskurOtomasyonu.Services;

public static class MemberImportReader
{
    public const int MaxRows = 500;
    public static readonly string[] Headers = ["Ad", "Soyad", "TC Kimlik No", "Öğrenci No", "Fakülte", "Bölüm", "Telefon"];
    public static List<(int Row, MemberViewModel Member)> Read(Stream stream, string extension, string? scope)
    {
        var rows = extension == ".csv" ? Csv(stream) : Excel(stream);
        if (rows.Count < 2) throw new InvalidDataException("Dosyada başlık ve en az bir öğrenci satırı olmalıdır.");
        var headerValues = rows[0].Values;
        var lastHeader = Array.FindLastIndex(headerValues, v => !string.IsNullOrWhiteSpace(v));
        var header = headerValues.Take(lastHeader + 1).Select(Normalize).ToArray();
        if (header.Distinct().Count() != header.Length) throw new InvalidDataException("Sütun başlıkları tekrarlanmamalıdır.");
        var indexes = Headers.Select(h => Array.IndexOf(header, Normalize(h))).ToArray();
        // Fakülte yetkilisinin fakültesi oturumdan alınır.
        for (var i = 0; i < indexes.Length; i++)
            if (indexes[i] < 0 && !(i == 4 && scope != null))
                throw new InvalidDataException($"Eksik sütun: {Headers[i]}. Şablondaki başlıkları kullanınız.");
        var result = new List<(int, MemberViewModel)>();
        foreach (var row in rows.Skip(1))
        {
            if (row.Values.All(string.IsNullOrWhiteSpace)) continue;
            if (result.Count >= MaxRows) throw new InvalidDataException("Bir dosyada en fazla 500 öğrenci yükleyebilirsiniz.");
            string Value(int i) => indexes[i] >= 0 && indexes[i] < row.Values.Length ? row.Values[indexes[i]].Trim() : "";
            var number = Value(3);
            result.Add((row.Number, new MemberViewModel
            {
                FirstName = Value(0), LastName = Value(1), TcNo = Value(2), StudentNo = number,
                Faculty = string.IsNullOrEmpty(Value(4)) ? scope ?? "" : Value(4), Department = Value(5),
                Phone = Value(6),
                Email = $"{number}@ogr.selcuk.edu.tr"
            }));
        }
        if (result.Count == 0) throw new InvalidDataException("Dosyada öğrenci bulunamadı.");
        return result;
    }
    private static string Normalize(string text) => new(text.Trim().TrimStart('\uFEFF').ToLower(new CultureInfo("tr-TR"))
        .Replace('ı', 'i').Replace('ö', 'o').Replace('ü', 'u').Replace('ş', 's').Replace('ç', 'c').Replace('ğ', 'g')
        .Where(char.IsLetterOrDigit).ToArray());
    private record DataRow(int Number, string[] Values);
    private static List<DataRow> Csv(Stream stream)
    {
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true), true, leaveOpen: true);
        var content = reader.ReadToEnd();
        var firstLine = content.Split('\n')[0];
        var separator = firstLine.Count(c => c == ';') >= firstLine.Count(c => c == ',') ? ";" : ",";
        using var parser = new TextFieldParser(new StringReader(content)) { HasFieldsEnclosedInQuotes = true, TrimWhiteSpace = true };
        parser.SetDelimiters(separator);
        var rows = new List<DataRow>();
        while (!parser.EndOfData)
        {
            var line = (int)parser.LineNumber;
            var fields = parser.ReadFields() ?? [];
            if (fields.Length > 32 || rows.Count > MaxRows) throw new InvalidDataException("Dosya en fazla 500 öğrenci ve 32 sütun içerebilir.");
            rows.Add(new DataRow(line, fields));
        }
        return rows;
    }
    private static List<DataRow> Excel(Stream stream)
    {
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
            if (zip.Entries.Count > 200 || zip.Entries.Sum(e => e.Length) > 25 * 1024 * 1024)
                throw new InvalidDataException("Excel dosyasının açılmış boyutu çok büyük.");
        stream.Position = 0;
        using var document = SpreadsheetDocument.Open(stream, false);
        var workbook = document.WorkbookPart ?? throw new InvalidDataException("Excel çalışma kitabı bulunamadı.");
        var sheet = workbook.Workbook?.Sheets?.Elements<Sheet>().FirstOrDefault()
            ?? throw new InvalidDataException("Excel sayfası bulunamadı.");
        var worksheet = (WorksheetPart)workbook.GetPartById(sheet.Id!.Value!);
        var strings = workbook.SharedStringTablePart?.SharedStringTable?.Elements<SharedStringItem>().Select(s => s.InnerText).ToArray() ?? [];
        var rows = new List<DataRow>();
        foreach (var row in (worksheet.Worksheet ?? throw new InvalidDataException("Excel sayfası okunamadı.")).Descendants<Row>())
        {
            var values = Enumerable.Repeat("", 32).ToArray();
            foreach (var cell in row.Elements<Cell>())
            {
                if (cell.CellFormula != null) throw new InvalidDataException("Formül içeren hücreleri metin veya değere çeviriniz.");
                var column = 0;
                foreach (var c in cell.CellReference?.Value ?? "")
                { if (!char.IsLetter(c)) break; column = column * 26 + char.ToUpperInvariant(c) - 'A' + 1; }
                if (column < 1 || column > 32) { if (!string.IsNullOrWhiteSpace(cell.InnerText)) throw new InvalidDataException("İlk 32 sütunu kullanınız."); continue; }
                var value = cell.CellValue?.Text ?? "";
                if (cell.DataType?.Value == CellValues.SharedString)
                {
                    if (!int.TryParse(value, out var index) || index < 0 || index >= strings.Length) throw new InvalidDataException("Excel metin hücresi okunamadı.");
                    value = strings[index];
                }
                else if (cell.DataType?.Value == CellValues.InlineString) value = cell.InlineString?.InnerText ?? "";
                values[column - 1] = value;
            }
            if (values.All(string.IsNullOrWhiteSpace)) continue;
            if (rows.Count > MaxRows) throw new InvalidDataException("Bir dosyada en fazla 500 öğrenci yükleyebilirsiniz.");
            rows.Add(new DataRow((int)(row.RowIndex?.Value ?? (uint)(rows.Count + 1)), values));
        }
        return rows;
    }
}
