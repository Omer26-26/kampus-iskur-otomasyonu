using System.Text;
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

internal static class PilotIsolationTests
{
    public static async Task Run()
    {
        var passed = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("FAIL: " + name);
            Console.WriteLine("PASS: " + name);
            passed++;
        }

        Check(SyntheticAccountCatalog.IsSyntheticStudentNo("269901001") &&
              SyntheticAccountCatalog.IsSyntheticStudentNo("269901150") &&
              !SyntheticAccountCatalog.IsSyntheticStudentNo("269901151") &&
              !SyntheticAccountCatalog.IsSyntheticStudentNo("233301066"),
            "Yerleştirme pilot numaraları resmî öğrencilerden ayrılır");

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
        await accounts.Database.ExecuteSqlRawAsync(
            "CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var now = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(3));
        var clock = new FrozenClock(now);
        var date = new DateOnly(2026, 12, 1);
        var pilotOnlyDate = new DateOnly(2026, 12, 7);
        var holidayDate = new DateOnly(2026, 12, 15);
        var upper = new ProgramWorkUnit
        {
            Faculty = ProgramRoles.ProgramFaculty, Name = "Pilot kapasite üst birimi",
            Code = "PILOT-UP", Capacity = 2, OutsideFaculty = true,
            AttendanceMethod = "Signature"
        };
        var unit = new ProgramWorkUnit
        {
            Faculty = ProgramRoles.ProgramFaculty, Name = "Pilot imza birimi",
            Code = "PILOT-DOWN", ParentUnit = upper, OutsideFaculty = true,
            AttendanceMethod = "Signature"
        };
        db.Units.AddRange(upper, unit);
        ProgramStudent Student(string number, string name, int suffix) => new()
        {
            StudentNo = number, TcNo = $"{10000000000L + suffix}", Name = name,
            Faculty = ProgramRoles.ProgramFaculty, Department = "Test",
            Email = $"isolation-{suffix}@example.invalid", Phone = "05000000000",
            Iban = "TR000000000000000000000000", Active = true
        };
        var pilot = new Participation
        {
            Student = Student("269901001", "Pilot Deneme Öğrencisi", 1),
            Start = new(2026, 10, 1), UnitId = unit.Id, Unit = unit.Name,
            End = new(2027, 8, 31)
        };
        var real = new Participation
        {
            Student = Student("233301801", "Gerçek Kontrol Öğrencisi", 2),
            Start = pilot.Start, UnitId = unit.Id, Unit = unit.Name,
            End = pilot.End
        };
        var newcomer = new Participation
        {
            Student = Student("233301802", "Yeni Gerçek Öğrenci", 3),
            Start = pilot.Start, End = pilot.End
        };
        db.Participations.AddRange(pilot, real, newcomer);
        var pilotPlan = new MonthlyPlan
        {
            Participation = pilot, Year = 2026, Month = 12, State = "Onaylandı",
            Days = [new PlannedDay { Date = date, Hours = 7.5m },
                    new PlannedDay { Date = pilotOnlyDate, Hours = 7.5m },
                    new PlannedDay { Date = holidayDate, Hours = 7.5m }]
        };
        var realPlan = new MonthlyPlan
        {
            Participation = real, Year = 2026, Month = 12, State = "Onaylandı",
            Days = [new PlannedDay { Date = date, Hours = 7.5m }]
        };
        db.Plans.AddRange(pilotPlan, realPlan);
        db.StudentUnitAssignments.AddRange(
            new ProgramStudentUnitAssignment
            {
                Participation = pilot, UnitId = unit.Id, Kind = "Actual",
                From = new(2026, 10, 1)
            },
            new ProgramStudentUnitAssignment
            {
                Participation = real, UnitId = unit.Id, Kind = "Actual",
                From = new(2026, 10, 1)
            });

        SqlStaffEntity Staff(string key, string role) => new()
        {
            Id = Guid.NewGuid(), Username = key + "@selcuk.edu.tr",
            FullName = key, Role = role, Faculty = ProgramRoles.ProgramFaculty,
            IsActive = true
        };
        var manager = Staff("isolation-manager", ProgramRoles.UnitResponsible);
        var secretary = Staff("isolation-secretary", ProgramRoles.Secretary);
        var super = Staff("isolation-super", ProgramRoles.TechnicalAdmin);
        accounts.Staff.AddRange(manager, secretary, super);
        db.UnitStaffAssignments.Add(new ProgramUnitStaffAssignment
        {
            UnitId = upper.Id, StaffId = manager.Id, Role = ProgramRoles.UnitResponsible,
            Period = "2026-2027", From = new(2026, 10, 1), AssignedBy = secretary.Id
        });
        var pilotAccount = new SqlStudentEntity
        {
            Id = Guid.NewGuid(), StudentNo = pilot.Student.StudentNo,
            TcNo = pilot.Student.TcNo, StudentEmail = pilot.Student.Email,
            Faculty = ProgramRoles.ProgramFaculty
        };
        accounts.Students.Add(pilotAccount);
        accounts.AccountLinks.Add(new StudentAccountLink
        {
            AccountId = pilotAccount.Id, ProgramStudentId = pilot.Student.Id,
            MemberId = Guid.NewGuid()
        });
        await db.SaveChangesAsync();
        await accounts.SaveChangesAsync();

        async Task<(ProgramAccess Access, MemorySession Session)> StaffAccess(SqlStaffEntity staff)
        {
            var session = new MemorySession();
            session.SetString(LoginController.AdminSessionKey, "true");
            session.SetString("StaffId", staff.Id.ToString());
            var access = new ProgramAccess(accounts, db, clock);
            Check(await access.Load(session), $"{staff.Role} test oturumu açılır");
            return (access, session);
        }
        var (managerAccess, _) = await StaffAccess(manager);
        var (secretaryAccess, secretarySession) = await StaffAccess(secretary);
        var (superAccess, superSession) = await StaffAccess(super);
        var pilotSession = new MemorySession();
        pilotSession.SetString(IskurController.StudentIdKey, pilotAccount.Id.ToString());
        pilotSession.SetString(IskurController.StudentNoKey, pilot.Student.StudentNo);
        var pilotAccess = new ProgramAccess(accounts, db, clock);
        Check(await pilotAccess.Load(pilotSession), "Pilot öğrenci test oturumu açılır");

        var signature = new ProgramSignatureEvidenceService(db, managerAccess, clock);
        try
        {
            await signature.PrintAsync(unit.Id, pilotOnlyDate);
            Check(false, "Yalnız pilot bulunan resmî imza föyü oluşmaz");
        }
        catch (SignatureEvidenceFailure failure)
        {
            Check(failure.StatusCode == 404,
                "Yalnız pilot bulunan resmî imza föyü oluşmaz");
        }
        var document = await signature.PrintAsync(unit.Id, date);
        using (var stream = new MemoryStream(document.Bytes))
        using (var word = WordprocessingDocument.Open(stream, false))
        {
            var content = word.MainDocumentPart!.Document!.Body!.InnerText;
            Check(content.Contains(real.Student.Name, StringComparison.Ordinal) &&
                  !content.Contains(pilot.Student.Name, StringComparison.Ordinal),
                "Karma imza föyü gerçek öğrenciyi içerir, pilotu dışlar");
        }

        var capacity = new ProgramStudentUnitCapacityValidator(db, secretaryAccess, clock);
        var projection = await capacity.ValidateAsync([newcomer.Id], upper.Id,
            "2026-2027", date);
        Check(!projection.Forbidden && projection.Page.Errors.Count == 0 &&
              projection.Page.ProjectedOccupancy == 2,
            "Pilot birim ataması gerçek kontenjanı tüketmez");

        var superHttp = new DefaultHttpContext { Session = superSession };
        var superController = new ProgramController(db, accounts, superAccess, clock)
        {
            ControllerContext = new ControllerContext { HttpContext = superHttp },
            TempData = new TempDataDictionary(superHttp, new MemoryTempData())
        };
        Check(await superController.Holiday(holidayDate, "Sentetik resmî tatil") is RedirectToActionResult &&
              await db.Holidays.AnyAsync(row => row.Date == holidayDate),
            "Pilot planı resmî tatil tanımını engellemez");

        var leave = new ProgramDirectLeaveService(db, accounts, pilotAccess, clock);
        var leaveResult = await leave.TakeAsync(pilot.Id, pilotOnlyDate, pilotOnlyDate,
            "İzin", "Pilot test gününde izin kullanımı");
        Check(leaveResult.UsedDays == 1 &&
              await db.Leaves.AnyAsync(item => item.Id == leaveResult.LeaveId &&
                  item.State == "Onaylandı") &&
              !await db.Messages.AnyAsync(item => item.RelatedRecordId == leaveResult.LeaveId),
            "Pilot izin akışı çalışır ve gerçek personele bildirim göndermez");

        var pilotDestinations = await ProgramMessageRecipients.ForActorAsync(db, accounts,
            pilotAccess, date);
        var secretaryDestinations = await ProgramMessageRecipients.ForActorAsync(db, accounts,
            secretaryAccess, date);
        Check(pilotDestinations.Count == 0 &&
              secretaryDestinations.All(item => item.RecipientId != pilotAccount.Id),
            "Pilot ile gerçek personel mesaj alıcı listelerinde birbirine gösterilmez");
        var pilotMessagesHttp = new DefaultHttpContext { Session = pilotSession };
        var pilotMessages = new ProgramMessagesController(db, accounts, pilotAccess, clock)
        { ControllerContext = new ControllerContext { HttpContext = pilotMessagesHttp } };
        var secretaryMessages = new ProgramMessagesController(db, accounts, secretaryAccess, clock)
        { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { Session = secretarySession } } };
        var staffKey = ProgramMessageRecipients.Key(ProgramRoles.Secretary, secretary.Id, pilot.Id, null);
        var pilotKey = ProgramMessageRecipients.Key(ProgramRoles.Student, pilotAccount.Id,
            pilot.Id, unit.Id);
        Check(await pilotMessages.Send(staffKey, "Pilot mesajı", "Resmî personele gitmemeli") is
                  ObjectResult { StatusCode: 403 } &&
              await secretaryMessages.Send(pilotKey, "Pilot mesajı", "Pilota gitmemeli") is
                  StatusCodeResult { StatusCode: 403 } &&
              !await db.Messages.AnyAsync(),
            "Gizli POST ile pilot ve gerçek personel arasında mesaj oluşturulamaz");
        var historicPilotMessage = new ProgramMessage
        {
            Faculty = ProgramRoles.ProgramFaculty, SenderId = pilotAccount.Id,
            SenderRole = ProgramRoles.Student, RecipientId = secretary.Id,
            RecipientRole = ProgramRoles.Secretary, ParticipationId = pilot.Id,
            Subject = "Eski test mesajı", Body = "Önceki sürümden kalma mesaj",
            SentAt = now
        };
        var secretaryVisibility = new ProgramMessageVisibility(db, accounts,
            secretaryAccess, clock);
        Check(!await secretaryVisibility.CanSeeIncomingAsync(historicPilotMessage),
            "Önceki sürümden kalan pilot bildirimi personel kutusunda görünmez");

