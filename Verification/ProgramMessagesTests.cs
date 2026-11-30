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

internal static class ProgramMessagesTests
{
    public static async Task Run(Action<bool, string> check)
    {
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
        await accounts.Database.ExecuteSqlRawAsync("CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var today = ProgramRules.Today(TimeProvider.System.GetUtcNow());
        var student1 = new ProgramStudent { TcNo = "10000002001", StudentNo = "233301201", Name = "Mesaj Öğrenci 1",
            Faculty = ProgramRoles.ProgramFaculty, Department = "Bilgisayar", Email = "mesaj1@example.invalid" };
        var student2 = new ProgramStudent { TcNo = "10000002002", StudentNo = "233301202", Name = "Mesaj Öğrenci 2",
            Faculty = student1.Faculty, Department = student1.Department, Email = "mesaj2@example.invalid" };
        var foreign = new ProgramStudent { TcNo = "10000002003", StudentNo = "233301203", Name = "Yabancı Fakülte",
            Faculty = "Fen Fakültesi", Department = "Fizik", Email = "mesaj3@example.invalid" };
        var period1 = new Participation { Student = student1, Start = today.AddDays(-10) };
        var period2 = new Participation { Student = student2, Start = today.AddDays(-10) };
        var foreignPeriod = new Participation { Student = foreign, Start = today.AddDays(-10) };
        db.Participations.AddRange(period1, period2, foreignPeriod);
        var upper1 = new ProgramWorkUnit { Faculty = student1.Faculty, Name = "Mesaj üst birim 1", Code = "MSG-U1" };
        var child1 = new ProgramWorkUnit { Faculty = student1.Faculty, Name = "Mesaj alt birim 1", Code = "MSG-C1", ParentUnit = upper1 };
        var upper2 = new ProgramWorkUnit { Faculty = student1.Faculty, Name = "Mesaj üst birim 2", Code = "MSG-U2" };
        db.Units.AddRange(upper1, child1, upper2);
        var ownPlan = new MonthlyPlan { Participation = period1, Year = today.Year, Month = today.Month };
        var otherPlan = new MonthlyPlan { Participation = period2, Year = today.Year, Month = today.Month };
        db.Plans.AddRange(ownPlan, otherPlan);
        await db.SaveChangesAsync();

        var secretary = Staff("secretary", ProgramRoles.Secretary);
        var unit1 = Staff("unit1", ProgramRoles.UnitResponsible);
        var worker1 = Staff("worker1", ProgramRoles.ResponsibleStaff);
        var unit2 = Staff("unit2", ProgramRoles.UnitResponsible);
        var worker2 = Staff("worker2", ProgramRoles.ResponsibleStaff);
        SqlStaffEntity Staff(string name, string role) => new() { Id = Guid.NewGuid(),
            Username = name + "@selcuk.edu.tr", FullName = name, Faculty = ProgramRoles.ProgramFaculty,
            Role = role, IsActive = true };
        accounts.Staff.AddRange(secretary, unit1, worker1, unit2, worker2);
        var studentAccount1 = StudentAccount(student1);
        var studentAccount2 = StudentAccount(student2);
        var foreignAccount = StudentAccount(foreign);
        SqlStudentEntity StudentAccount(ProgramStudent student) => new() { Id = Guid.NewGuid(),
            TcNo = student.TcNo, StudentNo = student.StudentNo, StudentEmail = student.Email,
            Faculty = student.Faculty, FirstName = student.Name, LastName = "" };
        accounts.Students.AddRange(studentAccount1, studentAccount2, foreignAccount);
        foreach (var (account, student) in new[] { (studentAccount1, student1),
                     (studentAccount2, student2), (foreignAccount, foreign) })
            accounts.AccountLinks.Add(new StudentAccountLink { AccountId = account.Id,
                ProgramStudentId = student.Id, MemberId = Guid.NewGuid() });
        await accounts.SaveChangesAsync();

        var from = today.AddDays(-2);
        db.StudentUnitAssignments.AddRange(
            new ProgramStudentUnitAssignment { ParticipationId = period1.Id, UnitId = child1.Id,
                Kind = "Actual", From = from, AssignedBy = secretary.Id },
            new ProgramStudentUnitAssignment { ParticipationId = period1.Id, UnitId = upper2.Id,
                Kind = "Initial", From = from, AssignedBy = secretary.Id },
            new ProgramStudentUnitAssignment { ParticipationId = period2.Id, UnitId = upper2.Id,
                Kind = "Actual", From = from, AssignedBy = secretary.Id });
        db.UnitStaffAssignments.AddRange(
            Assignment(upper1.Id, unit1.Id, ProgramRoles.UnitResponsible),
            Assignment(child1.Id, worker1.Id, ProgramRoles.ResponsibleStaff),
            Assignment(upper2.Id, unit2.Id, ProgramRoles.UnitResponsible),
            Assignment(upper2.Id, worker2.Id, ProgramRoles.ResponsibleStaff));
        ProgramUnitStaffAssignment Assignment(Guid unitId, Guid staffId, string role) => new()
        { UnitId = unitId, StaffId = staffId, Role = role, Period = "2026-2027", From = from, AssignedBy = secretary.Id };
        await db.SaveChangesAsync();

        async Task<(ProgramMessagesController Controller, ProgramAccess Access)> Api(Guid accountId, bool staff)
        {
            var session = new MemorySession();
            if (staff)
            {
                session.SetString(LoginController.AdminSessionKey, "true");
                session.SetString("StaffId", accountId.ToString());
            }
            else session.SetString(IskurController.StudentIdKey, accountId.ToString());
            var access = new ProgramAccess(accounts, db);
            check(await access.Load(session), "Mesaj aktör oturumu doğrulandı");
            var controller = new ProgramMessagesController(db, accounts, access, TimeProvider.System)
                { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = session } } };
            controller.TempData = new TempDataDictionary(controller.HttpContext, new FakeTempData());
            return (controller, access);
        }

