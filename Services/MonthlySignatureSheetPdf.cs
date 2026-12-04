using System.Globalization;
using IskurOtomasyonu.Models;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace IskurOtomasyonu.Services;

public static class MonthlySignatureSheetPdf
{
    private const double Margin = 34;
    private const double RowPadding = 6;
    private const double RowLineHeight = 13;
    private const double DateWidth = 120;
    private const double SignatureHeight = 44;
    private const string FontFamily = "Noto Sans";
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly XFont Title;
    private static readonly XFont Heading;
    private static readonly XFont Body;
    private static readonly XFont Caption;

    static MonthlySignatureSheetPdf()
    {
        GlobalFontSettings.FontResolver ??= new SheetFontResolver();
        var encoding = new XPdfFontOptions(PdfFontEncoding.Unicode, PdfFontEmbedding.EmbedCompleteFontFile);
        Title = new XFont(FontFamily, 20, XFontStyleEx.Bold, encoding);
        Heading = new XFont(FontFamily, 10, XFontStyleEx.Bold, encoding);
        Body = new XFont(FontFamily, 9, XFontStyleEx.Regular, encoding);
        Caption = new XFont(FontFamily, 8, XFontStyleEx.Regular, encoding);
    }

    public static byte[] Build(ProgramSignatureMonthPage sheet)
    {
        var unit = sheet.SelectedUnit ?? throw new ArgumentException("Bir çalışma birimi seçiniz.", nameof(sheet));
        using var document = new PdfDocument();
        document.Info.Title = "İŞKUR Gençlik Programı - Aylık İmzalı Devam Föyü";
        document.Info.Author = "Selçuk Üniversitesi";

        var size = PageSizeConverter.ToSize(PageSize.A4);
        var width = size.Height - 2 * Margin;
        using var measure = XGraphics.CreateMeasureContext(new XSize(size.Height, size.Width),
            XGraphicsUnit.Point, XPageDirection.Downwards);
        var period = new DateOnly(sheet.Year, sheet.Month, 1).ToString("MMMM yyyy", Turkish);
        var unitTitle = Wrap(measure, "Çalışma birimi: " + unit.Name, Heading, width);
        var manager = string.IsNullOrWhiteSpace(sheet.ResponsibleName)
            ? [] : Wrap(measure, sheet.ResponsibleName, Body, width - 20);

        var tableTop = 102 + unitTitle.Length * RowLineHeight;
        var approvalHeight = 87 + manager.Length * RowLineHeight;
        var matrix = ProgramSignatureMatrix.Create(sheet);
        var studentGroups = matrix.Students.Chunk(ProgramSignatureMatrix.StudentsPerPrintGroup).DefaultIfEmpty([]);
        var pages = new List<PrintPage>();
        foreach (var students in studentGroups)
        {
            var dateWidth = students.Length > 0 ? DateWidth : width;
            double[] widths = [dateWidth, .. students.Select(_ => (width - dateWidth) / students.Length)];
            var headers = new[] { "Tarih ve gün" }.Concat(students.Select(student => student.Name))
                .Select((value, index) => new PrintCell(Wrap(measure, value, Heading, widths[index] - 2 * RowPadding), false))
                .ToArray();
            var heading = new PrintRow(headers, Math.Max(28, 2 * RowPadding + headers.Max(c => c.Lines.Length) * RowLineHeight));
            var rows = students.Length == 0 ? [] : matrix.Dates.Select(date =>
            {
                var cells = new List<PrintCell> { new(Wrap(measure, ProgramSignatureMatrix.DateLabel(date), Body,
                    widths[0] - 2 * RowPadding), false) };
                for (var i = 0; i < students.Length; i++)
                {
                    var row = matrix.Find(date, students[i].StudentNo);
                    cells.Add(row is null ? new(["-"], true) : new(Wrap(measure,
                        ProgramSignatureMatrix.CellCaption(row), Caption, widths[i + 1] - 2 * RowPadding), false));
                }
                var signingSpace = cells.Skip(1).All(cell => cell.NoWork) ? 0 : SignatureHeight;
                var height = signingSpace + 2 * RowPadding + cells.Max(c => c.Lines.Length) * RowLineHeight;
                return new PrintRow(cells.ToArray(), height);
            }).ToArray();
            var pageBodyHeight = size.Width - Margin - approvalHeight - tableTop - heading.Height - 28;
            pages.AddRange(Paginate(rows, pageBodyHeight).Select(body => new PrintPage(widths, heading, body)));
        }
        var ink = new XSolidBrush(XColor.FromArgb(26, 39, 65));
        var muted = new XSolidBrush(XColor.FromArgb(79, 94, 115));
        var line = new XPen(XColor.FromArgb(166, 179, 195), .45);
        var headerFill = new XSolidBrush(XColor.FromArgb(233, 238, 246));
        var noWorkFill = new XSolidBrush(XColor.FromArgb(247, 248, 250));

        for (var pageIndex = 0; pageIndex < pages.Count; pageIndex++)
        {
            var page = document.AddPage();
            page.Size = PageSize.A4;
            page.Orientation = PageOrientation.Landscape;
            using var graphics = XGraphics.FromPdfPage(page);
            Text(graphics, "T.C. SELÇUK ÜNİVERSİTESİ  /  TEKNOLOJİ FAKÜLTESİ", Heading, muted, Margin, Margin);
            Text(graphics, "Aylık İmzalı Devam Föyü", Title, ink, Margin, Margin + 17);
            Text(graphics, "İŞKUR Gençlik Programı  /  " + period, Body, muted, Margin, Margin + 47);
            for (var i = 0; i < unitTitle.Length; i++)
                Text(graphics, unitTitle[i], Heading, ink, Margin, Margin + 63 + i * RowLineHeight);

            var content = pages[pageIndex];
            DrawRow(content.Heading, tableTop, true);
            var y = tableTop + content.Heading.Height;
            foreach (var row in content.Rows)
            {
                DrawRow(row, y, false);
                y += row.Height;
            }
            if (content.Rows.Count == 0)
            {
                graphics.DrawRectangle(line, Margin, y, width, 34);
                Text(graphics, "Bu ay için uygun onaylı çalışma günü bulunmuyor.", Body, muted, Margin + RowPadding, y + RowPadding);
                y += 34;
            }

            Text(graphics, "-  Planlı çalışma yok", Caption, muted, Margin, y + 3);
            y += 20;
            graphics.DrawRectangle(line, Margin, y, width, approvalHeight);
            Text(graphics, "Birim Sorumlusu Onayı", Heading, ink, Margin + 10, y + 7);
            for (var i = 0; i < manager.Length; i++)
                Text(graphics, manager[i], Body, ink, Margin + 10, y + 24 + i * RowLineHeight);

            var signatureY = y + 46 + manager.Length * RowLineHeight;
            Text(graphics, "Ad soyad:", Caption, muted, Margin + 10, signatureY);
            graphics.DrawLine(line, Margin + 56, signatureY + 15, Margin + width * .39, signatureY + 15);
            Text(graphics, "Tarih:", Caption, muted, Margin + width * .43, signatureY);
            graphics.DrawLine(line, Margin + width * .47, signatureY + 15, Margin + width * .59, signatureY + 15);
            Text(graphics, "İmza:", Caption, muted, Margin + width * .64, signatureY);
            graphics.DrawLine(line, Margin + width * .68, signatureY + 15, Margin + width - 10, signatureY + 15);

            graphics.DrawString($"Sayfa {pageIndex + 1} / {pages.Count}", Caption, muted,
                new XRect(Margin, size.Width - Margin + 8, width, 15), XStringFormats.TopRight);

            void DrawRow(PrintRow row, double top, bool header)
            {
                var x = Margin;
                for (var col = 0; col < row.Cells.Length; col++)
                {
                    var cell = row.Cells[col];
                    var fill = header || col == 0 ? headerFill : cell.NoWork ? noWorkFill : XBrushes.White;
                    var font = header ? Heading : col == 0 ? Body : Caption;
                    var brush = cell.NoWork ? muted : ink;
                    graphics.DrawRectangle(line, fill, x, top, content.Widths[col], row.Height);
                    for (var i = 0; i < cell.Lines.Length; i++)
                        Text(graphics, cell.Lines[i], font, brush, x + RowPadding, top + RowPadding + i * RowLineHeight);
                    x += content.Widths[col];
                }
            }
        }

        using var stream = new MemoryStream();
        document.Save(stream, closeStream: false);
        return stream.ToArray();
    }

