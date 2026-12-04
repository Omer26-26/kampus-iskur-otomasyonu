using DocumentFormat.OpenXml.Packaging;
using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

internal static class SignatureFlowTests
{
    public static async Task Run()
    {
        var count = 0;
        void Check(bool okay, string name)
        {
            if (!okay) throw new Exception("FAIL: " + name);
            Console.WriteLine("PASS: " + name);
            count++;
        }
        var date = new DateOnly(2026, 11, 22);
        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 22, 18, 0, 0, TimeSpan.Zero));
        await using var programConnection = new SqliteConnection("Data Source=:memory:");
        await programConnection.OpenAsync();
        await using var accountConnection = new SqliteConnection("Data Source=:memory:");
        await accountConnection.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlite(programConnection).Options);
        await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(accountConnection).Options);
        await db.Database.EnsureCreatedAsync();
        await accounts.Database.EnsureCreatedAsync();
        var manager = new SqlStaffEntity { Id = Guid.NewGuid(), Username = "unit_manager@selcuk.edu.tr",
            FullName = "Birim Sorumlusu", Role = ProgramRoles.UnitResponsible,
            Faculty = ProgramRoles.ProgramFaculty, PasswordHash = "x", PasswordSalt = "x" };
        var worker = new SqlStaffEntity { Id = Guid.NewGuid(), Username = "unit_worker@selcuk.edu.tr",
            FullName = "Sorumlu Personel", Role = ProgramRoles.ResponsibleStaff,
            Faculty = ProgramRoles.ProgramFaculty, PasswordHash = "x", PasswordSalt = "x" };
        var foreignManager = new SqlStaffEntity { Id = Guid.NewGuid(), Username = "other_manager@selcuk.edu.tr",
            FullName = "Başka Birim", Role = ProgramRoles.UnitResponsible,
            Faculty = ProgramRoles.ProgramFaculty, PasswordHash = "x", PasswordSalt = "x" };
        var secretary = new SqlStaffEntity { Id = Guid.NewGuid(), Username = "signature_secretary@selcuk.edu.tr",
            FullName = "Fakülte Sekreteri", Role = ProgramRoles.Secretary,
            Faculty = ProgramRoles.ProgramFaculty, PasswordHash = "x", PasswordSalt = "x" };
        accounts.Staff.AddRange(manager, worker, foreignManager, secretary);
        await accounts.SaveChangesAsync();
        var upper = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty, Name = "Dış üst birim", Code = "DIS",
            OutsideFaculty = true, LocationType = "Outside", AttendanceMethod = "Signature", LocationDescription = "Konya merkez" };
        var child = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty, Name = "Dış alt birim", Code = "DIS-1",
            ParentUnitId = upper.Id, OutsideFaculty = true, LocationType = "Outside", AttendanceMethod = "Signature", LocationDescription = "Konya merkez" };
        var otherUpper = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty, Name = "Başka üst birim", Code = "BASKA",
            OutsideFaculty = true, LocationType = "Outside", AttendanceMethod = "Signature", LocationDescription = "Konya dışı" };
        var otherChild = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty, Name = "Başka alt birim", Code = "BASKA-1",
            ParentUnitId = otherUpper.Id, OutsideFaculty = true, LocationType = "Outside", AttendanceMethod = "Signature", LocationDescription = "Konya dışı" };
        db.Units.AddRange(upper, child, otherUpper, otherChild);
        ProgramStudent Student(string name, string no) => new()
        {
            Id = Guid.NewGuid(), Name = name, StudentNo = no,
            TcNo = Guid.NewGuid().ToString("N")[..11],
            Faculty = ProgramRoles.ProgramFaculty, Department = "Bilgisayar Mühendisliği",
            Email = name + "@ogr.selcuk.edu.tr", Phone = "05000000000",
            Iban = "TR000000000000000000000000"
        };
        var student = Student("İmza Öğrencisi", "260101001");
        var otherStudent = Student("Başka Öğrenci", "260101002");
        db.Students.AddRange(student, otherStudent);
        var participation = new Participation { StudentId = student.Id, UnitId = child.Id,
            Unit = child.Name, Start = new(2026, 10, 1) };
        var otherParticipation = new Participation { StudentId = otherStudent.Id, UnitId = otherChild.Id,
            Unit = otherChild.Name, Start = new(2026, 10, 1) };
        db.Participations.AddRange(participation, otherParticipation);
        var plan = new MonthlyPlan { ParticipationId = participation.Id, Year = 2026, Month = 11,
            State = "Onaylandı" };
        var otherPlan = new MonthlyPlan { ParticipationId = otherParticipation.Id, Year = 2026, Month = 11,
            State = "Onaylandı" };
        db.Plans.AddRange(plan, otherPlan);
        var day = new PlannedDay { PlanId = plan.Id, Date = date,
            Slot = "Tam", Hours = 7.5m, StartTime = new(8, 30), EndTime = new(17, 0) };
        var futureDay = new PlannedDay { PlanId = plan.Id, Date = date.AddDays(1),
            Slot = "Tam", Hours = 7.5m, StartTime = new(8, 30), EndTime = new(17, 0) };
        var otherDay = new PlannedDay { PlanId = otherPlan.Id, Date = date,
            Slot = "Tam", Hours = 7.5m, StartTime = new(8, 30), EndTime = new(17, 0) };
        db.Days.AddRange(day, futureDay, otherDay);
        db.UnitStaffAssignments.AddRange(
            new ProgramUnitStaffAssignment { UnitId = upper.Id, StaffId = manager.Id, Role = ProgramRoles.UnitResponsible,
                Period = "2026-2027", From = new(2026, 10, 1) },
            new ProgramUnitStaffAssignment { UnitId = child.Id, StaffId = worker.Id, Role = ProgramRoles.ResponsibleStaff,
                Period = "2026-2027", From = new(2026, 10, 1) },
            new ProgramUnitStaffAssignment { UnitId = otherUpper.Id, StaffId = foreignManager.Id,
                Role = ProgramRoles.UnitResponsible, Period = "2026-2027", From = new(2026, 10, 1) });
        db.StudentUnitAssignments.AddRange(
            new ProgramStudentUnitAssignment { ParticipationId = participation.Id, UnitId = child.Id,
                Kind = "Actual", From = new(2026, 10, 1) },
            new ProgramStudentUnitAssignment { ParticipationId = otherParticipation.Id, UnitId = otherChild.Id,
                Kind = "Actual", From = new(2026, 10, 1) });
        await db.SaveChangesAsync();

        MemorySession Session(Guid staffId)
        {
            var session = new MemorySession();
            session.SetString(LoginController.AdminSessionKey, "true");
            session.SetString("StaffId", staffId.ToString());
            return session;
        }
        ProgramSignatureController Controller(Guid staffId)
        {
            var context = new DefaultHttpContext { Session = Session(staffId) };
            var controller = new ProgramSignatureController(db, accounts, new ProgramAccess(accounts, db, clock),
                clock, NullLogger<ProgramSignatureController>.Instance)
            { ControllerContext = new ControllerContext { HttpContext = context } };
            controller.TempData = new TempDataDictionary(context, new MemoryTempData());
            return controller;
        }
        var managerController = Controller(manager.Id);
        var workerController = Controller(worker.Id);
        Check(await managerController.Daily(date, child.Id) is ViewResult { Model: ProgramSignaturePage managerPage } &&
            managerPage.SelectedUnitId == child.Id && managerPage.Rows.Count == 1,
            "Birim Sorumlusu oturumuyla imzalı devam sayfası açılır");
        Check(await workerController.Index(date.Year, date.Month, child.Id) is StatusCodeResult { StatusCode: 403 } &&
              await workerController.Daily(date, child.Id) is StatusCodeResult { StatusCode: 403 } &&
              await workerController.Record(day.Id, child.Id, "Entry", new(8, 30)) is StatusCodeResult { StatusCode: 403 },
            "Birim personeli aylık ve günlük imzalı devam sayfalarına veya MVC imza kaydına erişemez");
        Check(await managerController.Index(unitId: child.Id, date: date) is RedirectToActionResult
            { ActionName: "Daily", RouteValues: { } legacyValues } &&
            Equals(legacyValues["date"], date) && Equals(legacyValues["unitId"], child.Id),
            "Günlük föyün önceki tarihli bağlantısı yeni günlük ekrana ulaşır");
        var expiredController = Controller(manager.Id);
        expiredController.HttpContext.Session.Clear();
        expiredController.Request.Path = "/ProgramSignature";
        var query = $"?date={date:yyyy-MM-dd}&unitId={child.Id}";
        expiredController.Request.QueryString = new QueryString(query);
        Check(await expiredController.Index(date.Year, date.Month, child.Id) is RedirectToActionResult
            { ControllerName: "Home", ActionName: "Index", RouteValues: { } routeValues } &&
            Equals(routeValues["login"], "staff") &&
            Equals(routeValues["staffReturnUrl"], "/ProgramSignature" + query),
            "Süresi dolmuş oturum personel girişine yönlendirilir ve seçili tarih ile birim korunur");
        Check(await expiredController.Record(day.Id, child.Id, "Entry", new(8, 30)) is UnauthorizedResult,
            "Süresi dolmuş oturumla imza kaydı yazılamaz");
        Check(await managerController.Print(child.Id, date) is FileContentResult file &&
            file.ContentType == SignatureSheetDocument.ContentType,
            "Birim Sorumlusu Word imza föyü indirebilir");
        var document = (FileContentResult)await managerController.Print(child.Id, date);
        using (var stream = new MemoryStream(document.FileContents))
        using (var word = WordprocessingDocument.Open(stream, false))
        {
            var text = word.MainDocumentPart!.Document!.Body!.InnerText ?? "";
            Check(text.Contains(student.Name) && !text.Contains(otherStudent.Name) &&
                text.Contains("Sabah / giriş imzası") && text.Contains("Akşam / çıkış imzası"),
                "Föy yalnız yetkili birimin onaylı öğrencisini ve iki imza alanını içerir");
        }
        Check(await workerController.Print(child.Id, date) is StatusCodeResult { StatusCode: 403 },
            "Sorumlu Personel Word föyü indiremez");
        Check(await managerController.Print(child.Id, futureDay.Date) is FileContentResult &&
            await managerController.Record(futureDay.Id, child.Id, "Entry", new(8, 30)) is BadRequestObjectResult,
            "Onaylı gelecek günün föyü önceden basılır; imzası gün gelmeden yazılamaz");
        Check(await Controller(foreignManager.Id).Print(child.Id, date) is StatusCodeResult { StatusCode: 403 },
            "Başka birim sorumlusu föyü indiremez");
        Check(await managerController.Record(otherDay.Id, otherChild.Id, "Entry", new(8, 30)) is StatusCodeResult { StatusCode: 403 },
            "Başka birimin öğrencisine imza yazılamaz");
        Check(await managerController.Record(day.Id, child.Id, "Exit", new(17, 0)) is ConflictObjectResult,
            "Çıkış için önce giriş imzası gerekir");
        Check(await managerController.Record(day.Id, child.Id, "Entry", new(8, 30)) is RedirectToActionResult,
            "Birim Sorumlusu fiziksel giriş imzasını doğrular");
        Check(await managerController.Record(day.Id, child.Id, "Entry", new(8, 30)) is ConflictObjectResult,
            "Aynı gün giriş imzası tekrar yazılamaz");
        Check(await managerController.Record(day.Id, child.Id, "Exit", new(8, 0)) is BadRequestObjectResult,
            "Çıkış saati girişten önce olamaz");
        Check(await managerController.Record(day.Id, child.Id, "Exit", new(17, 0)) is RedirectToActionResult,
            "Birim Sorumlusu çıkış imzasını doğrular");
        Check(await db.Set<ProgramSignatureEvent>().CountAsync() == 2 &&
            !await db.Attendance.AnyAsync(),
            "İki imza kanıtı kaydolur; nihai devam kendiliğinden oluşmaz");
        Check(await db.Audits.CountAsync(a => a.Action.StartsWith("Fiziksel")) == 2,
            "İmza kanıtlarının aktörü ve zamanı denetim izindedir");

        var monthView = await managerController.Index(date.Year, date.Month, child.Id) as ViewResult;
        Check(monthView?.Model is ProgramSignatureMonthViewModel initialMonth &&
            initialMonth.CanUpload && initialMonth.Document is null &&
            initialMonth.Sheet.Rows.Count == 2 && initialMonth.Sheet.Rows.All(row =>
                row.StudentNo == student.StudentNo && row.UnitName == child.Name),
            "Aylık önizleme yalnız yetkili birimin onaylı plan günlerini gösterir");

        var pdf = await managerController.Pdf(date.Year, date.Month, child.Id) as FileContentResult;
        Check(pdf is { ContentType: "application/pdf" } && pdf.FileContents.AsSpan().StartsWith("%PDF-"u8),
            "Aylık imza föyü PDF olarak üretilir");
        var wordFile = await managerController.Word(date.Year, date.Month, child.Id) as FileContentResult;
        Check(wordFile is { ContentType: SignatureSheetDocument.ContentType } &&
              wordFile.FileDownloadName?.EndsWith(".docx", StringComparison.Ordinal) == true &&
              await workerController.Word(date.Year, date.Month, child.Id) is StatusCodeResult { StatusCode: 403 } &&
              await Controller(foreignManager.Id).Word(date.Year, date.Month, child.Id) is StatusCodeResult { StatusCode: 403 },
            "Aylık DOCX yalnız yetkili birim kapsamından indirilebilir");
        using (var word = WordprocessingDocument.Open(new MemoryStream(wordFile!.FileContents), false))
        {
            var wordBody = word.MainDocumentPart?.Document?.Body ??
                throw new InvalidOperationException("DOCX belge gövdesi bulunamadı.");
            var firstTable = wordBody.Elements<DocumentFormat.OpenXml.Wordprocessing.Table>().First();
            var header = firstTable.Elements<DocumentFormat.OpenXml.Wordprocessing.TableRow>().First();
            Check(header.InnerText.Contains(student.Name) && !wordBody.InnerText.Contains(otherStudent.Name) &&
                  wordBody.InnerText.Contains("22.11.26 Pazar"),
                "DOCX öğrenci adlarını sütunda, tarihleri satırda taşır ve kayıtlı hafta sonu çalışmasını korur");
        }
        var january = ProgramSignatureMatrix.Create(new ProgramSignatureMonthPage
        {
            Year = 2027, Month = 1,
            Rows = [((ProgramSignatureMonthViewModel)monthView!.Model!).Sheet.Rows[0] with { Date = new(2027, 1, 4) }]
        });
        Check(january.Dates.Take(2).Select(ProgramSignatureMatrix.DateLabel)
                .SequenceEqual(["01.01.27 Cuma", "04.01.27 Pazartesi"]) &&
              january.Find(new(2027, 1, 1), student.StudentNo) is null,
            "Ocak matrisi boş hafta içi gününü gösterir ve plansız hafta sonunu atlar");
        var blob = pdf!.FileContents;
        IFormFile Attachment(byte[] content) => new FormFile(new MemoryStream(content), 0, content.Length,
            "file", "imzali-foy.pdf") { Headers = new HeaderDictionary(), ContentType = "application/pdf" };

        Check(await managerController.Upload(date.Year, date.Month, child.Id, Attachment("PDF değil"u8.ToArray()))
                is BadRequestObjectResult && !await db.SignedAttendanceDocuments.AnyAsync(),
            "PDF olmayan belge yüklenmez");
        Check(await workerController.Upload(date.Year, date.Month, child.Id, Attachment(blob))
                is StatusCodeResult { StatusCode: 403 } && !await db.SignedAttendanceDocuments.AnyAsync(),
            "Sorumlu Personel birim adına imzalı PDF yükleyemez");
        Check(await managerController.Upload(date.Year, date.Month, child.Id, Attachment(blob))
                is RedirectToActionResult,
            "Birim Sorumlusu imzalı föyü incelemeye gönderir");
        var firstSubmission = await db.SignedAttendanceDocuments.AsNoTracking().SingleAsync();
        Check(firstSubmission.State == "Pending" &&
            await Controller(foreignManager.Id).Download(firstSubmission.Id) is StatusCodeResult { StatusCode: 403 } &&
            await managerController.Review(firstSubmission.Id, "approve", null) is StatusCodeResult { StatusCode: 403 },
            "Belge kontrol bekler ve diğer birim ile yükleyen inceleme yapamaz");

        var review = Controller(secretary.Id);
        Check(await review.Review(firstSubmission.Id, "correct", null) is BadRequestObjectResult &&
            (await db.SignedAttendanceDocuments.AsNoTracking().SingleAsync()).State == "Pending",
            "Düzeltme isteği gerekçe olmadan kaydedilemez");
        const string correction = "Öğrencinin imzası eksik.";
        Check(await review.Review(firstSubmission.Id, "correct", correction) is RedirectToActionResult &&
            (await managerController.Index(date.Year, date.Month, child.Id) as ViewResult)?.Model
                is ProgramSignatureMonthViewModel corrected && corrected.CanUpload &&
            corrected.Document?.State == "NeedsCorrection" && corrected.Document.ReviewReason == correction,
            "Düzeltme gerekçesi yükleyene gösterilir ve yeni sürüm yüklenebilir");

        Check(await managerController.Upload(date.Year, date.Month, child.Id, Attachment(blob))
                is RedirectToActionResult,
            "Düzeltilen föy ikinci sürüm olarak gönderilir");
        var revised = await db.SignedAttendanceDocuments.AsNoTracking().SingleAsync(item => item.Revision == 2);
        Check(await review.Review(firstSubmission.Id, "approve", null) is ConflictObjectResult &&
            await review.Review(revised.Id, "approve", null) is RedirectToActionResult &&
            (await db.SignedAttendanceDocuments.AsNoTracking().SingleAsync(item => item.Id == revised.Id)).State == "Approved" &&
            !await db.Attendance.AnyAsync(),
            "Yalnız güncel sürüm onaylanır ve belge onayı puantaj kaydı oluşturmaz");
        Console.WriteLine($"RESULT: {count} signature flow checks passed.");
    }
}
