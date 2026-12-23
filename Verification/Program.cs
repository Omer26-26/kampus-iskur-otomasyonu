using IskurOtomasyonu.Controllers;
using IskurOtomasyonu.Data;
using IskurOtomasyonu.Models;
using IskurOtomasyonu.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

if(args.Contains("--bootstrap-real-super")){await RealSuperBootstrap.Run(args);return;}
if(args.Contains("--generate-real-super-marker")){await RealSuperMarkerGenerator.Run(args);return;}
if(args.Contains("--generate-synthetic-accounts-marker")){await SyntheticAccountsMarkerGenerator.Run(args);return;}
if(args.Contains("--synthetic-accounts-marker-tests")){SyntheticAccountsMarkerTests.Run();return;}
if(args.Contains("--synthetic-quick-login-tests")){await SyntheticQuickLoginTests.Run();return;}
if(args.Contains("--placement-parse")){await PlacementCohortCli.Run(args, import:false);return;}
if(args.Contains("--placement-import")){await PlacementCohortCli.Run(args, import:true);return;}
if(args.Contains("--pilot-provisioning-tests")){PilotProvisioningTests.Run();return;}
if(args.Contains("--pilot-isolation-tests")){await PilotIsolationTests.Run();return;}
if(args.Contains("--pilot-provisioning-sql-tests")){await PilotProvisioningSqlTests.Run(args);return;}
if(args.Contains("--real-super-marker-tests")){RealSuperMarkerTests.Run();return;}

if(args.Contains("--vize-http-tests")){await VizeHttpTests.Run(Environment.GetEnvironmentVariable("ISKUR_TEST_SQL")??throw new Exception("Ayrı vize test SQL gerekli."),"http://localhost:5196");return;}

if(args.Contains("--leave-flow-tests")){await LeaveFlowTests.Run();return;}
if(args.Contains("--leave-rules-tests")){LeaveRulesTests.Run();return;}
if(args.Contains("--leave-notification-tests")){var count=0;await LeaveNotificationTests.Run((ok,name)=>{if(!ok)throw new Exception(name);count++;});Console.WriteLine($"Leave notification: {count}/{count}");return;}
if(args.Contains("--direct-leave-api-tests")){await DirectLeaveApiTests.Run();return;}
if(args.Contains("--leave-entitlement-api-tests")){await LeaveEntitlementApiTests.Run();return;}
if(args.Contains("--bulk-leave-tests")){await BulkLeaveTests.Run();return;}
if(args.Contains("--secretary-page-access-tests")){await ProgramSecretaryPageAccessTests.Run();return;}
if(args.Contains("--excel-student-registration-tests")){await ExcelStudentRegistrationTests.Run();return;}
if(args.Contains("--student-lookup-tests")){await StudentLookupTests.Run();return;}
if(args.Contains("--training-rules-tests")){TrainingRulesTests.Run();return;}
if(args.Contains("--training-document-tests")){await TrainingDocumentFilesTests.Run();return;}
if(args.Contains("--unit-hierarchy-tests")){await UnitHierarchyTests.Run();return;}
if(args.Contains("--account-transition-tests"))
{
    var checks = 0;
    AccountTransitionTests.Run((ok, name) =>
    {
        if (!ok) throw new Exception("FAIL: " + name);
        Console.WriteLine("PASS: " + name);
        checks++;
    });
    Console.WriteLine($"Account transition: {checks} checks passed.");
    return;
}
if(args.Contains("--program-write-scope-tests")){await ProgramWriteScopeTests.Run();return;}
if(args.Contains("--absence-notice-api-tests")){await AbsenceNoticeApiTests.Run();return;}
if(args.Contains("--attendance-decision-api-tests")){await AttendanceDecisionApiTests.Run();return;}
if(args.Contains("--signature-flow-tests")){await SignatureFlowTests.Run();return;}
if(args.Contains("--signature-evidence-api-tests")){await SignatureEvidenceApiTests.Run();return;}
if(args.Contains("--training-flow-tests")){await TrainingFlowTests.Run();return;}
if(args.Contains("--training-preview-tests")){await TrainingPreviewTests.Run();return;}
if(args.Contains("--training-announcement-api-tests")){await TrainingAnnouncementApiTests.Run();return;}
if(args.Contains("--training-verification-api-tests")){await TrainingVerificationApiTests.Run();return;}
if(args.Contains("--calendar-read-tests")){await ProgramCalendarReadTests.Run();return;}
if(args.Contains("--course-selection-api-tests")){await CourseSelectionApiTests.Run();return;}
if(args.Contains("--course-sections-api-tests")){await ProgramCourseSectionsApiTests.Run();return;}
if(args.Contains("--notification-api-tests")){await ProgramNotificationsApiTests.Run();return;}
if(args.Contains("--plan-edit-request-tests")){await PlanEditRequestTests.Run();return;}
if(args.Contains("--archive-import-tests")){await ArchiveImportTests.Run();return;}
if(args.Contains("--archive-year-tests")){await ArchiveYearTests.Run();return;}
if(args.Contains("--program-contract-tests")){var contractPassed=0;await ProgramContractReadTests.Run((ok,name)=>{if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);contractPassed++;});Console.WriteLine($"RESULT: {contractPassed} program-contract checks passed.");return;}
if(args.Contains("--accounting-flow-tests")){await AccountingFlowTests.Run();return;}
if(args.Contains("--accounting-matrix-tests")){AccountingMatrixTests.Run();return;}
if(args.Contains("--member-import-tests")){await MemberImportTests.Run();return;}
if(args.Contains("--manual-registration-tests")){await ManualRegistrationTests.Run();return;}

if(args.Contains("--scope-read-http")){await ScopeReadHttpTests.Run(Environment.GetEnvironmentVariable("ISKUR_TEST_SQL")??throw new Exception("Sentetik test SQL gerekli."));return;}

if(args.Contains("--registration-decision-tests")){await RegistrationDecisionTests.Run(Environment.GetEnvironmentVariable("ISKUR_TEST_SQL")??throw new Exception("Test SQL gerekli."));return;}
if(args.Contains("--success-security-tests")){var checks=0;await SuccessSecurityTests.Run((ok,name)=>{if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);checks++;});Console.WriteLine($"RESULT: {checks} security checks passed.");return;}
if(args.Contains("--excel-file-tests")){await ExcelFileTests.Run();return;}
if(args.Contains("--location-tests")){await LocationTests.Run();return;}
if(args.Contains("--campus-tests")){CampusTests.Run();return;}
if(args.Contains("--static-qr-tests")){await StaticQrTests.Run();return;}
if(args.Contains("--qr-scan-api-tests")){await QrScanApiTests.Run();return;}
if(args.Contains("--plan-draft-api-tests")){await ProgramPlanDraftApiTests.Run();return;}
if(args.Contains("--weekly-leave-correction-api-tests")){await ProgramWeeklyLeaveCorrectionApiTests.Run();return;}
if(args.Contains("--tasks-api-tests")){await ProgramTasksApiTests.Run();return;}
if(args.Contains("--accounting-lock-api-tests")){await ProgramAccountingLockApiTests.Run();return;}
if(args.Contains("--unit-create-api-tests")){await ProgramUnitCreateApiTests.Run();return;}
if(args.Contains("--unit-staff-assignment-api-tests")){await ProgramUnitStaffAssignmentApiTests.Run();return;}
if(args.Contains("--student-unit-assignment-api-tests")){await ProgramStudentUnitAssignmentApiTests.Run();return;}
if(args.Contains("--students-api-tests")){await ProgramStudentsApiTests.Run();return;}
if(args.Contains("--staff-monitor-tests")){await ProgramStaffMonitorTests.Run();return;}
if(args.Contains("--summary-export-tests")){await ProgramSummaryExportTests.Run();return;}
if(args.Contains("--qr-display-api-tests")){await ProgramQrDisplayApiTests.Run();return;}
if(args.Contains("--session-api-tests")){await ProgramSessionApiTests.Run();return;}
if(args.Contains("--apply-account-conventions")){await AccountConventionUpgrade.Run();return;}

var configuredTestSql=Environment.GetEnvironmentVariable("ISKUR_TEST_SQL");
if(!string.IsNullOrWhiteSpace(configuredTestSql)&&!new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(configuredTestSql).InitialCatalog.StartsWith("IskurVerification_",StringComparison.Ordinal))
    throw new InvalidOperationException("Testler yalnız IskurVerification_ önekli sentetik SQL veritabanında çalıştırılabilir.");