    private static void Text(XGraphics graphics, string value, XFont font, XBrush brush, double x, double y) =>
        graphics.DrawString(value, font, brush, new XRect(x, y, 0, 0), XStringFormats.TopLeft);

    private static List<List<PrintRow>> Paginate(IEnumerable<PrintRow> rows, double pageBodyHeight)
    {
        List<List<PrintRow>> pages = [[]];
        var height = 0.0;
        foreach (var row in rows)
        {
            if (height > 0 && height + row.Height > pageBodyHeight)
            {
                pages.Add([]);
                height = 0;
            }
            pages[^1].Add(row);
            height += row.Height;
        }
        return pages;
    }

    private static string[] Wrap(XGraphics graphics, string value, XFont font, double width)
    {
        var result = new List<string>();
        foreach (var paragraph in value.Replace("\r", "").Split('\n'))
        {
            var line = "";
            foreach (var word in paragraph.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                var combined = line.Length == 0 ? word : line + " " + word;
                if (graphics.MeasureString(combined, font).Width <= width)
                {
                    line = combined;
                    continue;
                }

                if (line.Length > 0) result.Add(line);
                line = "";
                var elements = StringInfo.GetTextElementEnumerator(word);
                while (elements.MoveNext())
                {
                    var element = elements.GetTextElement();
                    if (line.Length > 0 && graphics.MeasureString(line + element, font).Width > width)
                    {
                        result.Add(line);
                        line = "";
                    }
                    line += element;
                }
            }
            result.Add(line);
        }
        return result.ToArray();
    }

    private sealed record PrintCell(string[] Lines, bool NoWork);
    private sealed record PrintRow(PrintCell[] Cells, double Height);
    private sealed record PrintPage(double[] Widths, PrintRow Heading, List<PrintRow> Rows);

    private sealed class SheetFontResolver : IFontResolver
    {
        private const string RegularFace = "NotoSans-Regular";
        private const string BoldFace = "NotoSans-Bold";

        public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic) =>
            familyName.Equals(FontFamily, StringComparison.OrdinalIgnoreCase)
                ? new FontResolverInfo(isBold ? BoldFace : RegularFace)
                : null;

        public byte[]? GetFont(string faceName)
        {
            if (faceName is not (RegularFace or BoldFace)) return null;
            using var font = typeof(MonthlySignatureSheetPdf).Assembly
                .GetManifestResourceStream($"IskurOtomasyonu.Assets.PdfFonts.{faceName}.ttf")
                ?? throw new InvalidOperationException("PDF yazı tipi kaynağı bulunamadı.");
            using var buffer = new MemoryStream();
            font.CopyTo(buffer);
            return buffer.ToArray();
        }
    }
}
