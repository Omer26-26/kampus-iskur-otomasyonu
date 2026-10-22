using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

var configuredTestSql=Environment.GetEnvironmentVariable("ISKUR_TEST_SQL");
if(!string.IsNullOrWhiteSpace(configuredTestSql)&&!new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(configuredTestSql).InitialCatalog.StartsWith("IskurVerification_",StringComparison.Ordinal))
    throw new InvalidOperationException("Testler yalnız IskurVerification_ önekli sentetik SQL veritabanında çalıştırılabilir.");

if(args.Contains("--store-tests")){await SqlStoreTests.Run(Environment.GetEnvironmentVariable("ISKUR_TEST_SQL")??throw new Exception("Test SQL gerekli."));return;}
if(args.Contains("--acceptance-http")){await AcceptanceHttpTests.Run(Environment.GetEnvironmentVariable("ISKUR_TEST_SQL")??throw new Exception("Sentetik test SQL gerekli."),"http://localhost:5190");return;}
if(args.Contains("--relational-tests")){await RelationalTests.Run(Environment.GetEnvironmentVariable("ISKUR_TEST_SQL")??throw new Exception("Test SQL gerekli."));return;}
if(args.Contains("--relational-import")){
    var connection=Environment.GetEnvironmentVariable("ISKUR_IMPORT_SQL")??throw new Exception("Aktarım SQL gerekli.");
    var sourceIndex=Array.IndexOf(args,"--source");if(sourceIndex<0)throw new Exception("Kaynak gerekli.");
    await using var legacy=new LegacyDbContext(new DbContextOptionsBuilder<LegacyDbContext>().UseSqlServer(connection,o=>o.MigrationsHistoryTable("LegacyMigrationHistory")).Options);
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(await new RelationalLegacyImporter(legacy).ImportAsync(Path.GetFullPath(args[sourceIndex+1]),args.Contains("--apply"))));return;
}
if(args.Contains("--verify-relational-source")){
    var connection=Environment.GetEnvironmentVariable("ISKUR_IMPORT_SQL")??throw new Exception("SQL gerekli.");var sourceIndex=Array.IndexOf(args,"--source");if(sourceIndex<0)throw new Exception("Kaynak gerekli.");var folder=Path.GetFullPath(args[sourceIndex+1]);
    var sourceMembers=System.Text.Json.JsonSerializer.Deserialize<List<MemberViewModel>>(await File.ReadAllTextAsync(Path.Combine(folder,"members.json")))!;
    var sourceData=System.Text.Json.JsonSerializer.Deserialize<AttendanceData>(await File.ReadAllTextAsync(Path.Combine(folder,"attendance.json")))!;
    await using var verifyLegacy=new LegacyDbContext(new DbContextOptionsBuilder<LegacyDbContext>().UseSqlServer(connection).Options);
    var sourceIds=sourceMembers.Select(m=>m.Id).ToList();var targetMembers=await verifyLegacy.Members.AsNoTracking().Where(m=>sourceIds.Contains(m.Id)).ToListAsync();
    if(RelationalLegacyImporter.Canonical(sourceMembers)!=RelationalLegacyImporter.Canonical(targetMembers)||RelationalLegacyImporter.Canonical(sourceData)!=RelationalLegacyImporter.Canonical(await RelationalAttendanceStore.Read(verifyLegacy)))throw new Exception("Kaynak/hedef karşılaştırması başarısız.");
    Console.WriteLine("OriginalMembersAllFieldsMatch=true;AttendanceAllFieldsMatch=true;SourceEntries="+sourceData.Entries.Count+";SourceLockedMonths="+sourceData.Months.Count(m=>m.Locked));return;
}
if(args.Contains("--link-accounts")){
    var connection=Environment.GetEnvironmentVariable("ISKUR_IMPORT_SQL")??throw new Exception("Aktarım SQL gerekli.");
    await using var accountsToLink=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
    var linked=0;
    foreach(var accountToLink in await accountsToLink.Students.AsNoTracking().ToListAsync()){
        await using var programToLink=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer(connection).Options);
        await new ProgramIdentityService(programToLink).EnsureAsync(accountToLink);linked++;
    }
    Console.WriteLine($"LinkedAccounts={linked}");return;
}
if(args.Contains("--bridge-program")){
    var connection=Environment.GetEnvironmentVariable("ISKUR_IMPORT_SQL")??throw new Exception("Aktarım SQL gerekli.");
    await using var programBridge=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer(connection).Options);
    await using var legacyBridge=new LegacyDbContext(new DbContextOptionsBuilder<LegacyDbContext>().UseSqlServer(connection).Options);
    var result=await new ProgramLegacyBridge(programBridge,legacyBridge).ImportAsync();Console.WriteLine($"ProfilesCreated={result.Profiles};PeriodsCreated={result.Periods};AwaitingStart={result.AwaitingStart}");return;
}
if(args.Contains("--activate-demo")){
    var connection=Environment.GetEnvironmentVariable("ISKUR_IMPORT_SQL")??throw new Exception("SQL gerekli.");var argument=Array.IndexOf(args,"--student");if(argument<0)throw new Exception("Öğrenci numarası gerekli.");
    await using var demoDb=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer(connection).Options);
    await using var demoTx=await demoDb.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    var demoStudent=await demoDb.Students.SingleAsync(s=>s.StudentNo==args[argument+1]);
    if(!demoStudent.TcNo.StartsWith("DEMO",StringComparison.Ordinal)||!demoStudent.Department.StartsWith("Demo",StringComparison.Ordinal))throw new Exception("Yalnız açıkça işaretli demo öğrenci etkinleştirilebilir.");
    if(!await demoDb.Participations.AnyAsync(p=>p.StudentId==demoStudent.Id)){
        demoDb.Participations.Add(new(){StudentId=demoStudent.Id,Start=AttendanceService.Today,Decision="Kullanıcı isteğiyle açılmış DEMO katılım. Gerçek programa kabul veya geçmiş çalışma kaydı değildir."});
        demoDb.Audits.Add(new(){Actor="Yerel veri geçişi",Action="Demo katılım oluşturuldu",Record=demoStudent.Id.ToString(),Detail="Gerçek katılım kaydı değildir."});await demoDb.SaveChangesAsync();
    }
    await demoTx.CommitAsync();Console.WriteLine("DemoParticipationReady=true");return;
}