if(args.Contains("--direct-leave-sql-tests"))
{
    await DirectLeaveSqlTests.Run(configuredTestSql ?? throw new Exception("Ayrı sentetik test SQL gerekli."));
    return;
}
if(args.Contains("--unit-migration-tests"))
{
    await UnitHierarchyMigrationTests.Run(configuredTestSql ?? throw new Exception("Ayrı sentetik test SQL gerekli."));
    return;
}
if(args.Contains("--turkish-schema-migration-tests"))
{
    await TurkishSchemaMigrationTests.Run(configuredTestSql ?? throw new Exception("Ayrı sentetik test SQL gerekli."));
    return;
}

if(args.Contains("--init-test-sql")){
    var connection=configuredTestSql??throw new Exception("Sentetik test SQL gerekli.");
    await using var setupAccounts=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
    foreach(var file in new[]{"Data/local-application-schema.sql","Data/local-staff-schema.sql"})
        foreach(var batch in System.Text.RegularExpressions.Regex.Split(await File.ReadAllTextAsync(file),@"(?im)^GO\s*$"))
            if(!string.IsNullOrWhiteSpace(batch))await setupAccounts.Database.ExecuteSqlRawAsync(batch);
    await using var setupProgram=new ProgramDbContext(new DbContextOptionsBuilder<ProgramDbContext>().UseSqlServer(connection,o=>o.MigrationsHistoryTable("ProgramMigrationHistory")).Options);
    await Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>(setupProgram.Database).MigrateAsync("20261023173037_RegistrationDecisions");
    await using var setupLegacy=new LegacyDbContext(new DbContextOptionsBuilder<LegacyDbContext>().UseSqlServer(connection,o=>o.MigrationsHistoryTable("LegacyMigrationHistory")).Options);
    await setupLegacy.Database.MigrateAsync();
    await setupProgram.Database.MigrateAsync();
    Console.WriteLine("Sentetik test şeması hazır.");return;
}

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
    var staffFixtures=new[]{
        ("super_test@selcuk.edu.tr",ProgramRoles.TechnicalAdmin,"Teknik yönetici"),
        ("secretary_test@selcuk.edu.tr",ProgramRoles.Secretary,"Fakülte sekreteri"),
        ("unit_responsible_test@selcuk.edu.tr",ProgramRoles.UnitResponsible,"Birim sorumlusu"),
        ("responsible_staff_test@selcuk.edu.tr",ProgramRoles.ResponsibleStaff,"Sorumlu personel"),
        ("legacy_head_test@selcuk.edu.tr","HEAD","Eski bölüm başkanı"),
        ("legacy_advisor_test@selcuk.edu.tr","ADVISOR","Eski danışman")};
    foreach(var (username,role,title) in staffFixtures){
        var webStaff=await webAccounts.Staff.SingleOrDefaultAsync(s=>s.Username==username);
        if(webStaff==null){webStaff=new(){Id=Guid.NewGuid(),Username=username};webAccounts.Staff.Add(webStaff);}
        webStaff.FullName="Sentetik "+title;webStaff.Role=role;webStaff.Title=title;
        webStaff.Faculty=ProgramRoles.ProgramFaculty;webStaff.Department="Sentetik Bölüm";webStaff.IsActive=true;
        var salt=System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
        webStaff.PasswordSalt=Convert.ToBase64String(salt);
        webStaff.PasswordHash=Convert.ToBase64String(System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(
            "abcdef",salt,100_000,System.Security.Cryptography.HashAlgorithmName.SHA256,32));
    }
    await webAccounts.SaveChangesAsync();
    var student=await webDb.Students.SingleOrDefaultAsync(s=>s.StudentNo=="233301001");
    if(student==null){student=new(){TcNo="10000000146",StudentNo="233301001",Name="Sentetik Web Öğrencisi",
        Faculty=ProgramRoles.ProgramFaculty,Department="Sentetik Bölüm",Email="student@example.invalid",
        Phone="05000000000",Iban="TR000000000000000000000000",RegistrationYear=2023};webDb.Students.Add(student);}
    var webMember=await webDb.LegacyMembers.SingleOrDefaultAsync(m=>m.TcNo==student.TcNo);
    if(webMember==null){webMember=new(){Id=Guid.NewGuid(),TcNo=student.TcNo,StudentNo=student.StudentNo,
        Email=student.Email,FirstName="Sentetik",LastName="Öğrenci",Faculty=student.Faculty,
        Department=student.Department,Phone=student.Phone};webDb.LegacyMembers.Add(webMember);}
    var today=ProgramRules.Today(DateTimeOffset.UtcNow);
    var periodStart=new DateOnly(today.Month>=9?today.Year:today.Year-1,9,1);
    var periodName=$"{periodStart.Year}-{periodStart.Year+1}";
    var upper=await webDb.Units.SingleOrDefaultAsync(u=>u.Code=="TEST-WEB");
    if(upper==null){upper=new(){Faculty=ProgramRoles.ProgramFaculty,Name="Sentetik üst birim",Code="TEST-WEB"};webDb.Units.Add(upper);}
    var child=await webDb.Units.SingleOrDefaultAsync(u=>u.Code=="TEST-WEB-1");
    if(child==null){child=new(){Faculty=ProgramRoles.ProgramFaculty,Name="Sentetik çalışma birimi",Code="TEST-WEB-1",ParentUnitId=upper.Id};webDb.Units.Add(child);}
    var participation=await webDb.Participations.SingleOrDefaultAsync(p=>p.StudentId==student.Id);
    if(participation==null){participation=new(){Student=student,Start=periodStart,UnitId=child.Id,Unit=child.Name};webDb.Participations.Add(participation);}
    var managerId=webAccounts.Staff.Single(s=>s.Username=="unit_responsible_test@selcuk.edu.tr").Id;
    var workerId=webAccounts.Staff.Single(s=>s.Username=="responsible_staff_test@selcuk.edu.tr").Id;
    if(!await webDb.UnitStaffAssignments.AnyAsync(a=>a.UnitId==upper.Id&&a.StaffId==managerId&&a.Period==periodName))
        webDb.UnitStaffAssignments.Add(new(){UnitId=upper.Id,StaffId=managerId,Role=ProgramRoles.UnitResponsible,
            Period=periodName,From=periodStart});
    if(!await webDb.UnitStaffAssignments.AnyAsync(a=>a.UnitId==child.Id&&a.StaffId==workerId&&a.Period==periodName))
        webDb.UnitStaffAssignments.Add(new(){UnitId=child.Id,StaffId=workerId,Role=ProgramRoles.ResponsibleStaff,
            Period=periodName,From=periodStart});
    if(!await webDb.StudentUnitAssignments.AnyAsync(a=>a.ParticipationId==participation.Id&&a.Kind=="Actual"))
        webDb.StudentUnitAssignments.Add(new(){ParticipationId=participation.Id,UnitId=child.Id,
            Kind="Actual",From=participation.Start});
    await webDb.SaveChangesAsync();
    var root=Path.GetFullPath("Verification/WebRoot");Directory.CreateDirectory(Path.Combine(root,"App_Data"));
    var account=await webAccounts.Students.SingleOrDefaultAsync(s=>s.TcNo==student.TcNo);
    if(account==null){account=new(){Id=Guid.NewGuid(),StudentNo=student.StudentNo,TcNo=student.TcNo,FirstName="Sentetik",LastName="Öğrenci",Phone="05000000000"};webAccounts.Students.Add(account);}
    account.StudentNo=student.StudentNo;account.StudentEmail="student@example.invalid";account.Password=StudentPassword.Hash("123456");account.Faculty=student.Faculty;account.Department=student.Department;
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
await AcademicRoleAccessTests.Run(Check);
await AcademicLeadershipTests.Run(Check);
if (args.Contains("--academic-role-tests"))
{
    Console.WriteLine($"RESULT: {passed} academic role checks passed.");
    return;
}
AcademicCalendarTests.Run(Check);
CourseScheduleRulesTests.Run(Check);
await CourseCatalogFlowTests.Run(Check);
WeeklyClassPlanTests.Run(Check);
await PlanChangeRequestTests.Run(Check);
await ProgramReadApiTests.Run(Check);
await ProgramReadApiTemporalScopeTests.Run(Check);
await StaffDirectoryTests.Run(Check);
await ProgramMessagesTests.Run(Check);
await LeaveNotificationTests.Run(Check);
AccountConventionTests.Run(Check);
AccountTransitionTests.Run(Check);
DocumentFormatTests.Run(Check);
await DocumentDownloadTests.Run(Check);
await CloudPatchTests.Run(Check);
var now = new DateTimeOffset(2026,10,20,9,0,0,TimeSpan.FromHours(3));
var person = new ProgramStudent { TcNo="10000000146", StudentNo="233301001", Name="Sentetik Öğrenci", Faculty=ProgramRoles.ProgramFaculty, Department="Test Bölümü", Email="student@example.invalid", Phone="05000000000", Iban="TR000000000000000000000000", RegistrationYear=2026 };
var p=new Participation { Student=person, Start=new(2026,10,1) };
var policy=new ProgramPolicy();
var selected=new[]{1,5,12,19,26}.Select(n=>new PlanSelection(new(2026,10,n),"Tam",false)).ToList();
string? Validate(List<PlanSelection> days, bool manager=false, bool declaration=true, string? note=null, List<ProgramHoliday>? holidays=null, ProgramPolicy? config=null)=>ProgramRules.ValidatePlan(p,2026,10,days,holidays??[],config??policy,now.AddMonths(-1),manager,declaration,note);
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
var qrBucketStart=DateTimeOffset.FromUnixTimeSeconds(now.ToUnixTimeSeconds()/ProgramRules.QrTokenLifetimeSeconds*ProgramRules.QrTokenLifetimeSeconds);
var boundaryToken=ProgramRules.Token(window,qrBucketStart);
Check(ProgramRules.ValidToken(window,boundaryToken,qrBucketStart.AddSeconds(19)),"20 saniyelik QR son saniyeye kadar geçerli");
Check(!ProgramRules.ValidToken(window,boundaryToken,qrBucketStart.AddSeconds(20))&&ProgramRules.Token(window,qrBucketStart.AddSeconds(20))!=boundaryToken,"QR tam 20. saniyede yenilenir ve eski kod reddedilir");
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
db.Students.Add(new(){TcNo=person.TcNo,StudentNo="233301002",Email="other@example.invalid"});
try{await db.SaveChangesAsync();Check(false,"Mükerrer TC reddi");}catch(DbUpdateException){Check(true,"Mükerrer TC veritabanı reddi");db.ChangeTracker.Clear();}
var otherPerson=new ProgramStudent { TcNo="10000000214",StudentNo="233301003",Name="Diğer Sentetik",Faculty="Diğer Fakülte",Department="Diğer Bölüm",Email="other@example.invalid",Phone="05000000001",Iban="TR000000000000000000000001" };
var other=new Participation{Student=otherPerson,Start=p.Start};db.Participations.Add(other);await db.SaveChangesAsync();