        var (studentController, studentAccess) = await Api(studentAccount1.Id, false);
        var studentDestinations = await ProgramMessageRecipients.ForActorAsync(db, accounts, studentAccess, today);
        check(studentDestinations.Any(d => d.RecipientId == secretary.Id) &&
            studentDestinations.Any(d => d.RecipientId == unit1.Id) &&
            studentDestinations.Any(d => d.RecipientId == worker1.Id),
            "Öğrenci tarihli sekreter, birim sorumlusu ve sorumlu personeli seçebilir");
        check(studentDestinations.All(d => d.RecipientId != unit2.Id && d.RecipientId != worker2.Id),
            "Fiili atama varken eski ilk birimin personeli mesaj alıcısı olamaz");
        var workerDestination = studentDestinations.Single(d => d.RecipientId == worker1.Id);
        check(await studentController.Send(workerDestination.Key, "Çalışma planı", "Yarınki görev için bilgi rica ederim.",
            "Plan", ownPlan.Id) is RedirectToActionResult,
            "Öğrenci kendi planıyla ilgili sorumlu personele mesaj gönderir");
        check(await db.Set<ProgramMessage>().CountAsync() == 1 &&
            await db.Audits.AnyAsync(a => a.Action == "Program mesajı gönderildi" &&
                !a.Detail.Contains("Yarınki görev")),
            "Mesaj ve içerik taşımayan denetim kaydı birlikte saklanır");
        check(await studentController.Send(workerDestination.Key, "Yanlış kayıt", "Bu kayıt başka öğrenciye ait.",
            "Plan", otherPlan.Id) is BadRequestObjectResult && await db.Set<ProgramMessage>().CountAsync() == 1,
            "Başka öğrencinin ilgili kayıt kimliği gizli POST ile kullanılamaz");
        var forged = ProgramMessageRecipients.Key(ProgramRoles.UnitResponsible, unit2.Id, period1.Id, upper2.Id);
        check(await studentController.Send(forged, "Yetkisiz alıcı", "Gönderilmemelidir") is StatusCodeResult { StatusCode: 403 }
            && await db.Set<ProgramMessage>().CountAsync() == 1,
            "Alıcı GUID'i gönderim anında tekrar doğrulanır");

        var (workerController, workerAccess) = await Api(worker1.Id, true);
        var incoming = (await workerController.Index() as ViewResult)?.Model as ProgramMessagesPage;
        check(incoming?.Items.Count == 1 && incoming.Items[0].Incoming,
            "Sorumlu personel gelen mesajı yalnız kendi kutusunda görür");
        var messageId = await db.Set<ProgramMessage>().Select(m => m.Id).SingleAsync();
        var outOfScope = new ProgramMessage
        {
            Faculty = ProgramRoles.ProgramFaculty, SenderId = studentAccount2.Id,
            SenderRole = ProgramRoles.Student, RecipientId = worker1.Id,
            RecipientRole = ProgramRoles.ResponsibleStaff,
            ParticipationId = period2.Id, UnitId = upper2.Id,
            Subject = "Başka birimin mesajı", Body = "Bu birime erişim yok",
            SentAt = TimeProvider.System.GetUtcNow()
        };
        db.Messages.Add(outOfScope);
        var stored = await db.Messages.SingleAsync(m => m.Id == messageId);
        stored.Body += " T.C. 10000002001 IBAN TR123456789012345678901234";
        await db.SaveChangesAsync();
        incoming = (await workerController.Index() as ViewResult)?.Model as ProgramMessagesPage;
        check(incoming?.Items.Count == 1 && incoming.Items[0].Message.Id == messageId &&
            !incoming.Items[0].Message.Body.Contains("10000002001", StringComparison.Ordinal) &&
            !incoming.Items[0].Message.Body.Contains("TR123456789012345678901234", StringComparison.Ordinal),
            "MVC kutusu tarihli yetki dışı mesajı gizler ve kimlik/IBAN'ı maskeler");
        check(await workerController.MarkRead(outOfScope.Id) is NotFoundResult &&
            await db.Messages.AsNoTracking().AnyAsync(m => m.Id == outOfScope.Id && m.ReadAt == null),
            "MVC okundu işlemi tarihli yetki dışı mesajı değiştiremez");
        check(await studentController.MarkRead(messageId) is NotFoundResult,
            "Gönderen alıcının okundu bilgisini değiştiremez");
        check(await workerController.MarkRead(messageId) is RedirectToActionResult &&
            await db.Set<ProgramMessage>().AnyAsync(m => m.Id == messageId && m.ReadAt != null),
            "Yalnız alıcı mesajı okundu olarak işaretler");
        var readAuditCount = await db.Audits.CountAsync(a => a.Action == "Program mesajı okundu");
        check(await workerController.MarkRead(messageId) is RedirectToActionResult &&
            await db.Audits.CountAsync(a => a.Action == "Program mesajı okundu") == readAuditCount,
            "Tekrarlanan MVC okundu isteği ikinci denetim kaydı üretmez");
        var workerDestinations = await ProgramMessageRecipients.ForActorAsync(db, accounts, workerAccess, today);
        check(workerDestinations.Any(d => d.RecipientId == studentAccount1.Id) &&
            workerDestinations.Any(d => d.RecipientId == unit1.Id) &&
            workerDestinations.All(d => d.RecipientId != studentAccount2.Id && d.RecipientId != unit2.Id),
            "Sorumlu personel yalnız bağlı öğrenci ve birim sorumlusuyla görüşür");

