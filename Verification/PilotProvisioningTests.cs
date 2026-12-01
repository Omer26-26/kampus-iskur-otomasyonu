using IskurOtomasyonu.Data;
using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

static class PilotProvisioningTests
{
    public static void Run()
    {
        var checks = 0;
        void Check(bool ok, string name)
        {
            if (!ok) throw new Exception(name);
            Console.WriteLine("PASS " + name);
            checks++;
        }

        static ApplicationDbContext Accounts(string database) => new(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlServer($"Server=.\\SQLEXPRESS;Database={database};Trusted_Connection=True;TrustServerCertificate=True")
                .Options);
        static IConfiguration Settings(bool enabled, string database, string server = @".\SQLEXPRESS",
            bool sharedStaging = false) =>
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PilotEnvironment:Enabled"] = enabled.ToString(),
                ["PilotEnvironment:ExpectedDatabase"] = database,
                ["PilotEnvironment:ExpectedServer"] = server,
                ["PlacementCohort:SharedDatabaseStagingEnabled"] = sharedStaging.ToString(),
                ["PlacementCohort:ExpectedDatabase"] = database,
                ["PlacementCohort:ExpectedServer"] = server
            }).Build();

        using (var production = Accounts("softetro_iskur"))
        {
            Check(!PilotEnvironmentGuard.IsAllowed(Settings(true, "softetro_iskur"), production),
                "Canlı veritabanı pilot moduna alınamaz");
            var shared = Settings(false, "softetro_iskur", sharedStaging: true);
            Check(PilotEnvironmentGuard.IsAllowed(shared, production),
                "Canlı veritabanında açıkça etkinleştirilmiş hazırlık izni vardır");
            Check(!PilotEnvironmentGuard.IsProvisioningAllowed(shared, production),
                "Canlı hazırlık modunda pilot hesabı açılamaz");
            Check(!PilotEnvironmentGuard.IsAllowed(Settings(true, "softetro_iskur", sharedStaging: true), production),
                "İki hedef modu birlikte açılamaz");
            Check(!PilotEnvironmentGuard.IsAllowed(Settings(false, "softetro_iskur", "other-server", true), production),
                "Canlı hazırlıkta yanlış SQL sunucusu reddedilir");
        }
        Check(!PilotEnvironmentGuard.IsPilotDatabaseName("softetro_iskur") &&
              !PilotEnvironmentGuard.IsPilotDatabaseName("softetro_iskur_IskurPilot_20261201") &&
              !PilotEnvironmentGuard.IsPilotDatabaseName("softetro_IskurPilot_") &&
              !PilotEnvironmentGuard.IsPilotDatabaseName("other_IskurPilot_20261201"),
            "Pilot dışı ve eksik veritabanı adları reddedilir");
        using (var pilot = Accounts("IskurPilot_20261201"))
        {
            Check(!PilotEnvironmentGuard.IsAllowed(Settings(false, "IskurPilot_20261201"), pilot),
                "Kapalı pilot ayarı hesap açamaz");
            Check(!PilotEnvironmentGuard.IsAllowed(Settings(true, "IskurPilot_20261201", "other-server"), pilot),
                "Farklı SQL sunucusu hesap açamaz");
            Check(PilotEnvironmentGuard.IsAllowed(Settings(true, "IskurPilot_20261201"), pilot),
                "Ayrı test veritabanı ve açık ayar kabul edilir");
            var registration = new IskurController(null!, null!, null!,
                Settings(true, "IskurPilot_20261201"));
            Check(registration.Register(new IskurPageViewModel()).GetAwaiter().GetResult()
                    is StatusCodeResult { StatusCode: 403 },
                "Pilot sitede açık öğrenci kaydı engellenir");
            var misconfiguredRegistration = new IskurController(null!, null!, null!,
                Settings(true, "softetro_iskur"));
            Check(misconfiguredRegistration.Register(new IskurPageViewModel()).GetAwaiter().GetResult()
                    is StatusCodeResult { StatusCode: 403 },
                "Yanlış SQL hedefi verilse bile açık öğrenci kaydı engellenir");
        }
        using (var hostedPilot = Accounts("softetro_IskurPilot_20261201"))
        {
            Check(PilotEnvironmentGuard.IsAllowed(
                    Settings(true, "SOFTETRO_ISKURPILOT_20261201"), hostedPilot),
                "Barındırma önekli ayrı pilot veritabanı kabul edilir");
            Check(!PilotEnvironmentGuard.IsAllowed(
                    Settings(true, "softetro_IskurPilot_20261202"), hostedPilot),
                "Barındırma önekli yanlış veritabanı hedefi reddedilir");
        }

        var row = new PlacementCohortRow
        {
            SourceNumber = 1, FullName = "Pilot Öğrenci", Department = "Örnek bölüm",
            PilotLoginId = "269901001", PilotPasswordHash = StudentPassword.Hash("123456"),
            IsPilot = true, Selected = true,
            PilotFacultyConfirmed = true, PilotFacultyEvidence = "Yetkili tarafından kontrol edildi"
        };
        Check(PilotCohortProvisioningService.IsReadyForProvision(row), "Doğrulanmış seçili pilot hazırlanabilir");
        row.Selected = false;
        Check(!PilotCohortProvisioningService.IsReadyForProvision(row), "Seçilmeyen pilot hesabı açılamaz");
        row.Selected = true; row.PilotFacultyConfirmed = false;
        Check(!PilotCohortProvisioningService.IsReadyForProvision(row), "Fakültesi doğrulanmayan pilot açılamaz");
        row.PilotFacultyConfirmed = true; row.PilotFacultyEvidence = "";
        Check(!PilotCohortProvisioningService.IsReadyForProvision(row), "Fakülte dayanağı olmayan pilot açılamaz");

        // A valid SUPER session must still be stopped before every placement action on the live target.
        using var accessAccounts = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite("Data Source=:memory:").Options);
        accessAccounts.Database.OpenConnection();
        accessAccounts.Database.EnsureCreated();
        var staff = new SqlStaffEntity { Id = Guid.NewGuid(), Username = "pilot-guard@example.invalid",
            FullName = "Guard test", Role = ProgramRoles.TechnicalAdmin, IsActive = true };
        accessAccounts.Staff.Add(staff);
        accessAccounts.SaveChanges();
        var session = new MemorySession();
        session.SetString(LoginController.AdminSessionKey, "true");
        session.SetString("StaffId", staff.Id.ToString());
        var access = new ProgramAccess(accessAccounts);
        using var productionAccounts = Accounts("softetro_iskur");
        using var programDb = new ProgramDbContext(
            new DbContextOptionsBuilder<ProgramDbContext>().UseSqlite("Data Source=:memory:").Options);
        var configuration = Settings(true, "softetro_iskur");
        var controller = new PlacementCohortController(programDb, productionAccounts, access,
            TimeProvider.System, configuration,
            new PilotCohortProvisioningService(productionAccounts, configuration, TimeProvider.System));
        var http = new DefaultHttpContext { Session = session };
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        foreach (var action in new[] { "Index", "Detail", "Upload", "Select", "ConfirmFaculty", "Prepare", "Provision" })
        {
            http.Request.Method = action is "Index" or "Detail" ? "GET" : "POST";
            var descriptor = new ActionDescriptor();
            descriptor.RouteValues["action"] = action;
            var actionContext = new ActionContext(http, new RouteData(), descriptor);
            var filterContext = new ActionExecutingContext(actionContext, [],
                new Dictionary<string, object?>(), controller);
            var reachedAction = false;
            controller.OnActionExecutionAsync(filterContext, () =>
            {
                reachedAction = true;
                return Task.FromResult(new ActionExecutedContext(actionContext, [], controller));
            }).GetAwaiter().GetResult();
            Check(!reachedAction && filterContext.Result is StatusCodeResult { StatusCode: 403 },
                $"Canlı hedefte {action} pilot işlemi 403 ile engellenir");
        }
        var sharedConfiguration = Settings(false, "softetro_iskur", sharedStaging: true);
        var sharedController = new PlacementCohortController(programDb, productionAccounts, access,
            TimeProvider.System, sharedConfiguration,
            new PilotCohortProvisioningService(productionAccounts, sharedConfiguration, TimeProvider.System))
        { ControllerContext = new ControllerContext { HttpContext = http } };
        Check(sharedController.Provision(Guid.NewGuid()).GetAwaiter().GetResult() is
            StatusCodeResult { StatusCode: 403 },
            "Canlı hazırlık ekranı hesap açma isteğini reddeder");
        Console.WriteLine($"Pilot provisioning: {checks} checks passed.");
    }
}
