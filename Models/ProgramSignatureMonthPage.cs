using System.Globalization;

namespace IskurOtomasyonu.Models;

public sealed class ProgramSignatureMonthPage
{
    public int Year { get; init; }
    public int Month { get; init; }
    public string Role { get; init; } = "";
    public IReadOnlyList<ProgramWorkUnit> Units { get; init; } = [];
    public ProgramWorkUnit? SelectedUnit { get; init; }
    public IReadOnlyList<ProgramSignatureMonthRow> Rows { get; init; } = [];
    public bool HasWholeMonthAuthority { get; init; }
    public string? ResponsibleName { get; init; }
}

public sealed record ProgramSignatureMonthRow(
    Guid ParticipationId,
    string StudentName,
    string StudentNo,
    string UnitName,
    DateOnly Date,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    decimal Hours,
    string Status);

public sealed record ProgramSignatureMatrixStudent(string StudentNo, string Name);

public sealed class ProgramSignatureMatrix
{
    public const int StudentsPerPrintGroup = 5;
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private readonly Dictionary<(DateOnly Date, string StudentNo), ProgramSignatureMonthRow> cells;

    private ProgramSignatureMatrix(IReadOnlyList<ProgramSignatureMatrixStudent> students,
        IReadOnlyList<DateOnly> dates,
        Dictionary<(DateOnly Date, string StudentNo), ProgramSignatureMonthRow> cells)
    {
        Students = students;
        Dates = dates;
        this.cells = cells;
    }

    public IReadOnlyList<ProgramSignatureMatrixStudent> Students { get; }
    public IReadOnlyList<DateOnly> Dates { get; }

    public ProgramSignatureMonthRow? Find(DateOnly date, string studentNo) =>
        cells.GetValueOrDefault((date, studentNo));

    public static ProgramSignatureMatrix Create(ProgramSignatureMonthPage sheet)
    {
        var rows = sheet.Rows.Where(row => row.Date.Year == sheet.Year && row.Date.Month == sheet.Month).ToArray();
        if (rows.Length == 0) return new([], [], []);

        var students = rows.GroupBy(row => row.StudentNo, StringComparer.Ordinal)
            .Select(group => new ProgramSignatureMatrixStudent(group.Key, group.First().StudentName))
            .OrderBy(student => student.Name, StringComparer.Create(Turkish, ignoreCase: true))
            .ThenBy(student => student.StudentNo, StringComparer.Ordinal)
            .ToArray();
        var plannedDates = rows.Select(row => row.Date).ToHashSet();
        var first = new DateOnly(sheet.Year, sheet.Month, 1);
        var dates = Enumerable.Range(0, DateTime.DaysInMonth(sheet.Year, sheet.Month))
            .Select(first.AddDays)
            .Where(date => date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) ||
                plannedDates.Contains(date))
            .ToArray();
        var cells = rows.GroupBy(row => (row.Date, row.StudentNo))
            .ToDictionary(group => group.Key, group => group.First());
        return new(students, dates, cells);
    }

    public static string DateLabel(DateOnly date) => date.ToString("dd.MM.yy dddd", Turkish);

    public static string CellCaption(ProgramSignatureMonthRow row)
    {
        var hours = row.StartTime is { } start && row.EndTime is { } end
            ? $"{start:HH:mm}–{end:HH:mm}"
            : $"{row.Hours.ToString("0.##", Turkish)} saat";
        return $"{hours}, {row.Status}";
    }
}
