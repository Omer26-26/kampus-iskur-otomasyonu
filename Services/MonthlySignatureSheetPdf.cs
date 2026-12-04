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
    private const double TableHeadingHeight = 26;
    private const double RowLineHeight = 13;
    private const string FontFamily = "Noto Sans";
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly string[] Headers =
        ["Öğrenci", "Öğrenci no", "Birim", "Tarih", "Planlanan çalışma", "Devam durumu", "Öğrenci imzası"];
    private static readonly double[] ColumnShares = [.20, .10, .16, .10, .14, .13, .17];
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
        var columns = ColumnShares.Select(share => width * share).ToArray();
        using var measure = XGraphics.CreateMeasureContext(new XSize(size.Height, size.Width),
            XGraphicsUnit.Point, XPageDirection.Downwards);
        var period = new DateOnly(sheet.Year, sheet.Month, 1).ToString("MMMM yyyy", Turkish);
        var unitTitle = Wrap(measure, "Çalışma birimi: " + unit.Name, Heading, width);
        var manager = string.IsNullOrWhiteSpace(sheet.ResponsibleName)
            ? [] : Wrap(measure, sheet.ResponsibleName, Body, width - 20);

        var rows = sheet.Rows.Select(row =>
        {
            var times = row.StartTime is { } start && row.EndTime is { } end
                ? $"{start:HH:mm} - {end:HH:mm}\n{row.Hours.ToString("0.##", Turkish)} saat"
                : $"{row.Hours.ToString("0.##", Turkish)} saat";
            string[] values = [row.StudentName, row.StudentNo, row.UnitName,
                row.Date.ToString("dd.MM.yyyy", Turkish), times, row.Status, ""];
            var cells = values.Select((value, index) => Wrap(measure, value, Body,
                columns[index] - 2 * RowPadding)).ToArray();
            return new PrintRow(cells, Math.Max(34, 2 * RowPadding + cells.Max(c => c.Length) * RowLineHeight));
        }).ToArray();

        var tableTop = 102 + unitTitle.Length * RowLineHeight;
        var approvalHeight = 72 + manager.Length * RowLineHeight;
        var pageBodyHeight = size.Width - Margin - approvalHeight - tableTop - TableHeadingHeight - 28;
        var pages = Paginate(rows, pageBodyHeight);
        var ink = new XSolidBrush(XColor.FromArgb(26, 39, 65));
        var muted = new XSolidBrush(XColor.FromArgb(79, 94, 115));
        var line = new XPen(XColor.FromArgb(166, 179, 195), .45);
        var headerFill = new XSolidBrush(XColor.FromArgb(233, 238, 246));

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

            var x = Margin;
            for (var col = 0; col < columns.Length; col++)
            {
                graphics.DrawRectangle(line, headerFill, x, tableTop, columns[col], TableHeadingHeight);
                Text(graphics, Headers[col], Heading, ink, x + RowPadding, tableTop + 6);
                x += columns[col];
            }
            var y = tableTop + TableHeadingHeight;
            foreach (var row in pages[pageIndex])
            {
                x = Margin;
                for (var col = 0; col < columns.Length; col++)
                {
                    graphics.DrawRectangle(line, x, y, columns[col], row.Height);
                    for (var i = 0; i < row.Cells[col].Length; i++)
                        Text(graphics, row.Cells[col][i], Body, ink, x + RowPadding, y + RowPadding + i * RowLineHeight);
                    x += columns[col];
                }
                y += row.Height;
            }
            if (rows.Length == 0)
            {
                graphics.DrawRectangle(line, Margin, y, width, 34);
                Text(graphics, "Bu ay için uygun onaylı çalışma günü bulunmuyor.", Body, muted, Margin + RowPadding, y + RowPadding);
                y += 34;
            }

            y += 19;
            graphics.DrawRectangle(line, Margin, y, width, approvalHeight);
            Text(graphics, "Birim Sorumlusu Onayı", Heading, ink, Margin + 10, y + 7);
            for (var i = 0; i < manager.Length; i++)
                Text(graphics, manager[i], Body, ink, Margin + 10, y + 24 + i * RowLineHeight);

            var signatureY = y + 34 + manager.Length * RowLineHeight;
            Text(graphics, "Ad soyad:", Caption, muted, Margin + 10, signatureY);
            graphics.DrawLine(line, Margin + 56, signatureY + 15, Margin + width * .39, signatureY + 15);
            Text(graphics, "Tarih:", Caption, muted, Margin + width * .43, signatureY);
            graphics.DrawLine(line, Margin + width * .47, signatureY + 15, Margin + width * .59, signatureY + 15);
            Text(graphics, "İmza:", Caption, muted, Margin + width * .64, signatureY);
            graphics.DrawLine(line, Margin + width * .68, signatureY + 15, Margin + width - 10, signatureY + 15);

            graphics.DrawString($"Sayfa {pageIndex + 1} / {pages.Count}", Caption, muted,
                new XRect(Margin, size.Width - Margin + 8, width, 15), XStringFormats.TopRight);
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

    private sealed record PrintRow(string[][] Cells, double Height);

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
