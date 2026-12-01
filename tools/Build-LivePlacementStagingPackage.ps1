param(
    [string]$SourceFile = 'C:\Users\omera\Desktop\iskur_yerlestirme.xlsx',
    [string]$ManifestFile = 'C:\Users\omera\Projects\Bitirme\outputs\pilot-20261201\iskur_pilot_hashed_manifest.json',
    [string]$ExpectedServer = '.\MSSQLSERVER2022',
    [string]$OutputDirectory = 'C:\Users\omera\Projects\Bitirme\outputs\live-placement-20261201'
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $SourceFile -PathType Leaf) -or
    -not (Test-Path -LiteralPath $ManifestFile -PathType Leaf)) {
    throw 'Placement workbook or hash-only manifest is missing.'
}
if (Test-Path -LiteralPath $OutputDirectory) {
    throw 'Output directory already exists; choose a fresh directory to prevent stale files.'
}

$sourceHash = (Get-FileHash -LiteralPath $SourceFile -Algorithm SHA256).Hash
$manifest = Get-Content -LiteralPath $ManifestFile -Raw | ConvertFrom-Json
if ($manifest.fileSha256 -ne $sourceHash -or $manifest.accounts.Count -ne 150 -or
    ($manifest.accounts | Where-Object { $_.PSObject.Properties.Name -contains 'password' }).Count -gt 0 -or
    ($manifest.accounts | Where-Object { $_.passwordHash -notmatch '^PBKDF2\$' }).Count -gt 0) {
    throw 'Manifest does not match the workbook or contains an unexpected credential field.'
}

$appData = Join-Path $OutputDirectory 'App_Data'
New-Item -ItemType Directory -Path $appData -Force | Out-Null
Copy-Item -LiteralPath $SourceFile -Destination (Join-Path $appData 'iskur_yerlestirme.xlsx')
Copy-Item -LiteralPath $ManifestFile -Destination (Join-Path $appData 'iskur_pilot_hashed_manifest.json')
$marker = [ordered]@{
    Version = 1
    ExpectedServer = $ExpectedServer
    ExpectedDatabase = 'softetro_iskur'
    Period = '2026-2027'
    SourceFileSha256 = $sourceHash
}
$settings = [ordered]@{
    PlacementCohort = [ordered]@{
        SharedDatabaseStagingEnabled = $true
        ExpectedDatabase = 'softetro_iskur'
        ExpectedServer = $ExpectedServer
    }
}
$utf8 = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText(
    (Join-Path $appData 'import-placement-cohort-20261201.once.json'),
    ($marker | ConvertTo-Json -Depth 4), $utf8)
[System.IO.File]::WriteAllText(
    (Join-Path $appData 'placement-cohort-settings.json'),
    ($settings | ConvertTo-Json -Depth 4), $utf8)
[System.IO.File]::WriteAllText(
    (Join-Path $appData 'apply-program-migrations-20261201.once'), '', $utf8)
$zipPath = Join-Path $OutputDirectory 'placement-staging-app-data.zip'
Compress-Archive -LiteralPath $appData -DestinationPath $zipPath -CompressionLevel Optimal
Write-Output "Package=$zipPath"
Write-Output "WorkbookSHA256=$sourceHash"
Write-Output 'Rows=150; prepared=150; selected=0; active=0; plaintext passwords excluded'
