using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

static class StaticQrTests
{
    public static void Export()
    {
        var folder=Path.GetFullPath("docs/qr-posters");Directory.CreateDirectory(folder);
        foreach(var mapping in AttendanceCampusSeed.Mappings()){
            using var generator=new QRCoder.QRCodeGenerator();using var data=generator.CreateQrCode(StaticQrRules.Payload(mapping.PosterId),QRCoder.QRCodeGenerator.ECCLevel.Q);using var svg=new QRCoder.SvgQRCode(data);
            var filename=mapping.Faculty=="Teknoloji Fakültesi"?"teknoloji-fakultesi":mapping.PosterId.ToString("N");
            File.WriteAllText(Path.Combine(folder,filename+".svg"),svg.GetGraphic(10));
            if(mapping.Faculty!="Teknoloji Fakültesi")continue;
            using var png=new QRCoder.PngByteQRCode(data);File.WriteAllBytes(Path.Combine(folder,filename+".png"),png.GetGraphic(8));
            var width=data.ModuleMatrix.Count*8;var rgba=new byte[width*width*4];
            for(var y=0;y<width;y++)for(var x=0;x<width;x++){var i=(y*width+x)*4;var value=data.ModuleMatrix[y/8][x/8]?(byte)0:(byte)255;rgba[i]=value;rgba[i+1]=value;rgba[i+2]=value;rgba[i+3]=255;}
            File.WriteAllBytes(Path.Combine(folder,filename+".rgba"),rgba);
            File.WriteAllText(Path.Combine(folder,filename+".json"),System.Text.Json.JsonSerializer.Serialize(new{Width=width,Payload=StaticQrRules.Payload(mapping.PosterId)}));
        }
        Console.WriteLine("24 fakülte için sabit SVG; Teknoloji için PNG ve okuma doğrulama verisi üretildi.");
    }
    public static async Task Run()
    {
        var count=0;void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);count++;}
        var posterId=AttendanceCampusSeed.Id("poster:Teknoloji Fakültesi");
        var payload=StaticQrRules.Payload(posterId);
        Check(StaticQrRules.TryParse(payload,out var parsed)&&parsed==posterId,"Sabit fakülte kodu doğru ayrıştırılır");
        Check(!StaticQrRules.TryParse("https://example.invalid",out _)&&!StaticQrRules.TryParse("ISKUR:1:"+Guid.Empty.ToString("N"),out _),"Yabancı ve boş QR reddi");
        var date=new DateOnly(2026,10,23);
        Check(StaticQrRules.WindowId(posterId,date,"Entry")!=StaticQrRules.WindowId(posterId,date,"Exit"),"Aynı sabit QR için giriş/çıkış kayıtları ayrı");
        Check(StaticQrRules.GroupId(posterId,date)!=StaticQrRules.GroupId(posterId,date.AddDays(1)),"Sabit QR değişmeden her gün ayrı katılım");
        var mappings=AttendanceCampusSeed.Mappings();
        Check(mappings.Count==24&&mappings.Select(f=>f.PosterId).Distinct().Count()==24&&mappings.All(f=>f.PosterId!=Guid.Empty),"24 fakültenin kalıcı QR kimlikleri tekil");

        await using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
        await using var db=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        await using var legacy=new LegacyDbContext(new DbContextOptionsBuilder<LegacyDbContext>().UseSqlite(connection).Options);
        await db.Database.ExecuteSqlRawAsync(legacy.Database.GenerateCreateScript());
        await using var accountConnection=new SqliteConnection("Data Source=:memory:");await accountConnection.OpenAsync();
        await using var accounts=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(accountConnection).Options);
        await accounts.Database.EnsureCreatedAsync();
        await accounts.Database.ExecuteSqlRawAsync("CREATE TABLE StudentAccountLink (AccountId TEXT PRIMARY KEY, ProgramStudentId TEXT NOT NULL, MemberId TEXT NOT NULL)");
        var person=new ProgramStudent{TcNo="10000000146",StudentNo="233301009",Name="Sabit QR Testi",Faculty="Teknoloji Fakültesi",Department="Test",Email="static@example.invalid",Phone="05000000000",Iban="TR000000000000000000000000"};
        var participation=new Participation{Student=person,Start=date.AddDays(-1)};
        var plan=new MonthlyPlan{Participation=participation,Year=2026,Month=10,State="Onaylandı",ProfileSnapshot="{}",Days=[new(){Date=date,Hours=7.5m},new(){Date=date.AddDays(3),Hours=7.5m}]};
        db.Plans.Add(plan);
        var memberId=Guid.NewGuid();db.LegacyMembers.Add(new(){Id=memberId,TcNo=person.TcNo,StudentNo=person.StudentNo,Email=person.Email,FirstName="Sabit",LastName="QR",Faculty=person.Faculty,Department=person.Department,Phone=person.Phone});await db.SaveChangesAsync();
        var account=new IskurOtomasyonu.Models.Sql.SqlStudentEntity{Id=Guid.NewGuid(),TcNo=person.TcNo,StudentNo=person.StudentNo,StudentEmail=person.Email,Password=StudentPassword.Hash("Synthetic-Static-Only!"),FirstName="Sabit",LastName="QR",Faculty=person.Faculty,Department=person.Department,Phone=person.Phone};
        accounts.Students.Add(account);accounts.AccountLinks.Add(new(){AccountId=account.Id,ProgramStudentId=person.Id,MemberId=memberId});await accounts.SaveChangesAsync();
        var session=new MemorySession();session.SetString(IskurController.StudentIdKey,account.Id.ToString());
        var access=new ProgramAccess(accounts);Check(await access.Load(session),"Öğrenci kendi hesabıyla yüklenir");
        ProgramController Controller(DateTimeOffset time){var controller=new ProgramController(db,accounts,access,new FrozenClock(time)){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=session}}};controller.TempData=new TempDataDictionary(controller.HttpContext,new MemoryTempData());return controller;}
        var morning=new DateTimeOffset(2026,10,23,9,5,0,TimeSpan.FromHours(3));
        var entry=Controller(morning);
        Check(await entry.StaticScan("yabancı",38.02365,32.50537,5,morning.ToUnixTimeMilliseconds()) is BadRequestObjectResult,"Yabancı QR sunucuda reddedilir");
        Check(await entry.StaticScan(StaticQrRules.Payload(AttendanceCampusSeed.Id("poster:Fen Fakültesi")),38.02365,32.50537,5,morning.ToUnixTimeMilliseconds()) is BadRequestObjectResult,"Aynı kampüste bile başka fakülte QR'ı reddedilir");
        Check(await Controller(morning.AddHours(-1)).StaticScan(payload,38.02365,32.50537,5,morning.AddHours(-1).ToUnixTimeMilliseconds()) is BadRequestObjectResult,"Saat dışında sabit QR reddi");
        Check(await db.Windows.CountAsync()==0,"Saat dışı deneme günlük oturum oluşturmaz");
        Check(await entry.StaticScan(payload) is BadRequestObjectResult,"Konumsuz sabit QR reddi");
        Check(await entry.StaticScan(payload,39,33,5,morning.ToUnixTimeMilliseconds()) is BadRequestObjectResult,"Kampüs dışından sabit QR reddi");
        Check(await db.Attendance.CountAsync()==0,"Retler devam kaydı oluşturmaz");
        Check(await entry.StaticScan(payload,38.02365,32.50537,5,morning.ToUnixTimeMilliseconds()) is RedirectToActionResult,"Sabit QR ile giriş otomatik kaydedilir");
        Check((await db.Attendance.SingleAsync()).State=="Open"&&(await db.Attendance.SingleAsync()).Hours==0,"Giriş tek başına günü var yapmaz");
        Check(await entry.StaticScan(payload,38.02365,32.50537,5,morning.ToUnixTimeMilliseconds()) is ConflictObjectResult,"Tekrar giriş engellenir");
        Check(await db.Windows.CountAsync()==2,"Yönetici başlatmadan günlük çift yalnız bir kez oluşur");
        var evening=morning.AddHours(8);
        Check(await Controller(evening).StaticScan(payload,38.02365,32.50537,5,evening.ToUnixTimeMilliseconds()) is RedirectToActionResult,"Aynı sabit QR ile çıkış otomatik kaydedilir");
        Check((await db.Attendance.SingleAsync()).Hours==7.5m&&(await db.Attendance.SingleAsync()).State=="Complete","İki okutma tamamlanınca gün var");
        Check(await Controller(evening).StaticScan(payload,38.02365,32.50537,5,evening.ToUnixTimeMilliseconds()) is ConflictObjectResult,"Tekrar çıkış engellenir");
        var nextExit=evening.AddDays(3);
        Check(await Controller(nextExit).StaticScan(payload,38.02365,32.50537,5,nextExit.ToUnixTimeMilliseconds()) is ConflictObjectResult,"Yeni günün girişsiz çıkışı reddedilir");
        Check(entry.StaticPoster(posterId) is StatusCodeResult{StatusCode:403},"Öğrenci afiş yönetemez");
        Check(await db.Audits.AnyAsync(a=>a.Action=="QR reddi")&&await db.Audits.AnyAsync(a=>a.Action=="QR çıkış"),"Sabit QR ret ve sonuçları loglanır");
        Console.WriteLine($"{count} sabit QR kontrolü başarılı.");
    }
}
