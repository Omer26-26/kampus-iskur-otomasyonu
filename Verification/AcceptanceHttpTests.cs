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
        using var manager=new BrowserClient(baseUrl);using var own=new BrowserClient(baseUrl);using var other=new BrowserClient(baseUrl);using var anonymous=new BrowserClient(baseUrl);using var advisor=new BrowserClient(baseUrl);
        await manager.Login("super_test@selcuk.edu.tr","abcdef",false);
        await own.Login(no,password,true);
        await other.Login("233301001","123456",true);
        await advisor.Login("advisor_test@selcuk.edu.tr","abcdef",false);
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
            Check(advisorDownload.StatusCode==HttpStatusCode.Forbidden,"Danışman özel izin belgesine erişemez");
            using var duplicate=await own.Upload(id,name,bytes,mime);
            Check(duplicate.StatusCode==HttpStatusCode.Conflict,"Tekrarlanan belge yüklemesi reddedilir");
        }
        using(var invalid=await own.Upload(leaves[3].Id,"sahte.pdf",Encoding.UTF8.GetBytes("not a pdf"),"application/pdf"))Check(invalid.StatusCode==HttpStatusCode.BadRequest,"Sahte uzantı/içerik reddi");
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
        var now=DateTimeOffset.UtcNow;
        using var created=await manager.Post("/Program/CreateWindow",new(){["start"]=now.AddMinutes(-1).ToOffset(TimeSpan.FromHours(3)).ToString("yyyy-MM-ddTHH:mm"),["end"]=now.AddMinutes(5).ToOffset(TimeSpan.FromHours(3)).ToString("yyyy-MM-ddTHH:mm")});
        Check(created.StatusCode==HttpStatusCode.Redirect&&created.Headers.Location!=null,"Yetkili QR oturumu oluşturur");
        var qrPage=created.Headers.Location!.OriginalString;
        
        var windowId=Guid.Parse(qrPage.Split('/').Last().Split('?')[0]);
        var window=(await db.Windows.FindAsync(windowId))!;
        using var tokenReply=await manager.Http.GetAsync("/Program/Token?id="+windowId);
        using var tokenJson=JsonDocument.Parse(await tokenReply.Content.ReadAsStringAsync());
        var token=tokenJson.RootElement.GetProperty("token").GetString()!;
        Check(tokenReply.IsSuccessStatusCode&&tokenJson.RootElement.GetProperty("svg").GetString()!.Contains("<svg"),"QR endpoint gerçek SVG ve imzalı kod üretir");
        Check(tokenJson.RootElement.GetProperty("expires").GetInt64()<=window.End.ToUnixTimeSeconds(),"QR bitişi oturum sonunu aşmaz");
        using(var forbidden=await own.Http.GetAsync("/Program/Token?id="+windowId))Check(forbidden.StatusCode==HttpStatusCode.Forbidden,"Öğrenci QR üretim endpointine erişemez");
        using(var invalid=await own.Post("/Program/Scan",new(){["token"]=token+"BOZUK"}))Check(invalid.StatusCode==HttpStatusCode.BadRequest,"Değiştirilmiş QR imzası reddedilir");
        using(var missing=await own.Post("/Program/Scan",new(){["token"]=token}))Check(missing.StatusCode==HttpStatusCode.BadRequest,"Konumsuz HTTP QR reddedilir");
        Dictionary<string,string> LocationData() => new(){["token"]=token,["latitude"]="38.02365",["longitude"]="32.50537",["accuracy"]="5",["capturedAt"]=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()};
        using(var accepted=await own.Post("/Program/Scan",LocationData()))Check(accepted.StatusCode==HttpStatusCode.Redirect,"Öğrenci QR ve bina konumu ile devamını kaydeder");
        using(var repeated=await own.Post("/Program/Scan",LocationData()))Check(repeated.StatusCode==HttpStatusCode.Conflict,"Tekrarlanan HTTP QR isteği çift devam oluşturmaz");
        Check(await db.Attendance.CountAsync(a=>a.PlannedDay.PlanId==plan.Id)==1,"SQL üzerinde yalnız bir devam kaydı bulunur");
        var openAttendance=await db.Attendance.AsNoTracking().SingleAsync(a=>a.PlannedDay.PlanId==plan.Id);
        Check(openAttendance.State=="Open"&&openAttendance.Hours==0,"HTTP giriş tek başına günü var yapmaz");
        using var exitCreated=await manager.Post("/Program/CreateWindow",new(){["start"]=now.AddMinutes(-1).ToOffset(TimeSpan.FromHours(3)).ToString("yyyy-MM-ddTHH:mm"),["end"]=now.AddMinutes(5).ToOffset(TimeSpan.FromHours(3)).ToString("yyyy-MM-ddTHH:mm"),["operation"]="Exit"});
        Check(exitCreated.StatusCode==HttpStatusCode.Redirect,"Yetkili HTTP çıkış oturumu oluşturur");
        var exitId=Guid.Parse(exitCreated.Headers.Location!.OriginalString.Split('/').Last().Split('?')[0]);
        using var exitReply=await manager.Http.GetAsync("/Program/Token?id="+exitId);using var exitJson=JsonDocument.Parse(await exitReply.Content.ReadAsStringAsync());
        token=exitJson.RootElement.GetProperty("token").GetString()!;
        using(var completed=await own.Post("/Program/Scan",LocationData()))Check(completed.StatusCode==HttpStatusCode.Redirect,"HTTP çıkış günü tamamlar");
        Check((await db.Attendance.AsNoTracking().SingleAsync(a=>a.PlannedDay.PlanId==plan.Id)).Hours==7.5m,"İki okutma tamamlanınca planın tamamı yazılır");
        token=tokenJson.RootElement.GetProperty("token").GetString()!;
        var ownWindow=await db.Windows.FindAsync(windowId);ownWindow!.End=DateTimeOffset.UtcNow.AddSeconds(-1);await db.SaveChangesAsync();
        using(var expired=await own.Post("/Program/Scan",new(){["token"]=token}))Check(expired.StatusCode==HttpStatusCode.BadRequest,"Kapanmış QR oturumu HTTP üzerinden reddedilir");
        Console.WriteLine($"RESULT: {count} QR/dosya HTTP kontrolü başarılı. Yalnız sentetik kayıtlar eklendi. Fiziksel kamera testi değildir.");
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
            var html=await Http.GetStringAsync("/Iskur");
            token=Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
            using var result=await Post(student?"/Iskur/Login":"/Login/Index",student?new(){["LoginModel.Email"]=username,["LoginModel.Password"]=password}:new(){["username"]=username,["password"]=password});
            if(result.StatusCode!=HttpStatusCode.Redirect)throw new Exception("Sentetik giriş başarısız: "+username);
            html=await Http.GetStringAsync("/Program");token=Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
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