        var (unitController, unitAccess) = await Api(unit1.Id, true);
        var unitDestinations = await ProgramMessageRecipients.ForActorAsync(db, accounts, unitAccess, today);
        check(unitDestinations.Any(d => d.RecipientId == worker1.Id) &&
            unitDestinations.Any(d => d.RecipientId == studentAccount1.Id) &&
            unitDestinations.All(d => d.RecipientId != worker2.Id && d.RecipientId != studentAccount2.Id),
            "Birim sorumlusu yalnız alt birimi ve kendi öğrencisini görür");
        check(await unitController.Send(forged, "Yanlış birim", "Gönderilmemelidir") is StatusCodeResult { StatusCode: 403 },
            "Birim sorumlusu gizli POST ile başka birime mesaj gönderemez");

        var (secretaryController, secretaryAccess) = await Api(secretary.Id, true);
        var secretaryDestinations = await ProgramMessageRecipients.ForActorAsync(db, accounts, secretaryAccess, today);
        check(secretaryDestinations.Any(d => d.RecipientId == studentAccount1.Id) &&
            secretaryDestinations.Any(d => d.RecipientId == studentAccount2.Id) &&
            secretaryDestinations.All(d => d.RecipientId != foreignAccount.Id),
            "Sekreter yalnız Teknoloji Fakültesi programına mesaj yazabilir");
        var oldAssignments = await db.StudentUnitAssignments
            .Where(a => a.ParticipationId == period1.Id).ToListAsync();
        db.StudentUnitAssignments.RemoveRange(oldAssignments);
        period1.UnitId = child1.Id;
        await db.SaveChangesAsync();
        var legacyDestinations = await ProgramMessageRecipients.ForActorAsync(db, accounts,
            studentAccess, today);
        check(legacyDestinations.Any(d => d.RecipientId == unit1.Id) &&
            legacyDestinations.Any(d => d.RecipientId == worker1.Id) &&
            legacyDestinations.All(d => d.RecipientId != unit2.Id && d.RecipientId != worker2.Id),
            "Tarihli ataması olmayan eski UnitId kaydı öğrenciyi güncel birim personeline ulaştırır");
        var legacyWorkerDestinations = await ProgramMessageRecipients.ForActorAsync(db, accounts,
            workerAccess, today);
        check(legacyWorkerDestinations.Any(d => d.RecipientId == studentAccount1.Id &&
            d.UnitId == child1.Id),
            "Sorumlu personel eski UnitId kaydındaki öğrenciye birim bağlamıyla yazabilir");
        worker1.Role = ProgramRoles.UnitResponsible;
        await accounts.SaveChangesAsync();
        var changedRoleDestinations = await ProgramMessageRecipients.ForActorAsync(db, accounts,
            studentAccess, today);
        check(changedRoleDestinations.All(d => d.RecipientId != worker1.Id),
            "Güncel rolü tarihli birim atamasıyla uyuşmayan personel alıcı olmaz");
        var foreignAccess = new ProgramAccess(accounts, db);
        var foreignSession = new MemorySession();
        foreignSession.SetString(IskurController.StudentIdKey, foreignAccount.Id.ToString());
        check(!await foreignAccess.Load(foreignSession),
            "Diğer fakülte öğrencisi program mesaj kutusuna giriş yapamaz");
    }

    private sealed class FakeTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
