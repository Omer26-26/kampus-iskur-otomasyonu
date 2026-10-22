param([string]$Url='http://localhost:5188')
$ErrorActionPreference='Stop'
$env:DataBackend__Mode='SqlServer'
$env:ASPNETCORE_ENVIRONMENT='Development'
$env:DataProtection__KeyDirectory=Join-Path $PSScriptRoot '../App_Data/keys'
dotnet run --project (Join-Path $PSScriptRoot '../IskurOtomasyonu.csproj') --no-launch-profile --urls $Url