await using var accountConn=new SqliteConnection("Data Source=:memory:");await accountConn.OpenAsync();
var accountOptions=new DbContextOptionsBuilder<ApplicationDbContext>();
if(string.IsNullOrWhiteSpace(sqlTest))accountOptions.UseSqlite(accountConn);else accountOptions.UseSqlServer(sqlTest);
await using var accounts=new ApplicationDbContext(accountOptions.Options);
if(string.IsNullOrWhiteSpace(sqlTest))await accounts.Database.EnsureCreatedAsync();
if(string.IsNullOrWhiteSpace(sqlTest))await accounts.Database.ExecuteSqlRawAsync("CREATE TABLE OgrenciHesapBaglantilari (HesapId TEXT PRIMARY KEY, ProgramOgrenciId TEXT NOT NULL, UyeId TEXT NOT NULL)");
var staffId=Guid.NewGuid();accounts.Staff.Add(new(){Id=staffId,Username="secretary_main@selcuk.edu.tr",Role=ProgramRoles.Secretary,Faculty=person.Faculty,Department=person.Department});await accounts.SaveChangesAsync();
var session=new MemorySession();session.SetString(LoginController.AdminSessionKey,"true");session.SetString("StaffId",staffId.ToString());
var access=new ProgramAccess(accounts,db,new FrozenClock(now));Check(await access.Load(session),"Fakülte sekreteri hesabı veritabanından doğrulanır");
Check(await access.Scope(db.Participations).CountAsync()==1,"Sekreterin kapsamı Teknoloji Fakültesi ile sınırlıdır");
var legacyRoleId=Guid.NewGuid();accounts.Staff.Add(new(){Id=legacyRoleId,Username="legacy_head@selcuk.edu.tr",Role="HEAD",Faculty=person.Faculty,Department=person.Department});await accounts.SaveChangesAsync();
var legacySession=new MemorySession();legacySession.SetString(LoginController.AdminSessionKey,"true");legacySession.SetString("StaffId",legacyRoleId.ToString());
var legacyAccess=new ProgramAccess(accounts,db,new FrozenClock(now));
Check(!await legacyAccess.Load(legacySession),"Kaldırılan bölüm başkanı rolü girişte reddedilir");
var oldAdvisorId=Guid.NewGuid();accounts.Staff.Add(new(){Id=oldAdvisorId,Username="legacy_advisor@selcuk.edu.tr",Role="ADVISOR",Faculty=person.Faculty,Department=person.Department});await accounts.SaveChangesAsync();
var oldAdvisorSession=new MemorySession();oldAdvisorSession.SetString(LoginController.AdminSessionKey,"true");oldAdvisorSession.SetString("StaffId",oldAdvisorId.ToString());
Check(!await new ProgramAccess(accounts,db,new FrozenClock(now)).Load(oldAdvisorSession),"Kaldırılan danışman rolü girişte reddedilir");
var headController=new ProgramController(db,accounts,legacyAccess,new FrozenClock(now)){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=legacySession}}};
Check(await headController.Profile(other.Id,"x@example.invalid","05000000000") is StatusCodeResult { StatusCode:403 },"Kaldırılan rol profil işlemi yapamaz");
var loginAccount=new IskurOtomasyonu.Models.Sql.SqlStudentEntity{Id=Guid.NewGuid(),StudentNo=person.StudentNo,TcNo=person.TcNo,StudentEmail=person.Email,Password=StudentPassword.Hash("123456"),FirstName="Sentetik",LastName="Öğrenci",Faculty=person.Faculty,Department=person.Department,Phone="05000000000"};
var loginMemberId=Guid.NewGuid();db.LegacyMembers.Add(new(){Id=loginMemberId,TcNo=person.TcNo,StudentNo=person.StudentNo,Email=person.Email,FirstName="Sentetik",LastName="Öğrenci",Faculty=person.Faculty,Department=person.Department,Phone="05000000000"});await db.SaveChangesAsync();
accounts.Students.Add(loginAccount);accounts.AccountLinks.Add(new(){AccountId=loginAccount.Id,ProgramStudentId=person.Id,MemberId=loginMemberId});await accounts.SaveChangesAsync();
var studentSession=new MemorySession();studentSession.SetString(IskurController.StudentIdKey,loginAccount.Id.ToString()); studentSession.SetString(IskurController.StudentTcNoKey,"bozuk-oturum");studentSession.SetString(IskurController.StudentNoKey,"başkasının-numarası");
var studentAccess=new ProgramAccess(accounts,db,new FrozenClock(now));Check(await studentAccess.Load(studentSession),"Öğrenci oturumunun yüklenmesi");
Check(await studentAccess.Scope(db.Participations).CountAsync()==1,"Öğrenci yalnız kendi katılımını sorgular");
var controller=new ProgramController(db,accounts,studentAccess,new FrozenClock(now)){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=studentSession}}};
Check(await controller.Profile(other.Id,"x@example.invalid","05000000000") is StatusCodeResult { StatusCode:403 },"Doğrudan başka öğrenci profil isteği reddi");
var plan=new MonthlyPlan{ParticipationId=p.Id,Year=2026,Month=10,State="Onaylandı",ProfileSnapshot=System.Text.Json.JsonSerializer.Serialize(new{person.Name,person.TcNo,person.Iban,person.Department,p.Unit}),Days=[new(){Date=new(2026,10,20),Hours=7.5m}]};db.Plans.Add(plan);await db.SaveChangesAsync();
window.CreatedBy=staffId;db.Windows.Add(window);await db.SaveChangesAsync();
controller.TempData=new TempDataDictionary(controller.HttpContext,new MemoryTempData());
var testUnit = new ProgramWorkUnit { Faculty = person.Faculty, Name = "Sentetik yoklama binası", Latitude = 38, Longitude = 32, RadiusMeters = 50 };
db.Units.Add(testUnit); (await db.Participations.FindAsync(p.Id))!.WorkUnit = testUnit; await db.SaveChangesAsync();
Check(await controller.UnitLocation(testUnit.Id,38,32,50) is StatusCodeResult {StatusCode:403},"Öğrenci bina konumu değiştiremez");
Check(await headController.UnitLocation(testUnit.Id,38,32,50) is StatusCodeResult {StatusCode:403},"Kaldırılan rol bina konumu değiştiremez");
Check(await controller.Scan(token) is BadRequestObjectResult,"Birim tanımı olmayan eski QR ile devam kaydedilemez");
window.UnitId=testUnit.Id;window.Faculty=ProgramRoles.ProgramFaculty;window.GroupId=Guid.NewGuid();await db.SaveChangesAsync();
testUnit.Active=false;await db.SaveChangesAsync();
Check(await controller.Scan(token) is BadRequestObjectResult,"Pasif çalışma biriminde QR ile devam reddedilir");
testUnit.Active=true;await db.SaveChangesAsync();
var testCampusMapping=await db.FacultyCampuses.Include(f=>f.Campus).SingleAsync(f=>f.Faculty==person.Faculty);
testCampusMapping.Campus.Active=false;await db.SaveChangesAsync();
var prematureExit=new QrWindow{CreatedBy=staffId,Faculty=ProgramRoles.ProgramFaculty,UnitId=testUnit.Id,GroupId=window.GroupId,Operation="Exit",Start=now.AddMinutes(-1),End=now.AddMinutes(5),Secret=window.Secret};db.Windows.Add(prematureExit);await db.SaveChangesAsync();
Check(await controller.Scan(ProgramRules.Token(prematureExit,now)) is ConflictObjectResult,"Giriş olmadan çıkış reddedilir");
var qrHalfDay=await db.Days.SingleAsync(d=>d.PlanId==plan.Id);
qrHalfDay.Slot="Öğleden sonra";qrHalfDay.Hours=3.75m;qrHalfDay.StartTime=new TimeOnly(13,0);qrHalfDay.EndTime=new TimeOnly(16,45);await db.SaveChangesAsync();
Check(await controller.Scan(token) is RedirectToActionResult,"Sabit sabah QR penceresi öğleden sonra planlı günü yalnız kanıt olarak kaydeder; çalışma saati yazmaz");
testCampusMapping.Campus.Active=true;await db.SaveChangesAsync();
Check(await controller.Scan(token) is ConflictObjectResult,"Tekrarlanan giriş QR reddi");
Check(await db.Attendance.CountAsync()==1,"Tekil devam veritabanı kaydı");
Check((await db.Attendance.SingleAsync()).Hours==0,"Çıkışsız giriş saat kazandırmaz");
var openReport=await controller.Report(2026,10,null,null,null,null) as ViewResult;
Check(((List<string[]>)openReport!.Model!)[0][7]==""&&((List<string[]>)openReport.Model!)[0][8]=="0","Çıkışsız kayıt raporda gerçekleşen gün değildir");
var exitTime=now.AddMinutes(10);
var exitWindow=new QrWindow{CreatedBy=staffId,Faculty=ProgramRoles.ProgramFaculty,UnitId=testUnit.Id,GroupId=window.GroupId,Operation="Exit",Start=exitTime.AddMinutes(-1),End=exitTime.AddMinutes(5),Secret=window.Secret};db.Windows.Add(exitWindow);await db.SaveChangesAsync();
var exitController=new ProgramController(db,accounts,studentAccess,new FrozenClock(exitTime)){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=studentSession}}};exitController.TempData=new TempDataDictionary(exitController.HttpContext,new MemoryTempData());
var exitToken=ProgramRules.Token(exitWindow,exitTime);
Check(await exitController.Scan(exitToken) is RedirectToActionResult,"Geçerli çıkış ikinci QR kanıtını tamamlar");
Check(await exitController.Scan(exitToken) is ConflictObjectResult,"Tekrarlanan çıkış reddi");
var entry=await db.Attendance.SingleAsync();Check(entry.Hours==0&&entry.State=="Evidence"&&entry.CheckoutAt==exitTime,"QR kanıtı yetkili kararı olmadan çalışma saati yazmaz");
qrHalfDay.Slot="Tam";qrHalfDay.Hours=7.5m;qrHalfDay.StartTime=null;qrHalfDay.EndTime=null;await db.SaveChangesAsync();
var secondPeriod=new Participation{StudentId=person.Id,Start=new(2027,1,1)};db.Participations.Add(secondPeriod);await db.SaveChangesAsync();
Check(await db.Plans.CountAsync()==1&&await db.Attendance.CountAsync()==1,"Yeni dönem eski plan ve devamı korur");
var advisor=Guid.NewGuid();var previousAdvisor=Guid.NewGuid();
accounts.Staff.AddRange(new(){Id=advisor,Username=advisor+"@example.invalid",Role=ProgramRoles.ResponsibleStaff,Faculty=person.Faculty,Department=person.Department},new(){Id=previousAdvisor,Username=previousAdvisor+"@example.invalid",Role=ProgramRoles.ResponsibleStaff,Faculty=person.Faculty,Department=person.Department});await accounts.SaveChangesAsync();
db.Assignments.Add(new(){ParticipationId=p.Id,AdvisorId=advisor,From=now.AddDays(-10).UtcDateTime,Until=now.UtcDateTime});db.Assignments.Add(new(){ParticipationId=p.Id,AdvisorId=previousAdvisor,From=now.UtcDateTime});
var task=new ProgramTask{ParticipationId=p.Id,AssignedBy=advisor,Description="Sentetik görev",Due=new(2026,10,25),Evaluations=[new(){By=advisor,Note="İlk not"},new(){By=advisor,Note="Tamamlandı",Completed=true}]};db.Tasks.Add(task);db.Notices.Add(new(){ParticipationId=p.Id,By=advisor,Message="Sentetik bildirim",State="Dekanlıkta"});await db.SaveChangesAsync();
Check(await db.Assignments.CountAsync()==2&&await db.Evaluations.CountAsync()==2,"Eski sorumlu atama ve değerlendirme geçmişi korunur");
Check((await db.Notices.SingleAsync()).State=="Dekanlıkta","Bildirim kalıcı kaydı");
var report=await controller.Report(2026,10,null,null,null,null) as ViewResult;
var rows=(List<string[]>)report!.Model!;
Check(rows.Count==1&&decimal.Parse(rows[0][8],System.Globalization.CultureInfo.InvariantCulture)==0m,"QR kanıtı yetkili var kararı olmadan raporda ücretli saat oluşturmaz");
var exported=await controller.Report(2026,10,null,null,null,null,true) as FileContentResult;
Check(exported!=null&&System.Text.Encoding.UTF8.GetString(exported.FileContents).Contains(string.Join(";",rows.Single().Select(ProgramRules.Csv))),"CSV ve ekran raporunun aynı satırı kullanması");
var hidden=await controller.Report(2026,10,otherPerson.Id,null,null,null) as ViewResult;
Check(((List<string[]>)hidden!.Model!).Count==0,"Rapor öğrenci filtresi kayıt kapsamını aşamaz");
Check(await db.Audits.CountAsync()>=4,"Görüntüleme ve dışa aktarma işlem izleri");
var trackedPerson=await db.Students.SingleAsync(s=>s.Id==person.Id);trackedPerson.Name="Değişen profil adı";await db.SaveChangesAsync();
var historical=await controller.Report(2026,10,null,null,null,null) as ViewResult;Check(((List<string[]>)historical!.Model!)[0][1]=="Sentetik Öğrenci","Profil değişimi geçmiş rapor görüntüsünü değiştirmez");
var trackedPeriod=await db.Participations.SingleAsync(x=>x.Id==p.Id);trackedPeriod.AdvisorId=staffId;
var staff=await accounts.Staff.FindAsync(staffId);staff!.Role=ProgramRoles.ResponsibleStaff;await accounts.SaveChangesAsync();
db.StudentStaffAssignments.Add(new(){ParticipationId=p.Id,StaffId=staffId,From=new(2026,10,1),AssignedBy=staffId});await db.SaveChangesAsync();
var advisorAccess=new ProgramAccess(accounts,db,new FrozenClock(now));Check(await advisorAccess.Load(session),"Sorumlu personel tarihli atamayla oturum açar");
var advisorController=new ProgramController(db,accounts,advisorAccess,new FrozenClock(now)){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=session}}};advisorController.TempData=new TempDataDictionary(advisorController.HttpContext,new MemoryTempData());
Check(await advisorController.Task(other.Id,"Yetkisiz görev",new(2026,10,25)) is StatusCodeResult {StatusCode:403},"Sorumlu personel başka öğrenciye görev atayamaz");
Check(await advisorController.Task(p.Id,"API sentetik görev",new(2026,10,25)) is RedirectToActionResult,"Sorumlu personel görev atama uç noktası");
var apiTask=await db.Tasks.SingleAsync(t=>t.Description=="API sentetik görev");
await advisorController.Evaluate(apiTask.Id,"İlk değerlendirme",false);await advisorController.Evaluate(apiTask.Id,"Son değerlendirme",true);
Check(await db.Evaluations.CountAsync(e=>e.TaskId==apiTask.Id)==2&&(await db.Tasks.FindAsync(apiTask.Id))!.CompletedAt!=null,"Görev güncellemesi değerlendirme geçmişini korur");
var missedDay=new PlannedDay{PlanId=plan.Id,Date=new(2026,10,19),Hours=3.75m,Slot="Öğleden önce"};db.Days.Add(missedDay);await db.SaveChangesAsync();
Check(await advisorController.Notify(p.Id,new(2026,10,19),"API sentetik devamsızlık") is RedirectToActionResult,"Sorumlu personel birime bildirim gönderir");
staff.Role=ProgramRoles.UnitResponsible;await accounts.SaveChangesAsync();
db.UnitStaffAssignments.Add(new(){UnitId=testUnit.Id,StaffId=staffId,Role=ProgramRoles.UnitResponsible,Period="2026-2027",From=new(2026,10,1),AssignedBy=staffId});await db.SaveChangesAsync();
db.StudentUnitAssignments.Add(new(){ParticipationId=p.Id,UnitId=testUnit.Id,Kind="Actual",From=new(2026,10,1),AssignedBy=staffId});await db.SaveChangesAsync();
var headAccess=new ProgramAccess(accounts,db,new FrozenClock(now));Check(await headAccess.Load(session),"Birim sorumlusu tarihli atamayla oturum açar");
var headApi=new ProgramController(db,accounts,headAccess,new FrozenClock(now)){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=session}}};headApi.TempData=new TempDataDictionary(headApi.HttpContext,new MemoryTempData());
var notice=await db.Notices.SingleAsync(n=>n.Message=="API sentetik devamsızlık");await headApi.Escalate(notice.Id,"İnceleme için iletildi");
Check((await db.Notices.FindAsync(notice.Id))!.State=="Sekreterlikte","Birim sorumlusu bildirimi sekreterliğe iletir");
Check(await headApi.Assign(other.Id,"Yetkisiz",null) is ObjectResult {StatusCode:410},"Eski atama uç noktası kapalıdır");
db.Days.Add(new(){PlanId=plan.Id,Date=new(2026,10,21),Slot="Öğleden önce",Hours=3.75m});await db.SaveChangesAsync();
Check(await controller.Leave(p.Id,new(2026,10,20),new(2026,10,20),"İzin","Sentetik gerekçe") is BadRequestObjectResult,"Devam kaydıyla çakışan izin reddi");
Check(await controller.Leave(p.Id,new(2026,10,21),new(2026,10,21),"İzin","Sentetik gerekçe") is RedirectToActionResult,"Yarım gün izin başvurusu uç noktası");
var requested=await db.Leaves.SingleAsync(l=>l.Start==new DateOnly(2026,10,21));Check(requested.Days==1m&&requested.State=="Onaylandı"&&requested.ReviewedBy==null&&requested.ReviewedAt!=null,"Seçilen çalışma gününe izin personel incelemesi olmadan doğrudan onaylanır ve bir gün sayılır");
Check(await controller.Leave(p.Id,new(2026,10,21),new(2026,10,21),"İzin","Kısa") is BadRequestObjectResult,"Kısa izin gerekçesi sunucuda reddedilir");
Check(ProgramLeaveRules.ValidateReason(new string('a',501))!=null,"Uzun izin gerekçesi reddedilir");
var balanceCases = new List<ProgramLeave> {
    new(){Type="İzin",State="Onaylandı",Days=8},
    new(){Type="İzin",State="Bekliyor",Days=1.5m},
    new(){Type="İzin",State="Reddedildi",Days=4},
    new(){Type="Sağlık raporu",State="Onaylandı",Days=5}
};
Check(ProgramLeaveRules.Available(10,balanceCases)==.5m,"Bekleyen izin ayrılır; ret ve sağlık raporu bakiyeyi tüketmez");
Check(ProgramLeaveRules.CanRequest(10,balanceCases,.5m)&&!ProgramLeaveRules.CanRequest(10,balanceCases,1),"Yarım günlük bakiye sınırı korunur");
Check(await controller.ReviewLeave(requested.Id,true,"Yetkisiz") is StatusCodeResult {StatusCode:403},"Öğrenci izin onaylayamaz");
staff.Role=ProgramRoles.Secretary;await accounts.SaveChangesAsync();var managerAccess=new ProgramAccess(accounts,db,new FrozenClock(now));Check(await managerAccess.Load(session),"Sekreter güncel rolüyle oturum açar");
var replacementManagerId=Guid.NewGuid();accounts.Staff.Add(new(){Id=replacementManagerId,Username="test-replacement-manager@selcuk.edu.tr",Role=ProgramRoles.UnitResponsible,Faculty=person.Faculty,IsActive=true});await accounts.SaveChangesAsync();
var oldManagerAssignment=await db.UnitStaffAssignments.SingleAsync(a=>a.UnitId==testUnit.Id&&a.StaffId==staffId);oldManagerAssignment.Until=new(2026,10,21);
db.UnitStaffAssignments.Add(new(){UnitId=testUnit.Id,StaffId=replacementManagerId,Role=ProgramRoles.UnitResponsible,Period="2026-2027",From=new(2026,10,22),AssignedBy=staffId});await db.SaveChangesAsync();
var managerApi=new ProgramController(db,accounts,managerAccess,new FrozenClock(now)){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=session}}};managerApi.TempData=new TempDataDictionary(managerApi.HttpContext,new MemoryTempData());
var superId=Guid.NewGuid();accounts.Staff.Add(new(){Id=superId,Username="super_program@selcuk.edu.tr",Role=ProgramRoles.TechnicalAdmin,Faculty=person.Faculty});await accounts.SaveChangesAsync();
var superSession=new MemorySession();superSession.SetString(LoginController.AdminSessionKey,"true");superSession.SetString("StaffId",superId.ToString());
var superAccess=new ProgramAccess(accounts,db,new FrozenClock(now));Check(await superAccess.Load(superSession),"Teknik yönetici rolü doğrulanır");
var superApi=new ProgramController(db,accounts,superAccess,new FrozenClock(now)){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=superSession}}};superApi.TempData=new TempDataDictionary(superApi.HttpContext,new MemoryTempData());
var chosenUnit=new ProgramWorkUnit{Faculty=person.Faculty,Name="Seçilen çalışma birimi"};
var inactiveUnit=new ProgramWorkUnit{Faculty=person.Faculty,Name="Pasif çalışma birimi",Active=false};
var wrongFacultyUnit=new ProgramWorkUnit{Faculty="Başka fakülte",Name="Başka fakülte birimi"};
db.Units.AddRange(chosenUnit,inactiveUnit,wrongFacultyUnit);await db.SaveChangesAsync();
Check(await controller.AssignUnit(p.Id,chosenUnit.Id) is ObjectResult{StatusCode:410},"Öğrenci eski birim atama yolunu kullanamaz");
Check(await managerApi.AssignUnit(p.Id,chosenUnit.Id) is ObjectResult{StatusCode:410},"Sekreter için de eski birim atama yolu kapalıdır");
Check((await db.Participations.AsNoTracking().SingleAsync(x=>x.Id==p.Id)).UnitId==testUnit.Id,"Kapatılan eski atama yolu mevcut birimi değiştirmez");
var leaveLimit = await db.Policies.SingleOrDefaultAsync();
if(leaveLimit == null){leaveLimit=new ProgramPolicy{Id=0};db.Policies.Add(leaveLimit);}
var originalLeaveLimit = leaveLimit.LeaveDays;
leaveLimit.LeaveDays = .5m;
var balanceTestDay = new PlannedDay{PlanId=plan.Id,Date=new(2026,10,22),Slot="Tam",Hours=7.5m};
db.Days.Add(balanceTestDay);
await db.SaveChangesAsync();
Check(await controller.Leave(p.Id,new(2026,10,22),new(2026,10,22),"İzin","Sentetik gerekçe") is RedirectToActionResult,"Öğrenciye özel hak yoksa genel parametreden bağımsız 10 günlük hak kullanılır");
leaveLimit.LeaveDays = .25m; await db.SaveChangesAsync();
var overLimitRequest=await db.Leaves.SingleAsync(l=>l.Start==new DateOnly(2026,10,22));
Check(overLimitRequest.State=="Onaylandı" && !ProgramRules.Warning(2,0,leaveLimit,0,ProgramLeaveRules.Entitlement(p)).Contains("aşım"),"Doğrudan alınan izin genel parametreden bağımsız öğrenci hakkını tüketir");
db.Leaves.Remove(overLimitRequest);
leaveLimit.LeaveDays = originalLeaveLimit; db.Days.Remove(balanceTestDay); await db.SaveChangesAsync();
Check(await controller.MarkAttendance(plan.Days[0].Id,true,"Yetkisiz") is StatusCodeResult{StatusCode:403},"Öğrenci var/yok kararı veremez");
Check(await managerApi.MarkAttendance(plan.Days[0].Id,true,"") is BadRequestObjectResult,"Gerekçesiz var/yok reddi");
Check(await managerApi.MarkAttendance(plan.Days[0].Id,false,"Katılım incelemesi: yok") is RedirectToActionResult,"Yetkili günü yok yapabilir");
Check((await db.Attendance.SingleAsync()).Hours==0,"Yok kararı saat kazandırmaz");
var absentReport=(ViewResult)await controller.Report(2026,10,null,null,null,null);
Check(((List<string[]>)absentReport.Model!)[0][10]=="2","Bildirilmiş geçmiş gün ve bugünkü yok kararı raporda devamsızlık olur");
Check(await managerApi.MarkAttendance(plan.Days[0].Id,true,"Geç kalan öğrenci kontrol edildi",7.5m) is RedirectToActionResult,"Sekreter QR kanıtını plan süresiyle var kararına dönüştürür");
Check((await db.Attendance.SingleAsync()).Hours==7.5m&&(await db.Attendance.SingleAsync()).CheckoutAt==exitTime,"Var kararı plan saatini yazar ve gerçek çıkışı korur");
Check(await db.Audits.CountAsync(a=>a.Action=="Devam var/yok düzeltmesi")==2,"Her var/yok değişikliği önceki durumuyla loglanır");
Check(await managerApi.UnitLocation(testUnit.Id,38,32,150) is BadRequestObjectResult,"150 metrelik bina alanı reddi");
Check(await managerApi.UnitLocation(testUnit.Id,38,32,50) is RedirectToActionResult,"Yetkili bina konumu kaydedebilir");
Check(await db.Audits.AnyAsync(a=>a.Action=="Birim yoklama alanı"),"Bina alanı değişikliği denetim kaydına yazılır");
staff.Role="FACULTY"; await accounts.SaveChangesAsync();
var scopedLocationAccess=new ProgramAccess(accounts,db,new FrozenClock(now));Check(!await scopedLocationAccess.Load(session),"Kaldırılan fakülte rolü girişte reddedilir");
var scopedLocationApi=new ProgramController(db,accounts,scopedLocationAccess,new FrozenClock(now));
var foreignUnit=new ProgramWorkUnit{Faculty="Başka fakülte",Name="Başka bina"};db.Units.Add(foreignUnit);await db.SaveChangesAsync();
Check(await scopedLocationApi.UnitLocation(foreignUnit.Id,38,32,50) is StatusCodeResult {StatusCode:403},"Kaldırılan fakülte rolü bina konumunu değiştiremez");
Check(await scopedLocationApi.CampusLocationSettings(AttendanceCampusSeed.MainId,null,null,100,AttendanceCampusSeed.MainBoundary,true,"Yetkisiz ortak sınır") is StatusCodeResult{StatusCode:403},"Kaldırılan fakülte rolü kampüs sınırını değiştiremez");
Check(await scopedLocationApi.AssignFacultyCampus(person.Faculty,AttendanceCampusSeed.MainId,"Yetkisiz eşleştirme") is StatusCodeResult{StatusCode:403},"Kaldırılan fakülte rolü yerleşke eşleştirmesini değiştiremez");
staff.Role=ProgramRoles.Secretary; await accounts.SaveChangesAsync();
Check(await managerApi.ReviewLeave(requested.Id,true,"Eski onay") is StatusCodeResult{StatusCode:403},"Doğrudan izin için eski personel onayı kapalıdır");
Check(ProgramRules.Used(await db.Leaves.Where(l=>l.Start==new DateOnly(2026,10,21)).ToListAsync())==1m,"İzin bakiyesi öğrenci işleminden sonra güncellenmiştir");
Check(await managerApi.ReviewLeave(requested.Id,false,"Tekrar") is StatusCodeResult{StatusCode:403},"Sekreter doğrudan alınan izni sonradan reddedemez");
Check(await superApi.Settings(10,7.5m,2,3,1,31) is RedirectToActionResult&&(await db.Policies.SingleAsync()).LeaveDays==10,"Teknik yönetici program parametrelerini günceller");
superApi.Request.Headers["X-Requested-With"]="XMLHttpRequest";
Check(await superApi.Settings(10,7.5m,2,3,1,31) is JsonResult && superApi.TempData.ContainsKey("ProgramMessage"),"Fetch kaydı başarı mesajını tüketmeden döner");
superApi.Request.Headers.Remove("X-Requested-With");
var nextDates=new[]{2,9,16,23,30}.Select(d=>new DateOnly(2026,11,d)).ToArray();
Check(await controller.SaveWeeklyClasses(p.StudentId, [], []) is RedirectToActionResult && await db.WeeklyClasses.CountAsync(c=>c.StudentId==p.StudentId)==5,"Öğrenci haftalık ders formunu kaydeder");
Check(await controller.Plan(p.Id,2026,11,nextDates,nextDates.Select(_=>"Öğleden önce").ToArray(),nextDates.Select(_=>false).ToArray(),true,null) is BadRequestObjectResult,"Saatleri eksik aylık plan reddedilir");
Check(await controller.Plan(p.Id,2026,11,nextDates,nextDates.Select(_=>"Öğleden önce").ToArray(),nextDates.Select(_=>false).ToArray(),true,null,startTimes:nextDates.Select(_=>"08:15").ToArray(),endTimes:nextDates.Select(_=>"12:00").ToArray()) is RedirectToActionResult,"Öğrenci aylık plan kaydı uç noktası");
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
Check(managerApi.Register(person.TcNo,"233301004","Mükerrer",person.Faculty,person.Department,"duplicate@example.invalid","05000000000",person.Iban,new(2026,11,1)) is ObjectResult{StatusCode:410},"Tekil öğrenci kayıt uç noktası kapalıdır");
Check(managerApi.Register("bozuk","233301005","Geçersiz",person.Faculty,person.Department,"bad","x","TR1",new(2026,11,1)) is ObjectResult{StatusCode:410},"Tekil kayıt doğrulamasına ulaşılmaz");
var invalidMemberApi=new UyelerController(null!,null!,null!,null!,null!){ControllerContext=new(){HttpContext=new DefaultHttpContext{Session=session}}};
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
var qrConfigUnit=new ProgramWorkUnit{Faculty=person.Faculty,Name="Saat ayarı sınama birimi"};
db.Units.Add(qrConfigUnit);await db.SaveChangesAsync();
var qrWindowCount=await db.Windows.CountAsync();
Check(await managerApi.CreateAttendanceWindows("2026-10-20T08:30","2026-10-20T09:00","2026-10-20T16:30","2026-10-20T17:00",qrConfigUnit.Id) is RedirectToActionResult,"Sekreter birime bağlı giriş/çıkış QR çiftini oluşturur");
Check(await db.Windows.CountAsync()==qrWindowCount+2&&await db.Windows.CountAsync(w=>w.UnitId==qrConfigUnit.Id&&w.GroupId!=null)==2,"Aynı birime ait iki ayrı giriş/çıkış QR kaydı oluşur");
Check(await managerApi.CreateAttendanceWindows("2026-10-20T09:00","2026-10-20T09:30","2026-10-20T09:15","2026-10-20T10:00",qrConfigUnit.Id) is BadRequestObjectResult,"Çakışan QR aralıkları reddedilir");
Check(await managerApi.MarkAttendance(missedDay.Id,true,"QR saatini kaçırdı; katılım yüz yüze doğrulandı",3.75m) is RedirectToActionResult,"Sekreter kanıt eksikliğini gerekçeyle düzeltip geçmiş güne var yazabilir");
Check((await db.Attendance.SingleAsync(a=>a.PlannedDayId==missedDay.Id)).Hours==3.75m,"Yetkili var kararı yarım gün plan saatini korur");
Check(await managerApi.MarkAttendance(missedDay.Id,false,"İnceleme sonucu yok") is RedirectToActionResult,"Yetkili sonradan yok kararına çevirebilir");
Check((await db.Attendance.SingleAsync(a=>a.PlannedDayId==missedDay.Id)).Hours==0,"Yetkili yok kararı aynı tekil kaydı günceller");
Check(await db.Audits.AnyAsync(a=>a.Action=="QR reddi")&&await db.Audits.AnyAsync(a=>a.Action=="QR giriş")&&await db.Audits.AnyAsync(a=>a.Action=="QR çıkış"),"Reddedilen ve başarılı QR işlemleri loglanır");
Check(!await db.Audits.AnyAsync(a=>a.Detail.Contains(token)),"QR sırları işlem günlüğüne yazılmaz");
var overlapPeriod=new Participation{StudentId=person.Id,Start=p.Start,UnitId=testUnit.Id};
var overlapPlan=new MonthlyPlan{Participation=overlapPeriod,Year=2026,Month=10,State="Onaylandı",Days=[new(){Date=new(2026,10,20),Hours=7.5m}]};db.Plans.Add(overlapPlan);await db.SaveChangesAsync();
Check(await controller.Scan(token,38.02365,32.50537,5,now.ToUnixTimeMilliseconds()) is BadRequestObjectResult { Value:string overlapMessage } && overlapMessage.Contains("birden fazla"),"Çakışan uygun katılım planı 500 yerine açıklamalı ret üretir");
var qrScheduleCount=await db.QrSchedules.CountAsync();
Check(await controller.SaveQrSchedule(new(9,0),new(17,0),15) is StatusCodeResult{StatusCode:403},"Öğrenci QR saat ayarı değiştiremez");
Check(await managerApi.SaveQrSchedule(new(17,0),new(9,0),15) is ObjectResult{StatusCode:410},"Eski serbest QR saat ayarı kapalıdır");
Check(await managerApi.SaveQrSchedule(new(9,0),new(17,0),20) is ObjectResult{StatusCode:410},"Eski varsayılan QR saat ayarı kapalıdır");
Check(await managerApi.SaveQrSchedule(new(10,0),new(18,0),30,new(2026,10,21)) is ObjectResult{StatusCode:410},"Eski güne özel QR saat ayarı kapalıdır");
Check(await db.QrSchedules.CountAsync()==qrScheduleCount,"Kapatılan QR ayar yolu eski veriye dokunmaz");
Check(await managerApi.StartDailyQr(new(8,30),new(16,30),qrConfigUnit.Id) is RedirectToActionResult,"Birim için günlük QR pencereleri açılır");
var dailyWindows=await db.Windows.CountAsync();
Check(await managerApi.StartDailyQr(new(8,30),new(16,30),qrConfigUnit.Id) is RedirectToActionResult&&await db.Windows.CountAsync()==dailyWindows,"Aynı birimde günlük QR tekrar açılınca yeni oturum oluşmaz");
Check(await managerApi.CreateAttendanceWindows("2026-10-20T10:00","2026-10-20T10:20","2026-10-20T17:00","2026-10-20T17:20",qrConfigUnit.Id) is BadRequestObjectResult,"QR saat değişikliği gerekçesiz yapılamaz");
Check(await managerApi.CreateAttendanceWindows("2026-10-20T10:00","2026-10-20T10:20","2026-10-20T17:00","2026-10-20T17:20",qrConfigUnit.Id,"Birim çalışma saatleri değişti") is RedirectToActionResult,"Sekreter QR saatini gerekçeyle değiştirir");
var configuredQrWindows=await db.Windows.AsNoTracking().Where(w=>w.UnitId==qrConfigUnit.Id).ToListAsync();
Check(configuredQrWindows.Count==2&&configuredQrWindows.Any(w=>w.Operation=="Entry"&&w.Start.ToOffset(TimeSpan.FromHours(3)).TimeOfDay==new TimeSpan(10,0,0))&&
      configuredQrWindows.Any(w=>w.Operation=="Exit"&&w.Start.ToOffset(TimeSpan.FromHours(3)).TimeOfDay==new TimeSpan(17,0,0)),"Değişen QR saatleri eski çiftin yerini alır");
