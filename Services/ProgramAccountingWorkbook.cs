using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using IskurOtomasyonu.Models;
using System.Globalization;

namespace IskurOtomasyonu.Services;

// A locked program close is the only source for the current-program workbook.
// The legacy Yoklama workbook remains an independent historical export.
public static class ProgramAccountingWorkbook
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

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
