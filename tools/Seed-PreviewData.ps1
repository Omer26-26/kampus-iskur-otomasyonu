param(
    [string]$Server = '.\SQLEXPRESS',
    [string]$Database = 'KampusIskurAtaPreview20261024'
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
if ($Database -notmatch '^KampusIskurAtaPreview[A-Za-z0-9_]*$') {
    throw 'Bu araç yalnız KampusIskurAtaPreview önekli ayrı önizleme veritabanında çalışır.'
}
& sqlcmd -S $Server -d $Database -E -C -b -Q "IF OBJECT_ID(N'dbo.ProgramIslemKayitlari',N'U') IS NOT NULL THROW 51000, 'Bu eski önizleme betiği Türkçe fiziksel şemada çalıştırılamaz.', 1;"
if ($LASTEXITCODE -ne 0) { throw 'Eski önizleme betiği yalnız migration öncesi şemada çalışır.' }

# Diğer öğrenciler listelerde görünür fakat parola ile giriş yapamaz. Yüksek
# entropili bilinmeyen parola, uygulamanın PBKDF2 biçiminde saklanır.
$secret = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
$salt = [Security.Cryptography.RandomNumberGenerator]::GetBytes(16)
$digest = [Security.Cryptography.Rfc2898DeriveBytes]::Pbkdf2(
    $secret, $salt, 210000, [Security.Cryptography.HashAlgorithmName]::SHA256, 32)
$saltText = [Convert]::ToBase64String($salt)
$digestText = [Convert]::ToBase64String($digest)

& sqlcmd -S $Server -d $Database -E -C -b -f 65001 -i (Join-Path $PSScriptRoot '../Data/preview-demo-seed.sql') -v ('PreviewStudentSalt="' + $saltText + '"') ('PreviewStudentDigest="' + $digestText + '"')
if ($LASTEXITCODE -ne 0) { throw 'Önizleme veri kurulumu başarısız oldu; SQL işlemi geri alındı.' }
& sqlcmd -S $Server -d $Database -E -C -b -f 65001 -i (Join-Path $PSScriptRoot '../Data/preview-calendar-supplement.sql')
if ($LASTEXITCODE -ne 0) { throw 'Takvim önizleme verisi eklenemedi.' }
& sqlcmd -S $Server -d $Database -E -C -b -f 65001 -i (Join-Path $PSScriptRoot '../Data/preview-hourly-supplement.sql')
if ($LASTEXITCODE -ne 0) { throw 'Saatli takvim önizleme verisi eklenemedi.' }
Write-Output 'Kurgusal önizleme verileri hazır. Gerçek hesap veya belge eklenmedi.'