Check(await superApi.StartDailyQr(new(10,0),new(17,0),qrConfigUnit.Id,new(10,20),new(17,20)) is RedirectToActionResult,"Teknik yönetici QR ekranını açabilir");
Check(await headApi.StartDailyQr(new(10,0),new(17,0),qrConfigUnit.Id,new(10,20),new(17,20)) is StatusCodeResult{StatusCode:403},"Birim sorumlusu başka birimin QR saatine erişemez");
Check(await controller.StartDailyQr(new(10,0),new(17,0),qrConfigUnit.Id,new(10,20),new(17,20)) is StatusCodeResult{StatusCode:403},"Öğrenci QR saatini değiştiremez");
var qrEvidenceDay=new PlannedDay{PlanId=plan.Id,Date=new(2026,10,23),Slot="Tam",Hours=7.5m};
db.Days.Add(qrEvidenceDay);await db.SaveChangesAsync();
var qrEntryWindow=configuredQrWindows.Single(w=>w.Operation=="Entry");
var qrEvidence=new ProgramAttendance{PlannedDayId=qrEvidenceDay.Id,WindowId=qrEntryWindow.Id,State="Open",Hours=0};
db.Attendance.Add(qrEvidence);await db.SaveChangesAsync();
Check(await managerApi.CreateAttendanceWindows("2026-10-20T11:00","2026-10-20T11:20","2026-10-20T18:00","2026-10-20T18:20",qrConfigUnit.Id,"Saatleri tekrar değiştirme") is ConflictObjectResult,"QR okutması başladıktan sonra saatler değiştirilemez");
db.Attendance.Remove(qrEvidence);db.Days.Remove(qrEvidenceDay);await db.SaveChangesAsync();
Check(await managerApi.DeleteQrDayOverride(new(2026,10,21)) is ObjectResult{StatusCode:410}&&await db.QrSchedules.CountAsync()==qrScheduleCount,"Eski QR gün ayarı silme yolu da kapalıdır");
var facultyName=ProgramRoles.ProgramFaculty;
Check(managerApi.StaticPoster(Guid.NewGuid()) is RedirectToActionResult{ActionName:"Index"},"Yetkili eski afiş bağlantısından devam takibine döner");
Check(managerApi.StaticPosterSvg(Guid.NewGuid()) is StatusCodeResult{StatusCode:403},"Yetkili QR görseli indiremez");
var staffCount=await accounts.Staff.CountAsync();
Check(await superApi.SaveStaff("test_dekan@selcuk.edu.tr","Test Dekan","DEAN",facultyName,null,"abcdef") is ObjectResult{StatusCode:410},"Teknik yönetici de eski personel oluşturma yolunu kullanamaz");
Check(await managerApi.SaveStaff("test_sekreter@selcuk.edu.tr","Test Sekreter","SECRETARY",facultyName,null,"abcdef") is StatusCodeResult{StatusCode:403},"Sekreter eski personel yetki ekranından hesap açamaz");
Check(await controller.SaveStaff("unauthorized@example.invalid","Yetkisiz","DEAN",facultyName,null,"abcdef") is StatusCodeResult{StatusCode:403},"Öğrenci personel hesabı oluşturamaz");
Check(await accounts.Staff.CountAsync()==staffCount,"Eski personel yolu hesap veya rol değiştirmez");
async Task<ProgramDashboard> Dashboard(ProgramController api,string? department=null,Guid? advisorFilter=null,Guid? studentFilter=null) => (ProgramDashboard)((ViewResult)await api.Index(2026,10,studentFilter,department,advisorFilter,null,null,null,null,null,null)).Model!;
var allDashboard=await Dashboard(managerApi);
Check(allDashboard.Students.Any(s=>s.Id==p.Id)&&!allDashboard.Students.Any(s=>s.Id==other.Id),"Sekreter yalnız Teknoloji Fakültesi öğrencilerini listeler");
var blankDepartmentDashboard=await Dashboard(managerApi,"   ");
Check(blankDepartmentDashboard.Students.Count==allDashboard.Students.Count,"Boş bölüm filtresi listeyi boşaltmaz");
var departmentDashboard=await Dashboard(managerApi,person.Department);
Check(departmentDashboard.Students.Any(s=>s.Id==p.Id)&&departmentDashboard.Students.All(s=>s.Student.Department==person.Department),"Bölüm filtresi yalnız eşleşen öğrencileri gösterir");
var filterPeriod=await db.Participations.SingleAsync(x=>x.Id==p.Id);filterPeriod.AdvisorId=advisor;await db.SaveChangesAsync();
var advisorDashboard=await Dashboard(managerApi,null,advisor);
Check(advisorDashboard.Students.Any(s=>s.Id==p.Id)&&advisorDashboard.Students.All(s=>s.AdvisorId==advisor),"Danışman filtresi yalnız atanmış öğrencileri gösterir");
Check(!(await Dashboard(controller,null,null,otherPerson.Id)).Students.Any(),"Öğrenci liste filtresiyle başkasına erişemez");
Check(((List<StudentFilterOption>)controller.ViewBag.FilterStudents).All(s=>s.Id==person.Id),"Filtre seçenekleri de öğrencinin yetki kapsamıyla sınırlıdır");
Check((await Dashboard(controller)).AccountProfile?.Id==person.Id,"Öğrenci profil ekranı kendi veritabanı kaydını yükler");
Check(await controller.Profile(p.Id,"updated@example.invalid","05000000009") is RedirectToActionResult&&await db.Students.AsNoTracking().AnyAsync(s=>s.Id==person.Id&&s.Email=="updated@example.invalid"&&s.Phone=="05000000009"),"İletişim güncellemesi veritabanında kalıcıdır");
Check(await controller.Profile(p.Id,"gecersiz","05000000009") is BadRequestResult,"Geçersiz profil güncellemesi reddedilir");
Check((await Dashboard(controller)).Plans.Any(x=>x.Id==plan.Id&&x.Days.Count>0),"Kaydedilmiş aylık plan tekrar açılınca yüklenir");
Check(managerApi.Register("10000000999","233301099","Yeni Sentetik Öğrenci",facultyName,"Test Bölümü","new-case@example.invalid","05000000099","TR900000000000000000000099",new(2026,10,1)) is ObjectResult{StatusCode:410}&&!await db.Participations.AnyAsync(x=>x.Student.StudentNo=="233301099"),"Tekil öğrenci kaydı katılım oluşturmaz");
var basicStudentCount=await db.Students.CountAsync();
Check(scopedLocationApi.Register("10000000888","233301088","Yetkisiz Fakülte", "Başka fakülte","Test","foreign@example.invalid","05000000088","TR000000000000000000000088",new(2026,10,1)) is StatusCodeResult{StatusCode:403}
    && await db.Students.CountAsync()==basicStudentCount,"BASIC TC-013: Başka fakülte kaydı reddedilir ve öğrenci sayısı değişmez");
