using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services;

public static class TrainingRules
{
    public const string ProgramFaculty = "Teknoloji Fakültesi";
    public const int MaximumProgramDates = 140;

    public static bool IsEligible(Participation participation, DateOnly date)
        => participation.Student is { Active: true } student
           && string.Equals(student.Faculty, ProgramFaculty, StringComparison.Ordinal)
           && participation.Start <= date
           && (participation.End is null || participation.End >= date);

    // İzinli plan tarihi rezervasyon oluşturmaz; eğitim ve çalışma aynı tarihte bir kez sayılır.
    public static int CountDistinctProgramDates(
        IEnumerable<DateOnly> reservedWorkDates,
        IEnumerable<DateOnly> activeLeaveDates,
        IEnumerable<DateOnly> verifiedTrainingDates)
    {
        var leaveDates = activeLeaveDates.ToHashSet();
        var dates = reservedWorkDates.Where(d => !leaveDates.Contains(d)).ToHashSet();
        dates.UnionWith(verifiedTrainingDates);
        return dates.Count;
    }

    public static bool FitsProgramLimit(
        IEnumerable<DateOnly> reservedWorkDates,
        IEnumerable<DateOnly> activeLeaveDates,
        IEnumerable<DateOnly> verifiedTrainingDates,
        int maximumDates = MaximumProgramDates)
    {
        if (maximumDates < 0) throw new ArgumentOutOfRangeException(nameof(maximumDates));
        return CountDistinctProgramDates(reservedWorkDates, activeLeaveDates, verifiedTrainingDates) <= maximumDates;
    }

    public static int MonthlyVerifiedActivityDates(
        int year, int month,
        IEnumerable<DateOnly> verifiedWorkDates,
        IEnumerable<DateOnly> verifiedTrainingDates)
    {
        if (year is < 1 or > 9999) throw new ArgumentOutOfRangeException(nameof(year));
        if (month is < 1 or > 12) throw new ArgumentOutOfRangeException(nameof(month));
        var dates = verifiedWorkDates.Where(d => d.Year == year && d.Month == month).ToHashSet();
        dates.UnionWith(verifiedTrainingDates.Where(d => d.Year == year && d.Month == month));
        return dates.Count;
    }

    public static bool HasMonthlyVerifiedActivity(
        int year, int month,
        IEnumerable<DateOnly> verifiedWorkDates,
        IEnumerable<DateOnly> verifiedTrainingDates)
        => MonthlyVerifiedActivityDates(year, month, verifiedWorkDates, verifiedTrainingDates) > 0;

    public static TrainingDateConflict PreviewConflict(
        DateOnly trainingDate, IEnumerable<DateOnly> plannedWorkDates, IEnumerable<DateOnly> activeLeaveDates)
        => new(plannedWorkDates.Contains(trainingDate), activeLeaveDates.Contains(trainingDate));
}

public sealed record TrainingDateConflict(bool HasPlannedWork, bool HasLeave);
