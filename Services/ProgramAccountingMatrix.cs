using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

// The screen and its XLSX use the same projection of the monthly accounting codes.
public static class ProgramAccountingMatrix
{
    public static AccountingMatrixPage Build(AccountingPreview preview, DateOnly today)
    {
        if (preview.Year is < 2000 or > 2100 || preview.Month is < 1 or > 12)
            throw new InvalidDataException("Geçerli bir ay seçiniz.");
        var locked = preview.SelectedLocked;
        var source = locked?.Rows ?? preview.Rows;
        var students = new List<AccountingMatrixStudentRow>();
        foreach (var group in source
                     .Where(row => !SyntheticAccountCatalog.IsSyntheticStudentNo(row.StudentNo))
                     .GroupBy(row => row.StudentNo.Trim()))
        {
            if (group.Select(row => row.TcNo.Trim())
                    .Where(tcNo => tcNo.Length > 0)
                    .Distinct(StringComparer.Ordinal).Take(2).Count() > 1)
                throw new InvalidDataException(
                    $"{group.Key} öğrenci numarası farklı kimlik kayıtlarıyla eşleşiyor.");
            var name = group.Select(row => row.StudentName)
                .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim()
                ?? group.Key;
            var cells = new List<AccountingMatrixCell>();
            for (var day = 1; day <= DateTime.DaysInMonth(preview.Year, preview.Month); day++)
            {
                var date = new DateOnly(preview.Year, preview.Month, day);
                if (locked is null && date > today)
                {
                    cells.Add(new AccountingMatrixCell(day, ""));
                    continue;
                }
                var codes = group.SelectMany(row => row.Days
                        .Where(value => value.Date == date)
                        .Select(value => Normalize(value.WorkCode)))
                    .Where(code => code != "")
                    .Distinct(StringComparer.Ordinal)
                    .ToArray();
                if (codes.Length > 1)
                    throw new InvalidDataException(
                        $"{name} için {date:dd.MM.yyyy} tarihinde çelişen günlük kodlar var.");
                cells.Add(new AccountingMatrixCell(day,
                    codes.FirstOrDefault() ?? ""));
            }
            students.Add(new AccountingMatrixStudentRow
            {
                StudentName = name,
                StudentNo = group.Key,
                Cells = cells
            });
        }
        return new AccountingMatrixPage
        {
            Year = preview.Year,
            Month = preview.Month,
            VersionId = locked?.Id,
            Rows = students.OrderBy(row => row.StudentName)
                .ThenBy(row => row.StudentNo).ToArray(),
            Issues = preview.Issues,
            CanLock = preview.CanLock
        };
    }

    private static string Normalize(string? code) => code switch
    {
        null or "" => "",
        "1" => "1",
        "G" => "g",
        "İ" => "i",
        _ => throw new InvalidDataException("Puantajda tanınmayan günlük kod var.")
    };
}
