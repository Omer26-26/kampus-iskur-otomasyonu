using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

public static class SignatureSheetDocument
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    public static string Reference(ProgramWorkUnit unit, DateOnly date)
    {
        var code = string.IsNullOrWhiteSpace(unit.Code) ? unit.Id.ToString("N")[..8] : unit.Code;
        return $"TF-{code}-{date:yyyyMMdd}";
    }

    public static byte[] Build(ProgramWorkUnit unit, DateOnly date,
        IReadOnlyList<ProgramSignatureDayRow> rows)
    {
        using var stream = new MemoryStream();
        using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document, true))
        {
            var main = document.AddMainDocumentPart();
            main.Document = new Document();
            var body = main.Document.AppendChild(new Body());
            body.Append(Paragraph("T.C. SELÇUK ÜNİVERSİTESİ", true, 12, JustificationValues.Center));
            body.Append(Paragraph("İŞKUR GENÇLİK PROGRAMI · GÜNLÜK İMZA FÖYÜ", true, 14,
                JustificationValues.Center));
            body.Append(Paragraph("Teknoloji Fakültesi programı · Fakülte dışı fiilî çalışma birimi", false, 9,
                JustificationValues.Center));
            body.Append(Paragraph($"Birim: {unit.Name} ({unit.Code})", true, 10));
            body.Append(Paragraph($"Tarih: {date:dd.MM.yyyy}    Föy no: {Reference(unit, date)}", false, 10));
            body.Append(Paragraph($"Konum: {unit.LocationDescription}", false, 10));
            body.Append(Paragraph("Bu föy fiziksel imzaların kayıt alanıdır. Nihai devam ve süre kararı yetkili personel tarafından sistemde ayrıca verilir.", false, 9));

            var table = new Table(new TableProperties(
                new TableWidth { Type = TableWidthUnitValues.Pct, Width = "5000" },
                new TableBorders(
                    new TopBorder { Val = BorderValues.Single, Size = 6 },
                    new BottomBorder { Val = BorderValues.Single, Size = 6 },
                    new LeftBorder { Val = BorderValues.Single, Size = 6 },
                    new RightBorder { Val = BorderValues.Single, Size = 6 },
                    new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4 },
                    new InsideVerticalBorder { Val = BorderValues.Single, Size = 4 })));
            table.Append(Row("No", "Öğrenci no", "Ad soyad", "Planlanan saat", "Sabah / giriş imzası", "Akşam / çıkış imzası"));
            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                var planned = row.Day.StartTime.HasValue && row.Day.EndTime.HasValue
                    ? $"{row.Day.StartTime:HH:mm}–{row.Day.EndTime:HH:mm}"
                    : $"{row.Day.Slot} · {row.Day.Hours:0.##} saat";
                table.Append(Row((i + 1).ToString(), row.Participation.Student.StudentNo,
                    row.Participation.Student.Name, planned, "", ""));
            }
            if (rows.Count == 0) table.Append(Row("", "", "Bu tarih için onaylı planlı öğrenci yok.", "", "", ""));
            body.Append(table);
            body.Append(Paragraph("", false, 8));
            body.Append(Paragraph("Birim Sorumlusu ad soyad / imza: ................................................", false, 10));
            body.Append(Paragraph("Föyün saklanması ve sistemdeki günlük değerlendirmeyle eşleştirilmesi birim sorumluluğundadır.", false, 8));
            body.Append(new SectionProperties(
                new PageSize { Width = 11906U, Height = 16838U },
                new PageMargin { Top = 850, Bottom = 850, Left = 750, Right = 750 }));
            main.Document.Save();
        }
        return stream.ToArray();
    }

    private static Paragraph Paragraph(string value, bool bold, int points,
        JustificationValues? align = null)
    {
        var properties = new RunProperties(new RunFonts { Ascii = "Calibri", HighAnsi = "Calibri" },
            new FontSize { Val = (points * 2).ToString() });
        if (bold) properties.Append(new Bold());
        return new Paragraph(
            new ParagraphProperties(new Justification { Val = align ?? JustificationValues.Left },
                new SpacingBetweenLines { After = "100" }),
            new Run(properties, new Text(value) { Space = SpaceProcessingModeValues.Preserve }));
    }

    private static TableRow Row(params string[] cells)
    {
        var row = new TableRow(new TableRowProperties(
            new TableRowHeight { Val = 700U, HeightType = HeightRuleValues.AtLeast }));
        foreach (var cell in cells)
            row.Append(new TableCell(Paragraph(cell, false, 9),
                new TableCellProperties(new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center })));
        return row;
    }
}
