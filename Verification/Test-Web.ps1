param([string]$BaseUrl='http://127.0.0.1:5189')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Net.Http
$count=0
function Test-Check([bool]$Condition,[string]$Name){if(!$Condition){throw "FAIL: $Name"};Write-Output "PASS: $Name";$script:count++}
foreach($role in @('SUPER','FACULTY','HEAD','ADVISOR','STUDENT','DEAN','SECRETARY')){
    $handler=[Net.Http.HttpClientHandler]::new();$handler.AllowAutoRedirect=$false;$handler.CookieContainer=[Net.CookieContainer]::new();$client=[Net.Http.HttpClient]::new($handler);$client.BaseAddress=[Uri]$BaseUrl
    try{
        $response=$client.GetAsync('/Iskur').GetAwaiter().GetResult();$html=$response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        $token=[regex]::Match($html,'name="__RequestVerificationToken"[^>]*value="([^"]+)"').Groups[1].Value
        Test-Check ($response.StatusCode -eq 200 -and $token.Length -gt 0) "$role giriş formu ve antiforgery"
        $fields=[Collections.Generic.Dictionary[string,string]]::new();$fields['__RequestVerificationToken']=$token
        if($role -eq 'STUDENT'){$fields['LoginModel.Email']='233301001';$fields['LoginModel.Password']='123456';$path='/Iskur/Login'}
        else{$fields['username']=$role.ToLowerInvariant()+'_test@selcuk.edu.tr';$fields['password']='abcdef';$path='/Login/Index'}
        $response=$client.PostAsync($path,[Net.Http.FormUrlEncodedContent]::new($fields)).GetAwaiter().GetResult()
        Test-Check ($response.StatusCode -eq 302) "$role oturum açma yanıtı"
        $response=$client.GetAsync('/Program?year=2026&month=10').GetAwaiter().GetResult();$html=$response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        $expectedRole=if($role -in @('DEAN','SECRETARY')){'FACULTY'}else{$role}
        Test-Check ($response.StatusCode -eq 200 -and $html.Contains('data-user-role="'+$expectedRole+'"')) "$role program ekranı gerçek HTTP yanıtı"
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
            foreach($retired in @('/Program/StaticScan','/Yoklama/Training','/Yoklama/Plan','/Yoklama/RequestWorkdayChange','/Yoklama/Mark','/Yoklama/Finish','/Yoklama/Lock','/Yoklama/Reopen','/Yoklama/Dates','/Yoklama/RequestCorrection','/Yoklama/Review')){
                $retiredFields=[Collections.Generic.Dictionary[string,string]]::new()
                $retiredFields['__RequestVerificationToken']=$formToken
                $retiredReply=$client.PostAsync($retired,[Net.Http.FormUrlEncodedContent]::new($retiredFields)).GetAwaiter().GetResult()
                $retiredExpected=if($retired.StartsWith('/Program/')){410}else{302}
                Test-Check ([int]$retiredReply.StatusCode -eq $retiredExpected -and ($retiredExpected -ne 302 -or $retiredReply.Headers.Location.OriginalString -eq '/Program')) "Kaldırılmış yazma yolu kapalı: $retired"
            }
            foreach($retired in @('/Program/StaticPosterSvg')){
                Test-Check ([int]$client.GetAsync($retired).GetAwaiter().GetResult().StatusCode -eq 403) "Kaldırılmış okuma yolu kapalı: $retired"
            }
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
$anonHandler=[Net.Http.HttpClientHandler]::new();$anonHandler.AllowAutoRedirect=$false;$anonHandler.CookieContainer=[Net.CookieContainer]::new()
$anonymous=[Net.Http.HttpClient]::new($anonHandler);$anonymous.BaseAddress=[Uri]$BaseUrl
try{
    Test-Check ([int]$anonymous.GetAsync('/Program').GetAwaiter().GetResult().StatusCode -eq 302) 'Oturumsuz Program erişimi girişe yönlenir'
    $login=$anonymous.GetAsync('/Iskur').GetAwaiter().GetResult().Content.ReadAsStringAsync().GetAwaiter().GetResult()
    $anonToken=[regex]::Match($login,'name="__RequestVerificationToken"[^>]*value="([^"]+)"').Groups[1].Value
    foreach($variant in @('blank','wrong')){
        $fields=[Collections.Generic.Dictionary[string,string]]::new();$fields['__RequestVerificationToken']=$anonToken
        if($variant -eq 'wrong'){$fields['LoginModel.Email']='233301001';$fields['LoginModel.Password']='000000'}
        $reply=$anonymous.PostAsync('/Iskur/Login',[Net.Http.FormUrlEncodedContent]::new($fields)).GetAwaiter().GetResult()
        $body=[Net.WebUtility]::HtmlDecode($reply.Content.ReadAsStringAsync().GetAwaiter().GetResult())
        $message=if($variant -eq 'blank'){'Lütfen öğrenci numaranızı ve şifrenizi giriniz.'}else{'Öğrenci numarası veya şifre hatalı!'}
        Test-Check ([int]$reply.StatusCode -eq 200 -and $body.Contains($message)) "Öğrenci giriş reddi görünür mesaj: $variant"
        Test-Check ([int]$anonymous.GetAsync('/Program').GetAwaiter().GetResult().StatusCode -eq 302) "Reddedilen giriş oturum açmaz: $variant"
    }
}finally{$anonymous.Dispose();$anonHandler.Dispose()}
Write-Output "RESULT: $count HTTP kontrolü başarılı. Görsel/telefon kabul testi değildir."
