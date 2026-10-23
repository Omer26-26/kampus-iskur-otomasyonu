param([string]$Server='localhost',[string]$Database='IskurOtomasyonuDb')
$ErrorActionPreference='Stop';$PSNativeCommandUseErrorActionPreference=$true
if($Database -notmatch '^[A-Za-z][A-Za-z0-9_]{0,100}$'){throw 'Veritabanı adı yalnız harf, rakam ve alt çizgi içermelidir.'}
# Yalnız eksik yapıları oluşturur. Reset, drop veya örnek kişi eklemesi yoktur.
& sqlcmd -S $Server -E -C -b -Q "IF DB_ID(N'$Database') IS NULL CREATE DATABASE [$Database];"
if($LASTEXITCODE-ne0){throw 'Veritabanı erişimi başarısız.'}
foreach($relative in @('../Data/local-application-schema.sql','../Data/local-staff-schema.sql','../docs/program-bootstrap.sql','../docs/legacy-relational-migration.sql','../docs/program-migration.sql','../Data/legacy-key-widths.sql','../Data/program-relational-integrity.sql')){
    & sqlcmd -S $Server -d $Database -E -C -b -i (Join-Path $PSScriptRoot $relative)
    if($LASTEXITCODE-ne0){throw 'Şema kurulumu başarısız; mevcut veriler resetlenmedi.'}
}
Write-Output 'Yerel şema hazır. Hesap ve veri aktarımı ayrı adımlardır.'
