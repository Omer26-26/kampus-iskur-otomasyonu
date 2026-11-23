using System.IO.Compression;
using System.Text.Json;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Models.Sql;
using IskurOtomasyonu.Services;
using Microsoft.EntityFrameworkCore;

public static class RelationalTests
{
    public sealed class Factory(DbContextOptions<LegacyDbContext> options):IDbContextFactory<LegacyDbContext> {public LegacyDbContext CreateDbContext()=>new(options);}
    public static async Task Run(string connection)
    {
        if(!new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection).InitialCatalog.StartsWith("IskurVerification_"))throw new Exception("Yalnız sentetik veritabanı.");
        var options=new DbContextOptionsBuilder<LegacyDbContext>().UseSqlServer(connection,o=>o.MigrationsHistoryTable("LegacyMigrationHistory")).Options;
        var factory=new Factory(options);var count=0;
        void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);count++;}
        var member=new MemberViewModel{Id=Guid.NewGuid(),FirstName="Sentetik",LastName="İlişkisel",TcNo="23330100008",StudentNo="999000008",Faculty="Teknoloji Fakültesi",Department="Sentetik Bölüm",Email="999000008@ogr.selcuk.edu.tr",Phone="05000000008",CreatedAt=new(2025,1,1,0,0,0,DateTimeKind.Utc)};
        var day=new DateOnly(2025,10,1);var instant=new DateTime(2025,10,31,12,0,0,DateTimeKind.Utc);
        var snapshot=RelationalAttendanceStore.Copy<MemberViewModel>(member);snapshot.FirstName="Tarihi ad";
        var source=new AttendanceData{Version=2,
            Profiles=[new(){MemberId=member.Id,StartDate=day,EndDate=day.AddDays(30),Grade="2. Sınıf",ScheduleFile="schedule.pdf",ScheduleName="Ders programı.pdf",Days=[1,3],Weeks=new(){["2025-10-06"]=[],["2025-10-13"]=[2,4]}}],
            Entries=[new(){MemberId=member.Id,Date=day,Status="1"},new(){MemberId=member.Id,Date=day.AddDays(1),Status="İ",LeaveReceivedAt=instant,LeaveReceivedBy="Eski yetkili"}],
            Trainings=[new(){Date=day.AddDays(2),Title="İSG eğitimi",Faculty=member.Faculty}],
            Completions=[new(){Date=day,Faculty=member.Faculty,At=instant,By="Eski yetkili"}],
            Changes=[new(){MemberId=member.Id,Date=day,At=instant,Faculty=member.Faculty,By="Eski yetkili",Action="İzin düzeltme",Before="G",After="İ",Reason="Kaynak gerekçesi"}],
            Corrections=[new(){MemberId=member.Id,Date=day,Reason="Düzeltme talebi",RequestedStatus="G",ReviewNote="Eski not",ReviewedBy="Yetkili",ReviewedAt=instant,CreatedAt=instant,State="ONAYLANDI"}],
            WorkdayChanges=[new(){MemberId=member.Id,Date=day,Reason="Ders",MorningClass=true,CreatedAt=instant,CreatedBy="Öğrenci",ResolvedAt=instant,State="TAMAMLANDI",NewDays="2,4"}],
            Months=[new(){Month="2025-10",Faculty=member.Faculty,Locked=true,ApprovedAt=instant,ApprovedBy="Eski yetkili",Rows=[new(){Member=snapshot,Unit="Tarihi birim",Cells=new(){["2025-10-01"]="1",["2025-10-02"]="İ",["2025-10-03"]="E",["2025-10-06"]="G",["2025-10-07"]="P",["2025-10-08"]="T",["2025-10-09"]=""}}]}]};
        var folder=Path.GetFullPath(Path.Combine("Verification/RelationalFixtures",Guid.NewGuid().ToString("N")));Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder,"members.json"),JsonSerializer.Serialize(new[]{member}));await File.WriteAllTextAsync(Path.Combine(folder,"attendance.json"),JsonSerializer.Serialize(source));
        await using(var db=factory.CreateDbContext()){
            var importer=new RelationalLegacyImporter(db);await importer.ImportAsync(folder,false);Check(!await db.Members.AnyAsync(),"Önizleme veri yazmaz");
            await importer.ImportAsync(folder,true);Check(await db.Members.CountAsync()==1,"Üye kimliği korunarak aktarılır");
            await importer.ImportAsync(folder,true);Check(await db.Entries.CountAsync()==2,"Tekrarlanan aktarım kayıt çoğaltmaz");
        }
        var store=new RelationalAttendanceStore(factory);var loaded=await store.ReadAsync();
        Check(RelationalLegacyImporter.Canonical(source)==RelationalLegacyImporter.Canonical(loaded),"Tüm alanlar ve geçmişler kaynakla bire bir eşleşir");
        Check(loaded.Profiles.Single().Weeks["2025-10-06"].Count==0,"Boş hafta varsayılan günlere dönüşmez");
        Check(loaded.Months.Single().Rows.Single().Member.FirstName=="Tarihi ad","Kilitli ay profil anlık görüntüsü korunur");
        Check(loaded.Months.Single().Rows.Single().Unit=="Tarihi birim","Kilitli ay birim anlık görüntüsü korunur");
        Check(Enumerable.Range(0,31).All(i=>AttendanceService.Cell(source,member,day.AddDays(i))==AttendanceService.Cell(loaded,member,day.AddDays(i))),"Ayın 31 rapor hücresi kaynakla aynı");
        AttendancePage Page(AttendanceData data)=>new(){Week=day,Members=[member],Data=data,Units=new(){[member.Id]="Tarihi birim"}};
        string Sheet(AttendanceData data){using var zip=new ZipArchive(new MemoryStream(AttendanceExcel.Build(Page(data))));using var reader=new StreamReader(zip.Entries.Single(e=>e.FullName.StartsWith("xl/worksheets/")&&e.FullName.EndsWith(".xml")).Open());return reader.ReadToEnd();}
        Check(Sheet(source)==Sheet(loaded),"Excel hücreleri, toplamlar ve formüller kaynakla aynı");
        var error=await store.UpdateAsync(d=>{d.Entries.Clear();return "Reddedilen işlem";});
        Check(error!=null&&(await store.ReadAsync()).Entries.Count==2,"Reddedilen işlem SQL verisini değiştirmez");
        await store.UpdateAsync(d=>{d.Changes.Add(new(){MemberId=member.Id,Date=day,Faculty=member.Faculty,Reason="Yeni SQL değişikliği"});return null;});
        loaded=await new RelationalAttendanceStore(factory).ReadAsync();
        Check(loaded.Changes.Count==2&&loaded.Months.Single().Locked,"Yeni servis örneği geçmiş ve ay kilidini SQL'den okur");
        Check(Sheet(source)==Sheet(loaded),"SQL güncellemesi sonrası kilitli rapor değişmez");
        try{await store.UpdateAsync(d=>{d.Entries.Add(new(){MemberId=Guid.NewGuid(),Date=day});return null;});Check(false,"Yetim üye reddi");}catch(DbUpdateException){Check((await store.ReadAsync()).Entries.Count==2,"Yabancı anahtar hatası tüm işlemi geri alır");}
        await using var accounts=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
        var account=new SqlStudentEntity{Id=Guid.NewGuid(),StudentNo=member.StudentNo,TcNo=member.TcNo,StudentEmail=member.Email,FirstName=member.FirstName,LastName=member.LastName,Faculty=member.Faculty,Department=member.Department,Phone=member.Phone,Password=StudentPassword.Hash("Synthetic-Relational-Only!")};
        accounts.Students.Add(account);await accounts.SaveChangesAsync();
        Guid programStudentId;
        await using(var program=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer(connection).Options)){
            var identity=new ProgramIdentityService(program);var id=await identity.EnsureAsync(account);programStudentId=id;Check(id==await identity.EnsureAsync(account),"Hesap-profili bağlantısı tekrarlanabilir");
            Check(!await program.Participations.AnyAsync(p=>p.StudentId==id),"Hesap açmak sahte katılım tarihi üretmez");
            Check((await program.AccountLinks.SingleAsync(l=>l.AccountId==account.Id)).MemberId==member.Id,"Mevcut üye yeniden oluşturulmaz");
        }
        await using(var db=factory.CreateDbContext()){
            Check(await db.AccountLinks.CountAsync(l=>l.AccountId==account.Id)==1,"Hesap/program/üye arasında tek ilişki var");
            db.AccountLinks.Add(new(){AccountId=Guid.NewGuid(),ProgramStudentId=Guid.NewGuid(),MemberId=member.Id});
            try{await db.SaveChangesAsync();Check(false,"Yetim hesap reddi");}catch(DbUpdateException){Check(true,"Yabancı anahtar yetim hesap bağlantısını reddeder");}
        }
        await Task.WhenAll(Enumerable.Range(0,3).Select(i=>store.UpdateAsync(d=>{d.Changes.Add(new(){MemberId=member.Id,Date=day,Reason="Eşzamanlı "+i});return null;})));
        Check((await store.ReadAsync()).Changes.Count==5,"Eşzamanlı SQL güncellemelerinde kayıt kaybı olmaz");
        var memberStore=new MemberService(factory);var edited=RelationalAttendanceStore.Copy<MemberViewModel>(member);edited.FirstName="Güncel ad";edited.Phone="05000000009";
        Check(await memberStore.SaveAsync(edited,"Başka fakülte")!=null,"Üye güncellemesi fakülte kapsamı dışında reddedilir");
        Check(await memberStore.SaveAsync(edited,member.Faculty)==null,"Üye güncellemesi SQL'e kaydedilir");
        await using(var currentProgram=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer(connection).Options)){
            var programProfile=await currentProgram.Students.SingleAsync(s=>s.Id==programStudentId);
            Check(programProfile.Name=="Güncel ad "+member.LastName,"Üye değişikliği bağlı program profiline yansır");
            Check(programProfile.DepartmentId!=null && await currentProgram.Departments.AnyAsync(d=>d.Id==programProfile.DepartmentId&&d.Name==member.Department),
                "Üye eşitlemesi akademik bölüm bağlantısını sıfırlamaz");
        }
        edited.Department="Yeni Sentetik Bölüm";
        Check(await memberStore.SaveAsync(edited,member.Faculty)==null,"Üye bölümü SQL üzerinde güncellenir");
        await using(var changedProgram=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer(connection).Options)){
            var changedProfile=await changedProgram.Students.SingleAsync(s=>s.Id==programStudentId);
            Check(changedProfile.Department==edited.Department && changedProfile.DepartmentId!=null
                  && await changedProgram.Departments.AnyAsync(d=>d.Id==changedProfile.DepartmentId&&d.Name==edited.Department)
                  && await changedProgram.Departments.AnyAsync(d=>d.Name==member.Department),
                "Yeni bölüm eşlemesi oluşturulur; eski katalog kaydı korunur");
        }
        await using(var currentAccounts=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options))
            Check((await currentAccounts.Students.SingleAsync(s=>s.Id==account.Id)).Phone==edited.Phone,"Üye değişikliği bağlı giriş hesabına yansır");
        Check(Sheet(source)==Sheet(await store.ReadAsync()),"Güncel profil değişikliği geçmiş Excel raporunu değiştirmez");
        Check(await memberStore.CloseAsync(member.Id,member.Faculty,"Sentetik kapanış"),"SQL üye kapanışı kaydedilir");
        await using(var currentProgram=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer(connection).Options))
            Check(!(await currentProgram.Students.SingleAsync(s=>s.Id==programStudentId)).Active,"Üye kapanışı bağlı program profilini pasifleştirir");
        Console.WriteLine($"RESULT: {count} relational checks passed.");
    }
}
