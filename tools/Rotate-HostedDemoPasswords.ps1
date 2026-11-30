param(
    [string]$ConfigPath = (Join-Path $PSScriptRoot '..\appsettings.Production.json'),
    [string]$ConnectionString,
    [string]$ExpectedDatabase = 'softetro_iskur',
    [switch]$Apply
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Data

if (-not $ConnectionString) {
    $settings = Get-Content -LiteralPath $ConfigPath -Raw | ConvertFrom-Json
    $ConnectionString = [string]$settings.ConnectionStrings.DefaultConnection
}
if ([string]::IsNullOrWhiteSpace($ConnectionString)) { throw 'SQL bağlantı dizesi bulunamadı.' }

function New-UniformPassword([string]$Alphabet, [int]$Length) {
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    $bytes = New-Object byte[] 1
    $limit = [int]([Math]::Floor(256 / $Alphabet.Length) * $Alphabet.Length)
    $result = New-Object Text.StringBuilder
    try {
        while ($result.Length -lt $Length) {
            $rng.GetBytes($bytes)
            if ($bytes[0] -lt $limit) { [void]$result.Append($Alphabet[[int]($bytes[0] % $Alphabet.Length)]) }
        }
        return $result.ToString()
    }
    finally { $rng.Dispose() }
}

function New-PasswordDigest([string]$Password, [int]$Iterations) {
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    $salt = New-Object byte[] 16
    try { $rng.GetBytes($salt) } finally { $rng.Dispose() }
    $derivation = [Security.Cryptography.Rfc2898DeriveBytes]::new($Password, $salt, $Iterations, [Security.Cryptography.HashAlgorithmName]::SHA256)
    try { $hash = $derivation.GetBytes(32) } finally { $derivation.Dispose() }
    return @{ Salt = [Convert]::ToBase64String($salt); Hash = [Convert]::ToBase64String($hash) }
}

function New-Command([System.Data.SqlClient.SqlConnection]$Connection, [System.Data.SqlClient.SqlTransaction]$Transaction, [string]$Text) {
    $command = $Connection.CreateCommand()
    $command.Transaction = $Transaction
    $command.CommandTimeout = 60
    $command.CommandText = $Text
    return $command
}

$expectedStaff = @{
    'test_yonetici@selcuk.edu.tr' = 'SUPER'
    'test_dekan@selcuk.edu.tr' = 'FACULTY'
    'test_sekreter@selcuk.edu.tr' = 'FACULTY'
    'test_bolum@selcuk.edu.tr' = 'HEAD'
    'test_danisman@selcuk.edu.tr' = 'ADVISOR'
}
$expectedStudents = @('990101901', '990101902')
$connection = [System.Data.SqlClient.SqlConnection]::new($ConnectionString)
$connection.Open()
try {
    $transaction = $connection.BeginTransaction([Data.IsolationLevel]::Serializable)
    try {
        $check = New-Command $connection $transaction 'SELECT DB_NAME()'
        $actualDatabase = [string]$check.ExecuteScalar()
        if ($actualDatabase -ne $ExpectedDatabase) { throw "Beklenen veritabanı $ExpectedDatabase, bulunan $actualDatabase. İşlem durduruldu." }

        $staffRows = @{}
        $check = New-Command $connection $transaction 'SELECT Username,Role FROM dbo.Staff WITH (UPDLOCK,HOLDLOCK)'
        $reader = $check.ExecuteReader()
        try { while ($reader.Read()) { $staffRows[[string]$reader.GetString(0)] = [string]$reader.GetString(1) } }
        finally { $reader.Close() }
        if ($staffRows.Count -ne $expectedStaff.Count) { throw 'Personel hesap sayısı değişmiş. İşlem durduruldu.' }
        foreach ($username in $expectedStaff.Keys) {
            if (-not $staffRows.ContainsKey($username) -or $staffRows[$username] -ne $expectedStaff[$username]) {
                throw "Beklenen personel/rol bulunamadı: $username"
            }
        }

        $studentRows = @()
        $check = New-Command $connection $transaction 'SELECT StudentNo FROM dbo.Students WITH (UPDLOCK,HOLDLOCK)'
        $reader = $check.ExecuteReader()
        try { while ($reader.Read()) { $studentRows += [string]$reader.GetString(0) } }
        finally { $reader.Close() }
        if ($studentRows.Count -ne $expectedStudents.Count) { throw 'Öğrenci hesap sayısı değişmiş. İşlem durduruldu.' }
        foreach ($number in $expectedStudents) { if ($number -cnotin $studentRows) { throw "Beklenen öğrenci bulunamadı: $number" } }

        if (-not $Apply) {
            $transaction.Rollback()
            Write-Output "PROVA_OK: $($staffRows.Count) personel, $($studentRows.Count) öğrenci; hiçbir şifre değiştirilmedi."
            return
        }

        $staffPassword = New-UniformPassword 'abcdefghijklmnopqrstuvwxyz' 6
        $studentPassword = New-UniformPassword '0123456789' 6
        foreach ($username in $expectedStaff.Keys) {
            $digest = New-PasswordDigest $staffPassword 100000
            $update = New-Command $connection $transaction 'UPDATE dbo.Staff SET PasswordHash=@hash, PasswordSalt=@salt WHERE Username=@username AND Role=@role'
            [void]$update.Parameters.AddWithValue('@hash', $digest.Hash)
            [void]$update.Parameters.AddWithValue('@salt', $digest.Salt)
            [void]$update.Parameters.AddWithValue('@username', $username)
            [void]$update.Parameters.AddWithValue('@role', $expectedStaff[$username])
            if ($update.ExecuteNonQuery() -ne 1) { throw "Personel şifresi güncellenemedi: $username" }
        }
        foreach ($number in $expectedStudents) {
            $digest = New-PasswordDigest $studentPassword 210000
            $storedHash = 'PBKDF2$' + $digest.Salt + '$' + $digest.Hash
            $update = New-Command $connection $transaction 'UPDATE dbo.Students SET Password=@hash WHERE StudentNo=@number'
            [void]$update.Parameters.AddWithValue('@hash', $storedHash)
            [void]$update.Parameters.AddWithValue('@number', $number)
            if ($update.ExecuteNonQuery() -ne 1) { throw "Öğrenci şifresi güncellenemedi: $number" }
        }
        $transaction.Commit()
        Write-Output "ROTATION_OK: $($staffRows.Count) personel, $($studentRows.Count) öğrenci."
        Write-Output "PERSONEL_SIFRESI=$staffPassword"
        Write-Output "OGRENCI_SIFRESI=$studentPassword"
    }
    catch {
        try { $transaction.Rollback() } catch { }
        throw
    }
}
finally { $connection.Dispose() }
