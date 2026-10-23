param([string]$BaseUrl='http://127.0.0.1:5190',[string]$OnlyUsername='')
$ErrorActionPreference='Stop'
if(!([Uri]$BaseUrl).IsLoopback -or ([Uri]$BaseUrl).Port -ne 5190){throw 'Yalnız yerel 5190 test sunucusu.'}
$testCount=0
function Check-Account([bool]$Ok,[string]$Message){if(!$Ok){throw "FAIL: $Message"};$script:testCount++;Write-Output "PASS: $Message"}
function Login-Account([string]$Username,[string]$Password,[bool]$Student,[bool]$Expected){
    $handler=[Net.Http.HttpClientHandler]::new();$handler.AllowAutoRedirect=$false;$handler.CookieContainer=[Net.CookieContainer]::new()
    $client=[Net.Http.HttpClient]::new($handler);$client.BaseAddress=[Uri]$BaseUrl
    try{
        $page=$client.GetAsync('/Iskur').GetAwaiter().GetResult();$html=$page.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        $token=[regex]::Match($html,'name="__RequestVerificationToken"[^>]*value="([^"]+)"').Groups[1].Value
        $fields=[Collections.Generic.Dictionary[string,string]]::new();$fields['__RequestVerificationToken']=$token
        if($Student){$fields['LoginModel.Email']=$Username;$fields['LoginModel.Password']=$Password;$route='/Iskur/Login'}
        else{$fields['username']=$Username;$fields['password']=$Password;$route='/Login/Index'}
        $reply=$client.PostAsync($route,[Net.Http.FormUrlEncodedContent]::new($fields)).GetAwaiter().GetResult()
        $program=$client.GetAsync('/Program?view=registration').GetAwaiter().GetResult()
        $programHtml=$program.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        if($Expected -and ($program.StatusCode -ne 200 -or !$programHtml.Contains('data-user-role='))){[IO.File]::WriteAllText((Join-Path $PWD 'Verification/account-convention-http-error.html'),$programHtml);Write-Output "HTTP: Login=$([int]$reply.StatusCode); Program=$([int]$program.StatusCode)"}
        if($Expected){Check-Account ($program.StatusCode -eq 200 -and $programHtml.Contains('data-user-role=')) "Yeni biçimle giriş: $Username";if($Student){Check-Account ($programHtml.Contains($Username)) "Öğrenci kendi numarasını görüntüler: $Username"}}
        else{Check-Account ($program.StatusCode -ne 200) "Hatalı veya eski giriş reddi: $Username"}
    }finally{$client.Dispose();$handler.Dispose()}
}
foreach($line in Get-Content docs/OrnekHesaplar.md){
    if(!$line.StartsWith('| ') -or $line.Contains('| Tür |')){continue}
    $parts=$line.Split('|')|ForEach-Object {$_.Trim()}
    if($parts.Count -lt 6){continue}
    $isStudent=$parts[1] -eq 'Öğrenci'
    if($OnlyUsername -and $parts[3] -ne $OnlyUsername){continue}
    $accountActive=$parts[5] -ne 'Pasif'; Login-Account $parts[3] $parts[4] $isStudent $accountActive
    if(!$isStudent){Login-Account $parts[3].Split('@')[0] $parts[4] $false $accountActive}
}
Login-Account '233301033' '000000' $true $false
Login-Account 'mert_arslan' 'xxxxxx' $false $false
Login-Account '900000027' '123456' $true $false
Login-Account 'sistem.yoneticisi' 'yoneti' $false $false
Write-Output "RESULT: $testCount hesap/giriş HTTP kontrolü başarılı."