        var ibanHttp = new DefaultHttpContext { Session = pilotSession };
        var ibanController = new ProgramIbanController(db, pilotAccess, clock)
        { ControllerContext = new ControllerContext { HttpContext = ibanHttp } };
        Check(await ibanController.Update("TR38999991TESTACCOUNT00001", pilot.Student.Name) is
                  ObjectResult { StatusCode: 403 } &&
              !await db.IbanChanges.AnyAsync(),
            "Pilot öğrenci gerçek IBAN beyanı oluşturamaz");
        var secretaryHttp = new DefaultHttpContext { Session = secretarySession };
        var secretaryIban = new ProgramIbanController(db, secretaryAccess, clock)
        { ControllerContext = new ControllerContext { HttpContext = secretaryHttp } };
        Check(await secretaryIban.Verify(pilot.Student.Id, "Yetkili kontrol", "Sentetik hesap doğrulanamaz",
                  true, true) is ObjectResult { StatusCode: 403 } &&
              !await db.IbanChanges.AnyAsync(),
            "Yetkili pilot IBAN hesabını doğrulayamaz");

        var locked = new ProgramMonthlyClose
        {
            Faculty = ProgramRoles.ProgramFaculty, Year = 2026, Month = 11,
            Version = 1, State = "Locked", SourceSha256 = new string('A', 64),
            Reason = "Geçmiş karma sentetik kapanış", LockedBy = secretary.Id,
            Rows = [
                new ProgramMonthlyCloseRow
                {
                    ParticipationId = real.Id, StudentNo = real.Student.StudentNo,
                    TcNo = real.Student.TcNo, StudentName = real.Student.Name,
                    VerifiedWorkDates = 1, VerifiedWorkMinutes = 450
                },
                new ProgramMonthlyCloseRow
                {
                    ParticipationId = pilot.Id, StudentNo = pilot.Student.StudentNo,
                    TcNo = pilot.Student.TcNo, StudentName = pilot.Student.Name,
                    VerifiedWorkDates = 1, VerifiedWorkMinutes = 450
                }
            ]
        };
        db.MonthlyCloses.Add(locked);
        await db.SaveChangesAsync();
        var contracts = new ProgramContractReadController(db, accounts, secretaryAccess, clock)
        { ControllerContext = new ControllerContext { HttpContext = secretaryHttp } };
        var versions = (await contracts.CloseVersions(2026, 11) as OkObjectResult)?.Value
            as ProgramApiCloseVersion[];
        var payroll = (await contracts.Payroll(2026, 11) as OkObjectResult)?.Value
            as ProgramApiPayrollReport;
        var summary = (await contracts.Summary(2026, 11) as OkObjectResult)?.Value
            as ProgramApiSummaryReport;
        Check(versions is { Length: 1 } && versions[0].SatirSayisi == 1 &&
              payroll is { ToplamSatir: 1 } && payroll.Satirlar.Single().OgrenciNo == real.Student.StudentNo &&
              summary is { ToplamSatir: 1 } && summary.Satirlar.Single().OgrenciNo == real.Student.StudentNo,
            "Geçmiş karma kapanışın JSON puantajı, icmali ve sürüm sayısı pilotu dışlar");
        var accounting = new ProgramAccountingService(db, accounts, clock);
        var oldClose = await accounting.PreviewAsync(2026, 11, locked.Id);
        var export = await accounting.CsvAsync(locked.Id);
        var csv = export is null ? "" : Encoding.UTF8.GetString(export.Value.Csv);
        Check(oldClose.SelectedLocked?.Rows.Select(row => row.StudentNo)
                  .SequenceEqual([real.Student.StudentNo]) == true &&
              csv.Contains(real.Student.StudentNo, StringComparison.Ordinal) &&
              !csv.Contains(pilot.Student.StudentNo, StringComparison.Ordinal),
            "Geçmiş karma kapanışın önizlemesi ve CSV çıktısı pilotu dışlar");

        Console.WriteLine($"Pilot isolation: {passed} checks passed.");
    }
}
