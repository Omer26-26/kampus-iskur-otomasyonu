param([string]$Server='localhost',[string]$Database='')
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
if($Server -notmatch '^[A-Za-z0-9._\\-]+$'){throw 'SQL Server adı geçersiz karakter içeriyor.'}
if([string]::IsNullOrWhiteSpace($Database)){
    $Database='IskurVerification_TurkishSchema_'+[guid]::NewGuid().ToString('N').Substring(0,8)
}
if($Database -notmatch '^IskurVerification_[A-Za-z0-9_]{1,75}$'){
    throw 'Bu araç yalnız IskurVerification_ önekli sentetik veritabanında çalışır.'
}

# Eski database-design-test-seed.sql, Türkçe fiziksel ad geçişinden önceki
# şemaya aittir. Yeni test eski şemadan başlayıp Up/Down geçişini doğrular.
$exists=(& sqlcmd -S $Server -E -C -b -h -1 -W -Q "SET NOCOUNT ON; SELECT CASE WHEN DB_ID(N'$Database') IS NULL THEN 0 ELSE 1 END;" | Out-String).Trim()
if($LASTEXITCODE-ne0){throw 'SQL Server erişimi başarısız.'}
if($exists-ne'0'){throw "Geçiş testi boş ve ayrı bir veritabanı ister: $Database zaten mevcut."}
& sqlcmd -S $Server -E -C -b -Q "CREATE DATABASE [$Database];"
if($LASTEXITCODE-ne0){throw 'Sentetik test veritabanı oluşturulamadı.'}

$previous=[Environment]::GetEnvironmentVariable('ISKUR_TEST_SQL','Process')
try{
    [Environment]::SetEnvironmentVariable('ISKUR_TEST_SQL',"Server=$Server;Database=$Database;Integrated Security=True;TrustServerCertificate=True",'Process')
    $project=(Resolve-Path (Join-Path $PSScriptRoot '../Verification/Verification.csproj')).Path
    & dotnet run --project $project -- --turkish-schema-migration-tests
    if($LASTEXITCODE-ne0){throw "Türkçe şema geçiş testi başarısız. Sentetik veritabanı inceleme için bırakıldı: $Database"}
}
finally{
    [Environment]::SetEnvironmentVariable('ISKUR_TEST_SQL',$previous,'Process')
}
Write-Output "Türkçe şema geçiş testi başarılı. Sentetik veritabanı: $Database"
