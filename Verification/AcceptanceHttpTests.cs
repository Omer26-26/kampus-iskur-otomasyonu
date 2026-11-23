using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.EntityFrameworkCore;

static class AcceptanceHttpTests
{
    public static async Task Run(string connection,string baseUrl)
    {
        if(!new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection).InitialCatalog.StartsWith("IskurVerification_",StringComparison.Ordinal)
            || !Uri.TryCreate(baseUrl,UriKind.Absolute,out var url) || !url.IsLoopback || url.Port!=5190)
            throw new InvalidOperationException("Yalnız sentetik SQL ve 5190 yerel test sunucusu kullanılabilir.");
        var count=0;
        void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);count++;}
        await using var db=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer(connection).Options);
        await using var accounts=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
        var marker=Guid.NewGuid().ToString("N");
        var no="253301"+Random.Shared.Next(100,999).ToString();
        var tc="99"+no;
        const string password="123456";
        var today=ProgramRules.Today(DateTimeOffset.UtcNow);
        var student=new ProgramStudent{TcNo=tc,StudentNo=no,Name="Kabul Testi "+marker[..8],Faculty="Teknoloji Fakültesi",Department="Sentetik Kabul",Email=no+"@ogr.selcuk.edu.tr",Phone="05000000000",Iban="TR000000000000000000000000",RegistrationYear=today.Year};
        var participation=new Participation{Student=student,Start=today,WorkUnit=new ProgramWorkUnit {Faculty=student.Faculty,Name="Konum Testi "+marker,Latitude=38,Longitude=32,RadiusMeters=50}};
        db.Participations.Add(participation);
        var memberId=Guid.NewGuid();
        db.LegacyMembers.Add(new(){Id=memberId,TcNo=tc,StudentNo=no,Email=student.Email,FirstName="Kabul",LastName="Testi",Faculty=student.Faculty,Department=student.Department,Phone=student.Phone});
        var plan=new MonthlyPlan{Participation=participation,Year=today.Year,Month=today.Month,State="Onaylandı",ProfileSnapshot="{}",Days=[new(){Date=today,Slot="Tam",Hours=7.5m}]};
        db.Plans.Add(plan);
        var leaves=Enumerable.Range(1,6).Select(i=>new ProgramLeave{Participation=participation,Start=today.AddDays(i),End=today.AddDays(i),Reason="SENTETİK DOSYA KABUL TESTİ "+marker,Days=1}).ToArray();
        db.Leaves.AddRange(leaves);await db.SaveChangesAsync();
        var account=new IskurOtomasyonu.Models.Sql.SqlStudentEntity{Id=Guid.NewGuid(),TcNo=tc,StudentNo=no,StudentEmail=student.Email,Password=StudentPassword.Hash(password),FirstName="Kabul",LastName="Testi",Faculty=student.Faculty,Department=student.Department,Phone=student.Phone};
        accounts.Students.Add(account);
        accounts.AccountLinks.Add(new(){AccountId=account.Id,ProgramStudentId=student.Id,MemberId=memberId});
        await accounts.SaveChangesAsync();
        using var manager=new BrowserClient(baseUrl);using var own=new BrowserClient(baseUrl);using var other=new BrowserClient(baseUrl);using var anonymous=new BrowserClient(baseUrl);using var advisor=new BrowserClient(baseUrl);using var legacy=new BrowserClient(baseUrl);
        await manager.Login("secretary_test@selcuk.edu.tr","abcdef",false);
        await own.Login(no,password,true);
        await other.Login("233301001","123456",true);
        await advisor.Login("responsible_staff_test@selcuk.edu.tr","abcdef",false);
        using(var denied=await legacy.TryStaffLogin("legacy_head_test@selcuk.edu.tr","abcdef"))
            Check(denied.StatusCode==HttpStatusCode.Redirect &&
                denied.Headers.Location?.OriginalString.Contains("login=staff",StringComparison.OrdinalIgnoreCase)==true,
                "Eski HEAD rolü gerçek girişte reddedilir");
        var pdf=PdfFixture();
        var png=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jK1sAAAAASUVORK5CYII=");
        var jpg=await File.ReadAllBytesAsync(Path.Combine("wwwroot","img","students-campus.jpg"));
        var files=new[]{("Türkçe belge.pdf",pdf,"application/pdf"),("görsel.png",png,"image/png"),("fotoğraf.jpg",jpg,"image/jpeg")};
        for(var i=0;i<files.Length;i++)
        {
            var (name,bytes,mime)=files[i];var id=leaves[i].Id;
            using var upload=await own.Upload(id,name,bytes,mime);
            Check(upload.StatusCode==HttpStatusCode.Redirect && upload.Headers.Location?.OriginalString=="/Program",$"{Path.GetExtension(name)} multipart yükleme");
            using var download=await own.Http.GetAsync("/Program/LeaveDocument?id="+id);
            Check(download.StatusCode==HttpStatusCode.OK && (await download.Content.ReadAsByteArrayAsync()).SequenceEqual(bytes),$"{Path.GetExtension(name)} indirme baytları birebir korunur");
            using var managerDownload=await manager.Http.GetAsync("/Program/LeaveDocument?id="+id);
            Check(managerDownload.StatusCode==HttpStatusCode.OK,"Yetkili özel belgeyi indirebilir");
            using var otherDownload=await other.Http.GetAsync("/Program/LeaveDocument?id="+id);
            Check(otherDownload.StatusCode==HttpStatusCode.NotFound,"Başka öğrenci özel belgeyi indiremez");
            using var advisorDownload=await advisor.Http.GetAsync("/Program/LeaveDocument?id="+id);
            Check(advisorDownload.StatusCode==HttpStatusCode.Forbidden,"Sorumlu Personel özel izin belgesine erişemez");
            using var duplicate=await own.Upload(id,name,bytes,mime);
            Check(duplicate.StatusCode==HttpStatusCode.Conflict,"Tekrarlanan belge yüklemesi reddedilir");
        }
        // PDF content signature checks belong to the unresolved document workflow;
        // this suite verifies the current extension, size, scope, and storage contract.
        Console.WriteLine("SKIP: Sahte PDF içerik imzası reddi — belge kabul kuralı henüz kararlaştırılmadı.");
        using(var invalid=await own.Upload(leaves[3].Id,"komut.exe",pdf,"application/octet-stream"))Check(invalid.StatusCode==HttpStatusCode.BadRequest,"İzin verilmeyen uzantı reddi");
        using(var invalid=await own.Upload(leaves[3].Id,"bos.pdf",[],"application/pdf"))Check(invalid.StatusCode==HttpStatusCode.BadRequest,"Boş dosya reddi");
        var oversized=new byte[10*1024*1024+1];pdf.CopyTo(oversized,0);
        using(var invalid=await own.Upload(leaves[3].Id,"buyuk.pdf",oversized,"application/pdf"))Check(invalid.StatusCode==HttpStatusCode.BadRequest,"10 MB sınırını aşan dosya reddi");
        using(var forbidden=await other.Upload(leaves[3].Id,"baskasi.pdf",pdf,"application/pdf"))Check(forbidden.StatusCode==HttpStatusCode.Forbidden,"Başka öğrencinin talebine dosya yüklenemez");
        var parallel=await Task.WhenAll(own.Upload(leaves[3].Id,"ilk.pdf",pdf,"application/pdf"),own.Upload(leaves[3].Id,"ikinci.pdf",pdf,"application/pdf"));
        try { Check(parallel.Count(r=>r.StatusCode==HttpStatusCode.Redirect)==1&&parallel.Count(r=>r.StatusCode==HttpStatusCode.Conflict)==1,"Eşzamanlı iki yüklemeden yalnız biri kaydedilir"); }
        finally {foreach(var response in parallel)response.Dispose();}
        using(var traversal=await own.Upload(leaves[4].Id,"../../deneme.pdf",pdf,"application/pdf"))Check(traversal.StatusCode==HttpStatusCode.Redirect,"Yol içeren dosya adı güvenli depoya alınır");
        db.ChangeTracker.Clear();var stored=await db.Leaves.FindAsync(leaves[4].Id);
        Check(stored!.DocumentName=="deneme.pdf"&&stored.DocumentPath!=null&&Path.GetFileName(stored.DocumentPath)==stored.DocumentPath,"Belge adı ve depolama yolu dizin geçişinden arındırılır");
        using(var direct=await anonymous.Http.GetAsync("/uploads/"+stored.DocumentPath))Check(direct.StatusCode==HttpStatusCode.NotFound,"Özel dosyanın statik URL erişimi kapalı");
        using(var anonymousDownload=await anonymous.Http.GetAsync("/Program/LeaveDocument?id="+leaves[0].Id))Check(anonymousDownload.StatusCode==HttpStatusCode.Redirect,"Anonim özel belge isteği girişe yönlenir");
        var closed=await db.Leaves.FindAsync(leaves[5].Id);closed!.State="Reddedildi";await db.SaveChangesAsync();
        using(var invalid=await own.Upload(closed.Id,"kapali.pdf",pdf,"application/pdf"))Check(invalid.StatusCode==HttpStatusCode.Conflict,"Kapanmış izin talebine belge yüklenemez");
        var qrDate=ProgramRules.Today(DateTimeOffset.UtcNow).AddDays(1);
        string QrTime(string time)=>$"{qrDate:yyyy-MM-dd}T{time}";
        using(var legacyWindow=await manager.Post("/Program/CreateWindow",new(){["start"]=QrTime("08:30"),["end"]=QrTime("09:00")}))
            Check(legacyWindow.StatusCode==HttpStatusCode.Gone,"Eski tekil QR oturumu kapalıdır");
        using var created=await manager.Post("/Program/CreateAttendanceWindows",new(){
            ["entryStart"]=QrTime("08:30"),["entryEnd"]=QrTime("09:00"),
            ["exitStart"]=QrTime("16:30"),["exitEnd"]=QrTime("17:00"),
            ["unitId"]=participation.UnitId!.Value.ToString()});
        Check(created.StatusCode==HttpStatusCode.Redirect && created.Headers.Location!=null,
            "Sekreter fiilî birime bağlı günlük giriş ve çıkış QR aralıklarını açar");
        var windowId=Guid.Parse(created.Headers.Location!.OriginalString.Split('/').Last().Split('?')[0]);
        var window=await db.Windows.AsNoTracking().SingleAsync(w=>w.Id==windowId);
        Check(window.UnitId==participation.UnitId && window.GroupId!=null &&
            await db.Windows.AnyAsync(w=>w.GroupId==window.GroupId&&w.Operation=="Exit"&&w.UnitId==window.UnitId),
            "QR giriş/çıkış oturumları aynı birim ve grup altında eşleşir");
        using(var early=await manager.Http.GetAsync("/Program/Token?id="+windowId))
            Check(early.StatusCode==HttpStatusCode.BadRequest,"QR kodu aralık başlamadan üretilmez");
        using(var forbidden=await own.Http.GetAsync("/Program/Token?id="+windowId))
            Check(forbidden.StatusCode==HttpStatusCode.Forbidden,"Öğrenci QR üretim endpointine erişemez");
        using(var invalid=await own.Post("/Program/Scan",new(){["token"]="bozuk"}))
            Check(invalid.StatusCode==HttpStatusCode.BadRequest,"Bozuk QR içeriği reddedilir");
        Check(!await db.Attendance.AnyAsync(a=>a.PlannedDay.PlanId==plan.Id),
            "Süre başlamadan öğrenciye devam veya ücretli saat yazılmaz");
        Console.WriteLine($"RESULT: {count} güncel rol/QR/dosya HTTP kontrolü başarılı. Yalnız sentetik kayıtlar eklendi.");
    }
    static byte[] PdfFixture()
    {
        const string content="BT /F1 12 Tf 40 100 Td (Synthetic acceptance document) Tj ET\n";
        string[] objects=["<< /Type /Catalog /Pages 2 0 R >>","<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 200] /Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R >>",
            $"<< /Length {content.Length} >>\nstream\n{content}endstream","<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"];
        var text=new StringBuilder("%PDF-1.4\n");var offsets=new List<int>();
        for(var i=0;i<objects.Length;i++){offsets.Add(text.Length);text.Append($"{i+1} 0 obj\n{objects[i]}\nendobj\n");}
        var xref=text.Length;text.Append($"xref\n0 {objects.Length+1}\n0000000000 65535 f \n");
        foreach(var offset in offsets)text.Append(offset.ToString("D10")+" 00000 n \n");
        text.Append($"trailer\n<< /Size {objects.Length+1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(text.ToString());
    }
    sealed class BrowserClient:IDisposable
    {
        public HttpClient Http {get;}
        string token="";
        public BrowserClient(string url){Http=new(new HttpClientHandler{AllowAutoRedirect=false,CookieContainer=new()}){BaseAddress=new Uri(url)};}
        public async Task Login(string username,string password,bool student)
        {
            var html=await Http.GetStringAsync("/");
            token=Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
            using var result=await Post(student?"/Iskur/Login":"/Login/Index",student?new(){["LoginModel.Email"]=username,["LoginModel.Password"]=password}:new(){["username"]=username,["password"]=password});
            if(result.StatusCode!=HttpStatusCode.Redirect)throw new Exception("Sentetik giriş başarısız: "+username);
            html=await Http.GetStringAsync("/Program");token=Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        }
        public async Task<HttpResponseMessage> TryStaffLogin(string username,string password)
        {
            var html=await Http.GetStringAsync("/");
            token=Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
            return await Post("/Login/Index",new(){["username"]=username,["password"]=password});
        }
        public Task<HttpResponseMessage> Post(string path,Dictionary<string,string> values){values["__RequestVerificationToken"]=token;return Http.PostAsync(path,new FormUrlEncodedContent(values));}
        public async Task<HttpResponseMessage> Upload(Guid id,string name,byte[] bytes,string mime)
        {
            using var form=new MultipartFormDataContent();form.Add(new StringContent(id.ToString()),"id");form.Add(new StringContent(token),"__RequestVerificationToken");
            var content=new ByteArrayContent(bytes);content.Headers.ContentType=new(mime);form.Add(content,"document",name);
            return await Http.PostAsync("/Program/AttachLeaveDocument",form);
        }
        public void Dispose()=>Http.Dispose();
    }
}



