using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace IskurOtomasyonu.Services;

public static class MemberImportTemplate
{
    public static byte[] Build()
    {
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook))
        {
            var book = document.AddWorkbookPart();
            book.Workbook = new Workbook();
            var styles = book.AddNewPart<WorkbookStylesPart>();
            styles.Stylesheet = new Stylesheet(
                new Fonts(new Font(new FontSize { Val = 11 }, new FontName { Val = "Calibri" }),
                    new Font(new Bold(), new FontSize { Val = 11 }, new Color { Rgb = "FFFFFFFF" }, new FontName { Val = "Calibri" })),
                new Fills(new Fill(new PatternFill { PatternType = PatternValues.None }),
                    new Fill(new PatternFill { PatternType = PatternValues.Gray125 }),
                    new Fill(new PatternFill(new ForegroundColor { Rgb = "FF17365D" }, new BackgroundColor { Indexed = 64 }) { PatternType = PatternValues.Solid })),
                new Borders(new Border()), new CellStyleFormats(new CellFormat()),
                new CellFormats(new CellFormat(),
                    new CellFormat { NumberFormatId = 49, ApplyNumberFormat = true },
                    new CellFormat { FontId = 1, FillId = 2, ApplyFont = true, ApplyFill = true }));
            var part = book.AddNewPart<WorksheetPart>();
            var data = new SheetData();
            var header = new Row { RowIndex = 1, Height = 26, CustomHeight = true };
            for (var i = 0; i < MemberImportReader.Headers.Length; i++)
                header.Append(new Cell { CellReference = $"{(char)('A' + i)}1", DataType = CellValues.InlineString,
                    StyleIndex = 2, InlineString = new InlineString(new Text(MemberImportReader.Headers[i])) });
            data.Append(header);
            // Preformat all supported input rows as text to preserve leading zeros.
            for (uint r = 2; r <= MemberImportReader.MaxRows + 1; r++)
            {
                var row = new Row { RowIndex = r };
                for (var c = 0; c < MemberImportReader.Headers.Length; c++)
                    row.Append(new Cell { CellReference = $"{(char)('A' + c)}{r}", StyleIndex = 1 });
                data.Append(row);
            }
            var columns = new Columns();
            for (uint c = 1; c <= MemberImportReader.Headers.Length; c++)
                columns.Append(new Column { Min = c, Max = c, Width = c is 5 or 6 ? 36 : 22, CustomWidth = true, Style = 1 });
            part.Worksheet = new Worksheet(new SheetViews(new SheetView(new Pane { VerticalSplit = 1,
                TopLeftCell = "A2", ActivePane = PaneValues.BottomLeft, State = PaneStateValues.Frozen }) { WorkbookViewId = 0 }), columns, data);
            book.Workbook.Append(new Sheets(new Sheet { Id = book.GetIdOfPart(part), SheetId = 1, Name = "Kazanan Öğrenciler" }));
            styles.Stylesheet.Save(); part.Worksheet.Save(); book.Workbook.Save();
        }
        return stream.ToArray();
    }
}
