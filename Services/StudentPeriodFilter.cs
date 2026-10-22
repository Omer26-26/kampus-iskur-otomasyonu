using IskurOtomasyonu.Data;

namespace IskurOtomasyonu.Services;

public static class StudentPeriodFilter
{
    public static IQueryable<StudentProfile> WithPlannedDays(
        IQueryable<StudentProfile> students, int year, int month) =>
        students.Where(student => student.Participations.Any(participation =>
            participation.MonthlyPlans.Any(plan =>
                plan.Year == year && plan.Month == month && plan.Days.Any())));

    public static ProgramParticipation? SelectParticipation(
        StudentProfile student, int year, int month, bool hasPeriodFilter)
    {
        var participations = student.Participations.OrderByDescending(x => x.StartDate);
        return hasPeriodFilter
            ? participations.FirstOrDefault(x => x.MonthlyPlans.Any(plan =>
                plan.Year == year && plan.Month == month && plan.Days.Any()))
            : participations.FirstOrDefault();
    }
}
