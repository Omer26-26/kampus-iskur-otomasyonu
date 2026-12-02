using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;

internal static class AccountingMatrixTests
{
    public static void Run()
    {
        var checks = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("FAIL: " + name);
            Console.WriteLine("PASS: " + name);
            checks++;
        }

        var first = new ProgramMonthlyCloseRow
        {
            StudentNo = "233301001", TcNo = "10000000001", StudentName = "Örnek Öğrenci",
            Days =
            [
                new() { Date = new DateOnly(2026, 2, 1), WorkCode = "1" },
                new() { Date = new DateOnly(2026, 2, 3), WorkCode = "İ" },
                new() { Date = new DateOnly(2026, 2, 15), WorkCode = "G" }
            ]
        };
        var secondParticipation = new ProgramMonthlyCloseRow
        {
            StudentNo = first.StudentNo, TcNo = first.TcNo,
            StudentName = first.StudentName,
            Days = [new() { Date = new DateOnly(2026, 2, 2), WorkCode = "G" }]
        };
        var empty = new ProgramMonthlyCloseRow
        {
            StudentNo = "233301002", TcNo = "10000000002", StudentName = "Başka Öğrenci"
        };
        var preview = new AccountingPreview
        {
            Year = 2026, Month = 2, Rows = [first, secondParticipation, empty]
        };
        var today = new DateOnly(2026, 2, 10);
        var matrix = ProgramAccountingMatrix.Build(preview, today);
        var row = matrix.Rows.Single(r => r.StudentNo == first.StudentNo);
        Check(matrix.DayCount == 28 && matrix.Rows.Count == 2 && row.Cells.Count == 28,
            "Şubat günü kadar sütun ve aynı kimliğe tek öğrenci satırı oluşur");
        Check(row.Cells[0].Code == "1" && row.Cells[1].Code == "g" &&
              row.Cells[2].Code == "i" && row.Cells[3].Code == "" &&
              row.Cells[14].Code == "",
            "Çalışma, gelmedi ve izin kodları eşleşir; boş ve gelecek günler nötrdür");
        Check(matrix.Rows.Single(r => r.StudentNo == empty.StudentNo)
                .Cells.All(c => c.Code == ""),
            "Kayıtsız öğrenci günleri nötr kalır");

        var bytes = ProgramAccountingWorkbook.BuildMatrix(matrix);
        using (var stream = new MemoryStream(bytes))
        using (var book = SpreadsheetDocument.Open(stream, false))
        {
            var errors = new OpenXmlValidator().Validate(book).Take(3).ToArray();
            Check(errors.Length == 0,
                "Excel OpenXML şeması geçerlidir: " + string.Join("; ",
                    errors.Select(error => error.Description)));
            var sheet = book.WorkbookPart!.WorksheetParts.Single().Worksheet!;
            var lines = sheet.Descendants<Row>().ToArray();
            Check(lines.Length == 3 && lines[0].Elements<Cell>().Count() == 29 &&
                  lines.Skip(1).All(line => line.Elements<Cell>().Count() == 29),
                "Excel yalnız öğrenci ve ayın 28 gününden oluşan matrisi içerir");
            var pane = sheet.Descendants<Pane>().Single();
            Check(pane.HorizontalSplit?.Value == 1 && pane.VerticalSplit?.Value == 1,
                "Excel öğrenci sütunu ile başlığı sabitler");
            var cells = sheet.Descendants<Cell>()
                .ToDictionary(cell => cell.CellReference!.Value!);
            string Text(Cell cell) => cell.DataType?.Value == CellValues.Number
                ? cell.CellValue?.Text ?? "" : cell.InlineString?.InnerText ?? "";
            var excelRow = matrix.Rows.ToList()
                .FindIndex(person => person.StudentNo == first.StudentNo) + 2;
            Check(Text(cells[$"A{excelRow}"]) == row.Label &&
                  Text(cells[$"B{excelRow}"]) == "1" &&
                  Text(cells[$"C{excelRow}"]) == "g" &&
                  Text(cells[$"D{excelRow}"]) == "i" &&
                  Text(cells[$"E{excelRow}"]) == "" &&
                  Text(cells[$"P{excelRow}"]) == "",
                "Excel hücre değerleri ekran projeksiyonuyla aynıdır");

            var styles = book.WorkbookPart.WorkbookStylesPart!.Stylesheet!;
            var formats = styles.CellFormats!.Elements<CellFormat>().ToArray();
            var fills = styles.Fills!.Elements<Fill>().ToArray();
            string FillFor(Cell cell) => fills[(int)formats[(int)cell.StyleIndex!.Value]
                    .FillId!.Value].PatternFill!.ForegroundColor!.Rgb!.Value!;
            Check(FillFor(cells[$"C{excelRow}"]) == "FFFFD9D9" &&
                  FillFor(cells[$"D{excelRow}"]) == "FFFFEB99",
                "Excel gelmedi ve izin hücreleri kırmızı/sarı dolgu kullanır");
        }

        var locked = new ProgramMonthlyClose
        {
            Year = 2026, Month = 2,
            Rows = [new ProgramMonthlyCloseRow
            {
                StudentNo = first.StudentNo, TcNo = first.TcNo,
                StudentName = first.StudentName,
                Days = [new ProgramMonthlyCloseDay
                {
                    Date = new DateOnly(2026, 2, 15), WorkCode = "G"
                }]
            }]
        };
        var lockedMatrix = ProgramAccountingMatrix.Build(new AccountingPreview
        {
            Year = 2026, Month = 2, Rows = [empty], SelectedLocked = locked
        }, today);
        Check(lockedMatrix.VersionId == locked.Id && lockedMatrix.Rows.Single()
                .Cells[14].Code == "g",
            "Seçili kilitli sürüm canlı önizleme yerine kendi anlık görüntüsünü verir");

        var conflicting = new ProgramMonthlyCloseRow
        {
            StudentNo = first.StudentNo, TcNo = first.TcNo,
            StudentName = first.StudentName,
            Days = [new() { Date = new DateOnly(2026, 2, 1), WorkCode = "G" }]
        };
        try
        {
            ProgramAccountingMatrix.Build(new AccountingPreview
            {
                Year = 2026, Month = 2, Rows = [first, conflicting]
            }, today);
            throw new Exception("FAIL: Çelişen öğrenci günü sessizce seçildi.");
        }
        catch (InvalidDataException)
        {
            Check(true, "Aynı öğrencinin çelişen günlük kodları sessizce birleştirilmez");
        }
        try
        {
            ProgramAccountingMatrix.Build(new AccountingPreview
            {
                Year = 2026, Month = 2, Rows = [first, new ProgramMonthlyCloseRow
                {
                    StudentNo = first.StudentNo, TcNo = "10000000999",
                    StudentName = first.StudentName
                }]
            }, today);
            throw new Exception("FAIL: Aynı öğrenci numarası farklı kimliklere bölündü.");
        }
        catch (InvalidDataException)
        {
            Check(true, "Öğrenci numarası farklı kimliklerle eşleşirse matris durur");
        }
        Check(ProgramAccountingMatrix.Build(new AccountingPreview
        {
            Year = 2028, Month = 2, Rows = [empty]
        }, today).DayCount == 29,
            "Artık yılın 29. günü matrise eklenir");
        Console.WriteLine($"Accounting matrix: {checks} checks passed.");
    }
}
