using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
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

static class AccountingFlowTests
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
        const string syntheticIban = "TR38999991TESTACCOUNT00001";
        Check(TurkishIban.IsValid(syntheticIban)
              && TurkishIban.IsValid("TR38 9999 91TE STAC COUN T000 01"),
            "Geçerli alfanümerik TR IBAN ve boşluklu yazımı kabul edilir");
        Check(!TurkishIban.IsValid("TR39999991TESTACCOUNT00001")
              && !TurkishIban.IsValid("TR" + new string('1', 24)),
            "Yanlış kontrol basamağı ve yalnız şekle uyan sahte IBAN reddedilir");
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        await using var accountConnection = new SqliteConnection("Data Source=:memory:");
        await accountConnection.OpenAsync();
        await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(accountConnection).Options);
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync("CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var secretary = new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = "accounting-secretary@example.invalid", FullName = "Ay Sonu Sekreteri",
            Role = ProgramRoles.Secretary, Faculty = ProgramRoles.ProgramFaculty, IsActive = true
        };
        var responsible = new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = "accounting-staff@example.invalid", FullName = "Birim Personeli",
            Role = ProgramRoles.ResponsibleStaff, Faculty = ProgramRoles.ProgramFaculty, IsActive = true
        };
        var unitRole = new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = "accounting-unit@example.invalid", FullName = "Birim Sorumlusu",
            Role = ProgramRoles.UnitResponsible, Faculty = ProgramRoles.ProgramFaculty, IsActive = true
        };
        accounts.Staff.AddRange(secretary, responsible, unitRole);
        await accounts.SaveChangesAsync();

        var student = new ProgramStudent
        {
            Name = "Muhasebe Öğrencisi", StudentNo = "233301077", TcNo = "10000000007",
            Email = "accounting-student@example.invalid", Faculty = ProgramRoles.ProgramFaculty,
            Department = "Bilgisayar Mühendisliği", Iban = syntheticIban,
            IbanOwnerName = "Muhasebe Öğrencisi", IbanVerificationStatus = "Unverified"
        };
        var participation = new Participation { Student = student, Start = new(2026, 1, 1) };
        var unit = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty, Name = "Test Laboratuvarı", Active = true };
        var d5 = new PlannedDay { Date = new(2026, 10, 5), Hours = 7.5m };
        var d6 = new PlannedDay { Date = new(2026, 10, 6), Hours = 7.5m };
        var d7 = new PlannedDay { Date = new(2026, 10, 7), Hours = 7.5m };
        db.Participations.Add(participation);
        db.Units.Add(unit);
        db.Plans.Add(new MonthlyPlan
        {
            Participation = participation, Year = 2026, Month = 10, State = "Onaylandı", Days = [d5, d6, d7]
        });
        db.Set<ProgramStudentUnitAssignment>().Add(new()
        {
            Participation = participation, Unit = unit, Kind = "Actual", From = new(2026, 10, 1), AssignedBy = secretary.Id
        });
        db.Set<ProgramUnitStaffAssignment>().Add(new()
        {
            Unit = unit, StaffId = responsible.Id, Role = ProgramRoles.ResponsibleStaff,
            Period = "2026-2027", From = new(2026, 10, 1), AssignedBy = secretary.Id
        });
        db.Attendance.AddRange(
            new ProgramAttendance { PlannedDay = d5, State = "Corrected", Hours = 7m,
                CorrectedBy = responsible.Id, Reason = "Yüz yüze doğrulandı" },
            new ProgramAttendance { PlannedDay = d6, State = "Evidence", Hours = 0m,
                At = new DateTimeOffset(2026, 10, 6, 8, 45, 0, TimeSpan.FromHours(3)),
                CheckoutAt = new DateTimeOffset(2026, 10, 6, 16, 45, 0, TimeSpan.FromHours(3)),
                Reason = "QR kanıtı" });
        db.Leaves.Add(new ProgramLeave
        {
            Participation = participation, Start = d7.Date, End = d7.Date,
            State = "Onaylandı", Type = "İzin", Days = 1m, Reason = "Örnek izin"
        });
        var education = new ProgramTraining
        {
            Faculty = ProgramRoles.ProgramFaculty, Date = new(2026, 10, 8),
            Title = "Ortak eğitim", CreatedBy = secretary.Id
        };
        db.Set<ProgramTraining>().Add(education);
        db.Set<TrainingAttendance>().Add(new()
        {
            Training = education, Participation = participation,
            VerifiedBy = secretary.Id, VerifiedAt = new DateTimeOffset(2026, 10, 8, 14, 0, 0, TimeSpan.FromHours(3))
        });
        await db.SaveChangesAsync();

        var clock = new FrozenClock(new DateTimeOffset(2026, 11, 22, 12, 0, 0, TimeSpan.FromHours(3)));
        var service = new ProgramAccountingService(db, accounts, clock);
        var blocked = await service.PreviewAsync(2026, 10);
        Check(!blocked.CanLock && blocked.Issues.Any(i => i.Message.Contains("QR kanıtı"))
              && blocked.Issues.Any(i => i.Message.Contains("IBAN")),
            "Açık QR ve doğrulanmamış IBAN kapanışı engeller");
        var currentMonth = await service.PreviewAsync(2026, 11);
        Check(currentMonth.Issues.Any(i => i.Message.Contains("Ay bitmeden")),
            "Henüz bitmemiş ay kilitlenemez");
        var secretarySession = new MemorySession();
        secretarySession.SetString(LoginController.AdminSessionKey, "true");
        secretarySession.SetString("StaffId", secretary.Id.ToString());
        var secretaryAccess = new ProgramAccess(accounts, db, clock);
        Check(await secretaryAccess.Load(secretarySession), "IBAN kontrolü için sekreter oturumu yüklendi");
        var ibanController = new ProgramIbanController(db, secretaryAccess, clock)
        {
            ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = secretarySession } }
        };
        ibanController.TempData = new TempDataDictionary(ibanController.HttpContext, new MemoryTempData());
        student.Iban = "TR39999991TESTACCOUNT00001";
        await db.SaveChangesAsync();
        Check(await ibanController.Verify(student.Id, "Banka kaydı", "Hesap ayrıntısı kontrol edildi", true, true)
              is ConflictObjectResult && student.IbanVerificationStatus == "Unverified",
            "Kontrol basamakları hatalı IBAN yetkili tarafından doğrulanamaz");
        student.Iban = syntheticIban;
        await db.SaveChangesAsync();
        Check(await ibanController.Verify(student.Id, "Banka kaydı", "Sanal hesap olduğu görüldü", true, false)
              is RedirectToActionResult && student.IbanVerificationStatus == "Rejected",
            "Sanal hesap işaretlenen IBAN reddedilir");
        Check(await ibanController.Verify(student.Id, "Banka hesap sahibi ve hesap türü teyidi",
                  "Hesap sahibi ve hesap türü kontrol edildi", true, true)
              is RedirectToActionResult && student.IbanVerificationStatus == "Verified"
              && student.IbanVerifiedBy == secretary.Id && db.IbanChanges.Count() == 2,
            "Kanıt kaynağı ve aktörle doğrulanan IBAN denetim geçmişine yazılır");
        var evidence = await db.Attendance.SingleAsync(a => a.PlannedDayId == d6.Id);
        evidence.State = "Corrected";
        evidence.Hours = 4m;
        evidence.CorrectedBy = responsible.Id;
        evidence.Reason = "Gerçek 4 saat doğrulandı";
        student.Department = "=1+1";
        await db.SaveChangesAsync();

        var ready = await service.PreviewAsync(2026, 10);
        Check(ready.CanLock && ready.Rows.Count == 1, "Giderilen kontrollerden sonra geçmiş ay kilitlenebilir");
        var row = ready.Rows.Single();
        Check(row.VerifiedWorkDates == 2 && row.VerifiedWorkMinutes == 660
              && row.VerifiedTrainingDates == 1 && row.LeaveDates == 1,
            "Gerçek 11 saat, bir eğitim ve bir izin ayrı hesaplanır");
        Check(row.Days.Single(d => d.Date == d7.Date).WorkCode == "İ"
              && row.Days.Single(d => d.Date == education.Date).TrainingVerified,
            "1/İ/G günlük kodu ve eğitim işareti birbirinden ayrıdır");
        Check(row.Amount is null && !row.PaymentReady
              && row.ControlState.Contains("Eğitim ücretlendirmesi"),
            "Eğitim ücreti bilinmeden tutar ve ödeme hazır durumu üretilmez");

        var v1 = await service.LockAsync(2026, 10, "Günlük sonuçlar ve IBAN kontrol edildi", secretary.Id);
        Check(v1.Version == 1 && await db.Set<ProgramMonthlyCloseRow>().CountAsync() == 1,
            "İlk kilitli puantaj bir sürüm ve öğrenci-ay satırı oluşturur");
        var csv = await service.CsvAsync(v1.Id);
        var csvText = Encoding.UTF8.GetString(csv!.Value.Csv);
        Check(csvText.Contains(student.TcNo) && csvText.Contains("2026-10-05:1")
              && csvText.Contains("2026-10-07:İ") && csvText.Contains("2026-10-08")
              && csvText.Contains("Eğitim ücretlendirmesi bekliyor"),
            "Muhasebe CSV T.C., günlük kodları ve eğitimi kilitli sürümden alır");
        var csvLines = csvText.TrimStart('\uFEFF').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        var csvHeaders = csvLines[0].Split(';');
        var activityColumn = Array.IndexOf(csvHeaders, "\"Ödemeye Esas Toplam (Doğrulanmış Farklı Tarih)\"");
        Check(activityColumn >= 0 && csvLines[1].Split(';')[activityColumn] == "\"3\"",
            "Muhasebe CSV çalışma ve eğitimi doğrulanmış üç farklı tarih olarak özetler");
        Check(csvText.Contains("\"'=1+1\""),
            "Kilitli muhasebe CSV kişisel metinlerde formül çalıştırmaz");
        Check(csv!.Value.Close.Rows.Single().Amount is null
              && !csv!.Value.Close.Rows.Single().PaymentReady,
            "Kilitli CSV satırında ödeme tutarı ve hazır işareti yoktur");
        using (var workbook = SpreadsheetDocument.Open(
                   new MemoryStream(ProgramAccountingWorkbook.Build(csv!.Value.Close)), false))
        {
            var excelRows = workbook.WorkbookPart!.WorksheetParts.Single().Worksheet!
                .Descendants<Row>().Select(r => r.Descendants<Cell>()
                    .Select(c => c.InlineString?.Text?.Text ?? "").ToArray()).ToArray();
            Check(excelRows.Length == 2 && excelRows[0][3] == "T.C."
                  && excelRows[1][3] == student.TcNo && excelRows[1][14] == "3",
                "Yetkili Excel kilitli sürümden T.C. ve farklı etkinlik tarihi toplamını alır");
        }
        var sameSourceRejected = false;
        try { await service.LockAsync(2026, 10, "Aynı kaynak tekrar kilitleniyor", secretary.Id); }
        catch (InvalidDataException) { sameSourceRejected = true; }
        Check(sameSourceRejected, "Değişmeyen kaynak için aynı ay yeniden sürümlenmez");

        evidence.Hours = 5m;
        evidence.Reason = "Gerekçeli gerçek 5 saat düzeltmesi";
        await db.SaveChangesAsync();
        var v2 = await service.LockAsync(2026, 10, "Gerçek çalışma süresi düzeltildi", secretary.Id);
        var historical = await db.Set<ProgramMonthlyClose>().Include(c => c.Rows)
            .SingleAsync(c => c.Id == v1.Id);
        Check(v2.Version == 2 && v2.PreviousVersionId == v1.Id
              && historical.Rows.Single().VerifiedWorkMinutes == 660
              && v2.Rows.Single().VerifiedWorkMinutes == 720,
            "Düzeltme yeni sürüm açar; eski puantaj değişmeden kalır");

        db.Set<TrainingExcuse>().Add(new TrainingExcuse
        {
            TrainingId = education.Id, ParticipationId = participation.Id,
            Explanation = "Önce mazeret bildirilmiş, sonradan katılım doğrulanmış"
        });
        await db.SaveChangesAsync();
        var revisedEducation = await service.PreviewAsync(2026, 10);
        Check(revisedEducation.Rows.Single().VerifiedTrainingDates == 1
              && revisedEducation.Rows.Single().TrainingExcuseDates == 0,
            "Doğrulanmış eğitim tarihi aynı gün mazeret olarak ikinci kez sayılmaz");

        var legacyLeave = new ProgramLeave
        {
            ParticipationId = participation.Id, Start = d6.Date, End = d6.Date,
            State = "Onaylandı", Type = "Sağlık raporu", Days = 1m,
            Reason = "Eski tür, manuel mutabakat gerekli"
        };
        db.Leaves.Add(legacyLeave);
        await db.SaveChangesAsync();
        var unresolvedLegacy = await service.PreviewAsync(2026, 10);
        Check(!unresolvedLegacy.CanLock
              && unresolvedLegacy.Issues.Any(issue => issue.Message.Contains("eski veya farklı izin türü"))
              && unresolvedLegacy.Rows.Single().Days.Single(d => d.Date == d6.Date).WorkCode == "1",
            "Eski izin türü kendiliğinden normal izin koduna veya 140 gün indirimine dönüşmez");
        db.Leaves.Remove(legacyLeave);
        await db.SaveChangesAsync();

        var additionalDates = Enumerable.Range(0, 260)
            .Select(offset => new DateOnly(2026, 1, 1).AddDays(offset))
            .Where(date => date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            .Take(138).ToArray();
        foreach (var group in additionalDates.GroupBy(date => (date.Year, date.Month)))
            db.Plans.Add(new MonthlyPlan
            {
                Participation = participation, Year = group.Key.Year, Month = group.Key.Month,
                State = "Onaylandı",
                Days = group.Select(date => new PlannedDay { Date = date, Hours = 7.5m }).ToList()
            });
        await db.SaveChangesAsync();
        var overLimit = await service.PreviewAsync(2026, 10);
        Check(!overLimit.CanLock && overLimit.Issues.Any(issue => issue.Message.Contains("140")),
            "140 tarih sınırı aşılırsa ay kapanışı engellenir");

        var session = new MemorySession();
        session.SetString(LoginController.AdminSessionKey, "true");
        session.SetString("StaffId", unitRole.Id.ToString());
        var unitAccess = new ProgramAccess(accounts, db);
        Check(await unitAccess.Load(session), "Birim sorumlusu oturumu yüklendi");
        var unitApi = new ProgramAccountingController(db, accounts, unitAccess, clock)
        {
            ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = session } }
        };
        Check(await unitApi.Index(2026, 10, null) is StatusCodeResult { StatusCode: 403 }
              && await unitApi.Csv(v1.Id) is StatusCodeResult { StatusCode: 403 }
              && await unitApi.Excel(v1.Id) is StatusCodeResult { StatusCode: 403 },
            "Birim sorumlusu T.C. içeren muhasebe ve kapanışa erişemez");

        var studentAccount = new SqlStudentEntity
        {
            Id = Guid.NewGuid(), StudentNo = student.StudentNo, TcNo = student.TcNo,
            StudentEmail = student.Email, Password = StudentPassword.Hash("FixturePassword"),
            FirstName = "Muhasebe", LastName = "Öğrencisi", Faculty = ProgramRoles.ProgramFaculty,
            Department = student.Department
        };
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink
        {
            AccountId = studentAccount.Id, ProgramStudentId = student.Id, MemberId = Guid.NewGuid()
        });
        await accounts.SaveChangesAsync();
        var studentSession = new MemorySession();
        studentSession.SetString(IskurController.StudentIdKey, studentAccount.Id.ToString());
        var studentAccess = new ProgramAccess(accounts, db, clock);
        Check(await studentAccess.Load(studentSession), "IBAN beyanı için öğrenci oturumu yüklendi");
        var studentIbanApi = new ProgramIbanController(db, studentAccess, clock)
        {
            ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = studentSession } }
        };
        studentIbanApi.TempData = new TempDataDictionary(studentIbanApi.HttpContext, new MemoryTempData());
        var historyCount = await db.IbanChanges.CountAsync();
        Check(await studentIbanApi.Update(syntheticIban, student.IbanOwnerName) is RedirectToActionResult
              && student.IbanVerificationStatus == "Verified"
              && await db.IbanChanges.CountAsync() == historyCount,
            "Değişmeyen hesap beyanı doğrulamayı sıfırlamaz veya geçmişi çoğaltmaz");
        Check(await studentIbanApi.Update("TR39999991TESTACCOUNT00001", "Muhasebe Öğrencisi")
              is BadRequestObjectResult && student.IbanVerificationStatus == "Verified",
            "Öğrenci yanlış kontrol basamaklı IBAN kaydedemez");
        Check(await studentIbanApi.Update(syntheticIban, "Muhasebe Öğrencisi Yeni")
              is RedirectToActionResult && student.IbanVerificationStatus == "Unverified"
              && student.IbanVerifiedBy is null && await db.IbanChanges.CountAsync() == historyCount + 1,
            "Öğrencinin değişen sahiplik beyanı doğrulama durumunu sıfırlar");
        var studentIndex = (ViewResult)await studentIbanApi.Index(Guid.NewGuid());
        Check(((List<IbanRow>)studentIndex.Model!).Single().StudentId == student.Id,
            "Öğrenci başka kimlik parametresiyle yabancı IBAN görüntüleyemez");
        student.Active = false;
        await db.SaveChangesAsync();
        var passiveIndex = (ViewResult)await studentIbanApi.Index(null);
        Check(!((List<IbanRow>)passiveIndex.Model!).Single().CanEdit
              && await studentIbanApi.Update(syntheticIban, student.IbanOwnerName) is StatusCodeResult { StatusCode: 403 },
            "Pasif öğrenci IBAN geçmişini görür ama düzenleyemez");
        Console.WriteLine($"RESULT: {checks} accounting-flow checks passed.");
    }
}