if(args.Contains("--import-legacy")){
    var connection=Environment.GetEnvironmentVariable("ISKUR_IMPORT_SQL")??throw new Exception("ISKUR_IMPORT_SQL gerekli.");
    var sourceIndex=Array.IndexOf(args,"--source");if(sourceIndex<0||sourceIndex+1>=args.Length)throw new Exception("--source App_Data klasörü gerekli.");
    await using var importDb=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
    var summary=await new LegacySqlImporter(importDb).ImportAsync(Path.GetFullPath(args[sourceIndex+1]),args.Contains("--apply"));
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(summary));return;
}

if(args.Contains("--seed-web")){
    var connection=Environment.GetEnvironmentVariable("ISKUR_TEST_SQL")??throw new Exception("Test SQL bağlantısı gerekli.");
    var parsed=new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection);if(!parsed.InitialCatalog.StartsWith("IskurVerification_",StringComparison.Ordinal))throw new Exception("Yalnız sentetik test veritabanına izin verilir.");
    await using var webDb=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer(connection).Options);
    await using var webAccounts=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
    Guid advisorId=Guid.Empty;
    foreach(var role in new[]{"SUPER","FACULTY","HEAD","ADVISOR"}){
        var username=role.ToLowerInvariant()+"@example.invalid";
        var webStaff=await webAccounts.Staff.SingleOrDefaultAsync(s=>s.Username==username);if(webStaff==null){webStaff=new(){Id=Guid.NewGuid(),Username=username};webAccounts.Staff.Add(webStaff);}
        webStaff.FullName="Sentetik "+role;webStaff.Role=role;webStaff.Faculty="Teknoloji Fakültesi";webStaff.Department="Sentetik Bölüm";webStaff.IsActive=true;
        var salt=System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);webStaff.PasswordSalt=Convert.ToBase64String(salt);webStaff.PasswordHash=Convert.ToBase64String(System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2("Synthetic-Web-Only-2026!",salt,100_000,System.Security.Cryptography.HashAlgorithmName.SHA256,32));if(role=="ADVISOR")advisorId=webStaff.Id;
    }
    await webAccounts.SaveChangesAsync();
    var student=await webDb.Students.SingleAsync(s=>s.StudentNo=="900000001");student.Faculty="Teknoloji Fakültesi";student.Department="Sentetik Bölüm";
    foreach(var period in await webDb.Participations.Where(p=>p.StudentId==student.Id).ToListAsync())period.AdvisorId=advisorId;
    await webDb.SaveChangesAsync();
    var root=Path.GetFullPath("Verification/WebRoot");Directory.CreateDirectory(Path.Combine(root,"App_Data"));
    var account=await webAccounts.Students.SingleAsync(s=>s.StudentNo==student.StudentNo);
    account.StudentEmail="student@example.invalid";account.Password=StudentPassword.Hash("Synthetic-Web-Only-2026!");account.Faculty=student.Faculty;account.Department=student.Department;
    await webAccounts.SaveChangesAsync();await new ProgramIdentityService(webDb).EnsureAsync(account);
    Console.WriteLine("Sentetik SQL web hesabı ve izole içerik kökü hazır.");return;
}

