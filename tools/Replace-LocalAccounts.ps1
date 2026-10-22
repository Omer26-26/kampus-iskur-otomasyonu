param(
    [Parameter(Mandatory)][string]$StudentNo,
    [Parameter(Mandatory)][string]$VerifiedBackupPath
)
$ErrorActionPreference='Stop'
if(!(Test-Path -LiteralPath $VerifiedBackupPath -PathType Leaf)){throw 'Doğrulanacak veritabanı yedeği gerekli.'}
if($StudentNo -notmatch '^\d{9}$'){throw 'Yeni öğrenci numarası dokuz haneli olmalıdır.'}
$projectRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$secretFile=Join-Path $projectRoot ('App_Data/account-credentials-'+[Guid]::NewGuid().ToString('N')+'.clixml')
$roles=@(
    @{Role='SUPER';Username='sistem.yoneticisi@selcuk.edu.tr';FullName='İŞKUR Sistem Yöneticisi'},
    @{Role='FACULTY';Username='dekanlik@selcuk.edu.tr';FullName='İŞKUR Fakülte Yetkilisi'},
    @{Role='HEAD';Username='bolum.baskani@selcuk.edu.tr';FullName='İŞKUR Bölüm Başkanı'},
    @{Role='ADVISOR';Username='danisman@selcuk.edu.tr';FullName='İŞKUR Danışmanı'}
)
foreach($account in $roles){
    $account.Id=[Guid]::NewGuid()
    $account.Password='I'+[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(18)).Replace('+','x').Replace('/','y')+'7!'
    $salt=[Security.Cryptography.RandomNumberGenerator]::GetBytes(16)
    $account.Salt=[Convert]::ToBase64String($salt)
    $account.Hash=[Convert]::ToBase64String([Security.Cryptography.Rfc2898DeriveBytes]::Pbkdf2($account.Password,$salt,100000,[Security.Cryptography.HashAlgorithmName]::SHA256,32))
}
$studentId=[Guid]::NewGuid()
$studentPassword='O'+[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(18)).Replace('+','x').Replace('/','y')+'7!'
$studentSalt=[Security.Cryptography.RandomNumberGenerator]::GetBytes(16)
$studentHash='PBKDF2$'+[Convert]::ToBase64String($studentSalt)+'$'+[Convert]::ToBase64String([Security.Cryptography.Rfc2898DeriveBytes]::Pbkdf2($studentPassword,$studentSalt,210000,[Security.Cryptography.HashAlgorithmName]::SHA256,32))
$secrets=@($roles | ForEach-Object{[PSCustomObject]@{Role=$_.Role;Credential=[PSCredential]::new($_.Username,(ConvertTo-SecureString $_.Password -AsPlainText -Force))}})
$secrets+=[PSCustomObject]@{Role='STUDENT';Credential=[PSCredential]::new($StudentNo,(ConvertTo-SecureString $studentPassword -AsPlainText -Force))}
# Windows DPAPI protects the passwords for the current Windows user before any account changes.
$secrets | Export-Clixml -LiteralPath $secretFile
$db=[System.Data.SqlClient.SqlConnection]::new('Server=localhost;Database=IskurOtomasyonuDb;Integrated Security=True;TrustServerCertificate=True')
try{
    $db.Open()
    $verify=$db.CreateCommand();$verify.CommandTimeout=120;$verify.CommandText='RESTORE VERIFYONLY FROM DISK=@path WITH CHECKSUM;'
    [void]$verify.Parameters.AddWithValue('@path',[IO.Path]::GetFullPath($VerifiedBackupPath));[void]$verify.ExecuteNonQuery()
    $tx=$db.BeginTransaction([Data.IsolationLevel]::Serializable)
    try{
        $command=$db.CreateCommand();$command.Transaction=$tx;$command.CommandText=@'
SET XACT_ABORT ON;
IF (SELECT COUNT(*) FROM Staff WITH(UPDLOCK,HOLDLOCK))<>1 OR (SELECT COUNT(*) FROM Students WITH(UPDLOCK,HOLDLOCK))<>4
    THROW 50000,'Account inventory changed; rotation cancelled.',1;
IF EXISTS(SELECT 1 FROM ProgramProgramStudent WHERE StudentNo=@no OR TcNo=N'10000000000') THROW 50000,'Synthetic identity already exists.',1;
DECLARE @detail nvarchar(max)=(SELECT Id,Username,Role FROM Staff FOR JSON PATH);
SET @detail=@detail+N'; Old student accounts: '+(SELECT Id,StudentNo FROM Students FOR JSON PATH);
UPDATE Staff SET IsActive=0;
DELETE FROM StudentAccountLink WHERE AccountId IN(SELECT Id FROM Students);
DELETE FROM Students;
INSERT INTO Students(Id,StudentEmail,Password,FirstName,LastName,TcNo,StudentNo,Faculty,Department,Grade,Phone,CreatedAt,LastLogin)
VALUES(@newStudent,@no+N'@example.invalid',@studentHash,N'Deniz',N'Örnek',N'10000000000',@no,N'Teknoloji Fakültesi',N'Bilgisayar Mühendisliği',N'1. Sınıf',N'00000000000',GETUTCDATE(),NULL);
INSERT INTO ProgramProgramAudit(Actor,Action,Record,Detail,At)
VALUES(N'Yerel hesap yönetimi',N'Kullanıcı girişleri yenilendi',CONVERT(nvarchar(36),@newStudent),@detail,GETUTCDATE());
SELECT N'Teknoloji Fakültesi' Faculty,N'Bilgisayar Mühendisliği' Department;
'@
        [void]$command.Parameters.AddWithValue('@no',$StudentNo);[void]$command.Parameters.AddWithValue('@newStudent',$studentId);[void]$command.Parameters.AddWithValue('@studentHash',$studentHash)
        $reader=$command.ExecuteReader();$table=[Data.DataTable]::new();$table.Load($reader);$reader.Close()
        $faculty=[string]$table.Rows[0].Faculty;$department=[string]$table.Rows[0].Department
        foreach($account in $roles){
            $insert=$db.CreateCommand();$insert.Transaction=$tx;$insert.CommandText='INSERT INTO Staff(Id,Username,FullName,PasswordHash,PasswordSalt,Role,Faculty,Department,IsActive) VALUES(@id,@username,@name,@hash,@salt,@role,@faculty,@department,1);'
            $values=@{id=$account.Id;username=$account.Username;name=$account.FullName;hash=$account.Hash;salt=$account.Salt;role=$account.Role;faculty=$faculty;department=$department}
            foreach($key in $values.Keys){[void]$insert.Parameters.AddWithValue('@'+$key,$values[$key])};[void]$insert.ExecuteNonQuery()
        }
        $tx.Commit()
    }catch{$tx.Rollback();throw}
    Write-Output "ProtectedCredentialFile=$secretFile"
    foreach($account in $roles){[PSCustomObject]@{Role=$account.Role;Username=$account.Username;Password=$account.Password;Faculty=$faculty;Department=$department}}
    [PSCustomObject]@{Role='STUDENT';Username=$StudentNo;Password=$studentPassword;Faculty=$faculty;Department=$department}
}finally{$db.Dispose()}

