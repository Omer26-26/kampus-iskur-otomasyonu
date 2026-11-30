param([string]$Url = 'http://127.0.0.1:5188')

$ErrorActionPreference = 'Stop'
$env:ConnectionStrings__DefaultConnection = 'Server=.\SQLEXPRESS;Database=IskurStudentOnePreview20261119;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:DataBackend__Mode = 'SqlServer'
$env:DataProtection__KeyDirectory = Join-Path $PSScriptRoot '../App_Data/keys'

dotnet run --project (Join-Path $PSScriptRoot '../IskurOtomasyonu.csproj') --no-launch-profile --urls $Url
