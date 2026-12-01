using System.Globalization;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

// Both formats use the same rows from a locked, immutable monthly close.
public static class ProgramAccountingSummaryExport
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly string[] Headers =
    [
        "Dönem", "Ay", "Sürüm", "T.C.", "Öğrenci No", "Ad Soyad",
        "Akademik Bölüm", "Fiilî Çalışma Birimi", "Dönem Sorumlusu",
        "Planlanan Gün", "Doğrulanmış Çalışma Günü", "İzin Günü",
        "Gelmedi Günü", "Doğrulanmış Eğitim Tarihi", "Eğitim Mazereti",
        "Doğrulanmış Farklı Etkinlik Tarihi", "Gerçekleşen Çalışma Dakikası",
        "IBAN Durumu", "IBAN", "Ödemeye Esas Tutar", "Ödemeye Hazır",
        "Kontrol Durumu"
    ];

    public static byte[] BuildCsv(ProgramMonthlyClose close)
    {
        Validate(close);
        var lines = Rows(close).Select(row =>
            string.Join(';', row.Select(ProgramRules.Csv)));
        return new UTF8Encoding(true).GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(string.Join("\r\n", lines) + "\r\n"))
            .ToArray();
    }

    public static byte[] BuildXlsx(ProgramMonthlyClose close)
    {
        Validate(close);
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream,
                   SpreadsheetDocumentType.Workbook))
        {
            var workbook = document.AddWorkbookPart();
            workbook.Workbook = new Workbook();
            var sheet = workbook.AddNewPart<WorksheetPart>();
            var data = new SheetData();
            var views = new SheetViews(new SheetView(new Pane
            {
                VerticalSplit = 1, TopLeftCell = "A2",
                ActivePane = PaneValues.BottomLeft,
                State = PaneStateValues.Frozen
            }) { WorkbookViewId = 0 });
            var columns = new Columns(new Column
            { Min = 1, Max = (uint)Headers.Length, Width = 22, CustomWidth = true });
            sheet.Worksheet = new Worksheet(views, columns, data);
            uint rowNumber = 1;
            foreach (var values in Rows(close))
            {
                var row = new Row { RowIndex = rowNumber };
                for (var i = 0; i < values.Length; i++)
                    row.Append(new Cell
                    {
                        CellReference = Column(i + 1) + rowNumber,
                        DataType = CellValues.InlineString,
                        InlineString = new InlineString(new Text(values[i])
                        { Space = SpaceProcessingModeValues.Preserve })
                    });
                data.Append(row);
                rowNumber++;
            }
            sheet.Worksheet.Save();
            workbook.Workbook.Append(new Sheets(new Sheet
            { Id = workbook.GetIdOfPart(sheet), SheetId = 1, Name = "İcmal" }));
            workbook.Workbook.Save();
        }
        return stream.ToArray();
    }

    private static IEnumerable<string[]> Rows(ProgramMonthlyClose close)
    {
        yield return Headers;
        var periodStart = close.Month >= 9 ? close.Year : close.Year - 1;
        foreach (var row in close.Rows.OrderBy(r => r.StudentNo, StringComparer.Ordinal)
                     .ThenBy(r => r.ParticipationId)
                     .Where(r => !SyntheticAccountCatalog.IsSyntheticParticipation(r.ParticipationId)
                                 && !SyntheticAccountCatalog.IsSyntheticStudentNo(r.StudentNo)))
            yield return
            [
                $"{periodStart}-{periodStart + 1}",
                $"{close.Year}-{close.Month:00}",
                close.Version.ToString(Invariant), row.TcNo, row.StudentNo,
                row.StudentName, row.AcademicDepartment, row.ActualUnitNames,
                row.ResponsibleNames,
                row.Days.Count(d => !string.IsNullOrEmpty(d.WorkCode)).ToString(Invariant),
                row.VerifiedWorkDates.ToString(Invariant),
                row.LeaveDates.ToString(Invariant),
                row.AbsentDates.ToString(Invariant),
                row.VerifiedTrainingDates.ToString(Invariant),
                row.TrainingExcuseDates.ToString(Invariant),
                row.Days.Count(d => d.WorkCode == "1" || d.TrainingVerified)
                    .ToString(Invariant),
                row.VerifiedWorkMinutes.ToString(Invariant),
                row.IbanVerificationStatus, row.Iban,
                row.Amount?.ToString(Invariant) ?? "",
                row.PaymentReady ? "Evet" : "Hayır", row.ControlState
            ];
    }

    private static void Validate(ProgramMonthlyClose close)
    {
        if (close.State != "Locked" || close.Faculty != ProgramRoles.ProgramFaculty)
            throw new InvalidDataException(
                "İcmal yalnız Teknoloji Fakültesinin kilitli ayından çıkarılabilir.");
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
