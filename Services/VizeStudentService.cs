using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Security;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Services;

public sealed class VizeStudentService(IskurDbContext db)
{
    public async Task<AppUser?> FindDemoUserAsync(string email) =>
        await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Email == email && x.IsActive);

    public async Task<StudentProfileViewModel?> GetOwnProfileAsync(string email)
    {
        var profile = await db.StudentProfiles.AsNoTracking()
            .Include(x => x.User).Include(x => x.Department)
            .Include(x => x.Participations).ThenInclude(x => x.WorkUnit)
            .Include(x => x.Participations).ThenInclude(x => x.AdvisorAssignments).ThenInclude(x => x.AdvisorUser)
            .FirstOrDefaultAsync(x => x.User.Email == email);
        if (profile is null) return null;
        var term = profile.Participations.OrderByDescending(x => x.StartDate).FirstOrDefault();
        return new StudentProfileViewModel
        {
            FullName = profile.User.DisplayName, StudentNumber = profile.StudentNumber,
            Email = profile.User.Email, PhoneNumber = profile.PhoneNumber,
            Department = profile.Department.Name, WorkUnit = term?.WorkUnit?.Name ?? "Atanmadı",
            Advisor = term?.AdvisorAssignments.FirstOrDefault(x => x.EndDate is null)?.AdvisorUser.DisplayName ?? "Atanmadı",
            Term = term?.TermCode ?? "—", StartDate = term?.StartDate ?? default,
            Status = term?.Status ?? "—"
        };
    }

    public async Task<bool> UpdateOwnPhoneAsync(string email, string? phone)
    {
        var profile = await db.StudentProfiles.Include(x => x.User)
            .FirstOrDefaultAsync(x => x.User.Email == email);
        if (profile is null) return false;
        profile.PhoneNumber = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        db.AuditEvents.Add(Audit(profile.UserId, "StudentPhoneUpdated", "StudentProfile", profile.Id));
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<VizeStudentListViewModel> ListAsync(string actorEmail, string role,
        Guid? departmentId, Guid? advisorId, int? year, int? month, string? search,
        Guid? workUnitId = null, string? planStatus = null)
    {
        var actor = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Email == actorEmail && x.IsActive);
        if (actor is null) return new VizeStudentListViewModel();
        var selectedYear = year is >= 2000 and <= 2100 ? year.Value : DateTime.Today.Year;
        var selectedMonth = month is >= 1 and <= 12 ? month.Value : DateTime.Today.Month;
        var selectedStatus = planStatus is MonthlyPlanStatus.Draft or MonthlyPlanStatus.Submitted
            or MonthlyPlanStatus.Approved or MonthlyPlanStatus.NeedsRevision ? planStatus : null;
        var hasPeriodFilter = year.HasValue || month.HasValue || selectedStatus is not null;
        var scope = ScopedProfiles(actor, role);
        var query = scope;
        if (departmentId.HasValue) query = query.Where(x => x.DepartmentId == departmentId.Value);
        if (advisorId.HasValue) query = query.Where(x => x.Participations.Any(p =>
            p.AdvisorAssignments.Any(a => a.AdvisorUserId == advisorId.Value && a.EndDate == null)));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.StudentNumber.Contains(term) || x.User.DisplayName.Contains(term));
        }
        // İlk açılışta tüm öğrencileri göster; ay/yıl seçilerek filtre uygulandığında
        // yalnızca o dönemde planlı çalışma günü bulunan kayıtları listele.
        if (hasPeriodFilter || workUnitId.HasValue)
            query = query.Where(x => x.Participations.Any(p =>
                (!workUnitId.HasValue || p.WorkUnitId == workUnitId.Value) &&
                (!hasPeriodFilter || p.MonthlyPlans.Any(plan =>
                    plan.Year == selectedYear && plan.Month == selectedMonth && plan.Days.Any() &&
                    (selectedStatus == null || plan.Status == selectedStatus)))));

        var profiles = await query.Include(x => x.User).Include(x => x.Department)
            .Include(x => x.Participations).ThenInclude(x => x.WorkUnit)
            .Include(x => x.Participations).ThenInclude(x => x.AdvisorAssignments).ThenInclude(x => x.AdvisorUser)
            .Include(x => x.Participations).ThenInclude(x => x.MonthlyPlans).ThenInclude(x => x.Days)
            .AsNoTracking().AsSplitQuery().ToListAsync();
        var departments = await scope.Select(x => new { Id = x.DepartmentId, Name = x.Department.Name })
            .Distinct().OrderBy(x => x.Name).AsNoTracking().ToListAsync();
        var advisors = await scope.SelectMany(x => x.Participations)
            .SelectMany(p => p.AdvisorAssignments).Where(a => a.EndDate == null)
            .Select(a => new { Id = a.AdvisorUserId, Name = a.AdvisorUser.DisplayName })
            .Distinct().OrderBy(x => x.Name).AsNoTracking().ToListAsync();
        var workUnits = await scope.SelectMany(x => x.Participations).Where(p => p.WorkUnitId != null)
            .Select(p => new { Id = p.WorkUnitId!.Value, Name = p.WorkUnit!.Name })
            .Distinct().OrderBy(x => x.Name).AsNoTracking().ToListAsync();
        var rows = profiles.Select(p =>
        {
            var participation = p.Participations.OrderByDescending(x => x.StartDate).FirstOrDefault(part =>
                (!workUnitId.HasValue || part.WorkUnitId == workUnitId.Value) &&
                (!hasPeriodFilter || part.MonthlyPlans.Any(plan =>
                    plan.Year == selectedYear && plan.Month == selectedMonth && plan.Days.Any() &&
                    (selectedStatus is null || plan.Status == selectedStatus))));
            var plan = participation?.MonthlyPlans.FirstOrDefault(x => x.Year == selectedYear && x.Month == selectedMonth);
            return new VizeStudentRow(p.Id, p.StudentNumber, p.User.DisplayName, p.User.Email,
                p.Department.Name,
                participation?.AdvisorAssignments.FirstOrDefault(x => x.EndDate is null)?.AdvisorUser.DisplayName ?? "Atanmadı",
                participation?.WorkUnit?.Name ?? "Atanmadı", participation?.Status ?? "—", plan?.Days.Count ?? 0);
        }).OrderBy(x => x.Name).ToList();
        return new VizeStudentListViewModel
        {
            Students = rows,
            Departments = departments.Select(x => new FilterOption(x.Id, x.Name)).ToArray(),
            Advisors = advisors.Select(x => new FilterOption(x.Id, x.Name)).ToArray(),
            WorkUnits = workUnits.Select(x => new FilterOption(x.Id, x.Name)).ToArray(),
            DepartmentId = departmentId, AdvisorId = advisorId, Year = selectedYear,
            WorkUnitId = workUnitId, PlanStatus = selectedStatus,
            Month = selectedMonth, Search = search,
            CanEdit = CanManage(role)
        };
    }

    public async Task<StudentRecordViewModel?> FindAsync(Guid id, string actorEmail, string role)
    {
        var actor = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Email == actorEmail && x.IsActive);
        if (actor is null) return null;
        var p = await ScopedProfiles(actor, role).Include(x => x.User).Include(x => x.Department)
            .Include(x => x.Participations).ThenInclude(x => x.WorkUnit)
            .Include(x => x.Participations).ThenInclude(x => x.AdvisorAssignments).ThenInclude(x => x.AdvisorUser)
            .AsNoTracking().AsSplitQuery().FirstOrDefaultAsync(x => x.Id == id);
        if (p is null) return null;
        var term = p.Participations.OrderByDescending(x => x.StartDate).FirstOrDefault();
        var currentAssignment = term?.AdvisorAssignments.FirstOrDefault(x => x.EndDate is null);
        var canAssignAdvisor = role == RoleNames.DepartmentHead &&
            actor.DepartmentId == p.DepartmentId && term?.Status == "Active";
        var model = new StudentRecordViewModel
        {
            Id = p.Id, FullName = p.User.DisplayName, StudentNumber = p.StudentNumber,
            Email = p.User.Email, PhoneNumber = p.PhoneNumber,
            DepartmentId = p.DepartmentId, DepartmentName = p.Department.Name,
            WorkUnitId = term?.WorkUnitId ?? Guid.Empty,
            WorkUnitName = term?.WorkUnit?.Name ?? "Atanmadı",
            AdvisorName = currentAssignment?.AdvisorUser.DisplayName ?? "Atanmadı",
            AdvisorId = currentAssignment?.AdvisorUserId,
            CanAssignAdvisor = canAssignAdvisor,
            Status = term?.Status ?? "—", CanEdit = CanManage(role)
        };
        if (canAssignAdvisor)
            model.AdvisorOptions = await db.Users.AsNoTracking()
                .Where(x => x.Role == RoleNames.Advisor && x.IsActive && x.DepartmentId == p.DepartmentId)
                .OrderBy(x => x.DisplayName)
                .Select(x => new FilterOption(x.Id, x.DisplayName))
                .ToListAsync();
        await FillOptionsAsync(model);
        return model;
    }

    public async Task<string?> AssignAdvisorAsync(Guid studentId, Guid advisorUserId, string actorEmail)
    {
        var actor = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Email == actorEmail && x.IsActive);
        var student = await db.StudentProfiles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == studentId);
        var advisor = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == advisorUserId);
        if (actor is null || student is null || advisor is null)
            return "Öğrenci veya danışman kaydı bulunamadı.";

        var participation = await db.ProgramParticipations.AsNoTracking()
            .Where(x => x.StudentProfileId == studentId && x.Status == "Active")
            .OrderByDescending(x => x.StartDate).FirstOrDefaultAsync();
        var error = AdvisorAssignmentRules.Validate(actor, student, participation, advisor);
        if (error is not null) return error;

        // EndDate is exclusive: the old advisor stops and the new one starts on this date.
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var existing = await db.AdvisorAssignments
            .FirstOrDefaultAsync(x => x.ProgramParticipationId == participation!.Id && x.EndDate == null);
        if (existing?.AdvisorUserId == advisorUserId) return null;
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (existing is not null)
        {
            existing.EndDate = today;
            await db.SaveChangesAsync();
        }

        var assignment = new AdvisorAssignment
        {
            Id = Guid.NewGuid(), ProgramParticipationId = participation!.Id,
            AdvisorUserId = advisorUserId, AssignedByUserId = actor.Id, StartDate = today
        };
        db.AdvisorAssignments.Add(assignment);
        var audit = Audit(actor.Id, "AdvisorAssigned", "AdvisorAssignment", assignment.Id);
        audit.Reason = $"Student={studentId};PreviousAdvisor={existing?.AdvisorUserId};NewAdvisor={advisorUserId}";
        db.AuditEvents.Add(audit);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return null;
    }

    public async Task FillOptionsAsync(StudentRecordViewModel model)
    {
        model.Departments = await db.Departments.AsNoTracking().OrderBy(x => x.Name)
            .Select(x => new FilterOption(x.Id, x.Name)).ToListAsync();
        model.WorkUnits = await db.WorkUnits.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name)
            .Select(x => new FilterOption(x.Id, x.Name)).ToListAsync();
    }

    public async Task<(Guid? Id, string? Error)> SaveAsync(StudentRecordViewModel model, string actorEmail, string role)
    {
        if (!CanManage(role)) return (null, "Bu işlemi yapmaya yetkiniz yok.");
        var actor = await db.Users.FirstOrDefaultAsync(x => x.Email == actorEmail && x.IsActive);
        if (actor is null) return (null, "Oturum kullanıcısı bulunamadı.");
        if (role == RoleNames.DepartmentHead && actor.DepartmentId != model.DepartmentId)
            return (null, "Yalnızca kendi bölümünüzdeki kayıtları düzenleyebilirsiniz.");
        if (!await db.Departments.AnyAsync(x => x.Id == model.DepartmentId) ||
            !await db.WorkUnits.AnyAsync(x => x.Id == model.WorkUnitId && x.IsActive))
            return (null, "Geçerli bölüm ve çalışma birimi seçin.");

        var email = model.Email.Trim().ToLowerInvariant();
        var number = model.StudentNumber.Trim();
        if (!email.EndsWith("@ogr.selcuk.edu.tr", StringComparison.Ordinal))
            return (null, "Demo öğrenci e-postası @ogr.selcuk.edu.tr uzantılı olmalıdır.");
        var emailOwner = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Email == email);
        if (emailOwner is not null &&
            !await db.StudentProfiles.AnyAsync(x => x.Id == model.Id && x.UserId == emailOwner.Id))
            return (null, "Bu e-posta adresi başka bir kayıtta kullanılıyor.");
        if (await db.StudentProfiles.AnyAsync(x => x.StudentNumber == number && x.Id != model.Id))
            return (null, "Bu öğrenci numarası başka bir kayıtta kullanılıyor.");

        StudentProfile profile;
        if (model.Id == Guid.Empty)
        {
            var user = new AppUser
            {
                Id = Guid.NewGuid(), Email = email, DisplayName = model.FullName.Trim(),
                Role = RoleNames.Student, DepartmentId = model.DepartmentId,
                IsActive = true, CreatedAt = DateTimeOffset.UtcNow
            };
            profile = new StudentProfile
            {
                Id = Guid.NewGuid(), UserId = user.Id, User = user,
                StudentNumber = number, DepartmentId = model.DepartmentId,
                PhoneNumber = string.IsNullOrWhiteSpace(model.PhoneNumber) ? null : model.PhoneNumber.Trim()
            };
            var participation = new ProgramParticipation
            {
                Id = Guid.NewGuid(), StudentProfileId = profile.Id, StudentProfile = profile,
                TermCode = $"{DateTime.Today.Year}-{DateTime.Today.Year + 1}-Guz",
                StartDate = DateOnly.FromDateTime(DateTime.Today), Status = "Active", WorkUnitId = model.WorkUnitId
            };
            db.Users.Add(user);
            db.StudentProfiles.Add(profile);
            db.ProgramParticipations.Add(participation);
        }
        else
        {
            var existing = await ScopedProfiles(actor, role).Include(x => x.User)
                .Include(x => x.Participations).FirstOrDefaultAsync(x => x.Id == model.Id);
            if (existing is null) return (null, "Öğrenci bulunamadı veya erişim izniniz yok.");
            profile = existing;
            profile.User.DisplayName = model.FullName.Trim();
            profile.User.Email = email;
            profile.User.DepartmentId = model.DepartmentId;
            profile.StudentNumber = number;
            profile.DepartmentId = model.DepartmentId;
            profile.PhoneNumber = string.IsNullOrWhiteSpace(model.PhoneNumber) ? null : model.PhoneNumber.Trim();
            var participation = profile.Participations.OrderByDescending(x => x.StartDate).FirstOrDefault();
            if (participation is not null) participation.WorkUnitId = model.WorkUnitId;
        }

        db.AuditEvents.Add(Audit(actor.Id, model.Id == Guid.Empty ? "StudentCreated" : "StudentUpdated", "StudentProfile", profile.Id));
        await db.SaveChangesAsync();
        return (profile.Id, null);
    }

    private IQueryable<StudentProfile> ScopedProfiles(AppUser actor, string role)
    {
        var query = db.StudentProfiles.AsQueryable();
        if (role == RoleNames.Advisor)
            return query.Where(x => x.Participations.Any(p => p.AdvisorAssignments.Any(a => a.AdvisorUserId == actor.Id && a.EndDate == null)));
        if (role == RoleNames.DepartmentHead)
            return query.Where(x => x.DepartmentId == actor.DepartmentId);
        return CanManage(role) || role == RoleNames.FacultyAdministration ? query : query.Where(_ => false);
    }

    public static bool CanManage(string role) => role is RoleNames.Coordinator or RoleNames.DepartmentHead
        or RoleNames.FacultySecretary or RoleNames.DeanOffice or RoleNames.FacultyAdministration;

    private static AuditEvent Audit(Guid actorId, string action, string type, Guid entityId) => new()
    {
        Id = Guid.NewGuid(), ActorUserId = actorId, Action = action,
        EntityType = type, EntityId = entityId.ToString(), OccurredAt = DateTimeOffset.UtcNow
    };
}
