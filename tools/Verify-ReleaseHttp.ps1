param([string]$BaseUrl='http://localhost:5189')
$ErrorActionPreference='Stop'
if(([Uri]$BaseUrl).Host -notin @('localhost','127.0.0.1')){throw 'Yalnız yerel sentetik test sunucusu kullanılabilir.'}
Add-Type -AssemblyName System.Net.Http
$passed=0
function Check($condition,$name){if(!$condition){throw "FAIL: $name"};Write-Output "PASS: $name"; $script:passed++}
function Fields($values){
    $dictionary=[Collections.Generic.Dictionary[string,string]]::new()
    foreach($key in $values.Keys){$dictionary[$key]=[string]$values[$key]}
    return [Net.Http.FormUrlEncodedContent]::new($dictionary)
}
foreach($role in @('SUPER','FACULTY','HEAD','ADVISOR','STUDENT')){
    $handler=[Net.Http.HttpClientHandler]::new()
    $handler.AllowAutoRedirect=$false
    $handler.CookieContainer=[Net.CookieContainer]::new()
    $client=[Net.Http.HttpClient]::new($handler)
    $client.BaseAddress=[Uri]$BaseUrl
    try{
        $page=$client.GetAsync('/Iskur').GetAwaiter().GetResult()
        $html=$page.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        $token=[regex]::Match($html,'name="__RequestVerificationToken"[^>]*value="([^"]+)"').Groups[1].Value
        Check ($page.StatusCode -eq 200 -and $token.Length -gt 0) "$role giriş formu ve antiforgery"
        if($role -eq 'STUDENT'){
            $path='/Iskur/Login'
            $values=@{'LoginModel.Email'='900000001';'LoginModel.Password'='Synthetic-Web-Only-2026!';__RequestVerificationToken=$token}
        }else{
            $path='/Login/Index'
            $values=@{username=($role.ToLowerInvariant()+'@example.invalid');password='Synthetic-Web-Only-2026!';__RequestVerificationToken=$token}
        }
        $reply=$client.PostAsync($path,(Fields $values)).GetAwaiter().GetResult()
        Check ([int]$reply.StatusCode -eq 302) "$role oturum açma"
        $page=$client.GetAsync('/Program').GetAwaiter().GetResult()
        $html=$page.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        Check ($page.StatusCode -eq 200 -and $html.Contains('su-program')) "$role çalışma alanı"
        $reply=$client.GetAsync('/Program/Report?year=2026&month=10&export=true').GetAwaiter().GetResult()
        $csv=$reply.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        Check ($reply.StatusCode -eq 200 -and $csv.Contains('Plan durumu')) "$role CSV rapor durumu"
        $reply=$client.PostAsync('/Program/ApprovePlan',(Fields @{id=[Guid]::Empty;approve='true'})).GetAwaiter().GetResult()
        Check ([int]$reply.StatusCode -eq 400) "$role antiforgery olmadan yazma reddi"
        $reply=$client.GetAsync('/Admin').GetAwaiter().GetResult()
        if($role -in @('SUPER','FACULTY')){Check ($reply.StatusCode -eq 200) "$role başvuru yetkisi"}
        else{Check ([int]$reply.StatusCode -in @(302,401,403)) "$role eski yönetim erişim reddi"}
        if($role -eq 'SUPER'){
            foreach($path in @('/Uyeler','/Uyeler/Edit','/Uyeler/Import','/Admin/Units','/Yoklama','/Ayarlar')){
                $reply=$client.GetAsync($path).GetAwaiter().GetResult()
                Check ($reply.StatusCode -eq 200) "SUPER $path ekranı"
            }
        }
    }finally{$client.Dispose();$handler.Dispose()}
}
Write-Output "RESULT: $passed HTTP kontrolü başarılı."
