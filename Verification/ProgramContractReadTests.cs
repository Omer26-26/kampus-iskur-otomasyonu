using System.Text.Json;
using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

internal static class ProgramContractReadTests
{
    public static async Task Run(Action<bool, string> check)
    {
        await using var programConnection = new SqliteConnection("Data Source=:memory:");
        await programConnection.OpenAsync();
        await using var accountsConnection = new SqliteConnection("Data Source=:memory:");
        await accountsConnection.OpenAsync();
        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlite(programConnection).Options);
        await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(accountsConnection).Options);
        await db.Database.EnsureCreatedAsync();
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync(
            "CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");

        var root = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Teknoloji ana birimi", Code = "API-ROOT" };
        var child = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Teknoloji alt birimi", Code = "API-CHILD", ParentUnitId = root.Id };
        var other = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Teknoloji diğer birimi", Code = "API-OTHER" };
        var foreignUnit = new ProgramWorkUnit { Faculty = "Fen Fakültesi",
            Name = "Fen birimi", Code = "API-FOREIGN" };
        var department = new ProgramDepartment { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Bilgisayar Mühendisliği" };
        db.Units.AddRange(root, child, other, foreignUnit);
        db.Departments.Add(department);
        var own = new ProgramStudent { Name = "API Öğrenci", StudentNo = "233301801",
            TcNo = "10000000801", Faculty = ProgramRoles.ProgramFaculty,
            Department = department.Name, DepartmentId = department.Id,
            Email = "api-contract-own@example.invalid" };
        var peer = new ProgramStudent { Name = "Diğer Öğrenci", StudentNo = "233301802",
            TcNo = "10000000802", Faculty = ProgramRoles.ProgramFaculty,
            Department = department.Name, DepartmentId = department.Id,
            Email = "api-contract-peer@example.invalid" };
        var ownParticipation = new Participation { Student = own, Start = new(2026, 11, 1),
            UnitId = child.Id };
        var peerParticipation = new Participation { Student = peer, Start = new(2026, 11, 1),
            UnitId = other.Id };
        db.Participations.AddRange(ownParticipation, peerParticipation);

        SqlStaffEntity Staff(string key, string role) => new()
        {
            Id = Guid.NewGuid(), Username = key + "@selcuk.edu.tr", FullName = key,
            Faculty = ProgramRoles.ProgramFaculty, Role = role, IsActive = true
        };
        var secretary = Staff("api-contract-secretary", ProgramRoles.Secretary);
        var manager = Staff("api-contract-manager", ProgramRoles.UnitResponsible);
        var worker = Staff("api-contract-worker", ProgramRoles.ResponsibleStaff);
        accounts.Staff.AddRange(secretary, manager, worker);
        var studentAccount = new SqlStudentEntity
        {
            Id = Guid.NewGuid(), StudentNo = own.StudentNo, TcNo = own.TcNo,
            StudentEmail = own.Email, Faculty = own.Faculty
        };
        accounts.Students.Add(studentAccount);
        accounts.AccountLinks.Add(new StudentAccountLink
        {
            AccountId = studentAccount.Id, ProgramStudentId = own.Id, MemberId = Guid.NewGuid()
        });
        await accounts.SaveChangesAsync();
        var assigned = new DateOnly(2026, 11, 12);
        db.UnitStaffAssignments.AddRange(
            new ProgramUnitStaffAssignment { UnitId = root.Id, StaffId = manager.Id,
                Role = ProgramRoles.UnitResponsible, Period = "2026-2027",
                From = assigned, AssignedBy = secretary.Id },
            new ProgramUnitStaffAssignment { UnitId = child.Id, StaffId = worker.Id,
                Role = ProgramRoles.ResponsibleStaff, Period = "2026-2027",
                From = assigned, AssignedBy = manager.Id });
        db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment
        {
            ParticipationId = ownParticipation.Id, UnitId = child.Id, Kind = "Actual",
            From = assigned, AssignedBy = secretary.Id
        });

        ProgramMonthlyClose Snapshot(int version, int minutes)
        {
            var close = new ProgramMonthlyClose
            {
                Faculty = ProgramRoles.ProgramFaculty, Year = 2026, Month = 11,
                Version = version, State = "Locked", Reason = "Sentetik test kapanışı",
                SourceSha256 = new string((char)('A' + version), 64), LockedBy = secretary.Id,
                LockedAt = new DateTimeOffset(2026, 11, 22 + version, 12, 0, 0, TimeSpan.FromHours(3))
            };
            close.Rows.Add(new ProgramMonthlyCloseRow
            {
                ParticipationId = ownParticipation.Id, StudentNo = own.StudentNo,
                TcNo = own.TcNo, StudentName = own.Name, AcademicDepartment = department.Name,
                ActualUnitNames = child.Name, ResponsibleNames = worker.FullName,
                VerifiedWorkDates = 1, VerifiedWorkMinutes = minutes,
                LeaveDates = 1, AbsentDates = 1, VerifiedTrainingDates = 1,
                TrainingExcuseDates = 0, Iban = "TR123456789012345678901234",
                IbanVerificationStatus = "Verified", ControlState = "Kontrol edildi",
                Days =
                [
                    new ProgramMonthlyCloseDay { Date = new(2026, 11, 24), WorkCode = "1",
                        ActualMinutes = minutes, ActualUnitName = child.Name },
                    new ProgramMonthlyCloseDay { Date = new(2026, 11, 25), WorkCode = "İ",
                        ActualUnitName = child.Name },
                    new ProgramMonthlyCloseDay { Date = new(2026, 11, 26), WorkCode = "G",
                        ActualUnitName = child.Name }
                ]
            });
            close.Rows.Add(new ProgramMonthlyCloseRow
            {
                ParticipationId = peerParticipation.Id, StudentNo = peer.StudentNo,
                TcNo = peer.TcNo, StudentName = peer.Name, AcademicDepartment = department.Name,
                ActualUnitNames = other.Name, VerifiedWorkDates = 1,
                VerifiedWorkMinutes = 300, Iban = "TR987654321098765432109876",
                Days = [new ProgramMonthlyCloseDay { Date = new(2026, 11, 24), WorkCode = "1",
                    ActualMinutes = 300, ActualUnitName = other.Name }]
            });
            return close;
        }
        var v1 = Snapshot(1, 180);
        var v2 = Snapshot(2, 240);
        v2.PreviousVersionId = v1.Id;
        db.MonthlyCloses.AddRange(v1, v2);
        await db.SaveChangesAsync();

        var clock = new FixedClock(new DateTimeOffset(2026, 11, 22, 12, 0, 0, TimeSpan.FromHours(3)));
        async Task<ProgramContractReadController> StaffApi(SqlStaffEntity staff)
        {
            var session = new MemorySession();
            session.SetString(LoginController.AdminSessionKey, "true");
            session.SetString("StaffId", staff.Id.ToString());
            var access = new ProgramAccess(accounts, db, clock);
            check(await access.Load(session), $"Sözleşme API {staff.Role} oturumu açıldı");
            return new ProgramContractReadController(db, accounts, access, clock)
                { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = session } } };
        }
        var studentSession = new MemorySession();
        studentSession.SetString(IskurController.StudentIdKey, studentAccount.Id.ToString());
        var studentAccess = new ProgramAccess(accounts, db, clock);
        check(await studentAccess.Load(studentSession), "Sözleşme API öğrenci oturumu açıldı");
        var studentApi = new ProgramContractReadController(db, accounts, studentAccess, clock)
            { ControllerContext = new() { HttpContext = new DefaultHttpContext { Session = studentSession } } };
        var secretaryApi = await StaffApi(secretary);
        var managerApi = await StaffApi(manager);
        var workerApi = await StaffApi(worker);
        var before = new DateOnly(2026, 11, 10);
        var after = new DateOnly(2026, 11, 24);

        check((await secretaryApi.UnitTree(root.Id, before) as OkObjectResult)?.Value is
                ProgramApiUnitTree { AltBirimler.Count: 0 } &&
              (await secretaryApi.UnitTree(root.Id, after) as OkObjectResult)?.Value is
                ProgramApiUnitTree { AltBirimler.Count: 1 },
            "Sekreter Teknoloji Fakültesi birim ağacını tarihli kayıtlarla görür");
        check(await secretaryApi.UnitTree(foreignUnit.Id, after) is NotFoundResult,
            "Yabancı fakültenin birimi doğrudan kimlikle açılamaz");
        check(await managerApi.UnitTree(root.Id, before) is NotFoundResult &&
              (await managerApi.UnitTree(root.Id, after) as OkObjectResult)?.Value is
                  ProgramApiUnitTree { AltBirimler.Count: 1 } &&
              await managerApi.UnitTree(other.Id, after) is NotFoundResult,
            "Birim Sorumlusu yalnız atama tarihindeki kendi ağacını görür");
        check(await workerApi.UnitTree(child.Id, before) is NotFoundResult &&
              (await workerApi.UnitTree(child.Id, after) as OkObjectResult)?.Value is
                  ProgramApiUnitTree { AltBirimler.Count: 0, UstBirimKimligi: null } &&
              await workerApi.UnitTree(root.Id, after) is NotFoundResult,
            "Sorumlu Personel yalnız tarihli atandığı birimi görür; üst kapsamın kimliği sızmaz");
        check(await studentApi.UnitTree(child.Id, before) is NotFoundResult &&
              (await studentApi.UnitTree(child.Id, after) as OkObjectResult)?.Value is
                  ProgramApiUnitTree { AltBirimler.Count: 0, UstBirimKimligi: null } &&
              await studentApi.UnitTree(other.Id, after) is NotFoundResult,
            "Öğrenci yalnız kendi tarihli fiilî birimini görür; üst kapsamın kimliği sızmaz");

        var lateChild = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Sonradan kullanılan alt birim", Code = "API-LATE", ParentUnitId = root.Id };
        var unprovenChild = new ProgramWorkUnit { Faculty = ProgramRoles.ProgramFaculty,
            Name = "Tarihli kaydı olmayan alt birim", Code = "API-UNPROVEN", ParentUnitId = root.Id };
        db.Units.AddRange(lateChild, unprovenChild);
        db.UnitStaffAssignments.Add(new ProgramUnitStaffAssignment
        {
            UnitId = lateChild.Id, StaffId = worker.Id, Role = ProgramRoles.ResponsibleStaff,
            Period = "2026-2027", From = new(2026, 11, 20), AssignedBy = manager.Id
        });
        await db.SaveChangesAsync();
        var earlyTree = (await managerApi.UnitTree(root.Id, new(2026, 11, 15))
            as OkObjectResult)?.Value as ProgramApiUnitTree;
        var lateTree = (await managerApi.UnitTree(root.Id, new(2026, 11, 21))
            as OkObjectResult)?.Value as ProgramApiUnitTree;
        var currentTree = (await managerApi.UnitTree(root.Id, new(2026, 11, 22))
            as OkObjectResult)?.Value as ProgramApiUnitTree;
        check(earlyTree?.AltBirimler.Select(u => u.BirimKimligi).SequenceEqual([child.Id]) == true &&
              lateTree?.AltBirimler.Select(u => u.BirimKimligi).ToHashSet()
                  .SetEquals(new[] { child.Id, lateChild.Id }) == true &&
              currentTree?.AltBirimler.Count == 3,
            "Geçmiş ağaç yalnız o tarihe kadar kanıtlanan alt birimleri, bugünkü ağaç mevcut alt birimleri gösterir");
        check((await secretaryApi.UnitTree(root.Id, new(2026, 11, 15))
                  as OkObjectResult)?.Value is ProgramApiUnitTree { AltBirimler.Count: 1 } &&
              await secretaryApi.UnitTree(lateChild.Id, new(2026, 11, 15)) is NotFoundResult &&
              await secretaryApi.UnitTree(unprovenChild.Id, new(2026, 11, 21)) is NotFoundResult,
            "Sekreterin geçmiş birim ağacı ve doğrudan alt birim okuması da tarihli varlıkla sınırlıdır");

        check(await managerApi.Payroll(2026, 11) is StatusCodeResult { StatusCode: 403 } &&
              await managerApi.Payroll(2026, 11, "csv") is StatusCodeResult { StatusCode: 403 } &&
              await workerApi.Summary(2026, 11) is StatusCodeResult { StatusCode: 403 } &&
              await studentApi.CloseVersions(2026, 11) is StatusCodeResult { StatusCode: 403 },
            "Puantaj, icmal ve sürümler yalnız sekreter rolüne açıktır");
        var versions = (await secretaryApi.CloseVersions(2026, 11) as OkObjectResult)?.Value
            as ProgramApiCloseVersion[];
        check(versions?.Length == 2 && versions[0].SurumNo == 2,
            "Kilitli puantaj sürümleri sırayla listelenir");
        var payroll = (await secretaryApi.Payroll(2026, 11) as OkObjectResult)?.Value
            as ProgramApiPayrollReport;
        check(payroll?.SurumKimligi == v2.Id && payroll.ToplamSatir == 2 &&
              payroll.Satirlar.Single(r => r.OgrenciNo == own.StudentNo).Gunler
                  .Single(d => d.Kod == "1").GerceklesenDakika == 240,
            "Puantaj en son kilitli sürümün günlük kod ve dakikalarını verir");
        var older = (await secretaryApi.Payroll(2026, 11, surumKimligi: v1.Id) as OkObjectResult)?.Value
            as ProgramApiPayrollReport;
        check(older?.Satirlar.Single(r => r.OgrenciNo == own.StudentNo).Gunler
                  .Single(d => d.Kod == "1").GerceklesenDakika == 180,
            "Önceki kilitli sürüm değişmeden okunur");
        var json = JsonSerializer.Serialize(payroll, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        check(json.Contains("tcKimlikNoMaskeli", StringComparison.Ordinal) &&
              !json.Contains(own.TcNo, StringComparison.Ordinal) &&
              !json.Contains("TR123456789012345678901234", StringComparison.Ordinal) &&
              payroll!.Satirlar.All(r => r.TcKimlikNoMaskeli.Contains('*') &&
                                        r.IbanMaskeli.Contains('*')),
            "JSON T.C. ve IBAN değerlerini açık taşımaz");
        var summary = (await secretaryApi.Summary(2026, 11, ogrenciKimligi: own.Id) as OkObjectResult)?.Value
            as ProgramApiSummaryReport;
        check(summary?.ToplamSatir == 1 && summary.Satirlar.Single() is
                  { PlanlananGun: 3, CalisilanGun: 1, IzinGunu: 1, GelmediGunu: 1,
                      EgitimGunu: 1, ToplamDakika: 240 },
            "İcmal kilitli satırın çalışma, izin, devamsızlık, eğitim ve dakika toplamını verir");
        var filtered = (await secretaryApi.Payroll(2026, 11, bolumKimligi: department.Id,
            birimKimligi: child.Id, ogrenciKimligi: own.Id) as OkObjectResult)?.Value
            as ProgramApiPayrollReport;
        check(filtered?.ToplamSatir == 1 && filtered.Satirlar.Single().OgrenciNo == own.StudentNo,
            "Bölüm, birim ve öğrenci filtreleri kilitli satıra uygulanır");
        var csv = await secretaryApi.Payroll(2026, 11, "csv") as FileContentResult;
        check(csv?.ContentType == "text/csv; charset=utf-8" &&
              csv.FileDownloadName == "iskur-puantaj-2026-11-v2.csv" &&
              System.Text.Encoding.UTF8.GetString(csv.FileContents).Contains(own.TcNo, StringComparison.Ordinal) &&
              System.Text.Encoding.UTF8.GetString(csv.FileContents).Contains(peer.StudentNo, StringComparison.Ordinal),
            "Sekreter API tam kilitli ayın CSV puantajını indirebilir");
        var excel = await secretaryApi.Payroll(2026, 11, "xlsx") as FileContentResult;
        check(excel?.ContentType ==
                  "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" &&
              excel.FileDownloadName == "iskur-puantaj-2026-11-v2.xlsx" &&
              excel.FileContents.Length > 4 && excel.FileContents[0] == (byte)'P' &&
              excel.FileContents[1] == (byte)'K',
            "Sekreter API kilitli sürümün XLSX puantajını indirebilir");
        var oldCsv = await secretaryApi.Payroll(2026, 11, "csv", surumKimligi: v1.Id)
            as FileContentResult;
        check(oldCsv?.FileDownloadName == "iskur-puantaj-2026-11-v1.csv" &&
              System.Text.Encoding.UTF8.GetString(oldCsv.FileContents).Contains("\"180\"", StringComparison.Ordinal),
            "Sürüm kimliğiyle önceki kilitli CSV değişmeden indirilir");
        var auditCount = await db.Audits.CountAsync(a => a.Action.StartsWith("API puantaj"));
        check(auditCount == 3, "CSV ve Excel indirmeleri denetim izine yazılır");
        check(await secretaryApi.Payroll(2026, 11, "csv", birimKimligi: child.Id)
                  is BadRequestObjectResult &&
              await secretaryApi.Payroll(2026, 11, "xlsx", sayfa: 2)
                  is BadRequestObjectResult &&
              await db.Audits.CountAsync(a => a.Action.StartsWith("API puantaj")) == auditCount,
            "Filtreli veya sayfalı dosya isteği tüm ayı yanlışlıkla sızdırmaz");
        secretaryApi.HttpContext.Request.QueryString = new QueryString("?bicim=csv&sayfa=1");
        check(await secretaryApi.Payroll(2026, 11, "csv") is BadRequestObjectResult,
            "Varsayılan sayfa değeri açıkça verilse de tam dosya sessizce gönderilmez");
        secretaryApi.HttpContext.Request.QueryString = QueryString.Empty;
        check(await secretaryApi.Payroll(2026, 10) is NotFoundResult &&
              await secretaryApi.Payroll(2026, 10, "csv") is NotFoundResult &&
              await secretaryApi.Payroll(2026, 11, "pdf") is ObjectResult { StatusCode: 415 } &&
              await secretaryApi.Summary(2026, 11, "pdf") is ObjectResult { StatusCode: 415 } &&
              await secretaryApi.Summary(2026, 13) is BadRequestObjectResult,
            "Kilitlenmemiş ay, desteklenmeyen biçim ve hatalı dönem sınırlandırılır");
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
