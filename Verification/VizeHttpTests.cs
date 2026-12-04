using System.Net;
using System.Text.RegularExpressions;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.EntityFrameworkCore;

static class VizeHttpTests
{
    public static async Task Run(string connection, string baseUrl)
    {
        var catalog = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection).InitialCatalog;
        if (!catalog.StartsWith("IskurVerification_Vize_", StringComparison.Ordinal) ||
            !Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) || !uri.IsLoopback || uri.Port != 5196)
            throw new InvalidOperationException("Yalnız 5196 yerel sunucusu ve ayrı sentetik vize SQL veritabanı kullanılabilir.");
        var count = 0;
        var deferredFailures = new List<string>();
        void Check(bool ok, string name)
        {
            if (!ok) throw new Exception("FAIL: " + name);
            Console.WriteLine("PASS: " + name);
            count++;
        }
        void DeferCheck(bool ok, string name)
        {
            if (ok) Check(true, name);
            else { Console.WriteLine("FAIL (devam ediliyor): " + name); deferredFailures.Add(name); }
        }

        await using var db = new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer(connection).Options);
        await using var accounts = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
        using var secretary = new Client(baseUrl);
        using var unitManager = new Client(baseUrl);
        using var worker = new Client(baseUrl);
        using var student = new Client(baseUrl);
        using var legacy = new Client(baseUrl);
        await secretary.Login("secretary_test@selcuk.edu.tr", "abcdef", false);
        await unitManager.Login("unit_responsible_test@selcuk.edu.tr", "abcdef", false);
        await worker.Login("responsible_staff_test@selcuk.edu.tr", "abcdef", false);
        await student.Login("233301001", "123456", true);
        using (var denied = await legacy.TryStaffLogin("legacy_head_test@selcuk.edu.tr", "abcdef"))
            Check(denied.StatusCode == HttpStatusCode.Redirect &&
                denied.Headers.Location?.OriginalString.Contains("login=staff", StringComparison.OrdinalIgnoreCase) == true,
                "Eski HEAD rolü girişte reddedildi");
        Check(await secretary.GetStatus("/UnitHierarchy") == HttpStatusCode.OK, "Sekreter birim yönetimini açtı");
        Check(await unitManager.GetStatus("/UnitHierarchy") == HttpStatusCode.OK, "Birim sorumlusu kendi birimlerini açtı");
        var workerUnitStatus = await worker.GetStatus("/UnitHierarchy");
        DeferCheck(workerUnitStatus == HttpStatusCode.Forbidden,
            $"Sorumlu personel birim yönetimine giremedi (HTTP {(int)workerUnitStatus})");
        var studentUnitStatus = await student.GetStatus("/UnitHierarchy");
        DeferCheck(studentUnitStatus == HttpStatusCode.Forbidden,
            $"Öğrenci birim yönetimine giremedi (HTTP {(int)studentUnitStatus})");
        Check(await unitManager.GetStatus("/Program?view=registration") == HttpStatusCode.Forbidden,
            "Birim sorumlusu sekreterin öğrenci kayıt ekranına giremedi");
        Check(await worker.GetStatus("/Program?view=registration") == HttpStatusCode.Forbidden,
            "Sorumlu personel sekreterin öğrenci kayıt ekranına giremedi");

        var today = ProgramRules.Today(DateTimeOffset.UtcNow);
        var periodStart = new DateOnly(today.Month >= 9 ? today.Year : today.Year - 1, 9, 1);
        var period = $"{periodStart.Year}-{periodStart.Year + 1}";
        var suffix = Random.Shared.Next(800, 999);
        while (await db.Students.AnyAsync(s => s.StudentNo == "263301" + suffix)) suffix = suffix == 998 ? 800 : suffix + 1;
        var no = "263301" + suffix;
        var tc = "99" + no;
        var name = "Vize Test Öğrencisi " + suffix;
        var register = await secretary.Get("/Program?view=registration");
        Check(register.Contains("action=\"/Program/Register\""), "Öğrenci kayıt formu mevcut");
        await secretary.PostOk("/Program/Register", new()
        {
            ["tcNo"] = tc, ["studentNo"] = no, ["name"] = name,
            ["faculty"] = ProgramRoles.ProgramFaculty, ["department"] = "Sentetik Bölüm",
            ["email"] = no + "@ogr.selcuk.edu.tr", ["phone"] = "05000000000",
            ["iban"] = "TR38999991TESTACCOUNT00001", ["start"] = periodStart.ToString("yyyy-MM-dd")
        });
        var person = await db.Students.AsNoTracking().SingleAsync(s => s.StudentNo == no);
        var participation = await db.Participations.AsNoTracking().SingleAsync(p => p.StudentId == person.Id);
        Check(person.Name == name && person.DepartmentId != null, "HTTP kaydı öğrenci ve bölüm ilişkisini SQL'e yazdı");
        Check((await secretary.Get("/Program?view=registration&student=" + person.Id)).Contains(no),
            "Sekreter yeni öğrenciyi sonraki HTTP isteğinde gördü");
        Check(await unitManager.PostStatus("/Program/Register", new()
        {
            ["tcNo"] = "98" + no, ["studentNo"] = "263301799", ["name"] = name,
            ["faculty"] = ProgramRoles.ProgramFaculty, ["department"] = "Sentetik Bölüm",
            ["email"] = "forbidden@example.invalid", ["phone"] = "05000000000",
            ["iban"] = "TR38999991TESTACCOUNT00001", ["start"] = periodStart.ToString("yyyy-MM-dd")
        }) == HttpStatusCode.Forbidden, "Birim sorumlusu öğrenci kaydı oluşturamadı");

        var upper = await db.Units.AsNoTracking().SingleAsync(u => u.Code == "TEST-WEB");
        var child = await db.Units.AsNoTracking().SingleAsync(u => u.Code == "TEST-WEB-1");
        await secretary.PostOk("/UnitHierarchy/AssignStudent", new()
        {
            ["participationId"] = participation.Id.ToString(), ["unitId"] = upper.Id.ToString(),
            ["period"] = period, ["from"] = today.ToString("yyyy-MM-dd")
        });
        await unitManager.PostOk("/UnitHierarchy/AssignStudent", new()
        {
            ["participationId"] = participation.Id.ToString(), ["unitId"] = child.Id.ToString(),
            ["period"] = period, ["from"] = today.AddDays(1).ToString("yyyy-MM-dd")
        });
        var assigned = await db.StudentUnitAssignments.AsNoTracking()
            .Where(a => a.ParticipationId == participation.Id && a.Kind == "Actual")
            .OrderBy(a => a.From).ToListAsync();
        Check(assigned.Count == 2 && assigned[0].UnitId == upper.Id && assigned[0].Until == today &&
              assigned[1].UnitId == child.Id && assigned[1].From == today.AddDays(1),
            "Sekreterin üst birim ve sorumlunun alt birim ataması tarihle SQL'de korundu");
        var workerAssignStatus = await worker.PostStatus("/UnitHierarchy/AssignStudent", new()
        {
            ["participationId"] = participation.Id.ToString(), ["unitId"] = upper.Id.ToString(),
            ["period"] = period, ["from"] = today.AddDays(2).ToString("yyyy-MM-dd")
        });
        DeferCheck(workerAssignStatus == HttpStatusCode.Forbidden,
            $"Sorumlu personel öğrenci birimini değiştiremedi (HTTP {(int)workerAssignStatus})");
        Check(await secretary.PostStatus("/Program/Assign", new() { ["id"] = participation.Id.ToString() }) ==
              HttpStatusCode.Gone, "Eski danışman atama endpointi kapalı");

        // Direct fixture is limited to student sign-in; profile and planning changes use HTTP forms.
        var account = new SqlStudentEntity
        {
            Id = Guid.NewGuid(), TcNo = person.TcNo, StudentNo = no,
            StudentEmail = person.Email, Password = StudentPassword.Hash("123456"),
            FirstName = "Vize Test", LastName = "Öğrencisi " + suffix,
            Faculty = person.Faculty, Department = person.Department, Phone = person.Phone
        };
        accounts.Students.Add(account);
        await accounts.SaveChangesAsync();
        await new ProgramIdentityService(db).EnsureAsync(account);
        using var newStudent = new Client(baseUrl);
        await newStudent.Login(no, "123456", true);
        var ownProfile = await newStudent.Get("/Program?view=registration");
        Check(ownProfile.Contains(no) && ownProfile.Contains("action=\"/Program/Profile\""),
            "Yeni öğrenci kendi profilini açtı");
        await newStudent.PostOk("/Program/Profile", new()
        {
            ["id"] = participation.Id.ToString(), ["email"] = person.Email, ["phone"] = "05000000999"
        });
        Check((await db.Students.AsNoTracking().SingleAsync(s => s.Id == person.Id)).Phone == "05000000999",
            "Profil değişikliği SQL'e kaydedildi");
        var seededParticipation = await db.Participations.AsNoTracking()
            .Where(p => p.Student.StudentNo == "233301001").Select(p => p.Id).SingleAsync();
        Check(await newStudent.PostStatus("/Program/Profile", new()
        {
            ["id"] = seededParticipation.ToString(), ["email"] = "other@example.invalid",
            ["phone"] = "05000000001"
        }) == HttpStatusCode.Forbidden, "Öğrenci başka öğrencinin profilini değiştiremedi");
        await newStudent.PostOk("/Program/SaveWeeklyClasses", new() { ["studentId"] = person.Id.ToString() });
        Check(await db.WeeklyClasses.CountAsync(c => c.StudentId == person.Id) == 5,
            "Derssiz haftalık beyanın beş günü kaydedildi");

        var month = new DateOnly(today.Year, today.Month, 1).AddMonths(1);
        var holidays = (await db.Holidays.Select(h => h.Date).ToListAsync()).ToHashSet();
        var selected = Enumerable.Range(0, DateTime.DaysInMonth(month.Year, month.Month))
            .Select(month.AddDays).Where(d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) &&
                                             !holidays.Contains(d))
            .GroupBy(AttendanceService.Monday).Select(g => g.First()).ToList();
        var marker = "VIZE-PLAN-" + no;
        var fields = new List<KeyValuePair<string, string>>
        {
            new("id", participation.Id.ToString()), new("year", month.Year.ToString()),
            new("month", month.Month.ToString()), new("declaration", "true"),
            new("explanation", marker)
        };
        foreach (var date in selected)
        {
            fields.Add(new("dates", date.ToString("yyyy-MM-dd")));
            fields.Add(new("slots", "Tam"));
            fields.Add(new("classes", "false"));
            fields.Add(new("startTimes", "09:00"));
            fields.Add(new("endTimes", "17:00"));
        }
        var planUrl = $"/Program?view=plan&year={month.Year}&month={month.Month}";
        var planHtml = await newStudent.Get(planUrl);
        DeferCheck(planHtml.Contains("action=\"/Program/Plan\""), "İlk aylık plan formu arayüzde mevcut");
        Check(await secretary.GetStatus(planUrl) == HttpStatusCode.Forbidden &&
              await unitManager.GetStatus(planUrl) == HttpStatusCode.Forbidden &&
              await worker.GetStatus(planUrl) == HttpStatusCode.Forbidden,
            "Çalışma planı sayfası yalnız öğrenciye açılıyor");
        await newStudent.PostListOk("/Program/Plan", fields);
        var plan = await db.Plans.AsNoTracking().Include(p => p.Days)
            .SingleAsync(p => p.ParticipationId == participation.Id && p.Year == month.Year && p.Month == month.Month);
        Check(plan.State == "Bekliyor" && plan.Days.Count == selected.Count &&
              plan.Days.All(d => d.StartTime == new TimeOnly(9, 0)),
            "Öğrencinin aylık planı saatleriyle kaydedildi");
        var secretaryOverview = await secretary.Get($"/Program?view=overview&year={month.Year}&month={month.Month}&student={person.Id}");
        Check(secretaryOverview.Contains("action=\"/Program/ApprovePlan\"") &&
              !secretaryOverview.Contains("action=\"/Program/Plan\""),
            "Sekreter plan düzenleyici yerine karar işlemini genel bakıştan açar");
        Check(await unitManager.PostStatus("/Program/ApprovePlan", new()
        {
            ["id"] = plan.Id.ToString(), ["approve"] = "true", ["note"] = "yetkisiz"
        }) == HttpStatusCode.Forbidden, "Birim sorumlusu planı onaylayamadı");
        await secretary.PostOk("/Program/ApprovePlan", new()
        {
            ["id"] = plan.Id.ToString(), ["approve"] = "true", ["note"] = "Sentetik kabul"
        });
        Check((await db.Plans.AsNoTracking().SingleAsync(p => p.Id == plan.Id)).State == "Onaylandı",
            "Sekreter planı onayladı");
        Check((await newStudent.Get($"/Program?view=calendar&year={month.Year}&month={month.Month}"))
            .Contains(selected[0].Day.ToString()), "Onaylı gün öğrenci takviminde görüntülendi");
        var csv = await secretary.Get($"/Program/Report?year={month.Year}&month={month.Month}&student={person.Id}&export=true");
        Check(csv.Contains(no), "Sekreterin aylık rapor CSV'sinde doğru öğrenci var");
        if (deferredFailures.Count > 0)
            throw new Exception("HTTP yetki kontrolleri başarısız: " + string.Join("; ", deferredFailures));
        Console.WriteLine($"RESULT: {count} güncel rol ve uçtan uca vize HTTP/SQL kontrolü başarılı. Test öğrenci no: {no}");
    }

    sealed class Client(string baseUrl) : IDisposable
    {
        readonly HttpClient http = new(new HttpClientHandler
            { AllowAutoRedirect = false, CookieContainer = new() }) { BaseAddress = new Uri(baseUrl) };
        string token = "";
        public async Task<string> Get(string url)
        {
            using var reply = await http.GetAsync(url);
            var raw = await reply.Content.ReadAsStringAsync();
            if (!reply.IsSuccessStatusCode)
                throw new Exception($"GET {url}: {(int)reply.StatusCode} {raw[..Math.Min(raw.Length, 500)]}");
            var match = Regex.Match(raw, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
            if (match.Success) token = WebUtility.HtmlDecode(match.Groups[1].Value);
            return WebUtility.HtmlDecode(raw);
        }
        public async Task<HttpStatusCode> GetStatus(string url)
        {
            using var reply = await http.GetAsync(url);
            return reply.StatusCode;
        }
        public async Task Login(string username, string password, bool isStudent)
        {
            await Get("/");
            await PostOk(isStudent ? "/Iskur/Login" : "/Login/Index", isStudent
                ? new() { ["LoginModel.Email"] = username, ["LoginModel.Password"] = password }
                : new() { ["username"] = username, ["password"] = password });
            await Get("/Program");
        }
        public async Task<HttpResponseMessage> TryStaffLogin(string username, string password)
        {
            await Get("/");
            return await Post("/Login/Index", new() { ["username"] = username, ["password"] = password });
        }
        public Task<HttpResponseMessage> Post(string url, Dictionary<string, string> fields)
        {
            fields["__RequestVerificationToken"] = token;
            return http.PostAsync(url, new FormUrlEncodedContent(fields));
        }
        public async Task PostOk(string url, Dictionary<string, string> fields)
        {
            using var reply = await Post(url, fields);
            if (reply.StatusCode != HttpStatusCode.Redirect)
                throw new Exception($"POST {url}: {(int)reply.StatusCode} {await reply.Content.ReadAsStringAsync()}");
        }
        public async Task PostListOk(string url, List<KeyValuePair<string, string>> fields)
        {
            fields.Add(new("__RequestVerificationToken", token));
            using var reply = await http.PostAsync(url, new FormUrlEncodedContent(fields));
            if (reply.StatusCode != HttpStatusCode.Redirect)
                throw new Exception($"POST {url}: {(int)reply.StatusCode} {await reply.Content.ReadAsStringAsync()}");
        }
        public async Task<HttpStatusCode> PostStatus(string url, Dictionary<string, string> fields)
        {
            using var reply = await Post(url, fields);
            return reply.StatusCode;
        }
        public void Dispose() => http.Dispose();
    }
}
