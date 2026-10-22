using IskurOtomasyonu.Security;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyonu.Data;

// Yalnızca yerel vize demosu için kurgusal kayıtlar. Gerçek kişisel veri içermez.
public static class DemoDataSeeder
{
    public static async Task SeedAsync(IskurDbContext db)
    {
        var policyDefaults = new Dictionary<string, string>
        {
            ["FullDayMinutes"] = "450", ["HalfDayMinutes"] = "225",
            ["MaxDaysPerWeek"] = "3", ["MinMinutesPerActiveWeek"] = "450",
            ["StartHour"] = "8", ["EndHour"] = "20", ["FutureMonths"] = "1",
            ["WeekendsAllowed"] = "false", ["BlockedDates"] = ""
        };
        policyDefaults["Leave.OpeningDays"] = "10";
        policyDefaults["Leave.LowBalanceWarningDays"] = "2";
        var policyStart = new DateOnly(2026, 1, 1);
        foreach (var (key, value) in policyDefaults)
        {
            var fullKey = key.StartsWith("Leave.", StringComparison.Ordinal) ? key : "WorkPlan." + key;
            if (!await db.ProgramSettings.AnyAsync(x => x.Key == fullKey && x.EffectiveFrom == policyStart))
                db.ProgramSettings.Add(new ProgramSetting { Id = Guid.NewGuid(), Key = fullKey, Value = value, EffectiveFrom = policyStart });
        }
        await db.SaveChangesAsync();
        if (await db.Users.AnyAsync()) return;

        var computer = new Department { Id = Guid.NewGuid(), Code = "BIL", Name = "Bilgisayar Mühendisliği" };
        var electrical = new Department { Id = Guid.NewGuid(), Code = "ELK", Name = "Elektrik-Elektronik Mühendisliği" };
        var industrial = new Department { Id = Guid.NewGuid(), Code = "END", Name = "Endüstri Mühendisliği" };
        var it = new WorkUnit { Id = Guid.NewGuid(), Name = "Bilgi İşlem Daire Başkanlığı" };
        var technical = new WorkUnit { Id = Guid.NewGuid(), Name = "Teknik Hizmetler" };
        var registry = new WorkUnit { Id = Guid.NewGuid(), Name = "Öğrenci İşleri" };
        db.Departments.AddRange(computer, electrical, industrial);
        db.WorkUnits.AddRange(it, technical, registry);

        static AppUser User(string email, string name, string role, Department? department = null) => new()
        {
            Id = Guid.NewGuid(), Email = email, DisplayName = name, Role = role,
            DepartmentId = department?.Id, CreatedAt = DateTimeOffset.UtcNow, IsActive = true
        };

        var coordinator = User("yonetici@selcuk.edu.tr", "Murat Akın", RoleNames.Coordinator);
        var advisor = User("danisman@selcuk.edu.tr", "Ahmet Çelik", RoleNames.Advisor, computer);
        var head = User("bolumbaskani@selcuk.edu.tr", "Ayşe Arslan", RoleNames.DepartmentHead, computer);
        var secretary = User("sekreterlik@selcuk.edu.tr", "Fakülte Sekreterliği", RoleNames.FacultySecretary);
        var dean = User("dekanlik@selcuk.edu.tr", "Dekanlık", RoleNames.DeanOffice);
        db.Users.AddRange(coordinator, advisor, head, secretary, dean);

        var samples = new (string Email, string Name, string Number, Department Department, WorkUnit Unit, string Phone)[]
        {
            ("elif.yilmaz@ogr.selcuk.edu.tr", "Elif Yılmaz", "202310101", computer, it, "05000000028"),
            ("mehmet.kaya@ogr.selcuk.edu.tr", "Mehmet Kaya", "202210248", electrical, technical, "05000000031"),
            ("zeynep.aydin@ogr.selcuk.edu.tr", "Zeynep Aydın", "202410087", industrial, registry, "05000000042")
        };

        foreach (var sample in samples)
        {
            var user = User(sample.Email, sample.Name, RoleNames.Student, sample.Department);
            var profile = new StudentProfile
            {
                Id = Guid.NewGuid(), UserId = user.Id, User = user,
                DepartmentId = sample.Department.Id, Department = sample.Department,
                StudentNumber = sample.Number, PhoneNumber = sample.Phone
            };
            var participation = new ProgramParticipation
            {
                Id = Guid.NewGuid(), StudentProfileId = profile.Id, StudentProfile = profile,
                TermCode = "2026-2027-Guz", StartDate = new DateOnly(2026, 9, 14),
                Status = "Active", WorkUnitId = sample.Unit.Id, WorkUnit = sample.Unit
            };
            db.Users.Add(user);
            db.StudentProfiles.Add(profile);
            db.ProgramParticipations.Add(participation);
            if (sample.Department.Id == computer.Id)
            {
                db.AdvisorAssignments.Add(new AdvisorAssignment
                {
                    Id = Guid.NewGuid(), ProgramParticipationId = participation.Id,
                    AdvisorUserId = advisor.Id, AssignedByUserId = head.Id,
                    StartDate = new DateOnly(2026, 9, 14)
                });
            }

            if (sample.Number != "202310101") continue;
            var monday = DateOnly.FromDateTime(DateTime.Today);
            monday = monday.AddDays(-((int)monday.DayOfWeek + 6) % 7);
            var plan = new MonthlyWorkPlan
            {
                Id = Guid.NewGuid(), ProgramParticipationId = participation.Id,
                Year = monday.Year, Month = monday.Month,
                CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
            };
            db.MonthlyWorkPlans.Add(plan);
            foreach (var day in new[] { monday.AddDays(1), monday.AddDays(3) }.Where(d => d.Month == monday.Month))
            {
                db.PlannedWorkDays.Add(new PlannedWorkDay
                {
                    Id = Guid.NewGuid(), MonthlyWorkPlanId = plan.Id,
                    Date = day, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(16, 30)
                });
            }
        }

        await db.SaveChangesAsync();
    }
}
