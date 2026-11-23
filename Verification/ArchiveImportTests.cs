using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;

static class ArchiveImportTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("FAIL " + name);
            Console.WriteLine("PASS " + name);
            checks++;
        }
        var today = new DateOnly(2026, 11, 22);
        var template = ProgramArchiveImportService.Template();
        Check(ProgramArchiveImportService.Parse(template, "2025-2026", ProgramArchiveKinds.Work,
                  "template.csv", today).Errors.Count > 0,
            "Boş örnek şablon gerçek tarihsel kayıt diye onaylanamaz");
        var validCsv = Encoding.UTF8.GetBytes(string.Join(';', ProgramArchiveImportService.CsvHeaders)
            + "\n2025-10-06;233301066;10000000001;Örnek Öğrenci;Bilgisayar Mühendisliği;Örnek Birim;Örnek Sorumlu;Örnek Personel;450;420;Örnek arşiv sayfası 1\n");
        var parsed = ProgramArchiveImportService.Parse(validCsv, "2025-2026", ProgramArchiveKinds.Work,
            "source.csv", today);
        Check(parsed.Errors.Count == 0 && parsed.Rows.Count == 1 && parsed.Rows[0].ActualMinutes == 420,
            "Örnek UTF-8 CSV doğru okunur; kaynak dakikası korunur");
        Check(!ProgramArchiveImportService.ValidPastPeriod("2026-2027", today)
              && ProgramArchiveImportService.ValidPastPeriod("2025-2026", today),
            "Güncel dönem arşiv içe aktarmasına kapalıdır");
        var missingIdentity = Encoding.UTF8.GetBytes(string.Join(';', ProgramArchiveImportService.CsvHeaders)
            + "\n2025-10-06;233301066;;Örnek Öğrenci;Bilgisayar Mühendisliği;;;;;;\n");
        Check(ProgramArchiveImportService.Parse(missingIdentity, "2025-2026", ProgramArchiveKinds.Work,
                  "missing.csv", today).Errors.Any(e => e.SourceRow == 2 && e.Message.Contains("T.C.")),
            "Kimliksiz satır sessizce atlanmaz");
        var duplicate = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(validCsv).TrimStart('\uFEFF')
            + "2025-10-06;233301066;10000000001;Örnek Öğrenci;Bilgisayar Mühendisliği;;;;;;\n");
        Check(ProgramArchiveImportService.Parse(duplicate, "2025-2026", ProgramArchiveKinds.Work,
                  "duplicate.csv", today).Errors.Any(e => e.Message.Contains("tekrarlanıyor")),
            "Dosya içindeki aynı öğrenci/tarih olayı raporlanır");
        var outsidePeriod = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(validCsv)
            .Replace("2025-10-06", "2024-10-06", StringComparison.Ordinal));
        Check(ProgramArchiveImportService.Parse(outsidePeriod, "2025-2026", ProgramArchiveKinds.Work,
                  "outside.csv", today).Errors.Any(e => e.Message.Contains("1 Eylül–31 Ağustos")),
            "Seçilen dönem dışındaki tarih satırda raporlanır");
        ArchivePreview WithDate(string value) => ProgramArchiveImportService.Parse(
            Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(validCsv)
                .Replace("2025-10-06", value, StringComparison.Ordinal)),
            "2025-2026", ProgramArchiveKinds.Work, "period.csv", today);
        Check(WithDate("2025-09-01").Errors.Count == 0 &&
              WithDate("2026-08-31").Errors.Count == 0,
            "Akademik dönemin ilk ve son günleri kabul edilir");
        Check(WithDate("2025-08-31").Errors.Any(e => e.Message.Contains("1 Eylül–31 Ağustos")) &&
              WithDate("2026-09-01").Errors.Any(e => e.Message.Contains("1 Eylül–31 Ağustos")),
            "Aynı takvim yıllarında olsa bile akademik dönem dışı günler reddedilir");
        var manyRows = Encoding.UTF8.GetBytes(string.Join(';', ProgramArchiveImportService.CsvHeaders) + "\n"
            + string.Concat(Enumerable.Range(0, 501).Select(index =>
                $"2025-10-06;{100000000 + index};{10000000000L + index};Örnek Öğrenci;Bilgisayar Mühendisliği;;;;;;\n")));
        Check(ProgramArchiveImportService.Parse(manyRows, "2025-2026", ProgramArchiveKinds.Work,
                  "too-many.csv", today).Errors.Any(e => e.Message.Contains("500 kayıt")),
            "500 satır üstü yükleme hata verir");
        var xlsxTemplate = ProgramArchiveImportService.ExcelTemplate();
        Check(ProgramArchiveImportService.ParseUploaded(xlsxTemplate, "2025-2026", ProgramArchiveKinds.Work,
                  "template.xlsx", today).Errors.Count > 0,
            "Excel şablonundaki örnek satır gerçek kayıt olarak onaylanamaz");
        var validXlsx = Xlsx(ProgramArchiveImportService.CsvHeaders,
            ["2025-10-08", "233301066", "10000000001", "Örnek Öğrenci", "Bilgisayar Mühendisliği",
                "Örnek Birim", "Örnek Sorumlu", "Örnek Personel", "450", "420", "Örnek arşiv sayfası 2"]);
        var parsedXlsx = ProgramArchiveImportService.ParseUploaded(validXlsx, "2025-2026",
            ProgramArchiveKinds.Work, "history.xlsx", today);
        Check(parsedXlsx.Errors.Count == 0 && parsedXlsx.Rows.Count == 1
              && parsedXlsx.Rows[0].SourceRow == 2 && parsedXlsx.Rows[0].ActualMinutes == 420,
            "Şablona uygun XLSX kaynak satırı ve dakikalarıyla doğrulanır");
        var placementXlsx = Xlsx(["Ad Soyad", "Bölüm", "Birim"],
            ["Örnek Öğrenci", "Bilgisayar Mühendisliği", "Örnek Birim"]);
        var placementPreview = ProgramArchiveImportService.ParseUploaded(placementXlsx, "2025-2026",
            ProgramArchiveKinds.Work, "yerlestirme.xlsx", today);
        Check(placementPreview.Rows.Count == 0 && placementPreview.RawRows.Count == 1
              && placementPreview.RawRows[0].Values[0] == "Örnek Öğrenci"
              && placementPreview.Errors.Any(e => e.Message.Contains("yalnız önizlenir")),
            "Kimlik sütunları olmayan yerleştirme Excel'i yalnız kaynak önizlemesi verir");
        var formulaRejected = false;
        try
        {
            ProgramArchiveImportService.ParseUploaded(Xlsx(ProgramArchiveImportService.CsvHeaders,
                ["2025-10-08", "233301066", "10000000001", "Örnek Öğrenci", "Bilgisayar Mühendisliği",
                    "Örnek Birim", "Örnek Sorumlu", "Örnek Personel", "450", "420", "A1"], formula: true),
                "2025-2026", ProgramArchiveKinds.Work, "formula.xlsx", today);
        }
        catch (InvalidDataException) { formulaRejected = true; }
        Check(formulaRejected, "XLSX formülüyle hesaplanan hücre kabul edilmez");
        var invalidWorkbookRejected = false;
        try
        {
            ProgramArchiveImportService.ParseUploaded(Encoding.UTF8.GetBytes("XLSX değil"), "2025-2026",
                ProgramArchiveKinds.Work, "bad.xlsx", today);
        }
        catch (InvalidDataException) { invalidWorkbookRejected = true; }
        Check(invalidWorkbookRejected, "Bozuk XLSX kullanıcı hatası olarak döner");

        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var baseFolder = Path.GetFullPath(Path.Combine(Environment.CurrentDirectory,
            "Verification", "TestArtifacts", "archive-" + Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(baseFolder);
        try
        {
            var service = new ProgramArchiveImportService(db,
                new TestArchiveEnvironment { ContentRootPath = baseFolder },
                new EphemeralDataProtectionProvider(),
                new FrozenClock(new DateTimeOffset(2026, 11, 22, 12, 0, 0, TimeSpan.FromHours(3))));
            var actor = Guid.NewGuid();
            IFormFile File(string name, byte[] bytes) => new FormFile(new MemoryStream(bytes), 0,
                bytes.Length, "file", name) { Headers = new HeaderDictionary(), ContentType = "text/csv" };
            Task<ArchivePreview> Stage(string name, byte[] bytes, string kind = ProgramArchiveKinds.Work)
                => service.StageAsync(File(name, bytes), "2025-2026", kind, actor,
                    "Teknoloji Fakültesi arşivi", "Her satır tek tarihsel olayı ve kaynak dakikalarını içerir.",
                    "Kaynak fakülte kayıtlarıyla karşılaştırılıp doğrulandı.");

            var preview = await Stage("history.csv", validCsv);
            Check(preview.Errors.Count == 0 && preview.ConfirmationToken is not null
                  && !await db.Set<ProgramArchiveEvent>().AnyAsync(),
                "Önizleme onay anahtarı üretir, tarihsel kaydı henüz yazmaz");
            var wrongActorRejected = false;
            try { await service.ConfirmAsync(preview.ConfirmationToken!, Guid.NewGuid()); }
            catch (InvalidDataException) { wrongActorRejected = true; }
            Check(wrongActorRejected && !await db.Set<ProgramArchiveEvent>().AnyAsync(),
                "Başka personel önizleme anahtarını onaylayamaz");
            var competingCsv = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(validCsv)
                .Replace("Örnek arşiv sayfası 1", "İkinci kaynak satırı", StringComparison.Ordinal));
            var competingPreview = await Stage("competing.csv", competingCsv);
            Check(competingPreview.ConfirmationToken is not null,
                "İkinci kaynak ilk onaydan önce önizlenebilir");
            var batch = await service.ConfirmAsync(preview.ConfirmationToken!, actor);
            Check(batch.RowCount == 1 && await db.Set<ProgramArchiveEvent>().CountAsync() == 1,
                "Onay tek tarihsel parti ve kaynak satırını kaydeder");
            var lateCollisionRejected = false;
            try { await service.ConfirmAsync(competingPreview.ConfirmationToken!, actor); }
            catch (ArchiveImportValidationException) { lateCollisionRejected = true; }
            Check(lateCollisionRejected && await db.Set<ProgramArchiveEvent>().CountAsync() == 1,
                "Onay anında arşiv çakışması yeniden denetlenir; kısmi kayıt oluşmaz");
            Check(batch.SourceOwner == "Teknoloji Fakültesi arşivi"
                  && batch.ColumnMeaning.Contains("dakikalarını")
                  && batch.ReliabilityNote.Contains("doğrulandı"),
                "Kaynak sahibi, sütun anlamı ve güvenilirlik kararı saklanır");
            Check(!await db.Plans.AnyAsync() && !await db.Leaves.AnyAsync()
                  && !await db.Attendance.AnyAsync() && !await db.Set<TrainingAttendance>().AnyAsync(),
                "Arşiv güncel plan, izin, QR ve eğitim tablolarını değiştirmez");
            var duplicatePreview = await Stage("history-again.csv", validCsv);
            Check(duplicatePreview.ConfirmationToken is null
                  && duplicatePreview.Errors.Any(e => e.Message.Contains("SHA-256")),
                "Aynı kaynak dosyası özetiyle yeniden yüklenemez");

            var other = Encoding.UTF8.GetBytes(string.Join(';', ProgramArchiveImportService.CsvHeaders)
                + "\n2025-10-06;233301066;10000000002;Başka Kimlik;Bilgisayar Mühendisliği;;;;;;\n");
            var conflict = await Stage("identity.csv", other);
            Check(conflict.Errors.Any(e => e.Message.Contains("eşlemesi")),
                "Mevcut arşivle T.C./öğrenci no çakışması satırda gösterilir");
            var newDateCsv = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(validCsv)
                .Replace("2025-10-06", "2025-10-07", StringComparison.Ordinal));
            var tamperPreview = await Stage("tamper.csv", newDateCsv);
            var stagedFile = Directory.GetFiles(Path.Combine(baseFolder, "App_Data", "archive-staging"), "*.csv")
                .Single(path => new FileInfo(path).Length == newDateCsv.Length);
            await System.IO.File.AppendAllTextAsync(stagedFile, "altered");
            var tamperRejected = false;
            try { await service.ConfirmAsync(tamperPreview.ConfirmationToken!, actor); }
            catch (InvalidDataException) { tamperRejected = true; }
            Check(tamperRejected && await db.Set<ProgramArchiveEvent>().CountAsync() == 1,
                "Önizleme dosyası değişirse SHA-256 onayı durdurur");
            var page = await service.ReadPeriodAsync("2025-2026", ProgramArchiveKinds.Work,
                ProgramRoles.Secretary, actor);
            Check(page.TotalRows == 1 && page.Events.Single().StudentNo == "233301066",
                "Geçmiş dönem salt okunur sorgulanır");
            Check(await service.RevertAsync(batch.Id, actor, "Kaynak dosya kurumca düzeltiliyor")
                  && !await db.Set<ProgramArchiveEvent>().AnyAsync(e => e.Active),
                "Parti gerekçeyle geri alınır; kayıt denetim iziyle saklanır");
            Check((await Stage("history-again.csv", validCsv)).Errors.Any(e => e.Message.Contains("SHA-256")),
                "Geri alınan aynı dosya bile sessizce yeniden içe alınmaz");
            var rawStage = await Stage("yerlestirme.xlsx", placementXlsx);
            Check(rawStage.ConfirmationToken is null && rawStage.RawRows.Count == 1
                  && !await db.Set<ProgramArchiveEvent>().AnyAsync(e => e.Active),
                "Kimliksiz kaynak Excel'i onay anahtarı ve etkin arşiv kaydı üretmez");
            var xlsxStage = await Stage("history.xlsx", validXlsx);
            Check(xlsxStage.ConfirmationToken is not null && xlsxStage.Errors.Count == 0,
                "Kimliği doğrulanmış Excel kaynağı onay önizlemesine girer");
            var xlsxBatch = await service.ConfirmAsync(xlsxStage.ConfirmationToken!, actor);
            Check(xlsxBatch.RowCount == 1
                  && await db.Set<ProgramArchiveEvent>().CountAsync(e => e.Active) == 1
                  && !await db.Plans.AnyAsync() && !await db.Attendance.AnyAsync(),
                "XLSX onayı yalnız tarihsel arşive yazar; güncel plan ve devamı değiştirmez");
            var xlsxDuplicate = await Stage("history-copy.xlsx", validXlsx);
            Check(xlsxDuplicate.ConfirmationToken is null
                  && xlsxDuplicate.Errors.Any(e => e.Message.Contains("SHA-256")),
                "XLSX kaynak özeti tekrar içe almayı engeller");
            ArchiveManualEntryInput Manual(string date, string number, string tc, string unit) => new()
            {
                Period = "2025-2026", Kind = ProgramArchiveKinds.Work, Date = date,
                StudentNo = number, TcNo = tc, StudentName = "Tarihsel Öğrenci",
                AcademicDepartment = "Bilgisayar Mühendisliği", WorkUnitName = unit,
                PlannedMinutes = "450", ActualMinutes = "420", SourceReference = "Arşiv defteri sayfa 2",
                SourceOwner = "Teknoloji Fakültesi arşivi",
                ColumnMeaning = "Tek tarihli çalışma ve kaynak dakikaları",
                ReliabilityNote = "Kurum arşiv defteriyle kimlik ve tarih doğrulandı"
            };
            var invalidManual = await service.StageManualAsync(
                Manual("2025-10-09", "233301067", "", "Örnek Birim"), actor);
            Check(invalidManual.ConfirmationToken is null
                  && invalidManual.Errors.Any(e => e.Message.Contains("T.C.")),
                "Tek kayıt kimliği eksikse önizleme onaya açılmaz");
            var otherUnitEntry = Manual("2025-10-09", "233301067", "10000000002", "Başka Birim");
            var manualPreview = await service.StageManualAsync(otherUnitEntry, actor);
            Check(manualPreview.Rows.Count == 1 && manualPreview.ConfirmationToken is not null
                  && await db.Set<ProgramArchiveEvent>().CountAsync(e => e.Active) == 1,
                "Tek kayıt girişi önce yalnız önizlenir");
            var manualBatch = await service.ConfirmAsync(manualPreview.ConfirmationToken!, actor);
            Check(manualBatch.RowCount == 1
                  && await db.Set<ProgramArchiveEvent>().CountAsync(e => e.Active) == 2
                  && !await db.Plans.AnyAsync() && !await db.Attendance.AnyAsync(),
                "Tek kayıt onayı yalnız tarihsel arşive ve denetim izine yazar");
            var manualDuplicate = await service.StageManualAsync(otherUnitEntry, actor);
            Check(manualDuplicate.ConfirmationToken is null
                  && manualDuplicate.Errors.Any(e => e.Message.Contains("SHA-256")),
                "Aynı tek kayıt tekrar onaylanamaz");
            var lateEntry = Manual("2025-11-01", "233301068", "10000000003", "Örnek Birim");
            var latePreview = await service.StageManualAsync(lateEntry, actor);
            await service.ConfirmAsync(latePreview.ConfirmationToken!, actor);

            await using var accountConnection = new SqliteConnection("Data Source=:memory:");
            await accountConnection.OpenAsync();
            await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(accountConnection).Options);
            await accounts.Database.EnsureCreatedAsync();
            var secretary = new SqlStaffEntity
            {
                Id = Guid.NewGuid(), Username = "archive-secretary@example.invalid", FullName = "Arşiv Sekreteri",
                Role = ProgramRoles.Secretary, Faculty = ProgramRoles.ProgramFaculty, IsActive = true
            };
            var unitStaff = new SqlStaffEntity
            {
                Id = Guid.NewGuid(), Username = "archive-unit@example.invalid", FullName = "Birim Sorumlusu",
                Role = ProgramRoles.UnitResponsible, Faculty = ProgramRoles.ProgramFaculty, IsActive = true
            };
            accounts.Staff.AddRange(secretary, unitStaff);
            await accounts.SaveChangesAsync();
            var ownUnit = new ProgramWorkUnit
            {
                Name = "Örnek Birim", Faculty = ProgramRoles.ProgramFaculty, Code = "ARCHIVE-OWN"
            };
            var otherUnit = new ProgramWorkUnit
            {
                Name = "Başka Birim", Faculty = ProgramRoles.ProgramFaculty, Code = "ARCHIVE-OTHER"
            };
            db.Units.AddRange(ownUnit, otherUnit);
            db.UnitStaffAssignments.Add(new ProgramUnitStaffAssignment
            {
                StaffId = unitStaff.Id, UnitId = ownUnit.Id, Role = ProgramRoles.UnitResponsible,
                Period = "2025-2026", From = new DateOnly(2025, 10, 8),
                Until = new DateOnly(2025, 10, 31)
            });
            await db.SaveChangesAsync();
            var scopedPage = await service.ReadPeriodAsync("2025-2026", ProgramArchiveKinds.Work,
                ProgramRoles.UnitResponsible, unitStaff.Id);
            Check(scopedPage.TotalRows == 1 && scopedPage.Events.Single().StudentNo == "233301066"
                  && scopedPage.Events.Single().TcNo == "" && scopedPage.Events.Single().SourceReference == ""
                  && scopedPage.Batches.Count == 0 && !scopedPage.CanManageArchive,
                "Birim sorumlusu yalnız tarihli kendi birimini görür; T.C. ve kaynak ayrıntısı gizlenir");
            var secretaryPage = await service.ReadPeriodAsync("2025-2026", ProgramArchiveKinds.Work,
                ProgramRoles.Secretary, secretary.Id);
            Check(secretaryPage.TotalRows == 3 && secretaryPage.CanManageArchive
                  && secretaryPage.Events.Any(e => e.WorkUnitName == "Başka Birim"),
                "Sekreter Teknoloji Fakültesi geçmişini tam kapsamda görür");
            async Task<ProgramArchiveController> Api(SqlStaffEntity staff)
            {
                var session = new MemorySession();
                session.SetString(LoginController.AdminSessionKey, "true");
                session.SetString("StaffId", staff.Id.ToString());
                var access = new ProgramAccess(accounts, db);
                Check(await access.Load(session), $"{staff.Role} oturumu yüklendi");
                return new ProgramArchiveController(db, access,
                    new FrozenClock(new DateTimeOffset(2026, 11, 22, 12, 0, 0, TimeSpan.FromHours(3))),
                    new EphemeralDataProtectionProvider(),
                    new TestArchiveEnvironment { ContentRootPath = baseFolder })
                {
                    ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = session } }
                };
            }
            var secretaryApi = await Api(secretary);
            var unitApi = await Api(unitStaff);
            Check(secretaryApi.Template() is FileContentResult,
                "Yalnız sekreter şablonu alabilir");
            Check(secretaryApi.ExcelTemplate() is FileContentResult
                  && unitApi.ExcelTemplate() is StatusCodeResult { StatusCode: 403 },
                "Excel şablonunu yalnız yetkili sekreter indirebilir");
            Check(unitApi.Template() is StatusCodeResult { StatusCode: 403 }
                  && await unitApi.ManualPreview(otherUnitEntry) is StatusCodeResult { StatusCode: 403 }
                  && await unitApi.Revert(xlsxBatch.Id, "Geri alma isteği") is StatusCodeResult { StatusCode: 403 },
                "Birim sorumlusu içe aktarma, tek kayıt ve geri alma işlemlerini yapamaz");
            var unitView = await unitApi.Index("2025-2026", ProgramArchiveKinds.Work) as ViewResult;
            Check(unitView?.Model is ProgramArchivePageViewModel { TotalRows: 1, CanManageArchive: false },
                "Birim sorumlusu salt okunur kapsamlı arşiv ekranını açabilir");
        }
        finally
        {
            var allowedRoot = Path.GetFullPath(Path.Combine(Environment.CurrentDirectory,
                "Verification", "TestArtifacts")) + Path.DirectorySeparatorChar;
            if (!baseFolder.StartsWith(allowedRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Test arşivi çalışma alanı dışına çıktı.");
            Directory.Delete(baseFolder, recursive: true);
        }
        Console.WriteLine($"RESULT: {checks} archive-import checks passed.");
    }

    private static byte[] Xlsx(IReadOnlyList<string> headers, string[] row, bool formula = false)
    {
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook))
        {
            var workbook = document.AddWorkbookPart();
            workbook.Workbook = new Workbook();
            var worksheet = workbook.AddNewPart<WorksheetPart>();
            var data = new SheetData();
            void AddRow(uint number, IReadOnlyList<string> values)
            {
                var line = new Row { RowIndex = number };
                for (var index = 0; index < values.Count; index++)
                {
                    var cell = new Cell
                    {
                        CellReference = $"{(char)('A' + index)}{number}",
                        DataType = CellValues.InlineString,
                        InlineString = new InlineString(new Text(values[index]))
                    };
                    if (formula && number == 2 && index == 10)
                        cell.CellFormula = new CellFormula("A1");
                    line.Append(cell);
                }
                data.Append(line);
            }
            AddRow(1, headers);
            AddRow(2, row);
            worksheet.Worksheet = new Worksheet(data);
            workbook.Workbook.Append(new Sheets(new Sheet
            {
                Id = workbook.GetIdOfPart(worksheet), SheetId = 1, Name = "Archive"
            }));
            worksheet.Worksheet.Save();
            workbook.Workbook.Save();
        }
        return stream.ToArray();
    }

    private sealed class TestArchiveEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "Verification";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
