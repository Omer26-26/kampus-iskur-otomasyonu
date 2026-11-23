using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.EntityFrameworkCore;

// Real persisted, uniquely marked fixtures. Only list/read HTTP routes are exercised.
public static class ScopeReadHttpTests
{
    public static async Task Run(string connection)
    {
        var database=new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection).InitialCatalog;
        if(!database.StartsWith("IskurVerification_",StringComparison.Ordinal))throw new Exception("Synthetic database required.");
        await using var db=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer(connection).Options);
        await using var accounts=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
        var manager=await accounts.Staff.SingleAsync(s=>s.Username=="unit_responsible_test@selcuk.edu.tr");
        var worker=await accounts.Staff.SingleAsync(s=>s.Username=="responsible_staff_test@selcuk.edu.tr");
        var upper=await db.Units.SingleAsync(u=>u.Code=="TEST-WEB");
        var child=await db.Units.SingleAsync(u=>u.Code=="TEST-WEB-1");
        var otherUnit=new ProgramWorkUnit { Faculty=ProgramRoles.ProgramFaculty,Name="Kapsam dışı sentetik birim "+Guid.NewGuid().ToString("N")[..8],Code="SCOPE-"+Guid.NewGuid().ToString("N")[..12] };
        db.Units.Add(otherUnit);
        var marker="SCOPEREAD"+Guid.NewGuid().ToString("N")[..10];
        var today=ProgramRules.Today(DateTimeOffset.UtcNow);
        var students=new List<ProgramStudent>();var members=new List<MemberViewModel>();var applications=new List<SqlApplicationEntity>();
        for(var i=0;i<5;i++)
        {
            var number="263301"+Random.Shared.Next(100,1000);
            while(await accounts.Students.AnyAsync(s=>s.StudentNo==number)||await db.Students.AnyAsync(s=>s.StudentNo==number)||students.Any(s=>s.StudentNo==number))number="263301"+Random.Shared.Next(100,1000);
            var faculty=i==4?"Mühendislik Fakültesi":manager.Faculty;
            var department=i==3?"Sentetik Başka Bölüm":manager.Department;
            var name=marker+"F"+i;
            var person=new ProgramStudent{StudentNo=number,TcNo="98"+number,Name=name+" Fixture",Faculty=faculty,Department=department,Email=number+"@example.invalid",Phone="05000000000",Iban="TR000000000000000000000000",RegistrationYear=today.Year};
            students.Add(person);
            var participation=new Participation{Student=person,Start=new(today.Year,1,1),Decision=marker};
            db.Participations.Add(participation);
            if(i<=2)db.StudentUnitAssignments.Add(new(){Participation=participation,UnitId=i<=1?child.Id:otherUnit.Id,Kind="Actual",From=participation.Start,AssignedBy=manager.Id});
            if(i==0)db.StudentStaffAssignments.Add(new(){Participation=participation,StaffId=worker.Id,From=participation.Start,AssignedBy=manager.Id});
            db.Plans.Add(new(){Participation=participation,Year=today.Year,Month=today.Month,State="Onaylandı",ProfileSnapshot="{}",Days=[new(){Date=today,Slot="Tam",Hours=7.5m}]});
            var member=new MemberViewModel{Id=Guid.NewGuid(),FirstName=name,LastName="Fixture",TcNo=person.TcNo,StudentNo=number,Faculty=faculty,Department=department,Email=person.Email,Phone=person.Phone};
            members.Add(member);db.LegacyMembers.Add(member);
            var application=new SqlApplicationEntity{FirstName=name,LastName="Fixture",TcNo=person.TcNo,StudentNo=number,Faculty=faculty,Department=department,Email=person.Email,Phone=person.Phone,Iban=person.Iban,ApplicationType="ASIL",TrackingCode=marker+"A"+i,Status="BEKLEMEDE"};
            applications.Add(application);accounts.Applications.Add(application);
        }
        await db.SaveChangesAsync();await accounts.SaveChangesAsync();
        var owner=students[0];var account=new SqlStudentEntity{Id=Guid.NewGuid(),FirstName=members[0].FirstName,LastName="Fixture",TcNo=owner.TcNo,StudentNo=owner.StudentNo,StudentEmail=owner.Email,Faculty=owner.Faculty,Department=owner.Department,Phone=owner.Phone,Password=StudentPassword.Hash("123456")};
        accounts.Students.Add(account);await accounts.SaveChangesAsync();
        accounts.AccountLinks.Add(new(){AccountId=account.Id,MemberId=members[0].Id,ProgramStudentId=owner.Id});await accounts.SaveChangesAsync();
        var ids=students.Select(s=>s.Id).ToArray();var memberIds=members.Select(s=>s.Id).ToArray();var applicationIds=applications.Select(s=>s.Id).ToArray();
        async Task<string> Snapshot()=>JsonSerializer.Serialize(new {
            Students=await db.Students.AsNoTracking().Where(s=>ids.Contains(s.Id)).OrderBy(s=>s.Id).ToListAsync(),
            Participations=await db.Participations.AsNoTracking().Where(p=>ids.Contains(p.StudentId)).OrderBy(p=>p.Id).Select(p=>new{p.Id,p.StudentId,p.Start,p.End,p.Unit,p.AdvisorId,p.Decision}).ToListAsync(),
            Members=await db.LegacyMembers.AsNoTracking().Where(m=>memberIds.Contains(m.Id)).OrderBy(m=>m.Id).ToListAsync(),
            Applications=await accounts.Applications.AsNoTracking().Where(a=>applicationIds.Contains(a.Id)).OrderBy(a=>a.Id).ToListAsync()});
        var before=await Snapshot();var results=new List<object>();var checks=new List<bool>();
        var roles=new[]{("Öğrenci",ProgramRoles.Student,owner.StudentNo,"123456"),
            ("Birim sorumlusu",ProgramRoles.UnitResponsible,"unit_responsible_test@selcuk.edu.tr","abcdef"),
            ("Sorumlu personel",ProgramRoles.ResponsibleStaff,"responsible_staff_test@selcuk.edu.tr","abcdef"),
            ("Sekreter",ProgramRoles.Secretary,"secretary_test@selcuk.edu.tr","abcdef"),
            ("Teknik yönetici",ProgramRoles.TechnicalAdmin,"super_test@selcuk.edu.tr","abcdef")};
        for(var roleIndex=0;roleIndex<roles.Length;roleIndex++)
        {
            var (label,role,username,password)=roles[roleIndex];using var http=Client();
            await Login(http,username,password,role);
            var expected=Enumerable.Range(0,5).Where(i=>role switch{
                ProgramRoles.Student=>i==0,
                ProgramRoles.UnitResponsible or ProgramRoles.ResponsibleStaff=>i<=1,
                ProgramRoles.Secretary or ProgramRoles.TechnicalAdmin=>i<=3,
                _=>false}).ToArray();
            async Task Observe(string caseId,string path,int[] visible,string? note=null)
            {
                using var response=await http.GetAsync(path);var body=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
                // A student's own name in the navigation is not a report data row.
                var dataBody=path.StartsWith("/Program/Report",StringComparison.Ordinal)?Regex.Match(body,@"<tbody[^>]*>(.*?)</tbody>",RegexOptions.Singleline|RegexOptions.IgnoreCase).Groups[1].Value:body;
                var actual=Enumerable.Range(0,5).Where(i=>dataBody.Contains(students[i].Name,StringComparison.Ordinal)).ToArray();
                var success=response.StatusCode==HttpStatusCode.OK&&actual.SequenceEqual(visible);
                checks.Add(success);results.Add(new{ id=caseId,role=label,verifiedSessionRole=role,path,httpStatus=(int)response.StatusCode,expectedFixtureIndices=visible,observedFixtureIndices=actual,scopeVerified=success,status=success?"Kısmi doğrulandı":"Uyumsuz",note,limitation="Gerçek SQL fixture ve HTTP liste/filtre kapsamı doğrulandı; menü ve bütün mutasyon yetkileri bu testin dışındadır." });
                Console.WriteLine($"{caseId} {role} {path}: {(success?"PASS":"FAIL")} expected={string.Join(',',visible)} actual={string.Join(',',actual)} HTTP {(int)response.StatusCode}");
            }
            await Observe($"SCOPE-{roleIndex}-PROGRAM","/Program",expected);
            await Observe($"SCOPE-{roleIndex}-REPORT",$"/Program/Report?year={today.Year}&month={today.Month}",expected);
            // Explicit foreign student filter must not widen existing scope.
            await Observe($"SCOPE-{roleIndex}-FOREIGN",$"/Program/Report?year={today.Year}&month={today.Month}&student={students[4].Id}",[],"Program yalnız Teknoloji Fakültesini kapsar");
            if(role==ProgramRoles.TechnicalAdmin)
            {
                await Observe("LEGACY-SUPER-APPLICATIONS","/Admin/Index",[0,1,2,3,4]);
                await Observe("LEGACY-SUPER-MEMBERS","/Uyeler/Index",[0,1,2,3,4]);
            }
            else
            {
                foreach(var path in new[]{"/Admin/Index","/Uyeler/Index"})
                {
                    using var denied=await http.GetAsync(path);var body=await denied.Content.ReadAsStringAsync();var safe=(role==ProgramRoles.Student?denied.StatusCode==HttpStatusCode.Redirect&&denied.Headers.Location?.OriginalString.StartsWith("/Login")==true:denied.StatusCode==HttpStatusCode.Forbidden)&&!students.Any(s=>body.Contains(s.Name));checks.Add(safe);
                    results.Add(new{id="SUPPLEMENT-LEGACY-DENIAL",role=label,path,httpStatus=(int)denied.StatusCode,location=denied.Headers.Location?.OriginalString,scopeVerified=safe});
                }
            }
            if(role==ProgramRoles.Student)await Observe("SUPPLEMENT-KAYIT","/Kayit",[0],"Öğrenci kayıt ekranı yalnız kendi mevcut başvurusunu gösterir");
        }
        using(var anonymous=Client())foreach(var path in new[]{"/Program","/Program/Report?year="+today.Year,"/Admin/Index","/Uyeler/Index","/Kayit"})
        {
            using var response=await anonymous.GetAsync(path);var body=await response.Content.ReadAsStringAsync();var location=response.Headers.Location?.OriginalString;
            var safe=response.StatusCode==HttpStatusCode.Redirect&&location!=null&&(location.StartsWith("/Login")||location.StartsWith("/Iskur"))&&!students.Any(s=>body.Contains(s.Name));checks.Add(safe);results.Add(new{id="SUPPLEMENT-ANONYMOUS",path,httpStatus=(int)response.StatusCode,location,scopeVerified=safe});
        }
        var unchanged=before==await Snapshot();checks.Add(unchanged);
        var output=new{database,marker,fixtures=students.Select((s,i)=>new{i,s.Id,s.StudentNo,s.Name,s.Faculty,s.Department,memberId=members[i].Id,applicationId=applications[i].Id}),businessRowsUnchanged=unchanged,auditRowsExcluded=true,results,passedChecks=checks.Count(x=>x),totalChecks=checks.Count,fullExcelCasePasses=0};
        var reportDir=Path.GetFullPath("outputs/test-run-20261031");Directory.CreateDirectory(reportDir);
        await File.WriteAllTextAsync(Path.Combine(reportDir,"role-read-scope-results.json"),JsonSerializer.Serialize(output,new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"RESULT: {checks.Count(x=>x)}/{checks.Count} scope checks; business rows unchanged={unchanged}.");
        if(checks.Any(x=>!x))throw new Exception("Scope read assertions failed; inspect evidence JSON.");
    }
    static HttpClient Client()=>new(new HttpClientHandler{AllowAutoRedirect=false,CookieContainer=new()}){BaseAddress=new Uri("http://localhost:5190")};
    static async Task Login(HttpClient http,string username,string password,string role)
    {
        var html=await http.GetStringAsync("/");var token=WebUtility.HtmlDecode(Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        var fields=role=="STUDENT"?new Dictionary<string,string>{{"LoginModel.Email",username},{"LoginModel.Password",password}}:new(){{"username",username},{"password",password}};
        fields["__RequestVerificationToken"]=token;using var response=await http.PostAsync(role=="STUDENT"?"/Iskur/Login":"/Login/Index",new FormUrlEncodedContent(fields));
        if(response.StatusCode!=HttpStatusCode.Redirect)throw new Exception("Fixture login failed "+role);
        var dashboard=await http.GetStringAsync("/Program");if(!dashboard.Contains("data-user-role=\""+role+"\""))throw new Exception("Session role mismatch "+role);
    }
}
