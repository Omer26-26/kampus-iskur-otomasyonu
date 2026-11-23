using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using System.Text;
using System.Text.Json;

static class RegistrationDecisionTests
{
    public static async Task Run(string connection)
    {
        var catalog=new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection).InitialCatalog;
        if(!System.Text.RegularExpressions.Regex.IsMatch(catalog,@"\AIskurVerification_RegistrationDecisions_\d{8}_\d{6}_[a-f0-9]{8}\z"))
            throw new Exception("Yalnız yeni tarihli ve rastgele ekli sentetik kayıt kararları veritabanı.");
        // Refuse every existing database before schema or migration code can run.
        var masterBuilder=new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection){InitialCatalog="master"};
        await using(var master=new Microsoft.Data.SqlClient.SqlConnection(masterBuilder.ConnectionString)){
            await master.OpenAsync();
            await using var exists=master.CreateCommand();exists.CommandText="SELECT DB_ID(@catalog)";exists.Parameters.AddWithValue("@catalog",catalog);
            if(await exists.ExecuteScalarAsync() is not DBNull)throw new InvalidOperationException("Mevcut veritabanı değiştirilemez; yeni bir fixture adı seçiniz.");
            await using var create=master.CreateCommand();create.CommandText=$"CREATE DATABASE [{catalog}]";await create.ExecuteNonQueryAsync();
        }
        Console.WriteLine("Created fresh synthetic database: "+catalog);
        var evidence=new List<string>();
        var count=0;void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);evidence.Add(name);count++;}
        await using var accounts=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
        foreach(var batch in System.Text.RegularExpressions.Regex.Split(await File.ReadAllTextAsync("Data/local-application-schema.sql"),@"(?im)^GO\s*$"))if(!string.IsNullOrWhiteSpace(batch))await accounts.Database.ExecuteSqlRawAsync(batch);
        await accounts.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync("Data/local-staff-schema.sql"));
        await using var db=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer(connection,s=>s.MigrationsHistoryTable("ProgramMigrationHistory")).Options);
        await Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>(db.Database).MigrateAsync("20261023173037_RegistrationDecisions");
        await using var legacy=new LegacyDbContext(new DbContextOptionsBuilder<LegacyDbContext>().UseSqlServer(connection,s=>s.MigrationsHistoryTable("LegacyMigrationHistory")).Options);await legacy.Database.MigrateAsync();await db.Database.MigrateAsync();
        var root=Path.GetFullPath(Path.Combine("outputs/test-run-20261031",catalog));Directory.CreateDirectory(root);var store=new SqlApplicationStore(accounts,new StoreEnvironment(root));
        var members=new MemberService(new DecisionLegacyFactory(connection));var registration=new RegistrationService(members,store,db);
        var faculty="Teknoloji Fakültesi";
        SqlStaffEntity Staff(string username,string role,string title,string school){var value=new SqlStaffEntity{Id=Guid.NewGuid(),Username=username+"@selcuk.edu.tr",FullName=username,Role=role,Title=title,Faculty=school,Department="Test Bölümü",IsActive=true};var salt=System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);value.PasswordSalt=Convert.ToBase64String(salt);value.PasswordHash=Convert.ToBase64String(System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2("abcdef",salt,100_000,System.Security.Cryptography.HashAlgorithmName.SHA256,32));accounts.Staff.Add(value);return value;}
        var dean=Staff("dean_test","FACULTY","Dekan",faculty);var secretary=Staff("secretary_test",ProgramRoles.Secretary,"Fakülte sekreteri",faculty);var super=Staff("super_test",ProgramRoles.TechnicalAdmin,"",faculty);var head=Staff("head_test","HEAD","",faculty);var advisor=Staff("advisor_test","ADVISOR","",faculty);var outsider=Staff("other_test","FACULTY","Dekan","Fen Fakültesi");await accounts.SaveChangesAsync();
        var seeds=new List<(SqlStudentEntity Account,MemberViewModel Member)>();
        for(int i=1;i<=5;i++){
            var account=new SqlStudentEntity{Id=Guid.NewGuid(),StudentNo=$"23330170{i}",TcNo=$"1000000070{i}",FirstName="Test",LastName=$"Öğrenci{i}",StudentEmail=$"23330170{i}@ogr.selcuk.edu.tr",Password=StudentPassword.Hash("123456"),Faculty=faculty,Department="Test Bölümü",Phone="05000000000"};accounts.Students.Add(account);await accounts.SaveChangesAsync();await new ProgramIdentityService(db).EnsureAsync(account);var member=await registration.FindMemberAsync(account.TcNo,account.StudentNo)??throw new Exception();seeds.Add((account,member));
        }
        MemorySession Session(SqlStaffEntity staff){var s=new MemorySession();s.SetString("StaffId",staff.Id.ToString());s.SetString(LoginController.AdminSessionKey,"true");return s;}
        RegistrationDecisionsController Controller(MemorySession session){var c=new RegistrationDecisionsController(db,new ProgramAccess(accounts),store,registration,TimeProvider.System){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=session}}};c.TempData=new TempDataDictionary(c.HttpContext,new MemoryTempData());return c;}
        var first=seeds[0].Member;var start=new DateOnly(2026,10,23);
        Check(await Controller(Session(head)).StartWithoutDocuments(first.Id,start,"Test") is StatusCodeResult{StatusCode:403},"Bölüm başkanı belge atlayamaz");
        Check(await Controller(Session(advisor)).StartWithoutDocuments(first.Id,start,"Test") is StatusCodeResult{StatusCode:403},"Danışman belge atlayamaz");
        Check(await Controller(Session(outsider)).StartWithoutDocuments(first.Id,start,"Test") is StatusCodeResult{StatusCode:403},"Başka fakülte dekanı belge atlayamaz");
        Check(await Controller(Session(dean)).StartWithoutDocuments(first.Id,start,"Test") is StatusCodeResult{StatusCode:403},"Eski dekan rolü belge atlayamaz");
        Check(await Controller(Session(secretary)).StartWithoutDocuments(first.Id,start,"Test") is StatusCodeResult{StatusCode:403},"Eski belge kararı uç noktası sekretere açık değildir");
        Check(await Controller(Session(super)).StartWithoutDocuments(first.Id,start," ") is BadRequestObjectResult,"Gerekçesiz başlangıç reddi");
        Check(await Controller(Session(super)).StartWithoutDocuments(first.Id,default,"Test") is BadRequestObjectResult,"Tarihsiz başlangıç reddi");
        foreach(var member in seeds.Take(3).Select(s=>s.Member))Check(await Controller(Session(super)).StartWithoutDocuments(member.Id,start,"Test sürecinde belge beklemeden başlangıç") is RedirectToActionResult,"SUPER belge beklemeden başlatır: "+member.StudentNo);
        Check(await Controller(Session(super)).StartWithoutDocuments(first.Id,start,"Tekrar") is ConflictObjectResult,"Mükerrer katılım engeli");
        var state=await registration.ForMemberAsync(first);Check(state.State=="BELGESIZ_BASLADI"&&state.Override?.Start==start,"Öğrenci başlangıç kararını SQL'den yeniden görüntüler");
        Check(await db.Participations.CountAsync(p=>p.Student.StudentNo==first.StudentNo)==1,"Belgesiz başlangıç gerçek program katılımı oluşturur");
        Check(await db.Audits.CountAsync(a=>a.Action=="Belge beklemeden katılım")==3,"Üç başlangıç için gerekçeli denetim kayıtları");
        var app=new ApplicationEntity{TcNo=seeds[3].Account.TcNo,StudentNo=seeds[3].Account.StudentNo,FirstName="Test",LastName="Öğrenci4",Faculty=faculty,Department="Test Bölümü",Email=seeds[3].Account.StudentEmail,Phone="05000000000",Iban="TR000000000000000000000000",ApplicationType="YURTTA_KALAN",TrackingCode="TEST-REGISTRATION-DECISION",Status="BEKLEMEDE"};
        var docs=RegistrationService.Required(app.ApplicationType).Select(r=>new ApplicationDocumentEntity{ApplicationId=app.Id,DocumentCategory=r.Key,DocumentName=r.Value,FileName="test.pdf",FilePath="/uploads/test.pdf",FileSize=20,ContentType="application/pdf"}).ToList();await store.SaveApplicationAsync(app,docs);
        Check(await registration.CompleteAsync(app),"Başlangıç belgeleri tam");
        Check(await Controller(Session(advisor)).RejectDocument(app.Id,docs[0].Id,"Test") is StatusCodeResult{StatusCode:403},"Danışman belge reddedemez");
        Check(await Controller(Session(outsider)).RejectDocument(app.Id,docs[0].Id,"Test") is StatusCodeResult{StatusCode:403},"Başka fakülte belgesine erişim reddi");
        Check(await Controller(Session(secretary)).RejectDocument(app.Id,docs[0].Id,"Test") is StatusCodeResult{StatusCode:403},"Eski belge kararı uç noktası sekretere açık değildir");
        Check(await Controller(Session(super)).RejectDocument(app.Id,Guid.NewGuid(),"Test") is NotFoundResult,"Başka belge kimliği reddi");
        Check(await Controller(Session(super)).RejectDocument(app.Id,docs[0].Id,"") is BadRequestObjectResult,"Gerekçesiz belge reddi engellenir");
        Check(await Controller(Session(super)).RejectDocument(app.Id,docs[0].Id,"Belge okunaksız; tekrar yükleyiniz.") is RedirectToActionResult,"Teknik yönetici belgeyi gerekçeyle reddeder");
        Check(!await registration.CompleteAsync(app),"Reddedilen belge tamamlanmış sayılamaz");
        Check((await store.GetApplicationByIdAsync(app.Id))?.Status=="EKSIK_BELGE","Başvuru durumu SQL'de eksik belgeye döner");
        Check(await Controller(Session(super)).RejectDocument(app.Id,docs[0].Id,"Tekrar") is ConflictObjectResult,"Aynı belge için mükerrer ret engeli");
        accounts.ChangeTracker.Clear(); // Yeni HTTP isteğinin yeni DbContext davranışını taklit eder.
        var session=new MemorySession();session.SetString(IskurController.StudentIdKey,seeds[3].Account.Id.ToString());session.SetString(IskurController.StudentTcNoKey,app.TcNo);session.SetString(IskurController.StudentNoKey,app.StudentNo);
        var upload=new BasvuruController(store,null!,registration){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=session}}};upload.TempData=new TempDataDictionary(upload.HttpContext,new MemoryTempData());
        var bytes=Encoding.UTF8.GetBytes("%PDF-1.4\nTest replacement document");using var stream=new MemoryStream(bytes);var file=new FormFile(stream,0,bytes.Length,"File","yeniden.pdf"){Headers=new HeaderDictionary(),ContentType="application/pdf"};
        Check(await upload.UploadMissingDocument(new(){ApplicationId=app.Id,DocumentCategory=docs[0].DocumentCategory,File=file}) is RedirectToActionResult,"Öğrenci reddedilen belgeyi yeniden yükler");
        Check(await registration.CompleteAsync(app),"Yeni dosya sonrasında belgeler tekrar tamamlanır");
        Check((await store.GetApplicationDocumentsAsync(app.Id)).Count==9,"Eski retli dosya silinmeden yeni sürüm eklenir");
        var again=await registration.ForMemberAsync(seeds[3].Member);Check(again.State=="INCELEME"&&again.Reviews.Single().Reason.Contains("okunaksız"),"Yeni bağlantı akışında ret gerekçesi ve inceleme durumu görüntülenir");
        await using(var reopened=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer(connection).Options)){Check(await reopened.DocumentReviews.CountAsync()==1&&await reopened.EnrollmentOverrides.CountAsync()==3,"Kayıtlar yeni DbContext ile SQL'den okunur");}
        await File.WriteAllTextAsync(Path.Combine(root,"registration-decision-fixtures.json"),JsonSerializer.Serialize(new{PendingMember=seeds[4].Member.Id,ApplicationId=app.Id,DocumentId=docs[1].Id,StudentNo=seeds[3].Account.StudentNo,BypassStudent=seeds[0].Account.StudentNo}));
        await RegistrationDecisionCaseReport.Write(catalog,evidence);
        Console.WriteLine($"RESULT: {count} kayıt/belge SQL kontrolü başarılı.");
    }
}
sealed class DecisionLegacyFactory(string connection):IDbContextFactory<LegacyDbContext>{public LegacyDbContext CreateDbContext()=>new(new DbContextOptionsBuilder<LegacyDbContext>().UseSqlServer(connection).Options);}