if(args.Contains("--schema")){
    using var schema=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer("Server=localhost;Database=SchemaOnly;Trusted_Connection=True;TrustServerCertificate=True").Options);
    var text=new System.Text.StringBuilder("# İlişkisel veritabanı şeması\n\nEF Core modelinden üretildi. Bu komut veritabanına bağlanmaz. Staff hesabı mevcut ApplicationDbContext tarafından yönetilir; ProgramMigrationHistory ayrı migration geçmişidir.\n\n");
    foreach(var entity in schema.Model.GetEntityTypes().OrderBy(e=>e.GetTableName())){
        text.AppendLine("## "+entity.GetTableName()+"\n\n| Alan | Tür | Zorunlu | Anahtar |\n|---|---|---|---|");
        foreach(var field in entity.GetProperties()){var key=entity.FindPrimaryKey()!.Properties.Contains(field)?"PK":"";var fk=entity.GetForeignKeys().FirstOrDefault(f=>f.Properties.Contains(field));if(fk!=null)key+=" FK → "+fk.PrincipalEntityType.GetTableName();text.AppendLine($"| {field.Name} | {field.GetColumnType()} | {!field.IsNullable} | {key} |");}
        foreach(var index in entity.GetIndexes())text.AppendLine("\nİndeks: "+string.Join(", ",index.Properties.Select(p=>p.Name))+(index.IsUnique?" — benzersiz":""));text.AppendLine();
    }
    Directory.CreateDirectory("docs");File.WriteAllText("docs/veritabani-semasi.md",text.ToString());Console.WriteLine("Şema üretildi.");return;
}

var passed=0;
void Check(bool condition,string name) { if(!condition) throw new Exception("FAIL: "+name); Console.WriteLine("PASS: "+name); passed++; }
await CloudPatchTests.Run(Check);
var now = new DateTimeOffset(2026,10,20,9,0,0,TimeSpan.FromHours(3));
var person = new ProgramStudent { TcNo="10000000146", StudentNo="900000001", Name="Sentetik Öğrenci", Faculty="Test Fakültesi", Department="Test Bölümü", Email="student@example.invalid", Phone="05000000000", Iban="TR000000000000000000000000", RegistrationYear=2026 };
var p=new Participation { Student=person, Start=new(2026,10,1) };
var policy=new ProgramPolicy();
var selected=new[]{1,5,12,19,26}.Select(n=>new PlanSelection(new(2026,10,n),"Tam",false)).ToList();
string? Validate(List<PlanSelection> days, bool manager=false, bool declaration=true, string? note=null, List<ProgramHoliday>? holidays=null, ProgramPolicy? config=null)=>ProgramRules.ValidatePlan(p,2026,10,days,holidays??[],config??policy,now,manager,declaration,note);
Check(Validate(selected)==null,"Her hafta en az bir gün içeren plan");
Check(Validate([])!=null,"Boş plan reddi");
Check(Validate(selected.Concat([new(new(2026,10,20),"Tam",false),new(new(2026,10,21),"Tam",false),new(new(2026,10,22),"Tam",false)]).ToList())!=null,"Haftada dört gün reddi");
Check(Validate(selected.Where(d=>d.Date.Day!=12).ToList())!=null,"Çalışmasız uygun hafta reddi");
Check(Validate(selected,holidays:[new(){Date=new(2026,10,19),Name="Test tatili"}])!=null,"Resmi tatil reddi");
Check(Validate(selected,config:new(){EditFromDay=1,EditUntilDay=10})!=null,"Düzenleme penceresi reddi");
Check(Validate(selected,declaration:false)!=null,"Ders beyanı zorunluluğu");
var classes=selected.Select(s=>s with { HasClass=true }).ToList();
Check(Validate(classes)!=null&&Validate(classes,note:"Boş gün yok") == null,"Ders çakışması açıklama zorunluluğu");
Check(ProgramRules.Hours("Öğleden önce",7.5m)==3.75m&&ProgramRules.Hours("Tam",7.5m)==7.5m,"Yarım gün saat hesabı");
Check(ProgramRules.Used([new(){State="Bekliyor",Days=2},new(){State="Onaylandı",Days=1},new(){State="Reddedildi",Days=3},new(){State="Onaylandı",Type="Sağlık raporu",Days=4}])==1,"İzin durumları ve sağlık istisnası ayrımı");
Check(ProgramRules.Warning(9,2,policy,0).Contains("aşım")&&ProgramRules.Warning(8,0,policy,0).Contains("yaklaşıyor"),"İzin bakiye risk uyarıları");
var window=new QrWindow{Faculty="ALL",Start=now.AddMinutes(-1),End=now.AddHours(1),Secret=Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))};
var token=ProgramRules.Token(window,now);
Check(ProgramRules.ValidToken(window,token,now),"Geçerli QR");
Check(!ProgramRules.ValidToken(window,token,now.AddSeconds(30)),"Süresi dolmuş QR");
Check(!ProgramRules.ValidToken(window,token+"X",now)&&!ProgramRules.ValidToken(window,token,window.End),"Bozuk QR ve kapanan oturum");
Check(ProgramRules.Csv("=SUM(1)").StartsWith("\"'="),"CSV formül enjeksiyonu önleme");
var hash=StudentPassword.Hash("Sentetik-Test-Parolasi-2026");Check(StudentPassword.IsHash(hash)&&StudentPassword.Verify(hash,"Sentetik-Test-Parolasi-2026")&&!StudentPassword.Verify(hash,"yanlis"),"Parola özeti ve yanlış parola reddi");
Check(!StudentPassword.Verify("PBKDF2$bozuk","parola"),"Bozuk parola özeti reddi");

