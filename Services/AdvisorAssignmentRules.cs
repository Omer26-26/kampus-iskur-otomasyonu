using IskurOtomasyonu.Data;
using IskurOtomasyonu.Security;

namespace IskurOtomasyonu.Services;

public static class AdvisorAssignmentRules
{
    public static string? Validate(AppUser actor, StudentProfile student,
        ProgramParticipation? participation, AppUser advisor)
    {
        if (!actor.IsActive || actor.Role != RoleNames.DepartmentHead ||
            actor.DepartmentId is null || actor.DepartmentId != student.DepartmentId)
            return "Yalnızca kendi bölümünüzdeki öğrencilere danışman atayabilirsiniz.";
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (participation is null || participation.Status != "Active" ||
            participation.StartDate > today ||
            (participation.EndDate.HasValue && participation.EndDate.Value < today))
            return "Öğrencinin aktif program dönemi bulunamadı.";
        if (!advisor.IsActive || advisor.Role != RoleNames.Advisor ||
            advisor.DepartmentId != student.DepartmentId)
            return "Yalnızca kendi bölümünüzdeki aktif danışmanları seçebilirsiniz.";
        return null;
    }
}
