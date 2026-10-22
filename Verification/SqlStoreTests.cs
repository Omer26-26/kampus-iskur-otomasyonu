using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using System.Text;
using System.Text.Json;

public static class SqlStoreTests
{
    public static async Task Run(string connection)
    {
        var parsed=new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection);
        if(!parsed.InitialCatalog.StartsWith("IskurVerification_",StringComparison.Ordinal))throw new Exception("Yalnız sentetik test veritabanı kullanılabilir.");
        var options=new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options;
        var root=Path.GetFullPath(Path.Combine("Verification","StoreFixtures",Guid.NewGuid().ToString("N")));Directory.CreateDirectory(root);
        await using var db=new ApplicationDbContext(options);var store=new SqlApplicationStore(db,new StoreEnvironment(root));var count=0;
        void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);count++;}
        var unique=Guid.NewGuid().ToString("N");var no=Random.Shared.Next(800000000,899999999).ToString();
        var student=new StudentEntity{Id=Guid.NewGuid(),StudentNo=no,TcNo="90000000002",FirstName="Sentetik",LastName="SQL Test",StudentEmail=unique+"@example.invalid",Password="Synthetic-Sql-Test-2026!",Faculty="Teknoloji Fakültesi",Department="Sentetik Bölüm",Phone="05000000000"};
        Check(await store.TestConnectionAsync(),"SQL veri deposu bağlantısı");
        Check(await store.RegisterStudentAsync(student),"SQL öğrenci kayıt işlemi");
        Check((await store.AuthenticateStudentAsync(no,"Synthetic-Sql-Test-2026!"))?.Id==student.Id,"SQL öğrenci numarasıyla giriş");
        Check(await store.AuthenticateStudentAsync(no,"yanlis")==null,"SQL yanlış parola reddi");
        Check(StudentPassword.IsHash((await db.Students.SingleAsync(s=>s.Id==student.Id)).Password),"SQL parolanın özet saklanması");
        var duplicate=SqlApplicationStore.ConvertTo<StudentEntity>(student);duplicate.Id=Guid.NewGuid();Check(!await store.RegisterStudentAsync(duplicate),"SQL mükerrer öğrenci reddi");
        var unit=new UnitEntity{Id=Guid.NewGuid(),Code="TEST-"+unique[..8],Name="Sentetik Çalışma Birimi",Category="Test",FacultyScope="Teknoloji Fakültesi",TotalQuota=1,SupervisorName="Sentetik Sorumlu",SupervisorTitle="Test",SupervisorEmail="supervisor@example.invalid",SupervisorPhone="05000000000",WorkLocation="Sentetik alan"};
        Check(await store.SaveUnitAsync(unit),"SQL birim kaydı");
        var app=new ApplicationEntity{Id=Guid.NewGuid(),TcNo=student.TcNo,FirstName=student.FirstName,LastName=student.LastName,StudentNo=no,Email=student.StudentEmail,Phone=student.Phone,Faculty=student.Faculty,Department=student.Department,Iban="TR000000000000000000000000",ApplicationType="YURTTA_KALAN",TrackingCode=unique[..20].ToUpperInvariant()};
        var bytes=Encoding.ASCII.GetBytes("%PDF-1.4\nSynthetic upload validation fixture\n");using var input=new MemoryStream(bytes);var file=new FormFile(input,0,bytes.Length,"file","synthetic.pdf");
        var path=await store.UploadFileAsync(file,app.Id.ToString());Check(File.Exists(Path.Combine(root,"App_Data",path.TrimStart('/'))),"Özel diske dosya yükleme");
        var document=new ApplicationDocumentEntity{Id=Guid.NewGuid(),DocumentCategory="TEST",DocumentName="Sentetik belge",FileName="synthetic.pdf",FilePath=path,FileSize=bytes.Length,ContentType="application/pdf"};
        await store.SaveApplicationAsync(app,[document]);Check((await store.GetApplicationDocumentsAsync(app.Id)).Single().ApplicationId==app.Id,"SQL başvuru/belge FK ilişkisi");
        Check((await store.GetApplicationByTrackingAsync(app.TcNo,app.TrackingCode))?.Id==app.Id,"SQL başvuru takip sorgusu");
        Check(await store.UpdateApplicationStatusAsync(app.Id,"EKSIK_BELGE","Sentetik not"),"Eksik belge durumunun SQL desteği");
        await store.UpdateApplicationStatusAsync(app.Id,"ONAYLANDI",null);Check(await store.AssignStudentToUnitAsync(app.Id,unit.Id,"Sentetik atama",DateTime.UtcNow.Date),"SQL birim atama");
        Check((await store.GetUnitByIdAsync(unit.Id))!.AssignedCount==1,"SQL kontenjanın kayıtlardan hesabı");
        var second=SqlApplicationStore.ConvertTo<ApplicationEntity>(app);second.Id=Guid.NewGuid();second.TrackingCode="B"+unique[..19];second.Status="ONAYLANDI";await store.SaveApplicationAsync(second,[]);
        Check(!await store.AssignStudentToUnitAsync(second.Id,unit.Id,null,null),"SQL dolu kontenjan reddi");
        await store.DeleteUnitAsync(unit.Id);Check((await store.GetUnitByIdAsync(unit.Id))!.IsActive==false&&(await store.GetApplicationByIdAsync(app.Id))!.AssignedUnitId==unit.Id,"Birim pasifleştirme geçmiş atamayı korur");
        await using(var reopened=new ApplicationDbContext(options)){var persisted=new SqlApplicationStore(reopened,new StoreEnvironment(root));Check((await persisted.GetStudentByEmailAsync(student.StudentEmail))?.Id==student.Id&&await reopened.ApplicationDocuments.AnyAsync(d=>d.Id==document.Id),"Yeni bağlantıda kayıt ve belge kalıcılığı");}
        var source=Path.Combine(root,"import");Directory.CreateDirectory(source);var imported=new StudentEntity{Id=Guid.NewGuid(),StudentNo=Random.Shared.Next(900000000,999999999).ToString(),TcNo="90000000010",FirstName="Sentetik",LastName="Aktarım",StudentEmail="import-"+unique+"@example.invalid",Password="Synthetic-Import-2026!",Faculty="Teknoloji Fakültesi",Department="Sentetik Bölüm",Phone="05000000000"};
        await File.WriteAllTextAsync(Path.Combine(source,"students.json"),JsonSerializer.Serialize(new[]{imported}));
        var importer=new LegacySqlImporter(db);var preview=await importer.ImportAsync(source,false);Check(preview.StudentsAdded==1&&!await db.Students.AnyAsync(s=>s.Id==imported.Id),"Aktarım önizlemesi veri yazmaz");
        var result=await importer.ImportAsync(source,true);Check(result.StudentsAdded==1&&(await db.Students.FindAsync(imported.Id))!.StudentNo==imported.StudentNo,"Aktarım kimliği ve öğrenci numarasını korur");
        Check((await importer.ImportAsync(source,true)).StudentsAdded==0,"Aktarım tekrarında mükerrer kayıt oluşmaz");
        await File.WriteAllTextAsync(Path.Combine(source,"students.json"),"[{\"StudentNo\":\"999999999\"}]");
        try{await importer.ImportAsync(source,false);Check(false,"Kimliksiz kaynak reddi");}catch(InvalidDataException){Check(true,"Kimliği eksik kaynak için yeni kimlik uydurulmaz");}
        Console.WriteLine($"RESULT: {count} SQL veri deposu kontrolü başarılı.");
    }
}
public sealed class StoreEnvironment(string root):IWebHostEnvironment
{
    public string ApplicationName{get;set;}="IskurOtomasyonu";public string EnvironmentName{get;set;}="Development";public string ContentRootPath{get;set;}=root;public IFileProvider ContentRootFileProvider{get;set;}=new NullFileProvider();public string WebRootPath{get;set;}=Path.Combine(root,"wwwroot");public IFileProvider WebRootFileProvider{get;set;}=new NullFileProvider();
}
