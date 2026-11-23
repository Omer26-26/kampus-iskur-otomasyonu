param(
    [string]$Server='localhost',
    [string]$Database='IskurOtomasyonuDb',
    [Parameter(Mandatory)][string]$Username,
    [Parameter(Mandatory)][string]$FullName,
    [string]$Faculty='Teknoloji Fakültesi',
    [ValidateSet('SUPER','SECRETARY','UNIT_RESPONSIBLE','RESPONSIBLE_STAFF')][string]$Role='SECRETARY',
    [string]$Department='',
    [string]$PersonnelNumber='',
    [string]$Title=''
)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
if($Role -ne 'SUPER' -and $Faculty -ne 'Teknoloji Fakültesi'){throw 'Program personeli yalnız Teknoloji Fakültesine bağlı olabilir.'}
if(!$Title){$Title=switch($Role){'SECRETARY' {'Fakülte sekreteri'} 'UNIT_RESPONSIBLE' {'Birim sorumlusu'} 'RESPONSIBLE_STAFF' {'Sorumlu personel'} default {'Teknik yönetici'}}}
if($Username.Length -gt 150 -or $FullName.Length -gt 200 -or $Faculty.Length -gt 200 -or $Department.Length -gt 150 -or $Title.Length -gt 40 -or $PersonnelNumber.Length -gt 30){throw 'Alan uzunluğu geçersiz.'}
$Username=$Username.Trim().ToLowerInvariant();if(!$Username.Contains('@')){$Username+='@selcuk.edu.tr'}
if($Username -notmatch '^[a-z]+(?:_[a-z]+)+@selcuk\.edu\.tr$'){throw 'Kullanıcı adı isim_soyisim@selcuk.edu.tr biçiminde olmalıdır.'}
$secure=Read-Host 'Yeni hesap parolası (6 küçük harf)' -AsSecureString
$plain=[Net.NetworkCredential]::new('',$secure).Password
if($plain -cnotmatch '^[a-z]{6}$'){throw 'Parola tam 6 küçük harften oluşmalıdır.'}
$salt=[Security.Cryptography.RandomNumberGenerator]::GetBytes(16)
$digest=[Security.Cryptography.Rfc2898DeriveBytes]::Pbkdf2($plain,$salt,100000,[Security.Cryptography.HashAlgorithmName]::SHA256,32)
$plain=$null
function SqlText([string]$Value){'CONVERT(nvarchar(max),0x'+[Convert]::ToHexString([Text.Encoding]::Unicode.GetBytes($Value))+')'}
$u=SqlText $Username;$n=SqlText $FullName;$f=SqlText $Faculty;$d=SqlText $Department;$r=SqlText $Role;$h=SqlText ([Convert]::ToBase64String($digest));$s=SqlText ([Convert]::ToBase64String($salt))
$t=SqlText $Title
$pn=if([string]::IsNullOrWhiteSpace($PersonnelNumber)){'NULL'}else{SqlText $PersonnelNumber.Trim()}
$query="SET XACT_ABORT ON; BEGIN TRANSACTION; IF EXISTS(SELECT 1 FROM dbo.Staff WITH(UPDLOCK,HOLDLOCK) WHERE Username=$u OR ($pn IS NOT NULL AND PersonnelNumber=$pn)) THROW 50000,'Account exists; no role or password changed.',1; INSERT INTO dbo.Staff(Id,Username,FullName,PasswordHash,PasswordSalt,Role,Faculty,Department,Title,PersonnelNumber,IsActive) VALUES(NEWID(),$u,$n,$h,$s,$r,$f,$d,$t,$pn,1); COMMIT;"
$temporary=Join-Path ([IO.Path]::GetTempPath()) ('iskur-bootstrap-'+[Guid]::NewGuid().ToString('N')+'.sql')
try{[IO.File]::WriteAllText($temporary,$query,[Text.UTF8Encoding]::new($false));& sqlcmd -S $Server -d $Database -E -C -b -i $temporary;if($LASTEXITCODE -ne 0){throw 'Hesap oluşturulamadı.'};Write-Output 'Yeni personel hesabı oluşturuldu; mevcut hesaplar değiştirilmedi.'}
finally{if([IO.File]::Exists($temporary)){[IO.File]::Delete($temporary)}}
