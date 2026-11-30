using System.Net;
using System.Text;
using System.Text.Json;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

internal static class ProgramSummaryExportTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("FAIL: " + name);
            Console.WriteLine("PASS: " + name);
            checks++;
        }

        await using var programConnection = new SqliteConnection("Data Source=:memory:");
        await programConnection.OpenAsync();
        await using var accountConnection = new SqliteConnection("Data Source=:memory:");
        await accountConnection.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlite(programConnection).Options);
        await using var accounts = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(accountConnection).Options);
        await db.Database.EnsureCreatedAsync();
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync(
            "CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var students = new[]
        {
            new ProgramStudent { TcNo = "10000000901", StudentNo = "233301901",
                Name = "İcmal Öğrenci", Faculty = ProgramRoles.ProgramFaculty,
                Department = "Bilgisayar Mühendisliği", Email = "summary-1@example.invalid" },
            new ProgramStudent { TcNo = "10000000902", StudentNo = "233301902",
                Name = "İkinci Öğrenci", Faculty = ProgramRoles.ProgramFaculty,
                Department = "Bilgisayar Mühendisliği", Email = "summary-2@example.invalid" }
        };
        var participations = students.Select(student => new Participation
        { Student = student, Start = new DateOnly(2026, 10, 1) }).ToArray();
        db.Participations.AddRange(participations);
        SqlStaffEntity Staff(string name, string role) => new()
        {
            Id = Guid.NewGuid(), Username = name + "@selcuk.edu.tr", FullName = name,
            Role = role, Faculty = ProgramRoles.ProgramFaculty, IsActive = true
        };
        var secretary = Staff("summary-secretary", ProgramRoles.Secretary);
        var manager = Staff("summary-manager", ProgramRoles.UnitResponsible);
        accounts.Staff.AddRange(secretary, manager);
        var studentAccount = new SqlStudentEntity
        {
            Id = Guid.NewGuid(), StudentNo = students[0].StudentNo, TcNo = students[0].TcNo,
            StudentEmail = students[0].Email, Faculty = ProgramRoles.ProgramFaculty
        };
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink
        {
            AccountId = studentAccount.Id, ProgramStudentId = students[0].Id,
            MemberId = Guid.NewGuid()
        });
        await accounts.SaveChangesAsync();

        const string maliciousName = "  =HYPERLINK(\"https://evil.invalid\",\"Tıkla\")";
        ProgramMonthlyClose Snapshot(int version, string state, int minutes,
            string faculty = ProgramRoles.ProgramFaculty)
        {
            var close = new ProgramMonthlyClose
            {
                Year = 2026, Month = 11, Version = version, State = state,
                Faculty = faculty, Reason = "Sentetik kilitli kapanış",
                SourceSha256 = new string('A', 64), LockedBy = secretary.Id,
                LockedAt = new DateTimeOffset(2026, 11, 23, 9, 0, 0, TimeSpan.FromHours(3))
            };
            close.Rows.Add(new ProgramMonthlyCloseRow
            {
                ParticipationId = participations[0].Id,
                StudentNo = students[0].StudentNo, TcNo = students[0].TcNo,
                StudentName = maliciousName, AcademicDepartment = students[0].Department,
                ActualUnitNames = "Kütüphane", ResponsibleNames = "Birim amiri",
                VerifiedWorkDates = 1, VerifiedWorkMinutes = minutes,
                LeaveDates = 1, VerifiedTrainingDates = 1,
                Iban = "TR123456789012345678901234", IbanVerificationStatus = "Verified",
                Amount = 123.45m, PaymentReady = true, ControlState = "Hazır",
                Days =
                [
                    new ProgramMonthlyCloseDay { Date = new(2026, 11, 3), WorkCode = "1",
                        ActualMinutes = minutes },
                    new ProgramMonthlyCloseDay { Date = new(2026, 11, 4), WorkCode = "İ" },
                    new ProgramMonthlyCloseDay { Date = new(2026, 11, 5), TrainingVerified = true }
                ]
            });
            close.Rows.Add(new ProgramMonthlyCloseRow
            {
                ParticipationId = participations[1].Id,
                StudentNo = students[1].StudentNo, TcNo = students[1].TcNo,
                StudentName = students[1].Name, AcademicDepartment = students[1].Department,
                ActualUnitNames = "Laboratuvar", VerifiedWorkDates = 1,
                VerifiedWorkMinutes = 120, Iban = "TR987654321098765432109876",
                Days = [new ProgramMonthlyCloseDay
                    { Date = new(2026, 11, 10), WorkCode = "1", ActualMinutes = 120 }]
            });
            return close;
        }
        var v1 = Snapshot(1, "Locked", 180);
        var v2 = Snapshot(2, "Locked", 240);
        v2.PreviousVersionId = v1.Id;
        var draft = Snapshot(3, "Draft", 300);
        var foreign = Snapshot(4, "Locked", 360, "Fen Fakültesi");
        db.MonthlyCloses.AddRange(v1, v2, draft, foreign);
        await db.SaveChangesAsync();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllersWithViews(options =>
                options.Filters.Add<LegacyRoleFilter>())
            .AddApplicationPart(typeof(ProgramContractReadController).Assembly);
        builder.Services.AddSingleton(db);
        builder.Services.AddSingleton(accounts);
        builder.Services.AddSingleton<TimeProvider>(new FrozenClock(
            new DateTimeOffset(2026, 11, 23, 10, 0, 0, TimeSpan.FromHours(3))));
        builder.Services.AddScoped<ProgramAccess>();
        builder.Services.AddDistributedMemoryCache();
        builder.Services.AddSession();
        await using var app = builder.Build();
        app.UseRouting();
        app.UseSession();
        app.MapGet("/_test/login/{role}", (HttpContext context, string role) =>
        {
            if (role == "student")
                context.Session.SetString(IskurController.StudentIdKey,
                    studentAccount.Id.ToString());
            else
            {
                context.Session.SetString(LoginController.AdminSessionKey, "true");
                context.Session.SetString("StaffId", (role == "manager" ? manager.Id :
                    secretary.Id).ToString());
            }
            return Results.Ok();
        });
        app.MapControllers();
        await app.StartAsync();
        var baseUri = new Uri(app.Urls.Single());
        using var secretaryClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        using var managerClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        using var studentClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        using var anonymousClient = new HttpClient(new HttpClientHandler { UseCookies = true })
        { BaseAddress = baseUri };
        await secretaryClient.GetAsync("/_test/login/secretary");
        await managerClient.GetAsync("/_test/login/manager");
        await studentClient.GetAsync("/_test/login/student");
        const string path = "/api/v1/raporlar/icmal?yil=2026&ay=11";
        using var csvResponse = await secretaryClient.GetAsync(path + "&bicim=csv");
        var csv = Encoding.UTF8.GetString(await csvResponse.Content.ReadAsByteArrayAsync());
        Check(csvResponse.StatusCode == HttpStatusCode.OK &&
              csvResponse.Content.Headers.ContentType?.MediaType == "text/csv" &&
              csvResponse.Content.Headers.ContentDisposition?.FileName ==
                  "iskur-icmal-2026-11-v2.csv" &&
              csv.StartsWith("\uFEFF\"Dönem\"", StringComparison.Ordinal) &&
              csv.Contains(students[0].TcNo, StringComparison.Ordinal) &&
              csv.Contains(students[1].StudentNo, StringComparison.Ordinal) &&
              csv.Contains("\"240\"", StringComparison.Ordinal) &&
              !csv.Contains("\"180\"", StringComparison.Ordinal) &&
              csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length == 3,
            "Sekreter son kilitli sürümün tam iki satırlı CSV icmalini indirir");
        Check(csv.Contains("\"'  =HYPERLINK", StringComparison.Ordinal) &&
              csv.Contains("\"TR123456789012345678901234\"", StringComparison.Ordinal),
            "CSV formül benzeri hücreyi etkisizleştirir ve yetkili dosyada IBAN bulunur");

        using var xlsxResponse = await secretaryClient.GetAsync(path + "&bicim=xlsx");
        var xlsx = await xlsxResponse.Content.ReadAsByteArrayAsync();
        Check(xlsxResponse.StatusCode == HttpStatusCode.OK &&
              xlsxResponse.Content.Headers.ContentType?.MediaType ==
                  "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" &&
              xlsxResponse.Content.Headers.ContentDisposition?.FileName ==
                  "iskur-icmal-2026-11-v2.xlsx" && xlsx.Length > 4 &&
              xlsx[0] == (byte)'P' && xlsx[1] == (byte)'K',
            "Sekreter kilitli sürümün XLSX icmalini indirir");
        using (var stream = new MemoryStream(xlsx))
        using (var book = SpreadsheetDocument.Open(stream, false))
        {
            var rows = book.WorkbookPart!.WorksheetParts.Single().Worksheet!
                .Descendants<Row>().ToArray();
            var cells = rows.SelectMany(row => row.Elements<Cell>()).ToArray();
            Check(rows.Length == 3 && cells.All(cell =>
                      cell.DataType?.Value == DocumentFormat.OpenXml.Spreadsheet.CellValues.InlineString &&
                      cell.CellFormula is null) &&
                  cells.Any(cell => cell.InnerText == maliciousName) &&
                  cells.Any(cell => cell.InnerText == students[0].TcNo),
                "XLSX hücreleri salt metindir; formül çalıştırmaz ve tüm ayı içerir");
        }

        using var oldResponse = await secretaryClient.GetAsync(
            path + "&bicim=csv&surumKimligi=" + v1.Id);
        var oldCsv = await oldResponse.Content.ReadAsStringAsync();
        Check(oldResponse.StatusCode == HttpStatusCode.OK &&
              oldResponse.Content.Headers.ContentDisposition?.FileName ==
                  "iskur-icmal-2026-11-v1.csv" &&
              oldCsv.Contains("\"180\"", StringComparison.Ordinal) &&
              !oldCsv.Contains("\"240\"", StringComparison.Ordinal),
            "Açık sürüm kimliği eski kilitli ayın değişmez içeriğini döndürür");

        using var filteredJsonResponse = await secretaryClient.GetAsync(path +
            "&ogrenciKimligi=" + students[0].Id + "&sayfa=1&sayfaBoyutu=1");
        var filteredJson = await filteredJsonResponse.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(filteredJson);
        Check(filteredJsonResponse.StatusCode == HttpStatusCode.OK &&
              document.RootElement.GetProperty("toplamSatir").GetInt32() == 1 &&
              document.RootElement.GetProperty("satirlar").GetArrayLength() == 1 &&
              !filteredJson.Contains(students[0].TcNo, StringComparison.Ordinal) &&
              !filteredJson.Contains("TR123456789012345678901234", StringComparison.Ordinal),
            "Filtreli JSON maskeli kalır; tam dosya semantiğine dönüşmez");

        var auditCount = await db.Audits.CountAsync(a => a.Action.StartsWith("API icmal"));
        var auditDetails = await db.Audits.Where(a => a.Action.StartsWith("API icmal"))
            .Select(a => a.Detail).ToArrayAsync();
        Check(auditCount == 3 && auditDetails.All(detail =>
                  detail.Contains("Tam kilitli ay", StringComparison.Ordinal)) &&
              await db.MonthlyCloses.CountAsync() == 4 &&
              await db.MonthlyCloses.Where(c => c.State == "Locked" &&
                  c.Faculty == ProgramRoles.ProgramFaculty).CountAsync() == 2,
            "Başarılı indirmeler kapsam/sürüm audit'i yazar, kapanış verisini değiştirmez");

        foreach (var query in new[]
                 {
                     "&bicim=csv&ogrenciKimligi=" + students[0].Id,
                     "&bicim=xlsx&sayfa=1", "&bicim=csv&sayfaBoyutu=100"
                 })
        {
            using var denied = await secretaryClient.GetAsync(path + query);
            Check(denied.StatusCode == HttpStatusCode.BadRequest,
                "Açık filtre/sayfalama tam dosya indirmesini engeller: " + query);
        }
        using var draftResponse = await secretaryClient.GetAsync(path +
            "&bicim=csv&surumKimligi=" + draft.Id);
        using var foreignResponse = await secretaryClient.GetAsync(path +
            "&bicim=xlsx&surumKimligi=" + foreign.Id);
        using var absentResponse = await secretaryClient.GetAsync(
            "/api/v1/raporlar/icmal?yil=2026&ay=10&bicim=csv");
        using var pdfResponse = await secretaryClient.GetAsync(path + "&bicim=pdf");
        Check(draftResponse.StatusCode == HttpStatusCode.NotFound &&
              foreignResponse.StatusCode == HttpStatusCode.NotFound &&
              absentResponse.StatusCode == HttpStatusCode.NotFound &&
              pdfResponse.StatusCode == HttpStatusCode.UnsupportedMediaType &&
              await db.Audits.CountAsync(a => a.Action.StartsWith("API icmal")) == auditCount,
            "Taslak/yabancı/boş ay reddedilir; başarısız istek audit oluşturmaz");

        foreach (var (client, expected, role) in new[]
                 {
                     (managerClient, HttpStatusCode.Forbidden, "Birim amiri"),
                     (studentClient, HttpStatusCode.Forbidden, "Öğrenci"),
                     (anonymousClient, HttpStatusCode.Unauthorized, "Oturumsuz")
                 })
        {
            using var deniedCsv = await client.GetAsync(path + "&bicim=csv");
            using var deniedXlsx = await client.GetAsync(path + "&bicim=xlsx");
            Check(deniedCsv.StatusCode == expected && deniedXlsx.StatusCode == expected &&
                  deniedCsv.Content.Headers.ContentDisposition is null &&
                  deniedXlsx.Content.Headers.ContentDisposition is null,
                role + " CSV/XLSX icmaline erişemez");
        }
        Check(await db.Audits.CountAsync(a => a.Action.StartsWith("API icmal")) == auditCount,
            "Yetkisiz indirme denemeleri dışa aktarma audit'i yazmaz");
        await app.StopAsync();
        Console.WriteLine($"RESULT: {checks} summary export checks passed.");
    }

    private sealed class FrozenClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