await using var conn=new SqliteConnection("Data Source=:memory:"); await conn.OpenAsync();
var sqlTest=Environment.GetEnvironmentVariable("ISKUR_TEST_SQL");
var programOptions=new DbContextOptionsBuilder<ProgramDbContext>();
if(string.IsNullOrWhiteSpace(sqlTest))programOptions.UseSqlite(conn);else programOptions.UseSqlServer(sqlTest);
await using var db=new ProgramDbContext(programOptions.Options);
await db.Database.EnsureCreatedAsync();
if(string.IsNullOrWhiteSpace(sqlTest)){
    await using var legacySchema=new LegacyDbContext(new DbContextOptionsBuilder<LegacyDbContext>().UseSqlite(conn).Options);
    await db.Database.ExecuteSqlRawAsync(legacySchema.Database.GenerateCreateScript());
}
db.Participations.Add(p); await db.SaveChangesAsync();
db.Students.Add(new(){TcNo=person.TcNo,StudentNo="900000002",Email="other@example.invalid"});
try{await db.SaveChangesAsync();Check(false,"Mükerrer TC reddi");}catch(DbUpdateException){Check(true,"Mükerrer TC veritabanı reddi");db.ChangeTracker.Clear();}
var otherPerson=new ProgramStudent { TcNo="10000000214",StudentNo="900000003",Name="Diğer Sentetik",Faculty="Diğer Fakülte",Department="Diğer Bölüm",Email="other@example.invalid",Phone="05000000001",Iban="TR000000000000000000000001" };
var other=new Participation{Student=otherPerson,Start=p.Start};db.Participations.Add(other);await db.SaveChangesAsync();

