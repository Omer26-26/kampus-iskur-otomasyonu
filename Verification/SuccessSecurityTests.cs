using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

static class SuccessSecurityTests
{
    public static async Task Run(Action<bool, string> check)
    {
        // Separate, process-local databases; no configured or production connection is used.
        await using var memberConnection = new SqliteConnection("Data Source=:memory:");
        await using var applicationConnection = new SqliteConnection("Data Source=:memory:");
        await memberConnection.OpenAsync();
        await applicationConnection.OpenAsync();
        var memberOptions = new DbContextOptionsBuilder<LegacyDbContext>().UseSqlite(memberConnection).Options;
        await using var members = new LegacyDbContext(memberOptions);
        await using var applications = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(applicationConnection).Options);
        await members.Database.EnsureCreatedAsync();
        await applications.Database.EnsureCreatedAsync();
        var owner = new MemberViewModel { Id = Guid.NewGuid(), TcNo = "10000000146", StudentNo = "233301001", Faculty = "Sentetik Fakülte", IsActive = true };
        var stranger = new MemberViewModel { Id = Guid.NewGuid(), TcNo = "10000000214", StudentNo = "233301002", Faculty = owner.Faculty, IsActive = true };
        members.Members.AddRange(owner, stranger);
        await members.SaveChangesAsync();
        var store = new SqlApplicationStore(applications, new StoreEnvironment(Path.GetFullPath("outputs/test-run-20261031")));
        var registration = new RegistrationService(new MemberService(new RelationalTests.Factory(memberOptions)), store);
        var application = new ApplicationEntity
        {
            Id = Guid.NewGuid(), TcNo = owner.TcNo, StudentNo = owner.StudentNo, Faculty = owner.Faculty,
            FirstName = "Sentetik", LastName = "Başvuru Sahibi", Department = "Test", Phone = "05000000000",
            Email = "security@example.invalid", Iban = "TR000000000000000000000000", ApplicationType = "YURTTA_KALAN",
            TrackingCode = "SECURITY-REGRESSION-OWNER", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
        };
        await store.SaveApplicationAsync(application, []);

        BasvuruController Controller(MemberViewModel? member)
        {
            var session = new MemorySession();
            if (member != null)
            {
                session.SetString(IskurController.StudentIdKey, member.Id.ToString());
                session.SetString(IskurController.StudentTcNoKey, member.TcNo);
                session.SetString(IskurController.StudentNoKey, member.StudentNo);
            }
            return new BasvuruController(store, new TaahhutnameService(), registration)
            { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = session } } };
        }
        async Task Denied(MemberViewModel? member, string code, string name)
        {
            var controller = Controller(member);
            var result = await controller.Success(code);
            check(result is RedirectToActionResult { ActionName: "Index" }
                && !controller.ViewData.ContainsKey("StudentName") && !controller.ViewData.ContainsKey("TrackingCode")
                && !controller.ViewData.ContainsKey("ApplicationType"), name);
        }

        await Denied(null, application.TrackingCode, "TC-0086 anonim takip kodu kişisel veri açamaz");
        await Denied(stranger, application.TrackingCode, "TC-0086 başka öğrenci aynı fakültede olsa da başvuru açamaz");
        var authorized = Controller(owner);
        check(await authorized.Success(application.TrackingCode) is ViewResult
            && (string?)authorized.ViewData["StudentName"] == "Sentetik Başvuru Sahibi"
            && (string?)authorized.ViewData["TrackingCode"] == application.TrackingCode
            && (string?)authorized.ViewData["ApplicationType"] == application.ApplicationType,
            "TC-0086 başvuru sahibi kendi başarı ekranını açabilir");
        await Denied(owner, "UNKNOWN-CODE", "TC-0086 bilinmeyen takip kodu veri açamaz");
        await Denied(owner, " ", "TC-0086 boş takip kodu veri açamaz");

        // Exercise each additional ownership predicate independently of the TC number.
        var row = await applications.Applications.SingleAsync();
        row.StudentNo = stranger.StudentNo;
        await applications.SaveChangesAsync();
        await Denied(owner, application.TrackingCode, "TC-0086 TC eşleşse bile farklı öğrenci numarası reddedilir");
        row.StudentNo = owner.StudentNo;
        row.Faculty = "Başka Sentetik Fakülte";
        await applications.SaveChangesAsync();
        await Denied(owner, application.TrackingCode, "TC-0086 TC ve öğrenci numarası eşleşse bile farklı fakülte reddedilir");
    }
}
