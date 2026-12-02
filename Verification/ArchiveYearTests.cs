using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

internal static class ArchiveYearTests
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
        await using var legacyConnection = new SqliteConnection("Data Source=:memory:");
        await using var accountConnection = new SqliteConnection("Data Source=:memory:");
        await Task.WhenAll(programConnection.OpenAsync(), legacyConnection.OpenAsync(),
            accountConnection.OpenAsync());
        var programOptions = new DbContextOptionsBuilder<ProgramDbContext>()
            .UseSqlite(programConnection).Options;
        var legacyOptions = new DbContextOptionsBuilder<LegacyDbContext>()
            .UseSqlite(legacyConnection).Options;
        var accountOptions = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(accountConnection).Options;
        await using var db = new ProgramDbContext(programOptions);
        await using var legacy = new LegacyDbContext(legacyOptions);
        await using var accounts = new ApplicationDbContext(accountOptions);
        await db.Database.EnsureCreatedAsync();
        await legacy.Database.EnsureCreatedAsync();
        await accounts.Database.EnsureCreatedAsync();

        var clock = new ArchiveClock(new DateTimeOffset(2026, 12, 2, 12, 0, 0,
            TimeSpan.FromHours(3)));
        var student = new ProgramStudent
        {
            StudentNo = "233301776", TcNo = "10000000776", Name = "Arşiv Öğrencisi",
            Faculty = ProgramRoles.ProgramFaculty, Department = "Bilgisayar Mühendisliği",
            Email = "archive.student@example.invalid"
        };
        var participation = new Participation
        {
            Student = student, Start = new DateOnly(2026, 1, 1)
        };
        var unit = new ProgramWorkUnit
        {
            Faculty = ProgramRoles.ProgramFaculty, Name = "Arşiv Birimi",
            Code = "ARCHIVE-UNIT"
        };
        var secretary = new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = "archive.secretary@selcuk.edu.tr",
            FullName = "Arşiv Sekreteri", Faculty = ProgramRoles.ProgramFaculty,
            Role = ProgramRoles.Secretary
        };
        var manager = new SqlStaffEntity
        {
            Id = Guid.NewGuid(), Username = "archive.manager@selcuk.edu.tr",
            FullName = "Arşiv Birim Amiri", Faculty = ProgramRoles.ProgramFaculty,
            Role = ProgramRoles.UnitResponsible
        };
        accounts.Staff.AddRange(secretary, manager);
        await accounts.SaveChangesAsync();
        db.Participations.Add(participation);
        db.Units.Add(unit);
        db.UnitStaffAssignments.Add(new ProgramUnitStaffAssignment
        {
            StaffId = manager.Id, UnitId = unit.Id, Role = ProgramRoles.UnitResponsible,
            Period = "2025-2026", From = new DateOnly(2025, 12, 1),
            Until = new DateOnly(2026, 2, 28), AssignedBy = secretary.Id
        });
        db.StudentUnitAssignments.Add(new ProgramStudentUnitAssignment
        {
            Participation = participation, Unit = unit, Kind = "Actual",
            From = new DateOnly(2026, 1, 1), Until = new DateOnly(2026, 2, 28),
            AssignedBy = secretary.Id
        });

        var batch = new ProgramArchiveBatch
        {
            Faculty = ProgramRoles.ProgramFaculty, AcademicPeriod = "2025-2026",
            Kind = ProgramArchiveKinds.Work, FileSha256 = new string('a', 64),
            SourceFileName = "archived.csv", SourceOwner = "Test", Status = "Imported"
        };
        db.ArchiveBatches.Add(batch);
        DateOnly Date(int month, int day) => new(2026, month, day);
        foreach (var date in new[]
                 {
                     Date(1, 5), Date(1, 6), Date(1, 7), Date(1, 8),
                     Date(2, 9), Date(2, 10), Date(2, 11), Date(3, 2)
                 })
            db.ArchiveEvents.Add(new ProgramArchiveEvent
            {
                Batch = batch, Faculty = ProgramRoles.ProgramFaculty,
                AcademicPeriod = "2025-2026", Kind = ProgramArchiveKinds.Work,
                Date = date, StudentNo = student.StudentNo, TcNo = student.TcNo,
                StudentName = student.Name, AcademicDepartment = student.Department,
                WorkUnitName = unit.Name, ActualMinutes = 420,
                SourceReference = "Kaynak satırı " + date.Day
            });
        db.ArchiveEvents.AddRange(
            new ProgramArchiveEvent
            {
                Batch = batch, Faculty = ProgramRoles.ProgramFaculty,
                AcademicPeriod = "2025-2026", Kind = ProgramArchiveKinds.Work,
                Date = new DateOnly(2025, 12, 10), StudentNo = "233301777",
                TcNo = "10000000777", StudentName = "Yalnız Eski Kayıt",
                AcademicDepartment = student.Department, WorkUnitName = unit.Name,
                ActualMinutes = null, SourceReference = "Eski kaynak"
            },
            new ProgramArchiveEvent
            {
                Batch = batch, Faculty = ProgramRoles.ProgramFaculty,
                AcademicPeriod = "2025-2026", Kind = ProgramArchiveKinds.Work,
                Date = new DateOnly(2025, 12, 11), StudentNo = "233301777",
                TcNo = "10000000777", StudentName = "Yalnız Eski Kayıt",
                AcademicDepartment = student.Department, WorkUnitName = unit.Name,
                ActualMinutes = 0, SourceReference = "Çalışılmadı"
            });
        db.MonthlyCloses.Add(new ProgramMonthlyClose
        {
            Faculty = ProgramRoles.ProgramFaculty, Year = 2026, Month = 1,
            Version = 1, State = "Locked", SourceSha256 = new string('b', 64),
            Rows =
            [
                new ProgramMonthlyCloseRow
                {
                    ParticipationId = participation.Id, StudentNo = student.StudentNo,
                    TcNo = student.TcNo, StudentName = student.Name,
                    AcademicDepartment = student.Department,
                    Days =
                    [
                        new() { Date = Date(1, 5), WorkCode = "G" },
                        new() { Date = Date(1, 6), WorkCode = "1" },
                        new() { Date = Date(1, 7), WorkCode = "İ" },
                        new() { Date = Date(1, 8), WorkCode = "", TrainingVerified = true }
                    ]
                }
            ]
        });
        var plan = new MonthlyPlan
        {
            Participation = participation, Year = 2026, Month = 2, State = "Onaylandı"
        };
        var feb9 = new PlannedDay { Date = Date(2, 9), Hours = 7.5m };
        var feb10 = new PlannedDay { Date = Date(2, 10), Hours = 7.5m };
        var feb11 = new PlannedDay { Date = Date(2, 11), Hours = 7.5m };
        plan.Days.AddRange([feb9, feb10, feb11]);
        db.Plans.Add(plan);
        db.Attendance.AddRange(
            new ProgramAttendance { PlannedDay = feb9, State = "Corrected", Hours = 0 },
            new ProgramAttendance { PlannedDay = feb10, State = "Corrected", Hours = 4 });
        db.Leaves.Add(new ProgramLeave
        {
            Participation = participation, Start = feb11.Date, End = feb11.Date,
            Type = "İzin", State = "Onaylandı", Days = 1
        });
        db.SignatureEvents.Add(new ProgramSignatureEvent
        {
            PlannedDay = feb10, Unit = unit, Kind = "Entry",
            SignedAt = clock.GetUtcNow(), SheetReference = "İMZA-10"
        });
        await db.SaveChangesAsync();

        var january = new LegacyMonth
        {
            Month = "2026-01", Faculty = ProgramRoles.ProgramFaculty, Locked = true
        };
        var april = new LegacyMonth
        {
            Month = "2026-04", Faculty = ProgramRoles.ProgramFaculty, Locked = true
        };
        var may = new LegacyMonth
        {
            Month = "2026-05", Faculty = ProgramRoles.ProgramFaculty, Locked = false
        };
        legacy.Months.AddRange(january, april, may);
        LegacySnapshot Snapshot(LegacyMonth month) => new()
        {
            MonthId = month.Id, MemberId = Guid.NewGuid(), Unit = unit.Name,
            Member = new LegacySnapshotMember
            {
                StudentNo = student.StudentNo, TcNo = student.TcNo,
                FirstName = "Arşiv", LastName = "Öğrencisi",
                Faculty = ProgramRoles.ProgramFaculty,
                Department = student.Department
            }
        };
        var janSnapshot = Snapshot(january);
        var aprSnapshot = Snapshot(april);
        var maySnapshot = Snapshot(may);
        legacy.Snapshots.AddRange(janSnapshot, aprSnapshot, maySnapshot);
        legacy.Cells.AddRange(
            new LegacyCell { SnapshotId = janSnapshot.Id, Date = Date(1, 5), Status = "1" },
            new LegacyCell { SnapshotId = aprSnapshot.Id, Date = Date(4, 1), Status = "1" },
            new LegacyCell { SnapshotId = maySnapshot.Id, Date = Date(5, 1), Status = "1" });
        await legacy.SaveChangesAsync();

        var factory = new ArchiveLegacyFactory(legacyOptions);
        async Task<ProgramArchiveYearPage> Read(SqlStaffEntity staff, int year)
        {
            var session = new MemorySession();
            session.SetString(LoginController.AdminSessionKey, "true");
            session.SetString("StaffId", staff.Id.ToString());
            var access = new ProgramAccess(accounts, db, clock);
            Check(await access.Load(session), staff.Role + " arşiv oturumu açıldı");
            return await new ProgramArchiveYearService(db, factory, access, clock)
                .ReadAsync(year);
        }

        var secretaryPage = await Read(secretary, 2026);
        var row = secretaryPage.People.Single();
        Check(row.WorkedDates.Select(d => d.Date).SequenceEqual(new[]
            { Date(1, 6), Date(2, 10), Date(3, 2), Date(4, 1) }),
            "Çalışma günü üç kaynaktan tekilleştirilir; G, eğitim ve sıfır saat bastırır");
        Check(row.LeaveDates.Select(d => d.Date).SequenceEqual(new[]
            { Date(1, 7), Date(2, 11) }),
            "Kilitli puantaj ve onaylı izin doğru tarihlerde görünür");
        Check(row.WorkedDayCount == 4 && row.RemainingDays == 136 &&
              row.SignatureCount == 1 && row.Signatures[0].SheetReference == "İMZA-10",
            "Kalan gün 140 eksi çalışılan farklı tarih; imza kanıtı ayrıca listelenir");
        Check(!row.WorkedDates.Any(d => d.Date == Date(5, 1)),
            "Kilitlenmemiş eski ay arşive alınmaz");

        var managerPage = await Read(manager, 2026);
        var managerRow = managerPage.People.Single();
        Check(managerRow.WorkedDayCount == 2 && managerRow.LeaveDayCount == 2 &&
              managerRow.SignatureCount == 1 &&
              managerRow.Signatures[0].SheetReference == "" &&
              managerRow.WorkedDates.All(d => d.Date.Month <= 2),
            "Birim amiri tarihli kapsam dışı günleri ve kaynak referansını göremez");
        var olderManagerPage = await Read(manager, 2025);
        Check(olderManagerPage.People.Single().WorkedDates.Single().Date ==
              new DateOnly(2025, 12, 10) &&
              olderManagerPage.People.Single().WorkedDayCount == 1,
            "Eski kayıtlı çalışan modern katılım olmadan görünür; bilinmeyen dakika sayılır, sıfır sayılmaz");
        Check((await Read(secretary, 2024)).People.Count == 0,
            "Seçilen takvim yılında kayıt yoksa boş durum oluşur");
        Console.WriteLine($"Archive year: {checks} checks passed.");
    }

    private sealed class ArchiveClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
    }

    private sealed class ArchiveLegacyFactory(DbContextOptions<LegacyDbContext> options)
        : IDbContextFactory<LegacyDbContext>
    {
        public LegacyDbContext CreateDbContext() => new(options);
    }
}
