param([string]$BaseUrl='http://127.0.0.1:5189')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Net.Http
$count=0
function Test-Check([bool]$Condition,[string]$Name){if(!$Condition){throw "FAIL: $Name"};Write-Output "PASS: $Name";$script:count++}
foreach($role in @('SUPER','FACULTY','HEAD','ADVISOR','STUDENT')){
    $handler=[Net.Http.HttpClientHandler]::new();$handler.AllowAutoRedirect=$false;$handler.CookieContainer=[Net.CookieContainer]::new();$client=[Net.Http.HttpClient]::new($handler);$client.BaseAddress=[Uri]$BaseUrl
    try{
        $response=$client.GetAsync('/Iskur').GetAwaiter().GetResult();$html=$response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        $token=[regex]::Match($html,'name="__RequestVerificationToken"[^>]*value="([^"]+)"').Groups[1].Value
        Test-Check ($response.StatusCode -eq 200 -and $token.Length -gt 0) "$role giriş formu ve antiforgery"
        $fields=[Collections.Generic.Dictionary[string,string]]::new();$fields['__RequestVerificationToken']=$token
        if($role -eq 'STUDENT'){$fields['LoginModel.Email']='student@example.invalid';$fields['LoginModel.Password']='Synthetic-Web-Only-2026!';$path='/Iskur/Login'}
        else{$fields['username']=$role.ToLowerInvariant()+'@example.invalid';$fields['password']='Synthetic-Web-Only-2026!';$path='/Login/Index'}
        $response=$client.PostAsync($path,[Net.Http.FormUrlEncodedContent]::new($fields)).GetAwaiter().GetResult()
        Test-Check ($response.StatusCode -eq 302) "$role oturum açma yanıtı"
        $response=$client.GetAsync('/Program?year=2026&month=10').GetAwaiter().GetResult();$html=$response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        Test-Check ($response.StatusCode -eq 200 -and $html.Contains('data-user-role="'+$role+'"')) "$role program ekranı gerçek HTTP yanıtı"
        if($role -eq 'STUDENT'){
            foreach($landing in @('/Iskur','/')){
                $landingReply=$client.GetAsync($landing).GetAwaiter().GetResult()
                Test-Check ($landingReply.StatusCode -eq 302 -and $landingReply.Headers.Location.OriginalString -eq '/Program') "Oturum açıkken $landing çalışma alanına yönlenir"
            }
            Test-Check (!$html.Contains('asp-controller=') -and $html.Contains('class="program-sidebar"') -and $html.Contains('workspace-user') -and !$html.Contains('Gün Seçimi / Yoklama')) 'Öğrenci menüsü çalışma alanını kullanır'
            $archive=$client.GetAsync('/Yoklama?month=2026-10').GetAwaiter().GetResult()
            Test-Check ($archive.StatusCode -eq 200) 'Öğrenci SQL puantaj arşivi açılır'
            Test-Check ($client.GetAsync('/Kayit').GetAwaiter().GetResult().StatusCode -eq 200) 'Öğrenci kayıt ekranı SQL üye kaydını okur'
        }
        if($role -eq 'SUPER'){
            $settingsPage=$client.GetAsync('/Ayarlar').GetAwaiter().GetResult();$settingsHtml=[Net.WebUtility]::HtmlDecode($settingsPage.Content.ReadAsStringAsync().GetAwaiter().GetResult())
            Test-Check ($settingsPage.StatusCode -eq 200 -and $settingsHtml.Contains('Yerel veritabanı bağlantısı hazır.')) 'Seçilen SQL ortamı ve bağlantı ekranı'
            $formToken=[regex]::Match($html,'name="__RequestVerificationToken"[^>]*value="([^"]+)"').Groups[1].Value
            $settings=[Collections.Generic.Dictionary[string,string]]::new();$settings['__RequestVerificationToken']=$formToken
            foreach($pair in @(@('leaveDays','12'),@('dailyHours','7.5'),@('warningDays','2'),@('absenceLimit','3'),@('editFromDay','1'),@('editUntilDay','31'))){$settings[$pair[0]]=$pair[1]}
            $reply=$client.PostAsync('/Program/Settings',[Net.Http.FormUrlEncodedContent]::new($settings)).GetAwaiter().GetResult()
            Test-Check ($reply.StatusCode -eq 302) 'Ondalıklı saat parametresinin HTTP formundan kaydı'
        }
        if($role -in @('HEAD','ADVISOR')){Test-Check ($client.GetAsync('/Admin').GetAwaiter().GetResult().StatusCode -eq 403) "$role eski yönetim URL erişimi reddi"}
        $empty=[Collections.Generic.Dictionary[string,string]]::new();$response=$client.PostAsync('/Program/Profile',[Net.Http.FormUrlEncodedContent]::new($empty)).GetAwaiter().GetResult()
        Test-Check ($response.StatusCode -eq 400) "$role antiforgery olmadan POST reddi"
        $logout=if($role -eq 'STUDENT'){'/Iskur/Logout'}else{'/Login/Logout'}
        $client.GetAsync($logout).GetAwaiter().GetResult() | Out-Null
        Test-Check ($client.GetAsync('/Program').GetAwaiter().GetResult().StatusCode -eq 302) "$role çıkış sonrası oturum erişimi kapanır"
    }finally{$client.Dispose();$handler.Dispose()}
}
$client=[Net.Http.HttpClient]::new();try{Test-Check ($client.GetAsync($BaseUrl+'/uploads/synthetic.pdf').GetAwaiter().GetResult().StatusCode -eq 404) 'Eski belge yolu statik erişime kapalı'}finally{$client.Dispose()}
Write-Output "RESULT: $count HTTP kontrolü başarılı. Görsel/telefon kabul testi değildir."
