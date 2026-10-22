using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using IskurOtomasyonu.Models;
using System.Globalization;
namespace IskurOtomasyonu.Services;
public static class AttendanceExcel
{
    private static string Column(int n) { var s = ""; while (n > 0) { n--; s = (char)('A' + n % 26) + s; n /= 26; } return s; }
    public static byte[] Build(AttendancePage page)
    {
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook)) {
            var workbook = document.AddWorkbookPart(); workbook.Workbook = new Workbook();
            var styles = workbook.AddNewPart<WorkbookStylesPart>();
            var fills = new Fills(new Fill(new PatternFill { PatternType = PatternValues.None }), new Fill(new PatternFill { PatternType = PatternValues.Gray125 }));
            foreach (var color in new[] { "FFE8EEF5", "FFF8B4B4", "FFFFE780", "FFFFBA70", "FFE9EDF2" }) fills.Append(new Fill(new PatternFill(new ForegroundColor { Rgb = color }, new BackgroundColor { Indexed = 64 }) { PatternType = PatternValues.Solid }));
            var border = new Border(new LeftBorder { Style = BorderStyleValues.Thin }, new RightBorder { Style = BorderStyleValues.Thin }, new TopBorder { Style = BorderStyleValues.Thin }, new BottomBorder { Style = BorderStyleValues.Thin }, new DiagonalBorder());
            var formats = new CellFormats();
            foreach (var fill in new uint[] { 0, 2, 3, 4, 5, 6 }) formats.Append(new CellFormat { FontId = 0, FillId = fill, BorderId = 0, ApplyFill = true, ApplyBorder = true, ApplyAlignment = true, Alignment = new Alignment { Horizontal = HorizontalAlignmentValues.Center, Vertical = VerticalAlignmentValues.Center, WrapText = true } });
            styles.Stylesheet = new Stylesheet(new Fonts(new Font(new FontSize { Val = 11 }, new FontName { Val = "Calibri" })), fills, new Borders(border), new CellStyleFormats(new CellFormat()), formats); styles.Stylesheet.Save();
            var sheet = workbook.AddNewPart<WorksheetPart>(); var rows = new SheetData();
            var length = DateTime.DaysInMonth(page.Week.Year, page.Week.Month);
            var end = Column(length + 2); var totalCol = Column(length + 3);
            var columns = new Columns(new Column { Min = 1, Max = 1, Width = 28, CustomWidth = true }, new Column { Min = 2, Max = 2, Width = 25, CustomWidth = true }, new Column { Min = 3, Max = (uint)(length + 2), Width = 6, CustomWidth = true }, new Column { Min = (uint)(length + 3), Max = (uint)(length + 3), Width = 10, CustomWidth = true });
            var views = new SheetViews(new SheetView(new Pane { HorizontalSplit = 2, VerticalSplit = 2, TopLeftCell = "C3", ActivePane = PaneValues.BottomRight, State = PaneStateValues.Frozen }) { WorkbookViewId = 0 });
            sheet.Worksheet = new Worksheet(views, columns, rows);
            Cell Text(int c, int r, string value, uint style = 0) => new Cell { CellReference = Column(c) + r, DataType = CellValues.InlineString, StyleIndex = style, InlineString = new InlineString(new Text(value)) };
            Cell Number(int c, int r, int value, uint style = 0) => new Cell { CellReference = Column(c) + r, DataType = CellValues.Number, StyleIndex = style, CellValue = new CellValue(value.ToString(CultureInfo.InvariantCulture)) };
            Cell Formula(int c, int r, string formula, int value) => new Cell { CellReference = Column(c) + r, StyleIndex = 1, CellFormula = new CellFormula(formula), CellValue = new CellValue(value.ToString(CultureInfo.InvariantCulture)) };
            var title = new Row { RowIndex = 1, Height = 30, CustomHeight = true }; title.Append(Text(1, 1, page.Week.ToString("MMMM yyyy", CultureInfo.GetCultureInfo("tr-TR")) + " Puantaj — Toplam: 1 + E; günlük sayı: 1; P/T: onay bekliyor", 1)); rows.Append(title);
            var header = new Row { RowIndex = 2, Height = 36, CustomHeight = true }; header.Append(Text(1, 2, "İsim Soyisim", 1), Text(2, 2, "Birim", 1));
            for (var d = 0; d < length; d++) header.Append(Text(d + 3, 2, page.Week.AddDays(d).ToString("dd\nddd", CultureInfo.GetCultureInfo("tr-TR")), 1)); header.Append(Text(length + 3, 2, "Toplam", 1)); rows.Append(header);
            var daily = new int[length]; var index = 3;
            foreach (var member in page.Members) {
                var row = new Row { RowIndex = (uint)index, Height = 27, CustomHeight = true }; row.Append(Text(1, index, member.FirstName + " " + member.LastName), Text(2, index, page.Units.GetValueOrDefault(member.Id, "Atanmadı"))); var total = 0;
                for (var d = 0; d < length; d++) {
                    var date = page.Week.AddDays(d); var value = AttendanceService.Cell(page.Data, member, date);
                    var style = value == "G" ? 2u : value == "İ" ? 3u : value == "E" ? 4u : value is "P" or "T" || date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 5u : 0u;
                    row.Append(value == "1" ? Number(d + 3, index, 1, style) : Text(d + 3, index, value, style));
                    if (value == "1") daily[d]++; if (AttendanceService.Worked(value)) total++;
                }
                row.Append(Formula(length + 3, index, $"COUNTIF(C{index}:{end}{index},1)+COUNTIF(C{index}:{end}{index},\"E\")", total)); rows.Append(row); index++;
            }
            var footer = new Row { RowIndex = (uint)index, Height = 30, CustomHeight = true }; footer.Append(Text(1, index, "Çalışan öğrenci sayısı", 1), Text(2, index, "Yalnızca 1", 1));
            for (var d = 0; d < length; d++) footer.Append(page.Members.Count == 0 ? Number(d + 3, index, 0, 1) : Formula(d + 3, index, $"COUNTIF({Column(d + 3)}3:{Column(d + 3)}{index - 1},1)", daily[d]));
            footer.Append(Formula(length + 3, index, $"SUM(C{index}:{end}{index})", daily.Sum())); rows.Append(footer);
            sheet.Worksheet.Append(new MergeCells(new MergeCell { Reference = $"A1:{totalCol}1" }));
            sheet.Worksheet.Save();
            workbook.Workbook.Append(new Sheets(new Sheet { Id = workbook.GetIdOfPart(sheet), SheetId = 1, Name = "Puantaj" }));
            workbook.Workbook.Append(new CalculationProperties { CalculationId = 191029, FullCalculationOnLoad = true, ForceFullCalculation = true }); workbook.Workbook.Save();
        }
        return stream.ToArray();
    }
}


