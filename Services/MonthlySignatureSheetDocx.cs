using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

public static class MonthlySignatureSheetDocx
{
    private const uint PageWidth = 16838;
    private const uint PageHeight = 11906;
    private const int PageMarginSize = 620;
    private const int TableWidthSize = (int)PageWidth - 2 * PageMarginSize;
    private const int DateColumnWidth = 2400;
    private const int DateRowsPerPage = 6;
    private const uint SignatureRowHeight = 1080;
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static byte[] Create(ProgramSignatureMonthPage sheet)
    {
        var unit = sheet.SelectedUnit ?? throw new ArgumentException("Çalışma birimi seçilmelidir.", nameof(sheet));
        var matrix = ProgramSignatureMatrix.Create(sheet);
        if (matrix.Students.Count == 0)
            throw new ArgumentException("İmza föyü için onaylı çalışma günü bulunmalıdır.", nameof(sheet));

        using var stream = new MemoryStream();
        using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var main = document.AddMainDocumentPart();
            var body = new Body();
            main.Document = new Document(body);
            document.PackageProperties.Title = "İŞKUR Gençlik Programı Aylık İmza Föyü";
            var month = new DateOnly(sheet.Year, sheet.Month, 1).ToString("MMMM yyyy", Turkish);
            var pageNumber = 0;
            var dateGroups = matrix.Dates.Chunk(DateRowsPerPage).ToArray();
            var studentGroups = matrix.Students.Chunk(ProgramSignatureMatrix.StudentsPerPrintGroup).ToArray();
            foreach (var students in studentGroups)
            {
                foreach (var dates in dateGroups)
                {
                    var heading = TextParagraph("İŞKUR GENÇLİK PROGRAMI AYLIK İMZA FÖYÜ", 29, bold: true,
                        center: true, after: 55);
                    if (pageNumber > 0) heading.ParagraphProperties!.InsertAt(new PageBreakBefore(), 0);
                    body.Append(heading);
                    body.Append(TextParagraph($"Selçuk Üniversitesi Teknoloji Fakültesi, {unit.Name}, {month}",
                        19, bold: true, center: true, after: 45));
                    body.Append(TextParagraph(
                        $"{dates[0]:dd.MM.yy}–{dates[^1]:dd.MM.yy}    Sayfa {++pageNumber}/{studentGroups.Length * dateGroups.Length}",
                        16, center: true, after: 35));
                    body.Append(TextParagraph("Gri hücrelerde imza alanı yoktur.", 16, after: 45));
                    body.Append(SignatureTable(matrix, students, dates));
                    var responsible = string.IsNullOrWhiteSpace(sheet.ResponsibleName)
                        ? "................................................" : sheet.ResponsibleName;
                    body.Append(TextParagraph($"Birim sorumlusu: {responsible}    İmza: ........................................",
                        19, bold: true, before: 625));
                }
            }
            body.Append(new SectionProperties(
                new PageSize { Width = PageWidth, Height = PageHeight, Orient = PageOrientationValues.Landscape },
                new PageMargin { Top = PageMarginSize, Bottom = PageMarginSize,
                    Left = PageMarginSize, Right = PageMarginSize, Header = 0, Footer = 0, Gutter = 0 }));
            main.Document.Save();
        }
        return stream.ToArray();
    }

    private static Table SignatureTable(ProgramSignatureMatrix matrix, ProgramSignatureMatrixStudent[] students,
        DateOnly[] dates)
    {
        var studentWidth = (TableWidthSize - DateColumnWidth) / students.Length;
        var widths = Enumerable.Repeat(studentWidth, students.Length + 1).ToArray();
        widths[0] = DateColumnWidth;
        widths[^1] += TableWidthSize - widths.Sum();
        var table = new Table(new TableProperties(
            new TableWidth { Width = Twips(TableWidthSize), Type = TableWidthUnitValues.Dxa },
            new TableBorders(
                new TopBorder { Val = BorderValues.Single, Size = 9, Color = "59687B" },
                new LeftBorder { Val = BorderValues.Single, Size = 9, Color = "59687B" },
                new BottomBorder { Val = BorderValues.Single, Size = 9, Color = "59687B" },
                new RightBorder { Val = BorderValues.Single, Size = 9, Color = "59687B" },
                new InsideHorizontalBorder { Val = BorderValues.Single, Size = 6, Color = "59687B" },
                new InsideVerticalBorder { Val = BorderValues.Single, Size = 6, Color = "59687B" }),
            new TableLayout { Type = TableLayoutValues.Fixed },
            new TableCellMarginDefault(
                new TopMargin { Width = "65", Type = TableWidthUnitValues.Dxa },
                new TableCellLeftMargin { Width = 120, Type = TableWidthValues.Dxa },
                new BottomMargin { Width = "65", Type = TableWidthUnitValues.Dxa },
                new TableCellRightMargin { Width = 120, Type = TableWidthValues.Dxa })),
            new TableGrid(widths.Select(width => new GridColumn { Width = Twips(width) })));

        var header = new TableRow(new TableRowProperties(new CantSplit(),
            new TableRowHeight { Val = 530, HeightType = HeightRuleValues.AtLeast }, new TableHeader()));
        header.Append(FixedCell("Tarih", widths[0]));
        for (var i = 0; i < students.Length; i++)
            header.Append(FixedCell(students[i].Name, widths[i + 1]));
        table.Append(header);

        foreach (var date in dates)
        {
            var row = new TableRow(new TableRowProperties(new CantSplit(),
                new TableRowHeight { Val = SignatureRowHeight, HeightType = HeightRuleValues.AtLeast }));
            row.Append(FixedCell(ProgramSignatureMatrix.DateLabel(date), widths[0]));
            for (var i = 0; i < students.Length; i++)
            {
                var entry = matrix.Find(date, students[i].StudentNo);
                row.Append(entry is null
                    ? Cell(TextParagraph("—", 17, center: true), widths[i + 1], "ECEFF2", centered: true)
                    : Cell(TextParagraph(ProgramSignatureMatrix.CellCaption(entry), 15), widths[i + 1], "FFFFFF"));
            }
            table.Append(row);
        }
        return table;
    }

    private static TableCell FixedCell(string text, int width) =>
        Cell(TextParagraph(text, 19, bold: true, center: true), width, "E2E8F0", centered: true);

    private static TableCell Cell(Paragraph paragraph, int width, string fill, bool centered = false) =>
        new(new TableCellProperties(
            new TableCellWidth { Width = Twips(width), Type = TableWidthUnitValues.Dxa },
            new Shading { Val = ShadingPatternValues.Clear, Fill = fill },
            new TableCellVerticalAlignment { Val = centered ? TableVerticalAlignmentValues.Center : TableVerticalAlignmentValues.Top }),
            paragraph);

    private static Paragraph TextParagraph(string text, int halfPoints, bool bold = false,
        bool center = false, int before = 0, int after = 0)
    {
        var properties = new RunProperties(new RunFonts { Ascii = "Calibri", HighAnsi = "Calibri" });
        if (bold) properties.Append(new Bold());
        properties.Append(new FontSize { Val = Twips(halfPoints) });
        return new Paragraph(new ParagraphProperties(
                new SpacingBetweenLines { Before = Twips(before), After = Twips(after) },
                new Justification { Val = center ? JustificationValues.Center : JustificationValues.Left }),
            new Run(properties, new Text(text) { Space = SpaceProcessingModeValues.Preserve }));
    }

    private static string Twips(int value) => value.ToString(CultureInfo.InvariantCulture);
}
