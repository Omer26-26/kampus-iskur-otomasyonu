using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;

internal static class ExcelStudentRegistrationTests
{
    public static async Task Run()
    {
        var count = 0;
        void Check(bool ok, string description)
        {
            if (!ok) throw new Exception("FAIL: " + description);
            Console.WriteLine("PASS: " + description);
            count++;
        }

        const string iban = "TR330006100519786457841326";
        Check(TurkishIban.IsValid(iban), "Fixture IBAN is valid");
        var headers = StudentRegistrationImportService.TemplateHeaders;
        string[] Row(string name, string tc, string phone = "05000000000") =>
            [name, tc, "Bilgisayar Mühendisliği", phone, "Asil", "01.12.2026", iban];
        var valid = Workbook(headers, Row("Yeni Öğrenci", "10000000146"));
        var parsed = StudentRegistrationImportService.Parse(valid);
        Check(parsed.Rows.Count == 1 && !parsed.HasErrors && parsed.Rows[0].Start == new DateOnly(2026, 12, 1),
            "Seven-column Excel parses a valid registration row");
        Check(StudentRegistrationImportService.Parse(Workbook(headers,
                Row("Öğrenci Bir", "10000000146"), Row("Öğrenci İki", "10000000146"))).HasErrors,
            "Duplicate T.C. in one workbook blocks the whole import");
        var wrongHeaders = headers.ToArray();
        wrongHeaders[1] = "Yanlış alan";
        Check(ThrowsInvalidData(() => StudentRegistrationImportService.Parse(Workbook(wrongHeaders,
                Row("Yeni Öğrenci", "10000000146")))),
            "Missing required column is rejected");
        var invalidIban = Row("Yeni Öğrenci", "10000000146");
        invalidIban[6] = "TR000000000000000000000000";
        Check(StudentRegistrationImportService.Parse(Workbook(headers, invalidIban)).HasErrors,
            "Invalid IBAN is shown as a row error");
        Check(StudentRegistrationImportService.Parse(Workbook(headers,
                Row("Yeni Öğrenci", "10000000147"))).HasErrors,
            "Invalid T.C. check digits block a registration row");

        await using var programConnection = new SqliteConnection("Data Source=:memory:");
        await programConnection.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlite(programConnection).Options);
        await db.Database.EnsureCreatedAsync();
        await using var accountConnection = new SqliteConnection("Data Source=:memory:");
        await accountConnection.OpenAsync();
        await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(accountConnection).Options);
        await accounts.Database.EnsureCreatedAsync();
        var secretary = new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = "excel-secretary@selcuk.edu.tr", FullName = "Fakülte Sekreteri",
            Role = ProgramRoles.Secretary, Faculty = ProgramRoles.ProgramFaculty, IsActive = true
        };
        var staff = new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = "excel-unit@selcuk.edu.tr", FullName = "Birim Amiri",
            Role = ProgramRoles.UnitResponsible, Faculty = ProgramRoles.ProgramFaculty, IsActive = true
        };
        var foreignSecretary = new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = "excel-foreign@selcuk.edu.tr", FullName = "Başka Sekreter",
            Role = ProgramRoles.Secretary, Faculty = "Fen Fakültesi", IsActive = true
        };
        accounts.Staff.AddRange(secretary, staff, foreignSecretary);
        await accounts.SaveChangesAsync();
        db.Students.Add(new ProgramStudent
        {
            TcNo = "10000000214", StudentNo = "233301987", Name = "Mevcut Öğrenci",
            Faculty = ProgramRoles.ProgramFaculty, Department = "Bilgisayar Mühendisliği",
            Email = "233301987@ogr.selcuk.edu.tr", Phone = "05000000001", Iban = iban
        });
        await db.SaveChangesAsync();
        var serviceCollection = new ServiceCollection().AddLogging().AddDistributedMemoryCache();
        serviceCollection.AddControllersWithViews();
        using var services = serviceCollection.BuildServiceProvider();
        var cache = services.GetRequiredService<IDistributedCache>();

        ProgramStudentRegistrationController Controller(SqlStaffEntity actor)
        {
            var session = new MemorySession();
            session.SetString("StaffId", actor.Id.ToString());
            session.SetString(LoginController.AdminSessionKey, "true");
            var context = new DefaultHttpContext { Session = session, RequestServices = services };
            return new ProgramStudentRegistrationController(db, new ProgramAccess(accounts, db),
                cache, TimeProvider.System)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = context,
                    RouteData = new RouteData(),
                    ActionDescriptor = new ControllerActionDescriptor()
                },
                TempData = new TempDataDictionary(context, new MemoryTempData())
            };
        }
        async Task<IActionResult?> Gate(ProgramStudentRegistrationController controller)
        {
            var action = new ActionExecutingContext(
                new ActionContext(controller.HttpContext, new RouteData(), new ActionDescriptor()),
                [], new Dictionary<string, object?>(), controller);
            await controller.OnActionExecutionAsync(action,
                () => Task.FromResult(new ActionExecutedContext(action, [], controller)));
            return action.Result;
        }
        Check(await Gate(Controller(staff)) is StatusCodeResult { StatusCode: 403 },
            "Unit staff cannot reach Excel registration");
        Check(await Gate(Controller(foreignSecretary)) is StatusCodeResult { StatusCode: 401 },
            "Secretary outside Technology Faculty cannot establish a program session");

        var controller = Controller(secretary);
        Check(await Gate(controller) == null, "Technology Faculty secretary may reach Excel registration");
        var importFile = Workbook(headers, Row("Yeni Öğrenci", "10000000146"),
            Row("Mevcut Öğrenci", "10000000214"));
        using var uploadStream = new MemoryStream(importFile);
        var upload = new FormFile(uploadStream, 0, importFile.Length, "file", "kayitlar.xlsx")
        { Headers = new HeaderDictionary() };
        var previewResult = await controller.Preview(upload) as ViewResult;
        var page = previewResult?.Model as StudentRegistrationPreviewPage;
        Check(page?.PreviewToken != null && page.Lines.Count == 2 &&
              page.Lines[0].Status.State == "Pending" && page.Lines[1].Status.State == "ExistingStudent",
            "Preview marks new and existing T.C. rows without duplicating the existing student");
        Check(await controller.Apply(page!.PreviewToken) is RedirectToActionResult,
            "Secretary applies the whole validated workbook");
        Check(await db.StudentRegistrationBatches.CountAsync() == 1 &&
              await db.StudentRegistrationRows.CountAsync() == 2 &&
              await db.StudentRegistrationRows.CountAsync(row => row.ActiveKey != null) == 1 &&
              await db.Students.CountAsync() == 1 && await db.Participations.CountAsync() == 0,
            "Import persists source rows atomically without creating an account or participation");
        Check(await controller.Apply(page.PreviewToken) is BadRequestObjectResult &&
              await db.StudentRegistrationBatches.CountAsync() == 1,
            "Applying the same preview twice does not reprocess the file");
        using var repeatStream = new MemoryStream(importFile);
        var repeatFile = new FormFile(repeatStream, 0, importFile.Length, "file", "kayitlar.xlsx")
        { Headers = new HeaderDictionary() };
        var repeatPage = (await controller.Preview(repeatFile) as ViewResult)?.Model as StudentRegistrationPreviewPage;
        Check(repeatPage?.ExistingBatchId != null && repeatPage.PreviewToken == null,
            "Uploading the same file again points to the prior batch");
        using var changedStream = new MemoryStream(Workbook(headers,
            Row("Yeni Öğrenci", "10000000146", "05000000002")));
        var changedFile = new FormFile(changedStream, 0, changedStream.Length, "file", "degisik.xlsx")
        { Headers = new HeaderDictionary() };
        var changedPage = (await controller.Preview(changedFile) as ViewResult)?.Model as StudentRegistrationPreviewPage;
        Check(changedPage?.Lines.Single().Status.State == "AlreadyPending",
            "A changed workbook does not create a second pending row for the same T.C. and year");

        StudentRegistrationManualInput Manual(string tc, string state = "Inactive") => new()
        {
            FullName = "Manuel Deneme Öğrencisi", Department = "Bilgisayar Mühendisliği",
            TcNo = tc, Participation = "Yedek", Start = new(2026, 12, 1), State = state
        };
        Check(await controller.CreateManual(Manual("10000000382")) is RedirectToActionResult
              { ControllerName: "Program", RouteValues: { } values } && Equals(values["view"], "registration"),
            "Manual form saves and returns to the Student Records screen");
        var manual = await db.StudentRegistrationRows.AsNoTracking().Include(row => row.Batch)
            .SingleAsync(row => row.TcNo == "10000000382");
        Check(manual.Batch.SourceFileName == StudentRegistrationBatch.ManualSource &&
              manual.State == "Inactive" && manual.IsReserve && manual.Phone == "" && manual.Iban == "" &&
              await db.Students.CountAsync() == 1 && await db.Participations.CountAsync() == 0,
            "Manual registration keeps the selected type and status without inventing phone, IBAN or enrollment");
        Check(await db.Audits.AnyAsync(row => row.Action == "Manuel öğrenci kaydı eklendi" &&
                  row.Actor == secretary.Id.ToString() && !row.Detail.Contains(manual.TcNo)),
            "Manual registration records its actor without copying the T.C. into the event detail");
        var inactive = (await controller.Index(null, "Inactive") as ViewResult)?.Model as StudentRegistrationIndexPage;
        Check(inactive?.Rows.Single().Id == manual.Id, "The inactive filter includes manually added rows");
        Check(await controller.CreateManual(Manual(manual.TcNo, "Pending")) is ViewResult { StatusCode: 409 },
            "Manual re-entry of the same T.C. and year is rejected");
        using var manualCollisionStream = new MemoryStream(Workbook(headers, Row(manual.FullName, manual.TcNo)));
        var manualCollisionFile = new FormFile(manualCollisionStream, 0, manualCollisionStream.Length, "file", "tekrar.xlsx")
        { Headers = new HeaderDictionary() };
        var collisionPage = (await controller.Preview(manualCollisionFile) as ViewResult)?.Model as StudentRegistrationPreviewPage;
        Check(collisionPage?.Lines.Single().Status.State == "AlreadyPending",
            "Excel and manual enrollment share duplicate protection");
        controller.ModelState.Clear();
        Check(await controller.CreateManual(Manual("10000000450", "ExistingStudent")) is ViewResult { StatusCode: 400 } &&
              !await db.StudentRegistrationRows.AnyAsync(row => row.TcNo == "10000000450"),
            "The manual form cannot claim the system-derived existing-student status");
        Console.WriteLine($"Excel registration: {count} checks passed.");
    }

    private static bool ThrowsInvalidData(Action action)
    {
        try { action(); return false; }
        catch (InvalidDataException) { return true; }
    }

    private static byte[] Workbook(string[] headers, params string[][] rows)
    {
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook, true))
        {
            var book = document.AddWorkbookPart();
            book.Workbook = new Workbook();
            var sheetPart = book.AddNewPart<WorksheetPart>();
            var data = new SheetData();
            void Append(uint number, IEnumerable<string> values)
            {
                var row = new Row { RowIndex = number };
                foreach (var value in values)
                    row.Append(new Cell { DataType = CellValues.InlineString,
                        InlineString = new InlineString(new Text(value)) });
                data.Append(row);
            }
            Append(1, headers);
            for (var i = 0; i < rows.Length; i++) Append((uint)(i + 2), rows[i]);
            sheetPart.Worksheet = new Worksheet(data);
            sheetPart.Worksheet.Save();
            book.Workbook.AppendChild(new Sheets()).Append(new Sheet
            { Id = book.GetIdOfPart(sheetPart), SheetId = 1, Name = "Kayıtlar" });
            book.Workbook.Save();
        }
        return stream.ToArray();
    }
}
