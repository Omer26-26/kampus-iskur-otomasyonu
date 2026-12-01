param(
    [string]$Server = '.\SQLEXPRESS',
    [string]$Database = 'IskurPilot_20261201',
    [string]$Url = 'http://127.0.0.1:5191'
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
if ($Database -notmatch '^IskurPilot_[A-Za-z0-9_]{1,75}$') {
    throw 'Pilot veritabanı IskurPilot_ önekiyle başlamalıdır.'
}
if ($Server -notin @('.\SQLEXPRESS', 'localhost', '127.0.0.1')) {
    throw 'Bu yerel başlatıcı yalnız bu bilgisayardaki SQL Server ile çalışır.'
}
if ($Url -notmatch '^http://(127\.0\.0\.1|localhost):[0-9]{2,5}$') {
    throw 'Pilot başlatıcı yalnız yerel HTTP adresinde açılabilir.'
}

$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$project = Join-Path $projectRoot 'IskurOtomasyonu.csproj'
$connection = "Server=$Server;Database=$Database;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"

& (Join-Path $PSScriptRoot 'Initialize-LocalDatabase.ps1') -Server $Server -Database $Database
if ($LASTEXITCODE -ne 0) { throw 'Pilot SQL şeması oluşturulamadı.' }

# The generic initializer can return early on an existing schema; always apply
# the newest additive Program migration for this separate pilot database.
dotnet ef database update --project $project --startup-project $project --context ProgramDbContext --connection $connection
if ($LASTEXITCODE -ne 0) { throw 'Pilot SQL migration adımı başarısız.' }

$env:ConnectionStrings__DefaultConnection = $connection
$env:DataBackend__Mode = 'SqlServer'
$env:PilotEnvironment__Enabled = 'true'
$env:PilotEnvironment__ExpectedDatabase = $Database
$env:PilotEnvironment__ExpectedServer = $Server
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:DataProtection__KeyDirectory = Join-Path $projectRoot 'App_Data/pilot-keys'

dotnet run --project $project --no-launch-profile --urls $Url