Check(controller.Register("10000000887","233301087","Yetkisiz Öğrenci",facultyName,"Test","student-create@example.invalid","05000000087","TR000000000000000000000087",new(2026,10,1)) is StatusCodeResult{StatusCode:403}
    && await db.Students.CountAsync()==basicStudentCount,"BASIC TC-029: Öğrenci kayıt ekleyemez ve veritabanı değişmez");
var combinedDashboard=await Dashboard(managerApi,person.Department,advisor,person.Id);
Check(combinedDashboard.Students.Any(x=>x.Id==p.Id)&&combinedDashboard.Students.All(x=>x.Student.Department==person.Department&&x.AdvisorId==advisor&&x.StudentId==person.Id),"BASIC TC-026: Birleşik bölüm danışman öğrenci filtreleri birlikte uygulanır");
Check(((List<StudentFilterOption>)managerApi.ViewBag.FilterStudents).Any(x=>x.Id==person.Id)&&!((List<StudentFilterOption>)managerApi.ViewBag.FilterStudents).Any(x=>x.Id==otherPerson.Id),"BASIC TC-027: Filtre seçenekleri yetkili fakülteyle sınırlıdır");
var revisedDates=new[]{3,10,17,24,30}.Select(d=>new DateOnly(2026,11,d)).ToArray();
var revisionResult=await controller.Plan(p.Id,2026,11,revisedDates,revisedDates.Select(_=>"Öğleden önce").ToArray(),revisedDates.Select(_=>false).ToArray(),true,null,startTimes:revisedDates.Select(_=>"08:15").ToArray(),endTimes:revisedDates.Select(_=>"12:00").ToArray());
var revisedPlan=await db.Plans.AsNoTracking().Include(x=>x.Days).SingleAsync(x=>x.ParticipationId==p.Id&&x.Year==2026&&x.Month==11);
var pendingChange=await db.PlanChangeRequests.AsNoTracking().SingleAsync(r=>r.PlanId==nextPlan.Id&&r.State=="Bekliyor");
var proposed=System.Text.Json.JsonSerializer.Deserialize<ProgramPlanChangeSnapshot>(pendingChange.SnapshotJson)!;
Check(revisionResult is RedirectToActionResult&&revisedPlan.Id==nextPlan.Id&&revisedPlan.State=="Onaylandı"&&revisedPlan.Days.Select(x=>x.Date).Order().SequenceEqual(nextDates.Order())&&proposed.Days.Select(x=>x.Date).Order().SequenceEqual(revisedDates.Order()),"BASIC TC-020: Onaylı plan değişiklik talebi olur, mevcut günler karar verilene kadar korunur");
Check(await controller.Plan(p.Id,2026,11,revisedDates,revisedDates.Select(_=>"Öğleden önce").ToArray(),revisedDates.Select(_=>false).ToArray(),true,null,startTimes:revisedDates.Select(_=>"08:15").ToArray(),endTimes:revisedDates.Select(_=>"12:00").ToArray()) is ConflictObjectResult,"Bekleyen plan değişiklik talebi tekrar gönderilemez");
Check(ProgramWorkspace.Allows(ProgramRoles.UnitResponsible,"leave") && ProgramWorkspace.Allows(ProgramRoles.ResponsibleStaff,"leave") && !ProgramWorkspace.Allows("HEAD","leave") && !ProgramWorkspace.Allows("ADVISOR","leave"),"Yeni sorumlu roller izin görünümüne erişir, kaldırılan roller erişemez");
async Task<bool> ReachesAction(string action)
{
    var descriptor=new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor();
    descriptor.RouteValues["action"]=action;
    var context=new Microsoft.AspNetCore.Mvc.Filters.ActionExecutingContext(new ActionContext(controller.HttpContext,new Microsoft.AspNetCore.Routing.RouteData(),descriptor),[],new Dictionary<string,object?>(),controller);
    var reached=false;
    await controller.OnActionExecutionAsync(context,()=>{reached=true;return Task.FromResult(new Microsoft.AspNetCore.Mvc.Filters.ActionExecutedContext(context,[],controller));});
    return reached;
}
Check(await ReachesAction("Scan"),"Dinamik QR tarama yolu giriş yapan öğrenciye açıktır");
Check(!await ReachesAction("StaticScan"),"Sabit afiş QR yolu dinamik doğrulamayı atlayamaz");
Check(await managerApi.Settings(10,7.5m,2m,3,1,25,1) is RedirectToActionResult,"Fakülte sekreteri program parametrelerini düzenler");
var secretaryHoliday=new DateOnly(2026,12,25);
Check(await managerApi.Holiday(secretaryHoliday,"Sentetik kurum tatili") is RedirectToActionResult&&
      await db.Holidays.AnyAsync(h=>h.Date==secretaryHoliday&&h.Name=="Sentetik kurum tatili"),"Fakülte sekreteri tatil kaydı ekler");
Console.WriteLine($"RESULT: {passed} kontrol başarılı.");

sealed class FrozenClock(DateTimeOffset now):TimeProvider {public override DateTimeOffset GetUtcNow()=>now;}
sealed class MemorySession:ISession
{
    private readonly Dictionary<string,byte[]> data=[];public bool IsAvailable=>true;public string Id=>"test";public IEnumerable<string> Keys=>data.Keys;
    public void Clear()=>data.Clear();public Task CommitAsync(CancellationToken cancellationToken=default)=>Task.CompletedTask;public Task LoadAsync(CancellationToken cancellationToken=default)=>Task.CompletedTask;public void Remove(string key)=>data.Remove(key);public void Set(string key,byte[] value)=>data[key]=value;public bool TryGetValue(string key,[System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out byte[]? value)=>data.TryGetValue(key,out value);
}
sealed class MemoryTempData:ITempDataProvider
{public IDictionary<string,object> LoadTempData(HttpContext context)=>new Dictionary<string,object>();public void SaveTempData(HttpContext context,IDictionary<string,object> values){} }

