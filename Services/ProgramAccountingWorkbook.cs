using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using IskurOtomasyonu.Models;
using System.Globalization;

namespace IskurOtomasyonu.Services;

// The detailed API workbook remains locked-close only. The compact screen
// matrix is exported from the same projection that the screen displays.
public static class ProgramAccountingWorkbook
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    // The compact on-screen matrix is a separate export from the existing
    // locked, detailed accounting workbook used by the read API.
    public static byte[] BuildMatrix(AccountingMatrixPage page)
    {
        if (page.Year is < 2000 or > 2100 || page.Month is < 1 or > 12)
            throw new InvalidDataException("Geçerli bir ay seçiniz.");

        var dayCount = page.DayCount;
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook))
        {
            var book = document.AddWorkbookPart();
            book.Workbook = new Workbook();
            var styles = book.AddNewPart<WorkbookStylesPart>();
            styles.Stylesheet = MatrixStyles();
            styles.Stylesheet.Save();

            var sheet = book.AddNewPart<WorksheetPart>();
            var data = new SheetData();
            var views = new SheetViews(new SheetView(new Pane
            {
                HorizontalSplit = 1,
                VerticalSplit = 1,
                TopLeftCell = "B2",
                ActivePane = PaneValues.BottomRight,
                State = PaneStateValues.Frozen
            }) { WorkbookViewId = 0 });
            var columns = new Columns(
                new Column { Min = 1, Max = 1, Width = 38, CustomWidth = true },
                new Column { Min = 2, Max = (uint)(dayCount + 1), Width = 5,
                    CustomWidth = true });
            sheet.Worksheet = new Worksheet(views, columns, data);

            var header = new Row { RowIndex = 1, Height = 25, CustomHeight = true };
            header.Append(MatrixText(1, 1, "Öğrenci", 1));
            for (var day = 1; day <= dayCount; day++)
                header.Append(MatrixNumber(day + 1, 1, day, 1));
            data.Append(header);

            var rowNumber = 2u;
            foreach (var person in page.Rows)
            {
                var line = new Row { RowIndex = rowNumber, Height = 22, CustomHeight = true };
                line.Append(MatrixText(1, rowNumber, person.Label, 2));
                if (person.Cells.Count != dayCount ||
                    !person.Cells.OrderBy(cell => cell.Day)
                        .Select(cell => cell.Day)
                        .SequenceEqual(Enumerable.Range(1, dayCount)))
                    throw new InvalidDataException("Excel matrisi ayın bütün günlerini içermelidir.");
                foreach (var cell in person.Cells.OrderBy(cell => cell.Day))
                {
                    var code = cell.Code;
                    var style = code switch { "g" => 4u, "i" => 5u, _ => 3u };
                    line.Append(code == "1"
                        ? MatrixNumber(cell.Day + 1, rowNumber, 1, style)
                        : MatrixText(cell.Day + 1, rowNumber, code, style));
                }
                data.Append(line);
                rowNumber++;
            }

            var last = Column(dayCount + 1) + (rowNumber - 1);
            sheet.Worksheet.Append(new AutoFilter { Reference = $"A1:{last}" });
            sheet.Worksheet.Save();
            book.Workbook.Append(new Sheets(new Sheet
            {
                Id = book.GetIdOfPart(sheet), SheetId = 1, Name = "Aylık Puantaj"
            }));
            book.Workbook.Save();
        }
        return stream.ToArray();
    }

    public static byte[] Build(ProgramMonthlyClose close)
    {
        if (close.State != "Locked") throw new InvalidDataException("Yalnız kilitli puantaj Excel olarak çıkarılabilir.");
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook))
        {
            var workbook = document.AddWorkbookPart();
            workbook.Workbook = new Workbook();
            var sheet = workbook.AddNewPart<WorksheetPart>();
            var data = new SheetData();
            var views = new SheetViews(new SheetView(new Pane
            {
                VerticalSplit = 1, TopLeftCell = "A2", ActivePane = PaneValues.BottomLeft,
                State = PaneStateValues.Frozen
            }) { WorkbookViewId = 0 });
            var columns = new Columns(
                new Column { Min = 1, Max = 3, Width = 15, CustomWidth = true },
                new Column { Min = 4, Max = 5, Width = 18, CustomWidth = true },
                new Column { Min = 6, Max = 9, Width = 29, CustomWidth = true },
                new Column { Min = 10, Max = 16, Width = 22, CustomWidth = true },
                new Column { Min = 17, Max = 18, Width = 34, CustomWidth = true });
            sheet.Worksheet = new Worksheet(views, columns, data);

            var headers = new[]
            {
                "Dönem", "Ay", "Sürüm", "T.C.", "Öğrenci No", "Ad Soyad", "Akademik Bölüm",
                "Fiilî Çalışma Birimi", "Dönem Sorumlusu", "Doğrulanmış Çalışma Günü",
                "Doğrulanmış Çalışma Dakikası", "Doğrulanmış Eğitim Tarihi", "İzin Günü",
                "Gelmedi Günü", "Doğrulanmış Farklı Etkinlik Tarihi", "IBAN Durumu", "IBAN", "Kontrol Durumu"
            };
            data.Append(Row(1, headers));
            var periodStart = close.Month >= 9 ? close.Year : close.Year - 1;
            var index = 2u;
            foreach (var item in close.Rows.OrderBy(row => row.StudentNo)
                         .Where(row => !SyntheticAccountCatalog.IsSyntheticStudentNo(row.StudentNo)))
            {
                data.Append(Row(index++, new[]
                {
                    $"{periodStart}-{periodStart + 1}", $"{close.Year}-{close.Month:00}",
                    close.Version.ToString(Invariant), item.TcNo, item.StudentNo, item.StudentName,
                    item.AcademicDepartment, item.ActualUnitNames, item.ResponsibleNames,
                    item.VerifiedWorkDates.ToString(Invariant), item.VerifiedWorkMinutes.ToString(Invariant),
                    item.VerifiedTrainingDates.ToString(Invariant), item.LeaveDates.ToString(Invariant),
                    item.AbsentDates.ToString(Invariant),
                    item.Days.Count(day => day.WorkCode == "1" || day.TrainingVerified).ToString(Invariant),
                    item.IbanVerificationStatus, item.Iban, item.ControlState
                }));
            }
            sheet.Worksheet.Save();
            workbook.Workbook.Append(new Sheets(new Sheet
            {
                Id = workbook.GetIdOfPart(sheet), SheetId = 1, Name = "Puantaj"
            }));
            workbook.Workbook.Save();
        }
        return stream.ToArray();
    }

    private static Row Row(uint number, IReadOnlyList<string> values)
    {
        var row = new Row { RowIndex = number };
        for (var i = 0; i < values.Count; i++)
            row.Append(new Cell
            {
                CellReference = Column(i + 1) + number,
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text(values[i] ?? ""))
            });
        return row;
    }

    private static Stylesheet MatrixStyles()
    {
        static Fill FillColor(string rgb) =>
            new(new PatternFill(new ForegroundColor { Rgb = rgb },
                new BackgroundColor { Indexed = 64 }) { PatternType = PatternValues.Solid });
        var border = new Border(
            new LeftBorder { Style = BorderStyleValues.Thin,
                Color = new Color { Rgb = "FFB8C0CC" } },
            new RightBorder { Style = BorderStyleValues.Thin,
                Color = new Color { Rgb = "FFB8C0CC" } },
            new TopBorder { Style = BorderStyleValues.Thin,
                Color = new Color { Rgb = "FFB8C0CC" } },
            new BottomBorder { Style = BorderStyleValues.Thin,
                Color = new Color { Rgb = "FFB8C0CC" } },
            new DiagonalBorder());
        var fonts = new Fonts(
            new Font(new FontSize { Val = 10 }, new FontName { Val = "Calibri" }),
            new Font(new Bold(), new FontSize { Val = 10 },
                new FontName { Val = "Calibri" }),
            new Font(new Bold(), new FontSize { Val = 10 },
                new Color { Rgb = "FF9B1C1C" }, new FontName { Val = "Calibri" }),
            new Font(new Bold(), new FontSize { Val = 10 },
                new Color { Rgb = "FF6B4E00" }, new FontName { Val = "Calibri" }));
        var fills = new Fills(
            new Fill(new PatternFill { PatternType = PatternValues.None }),
            new Fill(new PatternFill { PatternType = PatternValues.Gray125 }),
            FillColor("FFE8EDF4"),
            FillColor("FFFFD9D9"),
            FillColor("FFFFEB99"),
            FillColor("FFF6F8FB"));
        static CellFormat Format(uint font, uint fill,
            HorizontalAlignmentValues horizontal) => new()
        {
            FontId = font, FillId = fill, BorderId = 0,
            ApplyFont = true, ApplyFill = true, ApplyBorder = true,
            ApplyAlignment = true,
            Alignment = new Alignment
            {
                Horizontal = horizontal,
                Vertical = VerticalAlignmentValues.Center
            }
        };
        return new Stylesheet(fonts, fills, new Borders(border),
            new CellStyleFormats(new CellFormat()), new CellFormats(
                Format(0, 0, HorizontalAlignmentValues.Center),
                Format(1, 2, HorizontalAlignmentValues.Center),
                Format(1, 5, HorizontalAlignmentValues.Left),
                Format(0, 0, HorizontalAlignmentValues.Center),
                Format(2, 3, HorizontalAlignmentValues.Center),
                Format(3, 4, HorizontalAlignmentValues.Center)));
    }

    private static Cell MatrixText(int column, uint row, string value, uint style) =>
        new()
        {
            CellReference = Column(column) + row,
            DataType = CellValues.InlineString,
            StyleIndex = style,
            InlineString = new InlineString(new Text(value))
        };

    private static Cell MatrixNumber(int column, uint row, int value, uint style) =>
        new()
        {
            CellReference = Column(column) + row,
            DataType = CellValues.Number,
            StyleIndex = style,
            CellValue = new CellValue(value.ToString(Invariant))
        };

    private static string Column(int index)
    {
        var result = "";
        while (index > 0)
        {
            index--;
            result = (char)('A' + index % 26) + result;
            index /= 26;
        }
        return result;
    }
}