await using var accountConn=new SqliteConnection("Data Source=:memory:");await accountConn.OpenAsync();
var accountOptions=new DbContextOptionsBuilder<ApplicationDbContext>();
if(string.IsNullOrWhiteSpace(sqlTest))accountOptions.UseSqlite(accountConn);else accountOptions.UseSqlServer(sqlTest);
await using var accounts=new ApplicationDbContext(accountOptions.Options);
if(string.IsNullOrWhiteSpace(sqlTest))await accounts.Database.EnsureCreatedAsync();
if(string.IsNullOrWhiteSpace(sqlTest))await accounts.Database.ExecuteSqlRawAsync("CREATE TABLE StudentAccountLink (AccountId TEXT PRIMARY KEY, ProgramStudentId TEXT NOT NULL, MemberId TEXT NOT NULL)");
var staffId=Guid.NewGuid();accounts.Staff.Add(new(){Id=staffId,Role="HEAD",Faculty=person.Faculty,Department=person.Department});await accounts.SaveChangesAsync();
var session=new MemorySession();session.SetString(LoginController.AdminSessionKey,"true");session.SetString("StaffId",staffId.ToString());
var access=new ProgramAccess(accounts);Check(await access.Load(session),"Bölüm başkanı hesabının veritabanından doğrulanması");
Check(await access.Scope(db.Participations).CountAsync()==1,"Başka bölümün kayıt kapsamı dışında kalması");
var headController=new ProgramController(db,accounts,access,new FrozenClock(now)){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=session}}};
Check(await headController.Profile(other.Id,"x@example.invalid","05000000000") is StatusCodeResult { StatusCode:403 },"Bölüm başkanı profil işlem yetkisi reddi");
var loginAccount=new IskurOtomasyonu.Models.Sql.SqlStudentEntity{Id=Guid.NewGuid(),StudentNo=person.StudentNo,TcNo=person.TcNo,StudentEmail=person.Email,Password=StudentPassword.Hash("Synthetic-Core-Only!"),FirstName="Sentetik",LastName="Öğrenci",Faculty=person.Faculty,Department=person.Department,Phone="05000000000"};
var loginMemberId=Guid.NewGuid();db.LegacyMembers.Add(new(){Id=loginMemberId,TcNo=person.TcNo,StudentNo=person.StudentNo,Email=person.Email,FirstName="Sentetik",LastName="Öğrenci",Faculty=person.Faculty,Department=person.Department,Phone="05000000000"});await db.SaveChangesAsync();
accounts.Students.Add(loginAccount);accounts.AccountLinks.Add(new(){AccountId=loginAccount.Id,ProgramStudentId=person.Id,MemberId=loginMemberId});await accounts.SaveChangesAsync();
var studentSession=new MemorySession();studentSession.SetString(IskurController.StudentIdKey,loginAccount.Id.ToString()); studentSession.SetString(IskurController.StudentTcNoKey,"bozuk-oturum");studentSession.SetString(IskurController.StudentNoKey,"başkasının-numarası");
var studentAccess=new ProgramAccess(accounts);Check(await studentAccess.Load(studentSession),"Öğrenci oturumunun yüklenmesi");
Check(await studentAccess.Scope(db.Participations).CountAsync()==1,"Öğrenci yalnız kendi katılımını sorgular");
var controller=new ProgramController(db,accounts,studentAccess,new FrozenClock(now)){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=studentSession}}};
Check(await controller.Profile(other.Id,"x@example.invalid","05000000000") is StatusCodeResult { StatusCode:403 },"Doğrudan başka öğrenci profil isteği reddi");
var plan=new MonthlyPlan{ParticipationId=p.Id,Year=2026,Month=10,State="Onaylandı",ProfileSnapshot=System.Text.Json.JsonSerializer.Serialize(new{person.Name,person.TcNo,person.Iban,person.Department,p.Unit}),Days=[new(){Date=new(2026,10,20),Hours=7.5m}]};db.Plans.Add(plan);await db.SaveChangesAsync();
window.CreatedBy=staffId;db.Windows.Add(window);await db.SaveChangesAsync();
controller.TempData=new TempDataDictionary(controller.HttpContext,new MemoryTempData());
Check(await controller.Scan(token) is RedirectToActionResult,"QR ilişkisel devam kaydı oluşturur");
Check(await controller.Scan(token) is ConflictObjectResult,"Tekrarlanan QR reddi");
Check(await db.Attendance.CountAsync()==1,"Tekil devam veritabanı kaydı");
var entry=await db.Attendance.SingleAsync();Check(entry.Hours==7.5m,"Gerçek kayıttan saat doğrulaması");
var secondPeriod=new Participation{StudentId=person.Id,Start=new(2027,1,1)};db.Participations.Add(secondPeriod);await db.SaveChangesAsync();
Check(await db.Plans.CountAsync()==1&&await db.Attendance.CountAsync()==1,"Yeni dönem eski plan ve devamı korur");
var advisor=Guid.NewGuid();var previousAdvisor=Guid.NewGuid();
accounts.Staff.AddRange(new(){Id=advisor,Username=advisor+"@example.invalid",Role="ADVISOR",Faculty=person.Faculty,Department=person.Department},new(){Id=previousAdvisor,Username=previousAdvisor+"@example.invalid",Role="ADVISOR",Faculty=person.Faculty,Department=person.Department});await accounts.SaveChangesAsync();
db.Assignments.Add(new(){ParticipationId=p.Id,AdvisorId=advisor,From=now.AddDays(-10).UtcDateTime,Until=now.UtcDateTime});db.Assignments.Add(new(){ParticipationId=p.Id,AdvisorId=previousAdvisor,From=now.UtcDateTime});
var task=new ProgramTask{ParticipationId=p.Id,AssignedBy=advisor,Description="Sentetik görev",Due=new(2026,10,25),Evaluations=[new(){By=advisor,Note="İlk not"},new(){By=advisor,Note="Tamamlandı",Completed=true}]};db.Tasks.Add(task);db.Notices.Add(new(){ParticipationId=p.Id,By=advisor,Message="Sentetik bildirim",State="Dekanlıkta"});await db.SaveChangesAsync();
Check(await db.Assignments.CountAsync()==2&&await db.Evaluations.CountAsync()==2,"Danışman ve değerlendirme geçmişi korunur");
Check((await db.Notices.SingleAsync()).State=="Dekanlıkta","Bildirim kalıcı kaydı");
var report=await controller.Report(2026,10,null,null,null,null) as ViewResult;
var rows=(List<string[]>)report!.Model!;
Check(rows.Count==1&&decimal.Parse(rows[0][8],System.Globalization.CultureInfo.InvariantCulture)==7.5m,"Rapor saatlerinin ilişkisel kayıtla eşleşmesi");
var exported=await controller.Report(2026,10,null,null,null,null,true) as FileContentResult;
Check(exported!=null&&System.Text.Encoding.UTF8.GetString(exported.FileContents).Contains("7.5"),"CSV ve ekran raporunun aynı saatleri kullanması");
var hidden=await controller.Report(2026,10,otherPerson.Id,null,null,null) as ViewResult;
Check(((List<string[]>)hidden!.Model!).Count==0,"Rapor öğrenci filtresi kayıt kapsamını aşamaz");
Check(await db.Audits.CountAsync()>=4,"Görüntüleme ve dışa aktarma işlem izleri");
var trackedPerson=await db.Students.SingleAsync(s=>s.Id==person.Id);trackedPerson.Name="Değişen profil adı";await db.SaveChangesAsync();
var historical=await controller.Report(2026,10,null,null,null,null) as ViewResult;Check(((List<string[]>)historical!.Model!)[0][1]=="Sentetik Öğrenci","Profil değişimi geçmiş rapor görüntüsünü değiştirmez");
var trackedPeriod=await db.Participations.SingleAsync(x=>x.Id==p.Id);trackedPeriod.AdvisorId=staffId;
var staff=await accounts.Staff.FindAsync(staffId);staff!.Role="ADVISOR";await accounts.SaveChangesAsync();await db.SaveChangesAsync();
var advisorAccess=new ProgramAccess(accounts);await advisorAccess.Load(session);
var advisorController=new ProgramController(db,accounts,advisorAccess,new FrozenClock(now)){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=session}}};advisorController.TempData=new TempDataDictionary(advisorController.HttpContext,new MemoryTempData());
Check(await advisorController.Task(other.Id,"Yetkisiz görev",new(2026,10,25)) is StatusCodeResult {StatusCode:403},"Danışman başka öğrenciye görev atayamaz");
Check(await advisorController.Task(p.Id,"API sentetik görev",new(2026,10,25)) is RedirectToActionResult,"Danışman görev atama uç noktası");
var apiTask=await db.Tasks.SingleAsync(t=>t.Description=="API sentetik görev");
await advisorController.Evaluate(apiTask.Id,"İlk değerlendirme",false);await advisorController.Evaluate(apiTask.Id,"Son değerlendirme",true);
Check(await db.Evaluations.CountAsync(e=>e.TaskId==apiTask.Id)==2&&(await db.Tasks.FindAsync(apiTask.Id))!.CompletedAt!=null,"Görev güncellemesi değerlendirme geçmişini korur");
Check(await advisorController.Notify(p.Id,new(2026,10,19),"API sentetik devamsızlık") is RedirectToActionResult,"Danışman bölüme bildirim uç noktası");
staff.Role="HEAD";await accounts.SaveChangesAsync();var headAccess=new ProgramAccess(accounts);await headAccess.Load(session);
var headApi=new ProgramController(db,accounts,headAccess,new FrozenClock(now)){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=session}}};headApi.TempData=new TempDataDictionary(headApi.HttpContext,new MemoryTempData());
var notice=await db.Notices.SingleAsync(n=>n.Message=="API sentetik devamsızlık");await headApi.Escalate(notice.Id,"İnceleme için iletildi");
Check((await db.Notices.FindAsync(notice.Id))!.State=="Dekanlıkta","Bölüm başkanı dekanlığa iletim uç noktası");
Check(await headApi.Assign(other.Id,"Yetkisiz",null) is StatusCodeResult {StatusCode:403},"Bölüm başkanı başka bölümün atamasını değiştiremez");
db.Days.Add(new(){PlanId=plan.Id,Date=new(2026,10,21),Slot="Öğleden önce",Hours=3.75m});await db.SaveChangesAsync();
Check(await controller.Leave(p.Id,new(2026,10,20),new(2026,10,20),"İzin","Sentetik gerekçe") is BadRequestObjectResult,"Devam kaydıyla çakışan izin reddi");
Check(await controller.Leave(p.Id,new(2026,10,21),new(2026,10,21),"İzin","Sentetik gerekçe") is RedirectToActionResult,"Yarım gün izin başvurusu uç noktası");
var requested=await db.Leaves.SingleAsync(l=>l.Start==new DateOnly(2026,10,21));Check(requested.Days==.5m&&requested.State=="Bekliyor","İzin başvurusunda yarım gün ve bekleyen durum");
Check(await controller.ReviewLeave(requested.Id,true,"Yetkisiz") is StatusCodeResult {StatusCode:403},"Öğrenci izin onaylayamaz");
staff.Role="SUPER";await accounts.SaveChangesAsync();var managerAccess=new ProgramAccess(accounts);await managerAccess.Load(session);
var managerApi=new ProgramController(db,accounts,managerAccess,new FrozenClock(now)){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=session}}};managerApi.TempData=new TempDataDictionary(managerApi.HttpContext,new MemoryTempData());
Check(await managerApi.ReviewLeave(requested.Id,true,"Sentetik onay") is RedirectToActionResult,"Dekanlık izin onayı uç noktası");
Check(ProgramRules.Used(await db.Leaves.ToListAsync())==.5m,"Onay sonrası bakiye güncellemesi");
Check(await managerApi.ReviewLeave(requested.Id,false,"Tekrar") is ConflictResult,"İzin kararı ikinci kez uygulanamaz");
Check(await managerApi.Settings(12,7.5m,2,3,1,31) is RedirectToActionResult&&(await db.Policies.SingleAsync()).LeaveDays==12,"Kod değiştirmeden izin parametresi güncelleme");
managerApi.Request.Headers["X-Requested-With"]="XMLHttpRequest";
Check(await managerApi.Settings(12,7.5m,2,3,1,31) is JsonResult && managerApi.TempData.ContainsKey("ProgramMessage"),"Fetch kaydı başarı mesajını tüketmeden döner");
managerApi.Request.Headers.Remove("X-Requested-With");
var nextDates=new[]{2,9,16,23,30}.Select(d=>new DateOnly(2026,11,d)).ToArray();
Check(await controller.Plan(p.Id,2026,11,nextDates,nextDates.Select(_=>"Öğleden önce").ToArray(),nextDates.Select(_=>false).ToArray(),true,null) is RedirectToActionResult,"Öğrenci aylık plan kaydı uç noktası");
var nextPlan=await db.Plans.Include(p=>p.Days).SingleAsync(x=>x.Year==2026&&x.Month==11);
Check(nextPlan.Days.Sum(d=>d.Hours)==18.75m&&nextPlan.State=="Bekliyor","Yarım gün plan saatleri ve onay durumu");
Check(await managerApi.ApprovePlan(nextPlan.Id,true,"Sentetik plan onayı") is RedirectToActionResult,"Yetkili plan onayı");
Check(await managerApi.ApprovePlan(nextPlan.Id,false,"Tekrar karar") is ConflictObjectResult && nextPlan.State=="Onaylandı","Karar verilmiş plan tekrar reddedilemez");
Check(await managerApi.ApprovePlan(plan.Id,false,"Devamlı plan") is ConflictObjectResult && await db.Attendance.CountAsync()==1,"Devam bulunan plan ve kayıtları korunur");
var draftPlan=new MonthlyPlan{ParticipationId=p.Id,Year=2026,Month=9,State="Bekliyor",ProfileSnapshot="{}",Days=[new(){Date=new(2026,9,1),Slot="Tam",Hours=7.5m}]};
db.Plans.Add(draftPlan);await db.SaveChangesAsync();
var draftReport=(ViewResult)await controller.Report(2026,9,null,null,null,null);
var draftRows=(List<string[]>)draftReport.Model!;
Check(draftRows.Single()[10]=="0"&&draftRows.Single()[19]=="Bekliyor","Bekleyen plan devamsızlık üretmez ve raporda durumu görünür");
Check(await managerApi.ApprovePlan(draftPlan.Id,false,"Sentetik ret") is RedirectToActionResult,"Bekleyen plan reddedilebilir");
Check(await managerApi.ApprovePlan(draftPlan.Id,true,"Tekrar") is ConflictObjectResult,"Reddedilen plan yeniden karar için önce düzenlenmelidir");
var rejectedReport=(ViewResult)await controller.Report(2026,9,null,null,null,null);
Check(((List<string[]>)rejectedReport.Model!).Single()[10]=="0","Reddedilen plan devamsızlık üretmez");
Check(await controller.Plan(other.Id,2026,11,nextDates,nextDates.Select(_=>"Tam").ToArray(),nextDates.Select(_=>false).ToArray(),true,null) is StatusCodeResult {StatusCode:403},"Başka öğrencinin planına doğrudan API erişimi reddi");
Check(await managerApi.Register(person.TcNo,"900000004","Mükerrer",person.Faculty,person.Department,"duplicate@example.invalid","05000000000",person.Iban,new(2026,11,1)) is BadRequestObjectResult,"Mükerrer öğrenci kayıt uç noktası reddi");
Check(await managerApi.Register("bozuk","900000005","Geçersiz",person.Faculty,person.Department,"bad","x","TR1",new(2026,11,1)) is BadRequestObjectResult,"Hatalı öğrenci profil alanları reddi");
var invalidMemberApi=new UyelerController(null!,null!,null!){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=session}}};
invalidMemberApi.ModelState.AddModelError("StudentNo","Öğrenci numarası zorunludur.");
Check(await invalidMemberApi.Edit(new MemberViewModel{StudentNo=null!,Faculty=FacultyConstants.Faculties[0]}) is ViewResult,"Boş öğrenci numarası 500 yerine doğrulama formuna döner");
var revokedSession=new MemorySession();revokedSession.SetString(IskurController.StudentIdKey,Guid.NewGuid().ToString());revokedSession.SetString(IskurController.StudentTcNoKey,person.TcNo);
var revokedHttp=new DefaultHttpContext{Session=revokedSession};var revokedRoute=new Microsoft.AspNetCore.Routing.RouteData();revokedRoute.Values["controller"]="Basvuru";
var revokedContext=new Microsoft.AspNetCore.Mvc.Filters.ActionExecutingContext(new ActionContext(revokedHttp,revokedRoute,new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor()),[],new Dictionary<string,object?>(),new object());
var revokedExecuted=false;
await new LegacyRoleFilter(accounts,db).OnActionExecutionAsync(revokedContext,()=>{revokedExecuted=true;return Task.FromResult(new Microsoft.AspNetCore.Mvc.Filters.ActionExecutedContext(revokedContext,[],new object()));});
Check(revokedContext.Result is StatusCodeResult{StatusCode:401}&&!revokedExecuted&&!IskurController.IsStudentLoggedIn(revokedSession),"Kaldırılmış öğrenci hesabının eski oturumu belge işlemi yapamaz");
var activeHttp=new DefaultHttpContext{Session=studentSession};var activeRoute=new Microsoft.AspNetCore.Routing.RouteData();activeRoute.Values["controller"]="Program";
var activeContext=new Microsoft.AspNetCore.Mvc.Filters.ActionExecutingContext(new ActionContext(activeHttp,activeRoute,new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor()),[],new Dictionary<string,object?>(),new object());var activeExecuted=false;
await new LegacyRoleFilter(accounts,db).OnActionExecutionAsync(activeContext,()=>{activeExecuted=true;return Task.FromResult(new Microsoft.AspNetCore.Mvc.Filters.ActionExecutedContext(activeContext,[],new object()));});
Check(activeExecuted&&activeContext.Result==null,"Mevcut öğrenci hesabının oturumu çalışmaya devam eder");
Console.WriteLine($"RESULT: {passed} kontrol başarılı.");

sealed class FrozenClock(DateTimeOffset now):TimeProvider {public override DateTimeOffset GetUtcNow()=>now;}
sealed class MemorySession:ISession
{
    private readonly Dictionary<string,byte[]> data=[];public bool IsAvailable=>true;public string Id=>"test";public IEnumerable<string> Keys=>data.Keys;
    public void Clear()=>data.Clear();public Task CommitAsync(CancellationToken cancellationToken=default)=>Task.CompletedTask;public Task LoadAsync(CancellationToken cancellationToken=default)=>Task.CompletedTask;public void Remove(string key)=>data.Remove(key);public void Set(string key,byte[] value)=>data[key]=value;public bool TryGetValue(string key,[System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out byte[]? value)=>data.TryGetValue(key,out value);
}
sealed class MemoryTempData:ITempDataProvider
{public IDictionary<string,object> LoadTempData(HttpContext context)=>new Dictionary<string,object>();public void SaveTempData(HttpContext context,IDictionary<string,object> values){} }

