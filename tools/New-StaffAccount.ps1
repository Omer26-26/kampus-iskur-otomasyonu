param(
    [string]$Server='localhost',
    [string]$Database='IskurOtomasyonuDb',
    [Parameter(Mandatory)][string]$Username,
    [Parameter(Mandatory)][string]$FullName,
    [string]$Faculty='Teknoloji Fakültesi',
    [ValidateSet('SUPER','FACULTY','HEAD','ADVISOR')][string]$Role='SUPER',
    [string]$Department=''
)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
if($Role -in @('HEAD','ADVISOR') -and [string]::IsNullOrWhiteSpace($Department)){throw 'Bölüm zorunludur.'}
if($Username.Length -gt 150 -or $FullName.Length -gt 200 -or $Faculty.Length -gt 200 -or $Department.Length -gt 150){throw 'Alan uzunluğu geçersiz.'}
$Username=$Username.Trim().ToLowerInvariant();if(!$Username.Contains('@')){$Username+='@selcuk.edu.tr'}
$secure=Read-Host 'Yeni hesap parolası (en az 12 karakter)' -AsSecureString
$plain=[Net.NetworkCredential]::new('',$secure).Password
if($plain.Length -lt 12 -or $plain.Length -gt 200){throw 'Parola 12–200 karakter olmalıdır.'}
$salt=[Security.Cryptography.RandomNumberGenerator]::GetBytes(16)
$digest=[Security.Cryptography.Rfc2898DeriveBytes]::Pbkdf2($plain,$salt,100000,[Security.Cryptography.HashAlgorithmName]::SHA256,32)
$plain=$null
function SqlText([string]$Value){'CONVERT(nvarchar(max),0x'+[Convert]::ToHexString([Text.Encoding]::Unicode.GetBytes($Value))+')'}
$u=SqlText $Username;$n=SqlText $FullName;$f=SqlText $Faculty;$d=SqlText $Department;$r=SqlText $Role;$h=SqlText ([Convert]::ToBase64String($digest));$s=SqlText ([Convert]::ToBase64String($salt))
$query="SET XACT_ABORT ON; BEGIN TRANSACTION; IF EXISTS(SELECT 1 FROM dbo.Staff WITH(UPDLOCK,HOLDLOCK) WHERE Username=$u) THROW 50000,'Account exists; no role or password changed.',1; INSERT INTO dbo.Staff(Id,Username,FullName,PasswordHash,PasswordSalt,Role,Faculty,Department,IsActive) VALUES(NEWID(),$u,$n,$h,$s,$r,$f,$d,1); COMMIT;"
$temporary=Join-Path ([IO.Path]::GetTempPath()) ('iskur-bootstrap-'+[Guid]::NewGuid().ToString('N')+'.sql')
try{[IO.File]::WriteAllText($temporary,$query,[Text.UTF8Encoding]::new($false));& sqlcmd -S $Server -d $Database -E -C -b -i $temporary;if($LASTEXITCODE -ne 0){throw 'Hesap oluşturulamadı.'};Write-Output 'Yeni personel hesabı oluşturuldu; mevcut hesaplar değiştirilmedi.'}
finally{if([IO.File]::Exists($temporary)){[IO.File]::Delete($temporary)}}
