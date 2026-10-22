$ErrorActionPreference='Stop'
if([string]::IsNullOrWhiteSpace($env:ISKUR_TEST_SQL)){throw 'ISKUR_TEST_SQL ile IskurVerification_ önekli sentetik veritabanını belirtiniz.'}
$connection=[System.Data.Common.DbConnectionStringBuilder]::new()
$connection.ConnectionString=$env:ISKUR_TEST_SQL
$database=if($connection.ContainsKey('Database')){[string]$connection['Database']}elseif($connection.ContainsKey('Initial Catalog')){[string]$connection['Initial Catalog']}else{''}
if(!$database.StartsWith('IskurVerification_',[StringComparison]::Ordinal)){throw 'Yalnız IskurVerification_ önekli sentetik veritabanı kullanılabilir.'}
$projectRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$testRoot=Join-Path $projectRoot 'Verification/AcceptanceWebRoot'
dotnet build (Join-Path $projectRoot 'IskurOtomasyonu.csproj') --no-restore
if($LASTEXITCODE -ne 0){throw 'Derleme başarısız. Önceki test sunucusu açıksa kapatınız.'}
New-Item -ItemType Directory -Path $testRoot -Force | Out-Null
$viewsRoot=Join-Path $projectRoot 'Views'
foreach($file in Get-ChildItem -LiteralPath $viewsRoot -Recurse -File -Filter '*.cshtml'){
    $relative=[IO.Path]::GetRelativePath($viewsRoot,$file.FullName)
    $target=Join-Path (Join-Path $testRoot 'Views') $relative
    New-Item -ItemType Directory -Path (Split-Path $target) -Force | Out-Null
    Copy-Item -LiteralPath $file.FullName -Destination $target -Force
}
Copy-Item -LiteralPath (Join-Path $projectRoot 'wwwroot') -Destination $testRoot -Recurse -Force
$env:ASPNETCORE_ENVIRONMENT='Development'
$env:DataBackend__Mode='SqlServer'
$env:ConnectionStrings__DefaultConnection=$env:ISKUR_TEST_SQL
$env:DataProtection__KeyDirectory=Join-Path $testRoot 'App_Data/keys'
dotnet (Join-Path $projectRoot 'bin/Debug/net9.0/IskurOtomasyonu.dll') --contentRoot $testRoot --urls http://localhost:5190
