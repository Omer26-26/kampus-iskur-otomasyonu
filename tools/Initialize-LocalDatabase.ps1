param([string]$Server='localhost',[string]$Database='IskurOtomasyonuDb')
$ErrorActionPreference='Stop';$PSNativeCommandUseErrorActionPreference=$true
if($Database -notmatch '^[A-Za-z][A-Za-z0-9_]{0,100}$'){throw 'Veritabanı adı yalnız harf, rakam ve alt çizgi içermelidir.'}
if($Server -notmatch '^[A-Za-z0-9._\\-]+$'){throw 'SQL Server adı geçersiz karakter içeriyor.'}
# Yalnız eksik yapıları oluşturur. Reset, drop veya örnek kişi eklemesi yoktur.
& sqlcmd -S $Server -E -C -I -b -Q "IF DB_ID(N'$Database') IS NULL CREATE DATABASE [$Database];"
if($LASTEXITCODE-ne0){throw 'Veritabanı erişimi başarısız.'}
$migrationId='20261130164924_TurkishPhysicalDatabaseNames'
$appliedQuery="SET NOCOUNT ON; IF OBJECT_ID(N'dbo.ProgramMigrationHistory',N'U') IS NULL SELECT 0; ELSE SELECT CASE WHEN EXISTS(SELECT 1 FROM dbo.ProgramMigrationHistory WHERE MigrationId=N'$migrationId') THEN 1 ELSE 0 END;"
$legacyMigrationId='20261130165102_TurkishLegacySnapshot'
$legacyAppliedQuery="SET NOCOUNT ON; IF OBJECT_ID(N'dbo.LegacyMigrationHistory',N'U') IS NULL SELECT 0; ELSE SELECT CASE WHEN EXISTS(SELECT 1 FROM dbo.LegacyMigrationHistory WHERE MigrationId=N'$legacyMigrationId') THEN 1 ELSE 0 END;"
$projectPath=(Resolve-Path (Join-Path $PSScriptRoot '../IskurOtomasyonu.csproj')).Path
$localConnection="Server=$Server;Database=$Database;Trusted_Connection=True;TrustServerCertificate=True"
$alreadyApplied=(& sqlcmd -S $Server -d $Database -E -C -I -b -h -1 -W -Q $appliedQuery | Out-String).Trim()
if($LASTEXITCODE-ne0){throw 'Migration geçmişi okunamadı.'}
if($alreadyApplied -eq '1'){
    $ready=(& sqlcmd -S $Server -d $Database -E -C -I -b -h -1 -W -Q "SET NOCOUNT ON; SELECT CASE WHEN OBJECT_ID(N'dbo.ProgramOgrenciler',N'U') IS NOT NULL AND OBJECT_ID(N'dbo.OgrenciHesaplari',N'U') IS NOT NULL THEN 1 ELSE 0 END;" | Out-String).Trim()
    if($LASTEXITCODE-ne0 -or $ready -ne '1'){throw 'Migration geçmişi var, ancak Türkçe fiziksel şema eksik.'}
    $legacyApplied=(& sqlcmd -S $Server -d $Database -E -C -I -b -h -1 -W -Q $legacyAppliedQuery | Out-String).Trim()
    if($LASTEXITCODE-ne0){throw 'Arşiv migration geçmişi okunamadı.'}
    if($legacyApplied -ne '1'){
        & dotnet ef database update --project $projectPath --startup-project $projectPath --context LegacyDbContext --connection $localConnection
        if($LASTEXITCODE-ne0){throw 'Arşiv EF migration geçmişi tamamlanamadı.'}
        $legacyApplied=(& sqlcmd -S $Server -d $Database -E -C -b -h -1 -W -Q $legacyAppliedQuery | Out-String).Trim()
        if($LASTEXITCODE-ne0 -or $legacyApplied -ne '1'){throw 'Arşiv migration kaydı doğrulanamadı.'}
    }
    Write-Output 'Yerel Türkçe şema zaten hazır. Mevcut veriler değiştirilmedi.'
    return
}
foreach($relative in @('../Data/local-application-schema.sql','../Data/local-staff-schema.sql','../docs/program-bootstrap.sql','../docs/legacy-relational-migration.sql','../docs/program-migration.sql','../Data/legacy-key-widths.sql','../Data/program-relational-integrity.sql')){
    & sqlcmd -S $Server -d $Database -E -C -I -b -i (Join-Path $PSScriptRoot $relative)
    if($LASTEXITCODE-ne0){throw 'Şema kurulumu başarısız; mevcut veriler resetlenmedi.'}
}

# The historical SQL scripts stop before the latest EF migrations. Apply those
# migrations in their original order; the physical name migration runs last.
& dotnet ef database update --project $projectPath --startup-project $projectPath --context LegacyDbContext --connection $localConnection
if($LASTEXITCODE-ne0){throw 'Arşiv EF migration geçmişi adımı başarısız.'}
& dotnet ef database update --project $projectPath --startup-project $projectPath --context ProgramDbContext --connection $localConnection
if($LASTEXITCODE-ne0){throw 'Program EF migration adımı başarısız.'}
$applied=(& sqlcmd -S $Server -d $Database -E -C -I -b -h -1 -W -Q $appliedQuery | Out-String).Trim()
if($LASTEXITCODE-ne0 -or $applied -ne '1'){throw 'Türkçe şema migration kaydı doğrulanamadı.'}
$legacyApplied=(& sqlcmd -S $Server -d $Database -E -C -I -b -h -1 -W -Q $legacyAppliedQuery | Out-String).Trim()
if($LASTEXITCODE-ne0 -or $legacyApplied -ne '1'){throw 'Arşiv migration kaydı doğrulanamadı.'}
Write-Output 'Yerel Türkçe şema hazır. Hesap ve veri aktarımı ayrı adımlardır.'
