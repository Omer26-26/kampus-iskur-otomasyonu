using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;
using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

static class MemberImportTests
{
    public static async Task Run()
    {
        var checks = 0;
        void Check(bool ok, string name) { if (!ok) throw new Exception(name); Console.WriteLine("PASS " + name); checks++; }
        using var stream = new MemoryStream();
        stream.Write(MemberImportTemplate.Build()); stream.Position = 0;
        using (var book = SpreadsheetDocument.Open(stream, true))
        {
            var issues = new OpenXmlValidator().Validate(book).ToList(); Check(issues.Count == 0, "Excel şablonu geçerli OpenXML: " + string.Join("; ", issues.Select(e => e.Description)));
            var sheet = book.WorkbookPart!.WorksheetParts.Single();
            var row = sheet.Worksheet!.GetFirstChild<SheetData>()!.Elements<Row>().Skip(1).First();
            var values = new[] { "Test", "Öğrenci", "10000000001", "233301033", "", "Bilgisayar", "05001234567" };
            var cells = row.Elements<Cell>().ToArray();
            Check(cells.All(c => c.StyleIndex?.Value == 1), "Giriş alanları metin biçiminde");
            for (var i = 0; i < values.Length; i++) { cells[i].DataType = CellValues.InlineString; cells[i].InlineString = new InlineString(new Text(values[i])); }
            sheet.Worksheet.Save();
        }
        stream.Position = 0;
        var rows = MemberImportReader.Read(stream, ".xlsx", "Teknoloji Fakültesi");
        Check(rows.Count == 1 && rows[0].Row == 2, "Şablondaki boş satırlar atlanır");
        Check(rows[0].Member.Phone == "05001234567" && rows[0].Member.StudentNo == "233301033", "Telefon ve öğrenci numarası korunur");
        Check(rows[0].Member.Faculty == "Teknoloji Fakültesi", "Boş fakülte yetkilinin fakültesinden alınır");
        using (var book = SpreadsheetDocument.Open(stream, true))
        {
            var cell = book.WorkbookPart!.WorksheetParts.Single().Worksheet!.Descendants<Cell>().First(c => c.CellReference == "A2");
            cell.CellFormula = new CellFormula("1+1"); book.WorkbookPart.WorksheetParts.Single().Worksheet!.Save();
        }
        stream.Position = 0;
        try { MemberImportReader.Read(stream, ".xlsx", "Teknoloji Fakültesi"); throw new Exception("Formula accepted"); }
        catch (InvalidDataException) { Check(true, "Formül içeren dosya reddedilir"); }
        await using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await accounts.Database.EnsureCreatedAsync();
        foreach (var (role, title, active, allowed) in new[] {
            ("FACULTY", "Dekan", true, true), ("FACULTY", "Fakülte sekreteri", true, true),
            ("SUPER", "", true, true), ("FACULTY", "Diğer", true, false),
            ("HEAD", "Dekan", true, false), ("ADVISOR", "Dekan", true, false), ("FACULTY", "Dekan", false, false) })
        {
            var staff = new SqlStaffEntity { Id=Guid.NewGuid(), Username=Guid.NewGuid().ToString(), FullName="Test", Role=role, Title=title, Faculty="Teknoloji Fakültesi", Department="Test", IsActive=active, PasswordHash="test", PasswordSalt="test" };
            accounts.Staff.Add(staff); await accounts.SaveChangesAsync();
            var session = new MemorySession(); session.SetString(LoginController.AdminSessionKey,"true"); session.SetString("StaffId",staff.Id.ToString()); session.SetString(LoginController.AdminRoleKey,role); session.SetString(LoginController.AdminFacultyKey,staff.Faculty);
            var controller = new UyelerController(null!,null!,null!,new ProgramAccess(accounts),accounts) { ControllerContext=new(){HttpContext=new DefaultHttpContext { Session=session }} };
            var get = await controller.Import(); var post = await controller.Import(null); var template = await controller.ImportTemplate();
            Check(allowed ? get is ViewResult && post is ViewResult && template is FileContentResult : new[]{get,post,template}.All(r=>r is StatusCodeResult{StatusCode:403}), $"{role}/{title}/aktif={active}: ekran, yükleme ve şablon yetkisi");
            if (allowed && role == "FACULTY")
            {
                session.SetString(LoginController.AdminFacultyKey,"Fen Fakültesi");
                Check(await controller.Import(null) is StatusCodeResult{StatusCode:403}, "Eski veya farklı fakülte oturumu reddedilir");
            }
        }
        Console.WriteLine($"RESULT: {checks} import checks passed.");
    }
}
