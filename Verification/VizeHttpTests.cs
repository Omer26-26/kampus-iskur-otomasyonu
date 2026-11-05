using System.Net;
using System.Text.Json;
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
        if (!catalog.StartsWith("IskurVerification_Vize_", StringComparison.Ordinal) || new Uri(baseUrl).Host is not ("localhost" or "127.0.0.1"))
            throw new InvalidOperationException("Yalnız yerel ve ayrı vize test ortamı kullanılabilir.");
        var count=0;
        void Check(bool ok,string name) { if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);count++; }
        await using var db=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer(connection).Options);
        await using var accounts=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
        using var manager=new Client(baseUrl); using var head=new Client(baseUrl); using var advisor=new Client(baseUrl); using var student=new Client(baseUrl);
        await manager.Login("super_test@selcuk.edu.tr","abcdef",false);
        await head.Login("head_test@selcuk.edu.tr","abcdef",false);
        await advisor.Login("advisor_test@selcuk.edu.tr","abcdef",false);
        var current=ProgramRules.Today(DateTimeOffset.UtcNow); var first=new DateOnly(current.Year,current.Month,1);
        var n=801; while(await db.Students.AnyAsync(s=>s.StudentNo=="263301"+n))n+=2;
        var no="263301"+n; var otherNo="263301"+(n+1); var name="Vize Test Öğrencisi "+n;
        async Task Register(string number,string fullName,string department)
        {
            var form=await manager.Get("/Program?view=registration");
            Check(form.Contains("action=\"/Program/Register\""),"Öğrenci ekleme formu arayüzde mevcut");
            await manager.PostOk("/Program/Register",new(){["tcNo"]="99"+number,["studentNo"]=number,["name"]=fullName,["faculty"]="Teknoloji Fakültesi",["department"]=department,["email"]=number+"@ogr.selcuk.edu.tr",["phone"]="05000000000",["iban"]="TR000000000000000000000000",["start"]=first.AddYears(-1).ToString("yyyy-MM-dd")});
        }
        await Register(no,name,"Sentetik Bölüm"); await Register(otherNo,"Vize Diğer Bölüm "+n,"Vize Elektrik Bölümü");
        var person=await db.Students.AsNoTracking().SingleAsync(s=>s.StudentNo==no);
        var other=await db.Students.AsNoTracking().SingleAsync(s=>s.StudentNo==otherNo);
        var participation=await db.Participations.AsNoTracking().SingleAsync(p=>p.StudentId==person.Id);
        var advisorId=await accounts.Staff.Where(s=>s.Username=="advisor_test@selcuk.edu.tr").Select(s=>s.Id).SingleAsync();
        Check(person.Name==name && person.DepartmentId!=null,"HTTP öğrenci ekleme SQL'e bölüm FK ile kaydedildi");
        Check((await manager.Get("/Program?view=registration&student="+person.Id)).Contains(no),"Yeni öğrenci sayfa yeniden açılınca SQL'den görüntülendi");
        await head.Get("/Program?view=assignments");
        await head.PostOk("/Program/Assign",new(){["id"]=participation.Id.ToString(),["advisor"]=advisorId.ToString()});
        Check(await db.Assignments.AnyAsync(a=>a.ParticipationId==participation.Id&&a.AdvisorId==advisorId),"Bölüm başkanı danışman atadı; atama geçmişi SQL'de");
        var filtered=await manager.Get("/Program?view=registration&department="+Uri.EscapeDataString("Sentetik Bölüm")+"&advisor="+advisorId);
        Check(RecordContains(filtered,no)&&!RecordContains(filtered,otherNo),"Bölüm ve danışman filtresi kayıtları birlikte daralttı");
        var advisorPage=await advisor.Get("/Program?view=tasks");
        Check(RecordContains(advisorPage,no)&&!RecordContains(advisorPage,otherNo),"Danışman yalnız atanan öğrenci kaydını gördü");

        // Only the sign-in fixture is provisioned directly; all student/plan mutations above and below use real forms.
        var account=new SqlStudentEntity { Id=Guid.NewGuid(),TcNo=person.TcNo,StudentNo=no,StudentEmail=person.Email,Password=StudentPassword.Hash("123456"),FirstName="Vize Test",LastName="Öğrencisi "+n,Faculty=person.Faculty,Department=person.Department,Phone=person.Phone };
        accounts.Students.Add(account); await accounts.SaveChangesAsync(); await new ProgramIdentityService(db).EnsureAsync(account);
        await student.Login(no,"123456",true);
        var profile=await student.Get("/Program?view=registration");
        Check(profile.Contains(no)&&profile.Contains("action=\"/Program/Profile\""),"Öğrenci kendi profilini ve güncelleme formunu açtı");
        await student.PostOk("/Program/Profile",new(){["id"]=participation.Id.ToString(),["email"]=person.Email,["phone"]="05000000999"});
        Check((await student.Get("/Program?view=registration")).Contains("05000000999"),"Profil güncellemesi sayfa yenilemede korundu");
        await using(var fresh=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer(connection).Options))
            Check((await fresh.Students.SingleAsync(s=>s.Id==person.Id)).Phone=="05000000999","Profil yeni SQL bağlantısından aynı değerle okundu");
        var member=await db.LegacyMembers.AsNoTracking().SingleAsync(m=>m.StudentNo==no);
        await manager.Get("/Uyeler");
        await manager.PostOk("/ManualRegistration/Complete",new(){["memberIds"]=member.Id.ToString(),["period"]=RegistrationModeService.PeriodFor(DateTimeOffset.UtcNow)});
        var registrationPage=await student.Get("/Kayit");
        Check(registrationPage.Contains("Manuel kontrol tamamlandı")&&!registrationPage.Contains("action=\"/Basvuru/Submit\""),"Manuel kontrol sonucu öğrenci ekranında; dijital evrak formu kapalı");

        var holidays=(await db.Holidays.Select(h=>h.Date).ToListAsync()).ToHashSet();
        List<DateOnly> Dates(DateOnly start)=>Enumerable.Range(0,DateTime.DaysInMonth(start.Year,start.Month)).Select(d=>start.AddDays(d)).Where(d=>d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)&&!holidays.Contains(d)).GroupBy(AttendanceService.Monday).Select(g=>g.First()).ToList();
        async Task Plan(Client client,DateOnly month,string note,bool half)
        {
            var html=await client.Get($"/Program?view=plan&year={month.Year}&month={month.Month}&student={person.Id}");
            Check(html.Contains("action=\"/Program/Plan\""),"Aylık plan formu arayüzde mevcut");
            var fields=new List<KeyValuePair<string,string>> { new("id",participation.Id.ToString()),new("year",month.Year.ToString()),new("month",month.Month.ToString()),new("declaration","true"),new("explanation",note) };
            var dates=Dates(month);
            for(var i=0;i<dates.Count;i++){fields.Add(new("dates",dates[i].ToString("yyyy-MM-dd")));fields.Add(new("slots",half&&i==0?"Öğleden önce":"Tam"));fields.Add(new("classes","false"));fields.Add(new("startTimes","09:00"));fields.Add(new("endTimes",half&&i==0?"12:45":"17:00"));}
            await client.PostListOk("/Program/Plan",fields);
        }
        var marker="VIZE-PLAN-"+no;
        await Plan(student,first,marker,false);
        var plan=await db.Plans.AsNoTracking().Include(p=>p.Days).SingleAsync(p=>p.ParticipationId==participation.Id&&p.Year==first.Year&&p.Month==first.Month);
        Check(plan.Days.Count==Dates(first).Count&&plan.Days.All(d=>d.StartTime==new TimeOnly(9,0)),"Öğrenci aylık planı saatleriyle SQL'e kaydetti");
        Check((await student.Get($"/Program?view=plan&year={first.Year}&month={first.Month}")).Contains(marker),"Kaydedilen plan yeni HTTP isteğinde tekrar görüntülendi");
        await Plan(student,first,marker+"-GUNCEL",true);
        var changed=await db.Plans.AsNoTracking().Include(p=>p.Days).SingleAsync(p=>p.Id==plan.Id);
        Check(changed.Explanation.EndsWith("-GUNCEL")&&changed.Days.Min(d=>d.Hours)==3.75m&&await db.Plans.CountAsync(p=>p.ParticipationId==participation.Id&&p.Year==first.Year&&p.Month==first.Month)==1,"Plan güncellemesi aynı kaydı korudu ve yarım günü kaydetti");
        var next=first.AddMonths(1);
        Check(!(await student.Get($"/Program?view=plan&year={next.Year}&month={next.Month}")).Contains(marker),"Ay filtresi önceki ayın planını getirmedi");
        await Plan(manager,first.AddYears(-1),"VIZE-GECMIS-YIL-"+no,false);
        var prior=await student.Get($"/Program?view=plan&year={first.Year-1}&month={first.Month}");
        Check(prior.Contains("VIZE-GECMIS-YIL-"+no)&&!prior.Contains(marker),"Aynı ayın farklı yılı ayrı kaydedildi ve filtrelendi");
        var csv=await manager.Get($"/Program/Report?year={first.Year}&month={first.Month}&student={person.Id}&export=true");
        Check(csv.Contains(no)&&csv.Contains($"{first.Year}-{first.Month:00}")&&!csv.Contains($"{first.Year-1}-{first.Month:00}"),"Aylık CSV seçilen öğrenci ve yıl/ayla sınırlı");
        var otherParticipation=await db.Participations.Where(p=>p.StudentId==other.Id).Select(p=>p.Id).SingleAsync();
        Check(await student.PostStatus("/Program/Profile",new(){["id"]=otherParticipation.ToString(),["email"]="other@example.invalid",["phone"]="05000000001"})==HttpStatusCode.Forbidden,"Öğrenci başka öğrencinin profilini değiştiremedi");
        var output=Path.GetFullPath("docs/vize/kanitlar/2026-11-02"); Directory.CreateDirectory(output);
        await File.WriteAllTextAsync(Path.Combine(output,"vize-http-fixture.json"),JsonSerializer.Serialize(new{Database=catalog,BaseUrl=baseUrl,StudentNo=no,StudentId=person.Id,ParticipationId=participation.Id,PlanId=plan.Id,Year=first.Year,Month=first.Month,Checks=count},new JsonSerializerOptions{WriteIndented=true}));
        await File.WriteAllTextAsync(Path.Combine(output,"ornek-aylik-rapor.csv"),csv);
        Console.WriteLine($"RESULT: {count} vize HTTP/SQL kontrolü başarılı. Test öğrenci no: {no}");
    }
    static bool RecordContains(string html,string no)=>Regex.Matches(html,"<section[^>]*class=\"[^\"]*program-student[^\"]*\"[\\s\\S]*?</section>").Any(m=>WebUtility.HtmlDecode(m.Value).Contains(no));
    sealed class Client(string baseUrl):IDisposable
    {
        readonly HttpClient http=new(new HttpClientHandler{AllowAutoRedirect=false,CookieContainer=new()}){BaseAddress=new Uri(baseUrl)};
        string token="";
        public async Task<string> Get(string url){using var reply=await http.GetAsync(url);var raw=await reply.Content.ReadAsStringAsync();if(!reply.IsSuccessStatusCode)throw new Exception($"GET {url}: {(int)reply.StatusCode} {raw[..Math.Min(raw.Length,500)]}");var match=Regex.Match(raw,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");if(match.Success)token=WebUtility.HtmlDecode(match.Groups[1].Value);return WebUtility.HtmlDecode(raw);}
        public async Task Login(string username,string password,bool student){await Get("/Iskur");await PostOk(student?"/Iskur/Login":"/Login/Index",student?new Dictionary<string,string>{{"LoginModel.Email",username},{"LoginModel.Password",password}}:new Dictionary<string,string>{{"username",username},{"password",password}});await Get("/Program");}
        public Task PostOk(string url,Dictionary<string,string> fields)=>PostListOk(url,fields.ToList());
        public async Task PostListOk(string url,List<KeyValuePair<string,string>> fields){fields.Add(new("__RequestVerificationToken",token));using var reply=await http.PostAsync(url,new FormUrlEncodedContent(fields));if(reply.StatusCode!=HttpStatusCode.Redirect)throw new Exception($"POST {url}: {(int)reply.StatusCode} {await reply.Content.ReadAsStringAsync()}");}
        public async Task<HttpStatusCode> PostStatus(string url,Dictionary<string,string> fields){fields["__RequestVerificationToken"]=token;using var reply=await http.PostAsync(url,new FormUrlEncodedContent(fields));return reply.StatusCode;}
        public void Dispose()=>http.Dispose();
    }
}
