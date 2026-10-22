param([string]$Server='localhost',[string]$Database='IskurVerification_DatabaseDesign_20261021')
$ErrorActionPreference='Stop'
if($Database -notmatch '^IskurVerification_[A-Za-z0-9_]{1,75}$'){throw 'Bu araç yalnız IskurVerification_ önekli sentetik veritabanında çalışır.'}
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
& (Join-Path $PSScriptRoot 'Initialize-LocalDatabase.ps1') -Server $Server -Database $Database
if($LASTEXITCODE -ne 0){throw 'Şema kurulamadı.'}
$password='DatabaseDesign-Only-2026!'
$staffSalt=[Security.Cryptography.RandomNumberGenerator]::GetBytes(16)
$studentSalt=[Security.Cryptography.RandomNumberGenerator]::GetBytes(16)
$hash=[Convert]::ToBase64String([Security.Cryptography.Rfc2898DeriveBytes]::Pbkdf2($password,$staffSalt,100000,[Security.Cryptography.HashAlgorithmName]::SHA256,32))
$studentHash='PBKDF2$'+[Convert]::ToBase64String($studentSalt)+'$'+[Convert]::ToBase64String([Security.Cryptography.Rfc2898DeriveBytes]::Pbkdf2($password,$studentSalt,210000,[Security.Cryptography.HashAlgorithmName]::SHA256,32))
$seed=Join-Path $root 'Data/database-design-test-seed.sql'
$env:ISKUR_DESIGN_STAFF_HASH=$hash
$env:ISKUR_DESIGN_STAFF_SALT=[Convert]::ToBase64String($staffSalt)
$env:ISKUR_DESIGN_STUDENT_HASH=$studentHash
& sqlcmd -S $Server -d $Database -E -C -b -f 65001 -i $seed
if($LASTEXITCODE -ne 0){throw 'Sentetik veri eklenemedi.'}
$connection=[Data.SqlClient.SqlConnection]::new("Server=$Server;Database=$Database;Integrated Security=True;TrustServerCertificate=True")
$connection.Open()
$script:passed=0
function Scalar([string]$sql){$command=$connection.CreateCommand();$command.CommandText=$sql;try{return $command.ExecuteScalar()}finally{$command.Dispose()}}
function Check([bool]$ok,[string]$name){if(!$ok){throw "FAIL: $name"};$script:passed++;Write-Output "PASS: $name"}
function Reject([string]$sql,[int[]]$expected,[string]$name){
    $transaction=$connection.BeginTransaction();$command=$connection.CreateCommand();$command.Transaction=$transaction;$command.CommandText=$sql;$rejected=$false
    try{[void]$command.ExecuteNonQuery()}
    catch{if($_.Exception.GetBaseException().Number -in $expected){$rejected=$true}else{throw}}
    finally{$transaction.Rollback();$command.Dispose()}
    Check $rejected $name
}
try{
    Check ((Scalar "SELECT COUNT(*) FROM ProgramProgramDepartment") -ge 2) 'Bölümler ayrı ilişkisel kayıtlar'
    Check ((Scalar "SELECT max_length FROM sys.columns WHERE object_id=OBJECT_ID('LegacyCompletion') AND name='Faculty'") -eq 400) 'Arşiv fakülte anahtarı 200 karakter ile SQL sınırına uygun'
    Check ((Scalar "SELECT max_length FROM sys.columns WHERE object_id=OBJECT_ID('LegacyMonth') AND name='Month'") -eq 14) 'Arşiv ay anahtarı yyyy-MM için 7 karakter'
    Check ((Scalar "SELECT COUNT(*) FROM (SELECT i.object_id,i.index_id FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id WHERE i.object_id IN(OBJECT_ID('LegacyCompletion'),OBJECT_ID('LegacyMonth')) AND ic.key_ordinal>0 GROUP BY i.object_id,i.index_id,i.type HAVING SUM(c.max_length)>CASE WHEN i.type=1 THEN 900 ELSE 1700 END) x") -eq 0) 'Arşiv anahtarları 900/1700 bayt indeks sınırını aşmaz'
    Check ((Scalar "SELECT COUNT(*) FROM Staff WHERE Username LIKE 'design-%@example.invalid'") -eq 6) 'Beş kurumsal rolün personel hesapları ve teknik yönetici örnekleri'
    Check ((Scalar "SELECT COUNT(*) FROM StudentAccountLink l JOIN Students a ON a.Id=l.AccountId JOIN ProgramProgramStudent s ON s.Id=l.ProgramStudentId JOIN ProgramProgramDepartment d ON d.Id=s.DepartmentId JOIN LegacyMember m ON m.Id=l.MemberId WHERE s.StudentNo='990000101'") -eq 1) 'Hesap, öğrenci, bölüm ve arşiv üyesi FK zinciri'
    Check ((Scalar "SELECT COUNT(*) FROM ProgramParticipation WHERE StudentId='21000000-0000-0000-0000-000000000001'") -eq 2) 'Aynı öğrenciye iki katılım dönemi'
    Check ((Scalar "SELECT COUNT(*) FROM ProgramMonthlyPlan p JOIN ProgramParticipation t ON t.Id=p.ParticipationId WHERE t.StudentId='21000000-0000-0000-0000-000000000001'") -eq 4) 'Aynı öğrenciye dört ayrı aylık plan'
    Check ((Scalar "SELECT COUNT(DISTINCT p.Year) FROM ProgramMonthlyPlan p JOIN ProgramParticipation t ON t.Id=p.ParticipationId WHERE t.StudentId='21000000-0000-0000-0000-000000000001'") -eq 3) '2025, 2026 ve 2027 birbirinden ayrılır'
    Check ((Scalar "SELECT COUNT(*) FROM ProgramMonthlyPlan WHERE Month=10 AND Year IN(2025,2026)") -eq 2) 'Aynı ay numarası farklı yıllarda çakışmaz'
    Check ((Scalar "SELECT SUM(d.Hours) FROM ProgramMonthlyPlan p JOIN ProgramPlannedDay d ON d.PlanId=p.Id WHERE p.Year=2025") -eq 22.5) '2025 saat toplamı yalnız kendi iki ayından gelir'
    Check ((Scalar "SELECT SUM(d.Hours) FROM ProgramMonthlyPlan p JOIN ProgramPlannedDay d ON d.PlanId=p.Id WHERE p.Year=2026 AND p.Month=10") -eq 11.25) '2026 Ekim tam ve yarım gün toplamı'
    Check ((Scalar "SELECT SUM(d.Hours) FROM ProgramMonthlyPlan p JOIN ProgramPlannedDay d ON d.PlanId=p.Id WHERE p.Year=2027") -eq 11.25) '2027 ayrı sorgulanır; önceki yıllar karışmaz'
    Check ((Scalar "SELECT COUNT(*) FROM sys.foreign_keys WHERE referenced_object_id=OBJECT_ID('Staff') AND is_disabled=0 AND is_not_trusted=0") -eq 9) 'Dokuz personel FK etkin ve doğrulanmış'
    Reject "UPDATE ProgramParticipation SET AdvisorId=NEWID() WHERE Id='51000000-0000-0000-0000-000000000002'" @(547) 'Olmayan danışmana atama DB tarafından reddedilir'
    Reject "UPDATE ProgramMonthlyPlan SET ApprovedBy=NEWID() WHERE Id='61000000-0000-0000-0000-000000000003'" @(547) 'Olmayan onaylayan kullanıcı reddedilir'
    Reject "UPDATE ProgramProgramTask SET AssignedBy=NEWID() WHERE Id='84000000-0000-0000-0000-000000000001'" @(547) 'Olmayan görev atayan kullanıcı reddedilir'
    Reject "UPDATE ProgramProgramStudent SET DepartmentId=NEWID() WHERE StudentNo='990000101'" @(547) 'Olmayan bölüm ilişkisi reddedilir'
    Reject "UPDATE ProgramMonthlyPlan SET ParticipationId=NEWID() WHERE Id='61000000-0000-0000-0000-000000000003'" @(547) 'Yetim aylık plan reddedilir'
    Reject "UPDATE ProgramMonthlyPlan SET Month=13 WHERE Id='61000000-0000-0000-0000-000000000003'" @(547) 'Geçersiz ay CHECK ile reddedilir'
    Reject "INSERT ProgramMonthlyPlan(Id,ParticipationId,Year,Month,State,ChangedAt,ApprovedBy,Explanation,ProfileSnapshot) SELECT NEWID(),ParticipationId,Year,Month,State,ChangedAt,ApprovedBy,Explanation,ProfileSnapshot FROM ProgramMonthlyPlan WHERE Id='61000000-0000-0000-0000-000000000003'" @(2601,2627) 'Aynı katılım, yıl ve ay için mükerrer plan reddedilir'
    Reject "INSERT ProgramPlannedDay(Id,PlanId,Date,Slot,Hours,HasClass) SELECT NEWID(),PlanId,Date,Slot,Hours,HasClass FROM ProgramPlannedDay WHERE Id='71000000-0000-0000-0000-000000000005'" @(2601,2627) 'Aynı planın aynı günü tekrar eklenemez'
    Reject "DELETE Staff WHERE Id='91000000-0000-0000-0000-000000000006'" @(547) 'Pasif danışmanı fiziksel silmek geçmiş FK nedeniyle reddedilir'
    Reject "DELETE ProgramParticipation WHERE Id='51000000-0000-0000-0000-000000000001'" @(547) 'Geçmiş planı bulunan katılım silinemez'
    Reject "UPDATE ProgramAdvisorAssignment SET Until=DATEADD(day,-1,[From]) WHERE Id='52000000-0000-0000-0000-000000000001'" @(547) 'Atama bitişi başlangıçtan önce olamaz'
    Check ((Scalar "SELECT COUNT(*) FROM ProgramAdvisorAssignment a JOIN Staff s ON s.Id=a.AdvisorId WHERE a.Until IS NOT NULL AND s.IsActive=0") -eq 2) 'Pasif kullanıcıya ait eski danışman atamaları sorgulanabilir'
    Check ((Scalar "SELECT COUNT(*) FROM ProgramProgramLeave l JOIN Staff s ON s.Id=l.ReviewedBy WHERE l.State=N'Onaylandı'") -eq 1) 'İzin ve değerlendiren kullanıcı ilişkisi hazır'
    Check ((Scalar "SELECT COUNT(*) FROM ProgramProgramAttendance a JOIN ProgramPlannedDay d ON d.Id=a.PlannedDayId JOIN ProgramMonthlyPlan p ON p.Id=d.PlanId JOIN ProgramQrWindow w ON w.Id=a.WindowId") -eq 1) 'Devam, gün, aylık plan ve QR ilişkisi hazır'
    Check ((Scalar "SELECT COUNT(*) FROM ProgramTaskEvaluation e JOIN ProgramProgramTask t ON t.Id=e.TaskId JOIN Staff s ON s.Id=e.[By]") -eq 2) 'Görev değerlendirme geçmişi iki ayrı satır'
    Check ((Scalar "SELECT COUNT(*) FROM ProgramMonthlyPlan WHERE JSON_VALUE(ProfileSnapshot,'$.Name')=N'Örnek Öğrenci - Tarihi Profil'") -eq 4) 'Tarihi profil anlık görüntüleri güncel isimden ayrı korunur'
    $before=Scalar 'SELECT COUNT(*) FROM ProgramMonthlyPlan'
    & sqlcmd -S $Server -d $Database -E -C -b -f 65001 -i $seed
    if($LASTEXITCODE -ne 0){throw 'Seed tekrar kontrolü başarısız.'}
    Check ((Scalar 'SELECT COUNT(*) FROM ProgramMonthlyPlan') -eq $before) 'Seed tekrar çalıştırılınca veri çoğalmaz'
    & sqlcmd -S $Server -d $Database -E -C -b -i (Join-Path $root 'Data/program-relational-integrity.sql')
    if($LASTEXITCODE -ne 0){throw 'Şema tekrar kontrolü başarısız.'}
    Check ((Scalar "SELECT COUNT(*) FROM ProgramIntegrityHistory WHERE VersionId=N'20261021_StaffReferencesAndHistoryIndexes'") -eq 1) 'İlişkisel güçlendirme tekrar uygulanabilir'
    Write-Output "RESULT: $script:passed SQL Server veritabanı tasarım kontrolü başarılı. Database=$Database"
}finally{$connection.Dispose();Remove-Item Env:ISKUR_DESIGN_STAFF_HASH,Env:ISKUR_DESIGN_STAFF_SALT,Env:ISKUR_DESIGN_STUDENT_HASH -ErrorAction SilentlyContinue}


