param([Parameter(Mandatory)][string]$CredentialFile)
$ErrorActionPreference='Stop'
$credentials=Import-Clixml -LiteralPath $CredentialFile
$results=@()
foreach($item in $credentials){
 $handler=[Net.Http.HttpClientHandler]::new();$handler.AllowAutoRedirect=$false;$handler.CookieContainer=[Net.CookieContainer]::new()
 $client=[Net.Http.HttpClient]::new($handler);$client.BaseAddress=[Uri]'http://localhost:5188'
 try{
  $page=$client.GetAsync('/Iskur').GetAwaiter().GetResult();$html=$page.Content.ReadAsStringAsync().GetAwaiter().GetResult()
  $token=[regex]::Match($html,'name="__RequestVerificationToken"[^>]*value="([^"]+)"').Groups[1].Value
  if(!$token){throw 'Antiforgery token missing.'}
  $values=[Collections.Generic.Dictionary[string,string]]::new();$values['__RequestVerificationToken']=$token
  if($item.Role -eq 'STUDENT'){$path='/Iskur/Login';$values['LoginModel.Email']=$item.Credential.UserName;$values['LoginModel.Password']=$item.Credential.GetNetworkCredential().Password}
  else{$path='/Login/Index';$values['username']=$item.Credential.UserName;$values['password']=$item.Credential.GetNetworkCredential().Password}
  $reply=$client.PostAsync($path,[Net.Http.FormUrlEncodedContent]::new($values)).GetAwaiter().GetResult()
  if([int]$reply.StatusCode -ne 302 -or $reply.Headers.Location.ToString().StartsWith('/Iskur')){throw "Login failed: $($item.Role)"}
  $page=$client.GetAsync('/Program').GetAwaiter().GetResult();$html=$page.Content.ReadAsStringAsync().GetAwaiter().GetResult()
  if([int]$page.StatusCode -ne 200 -or !$html.Contains('su-program')){throw "Workspace failed: $($item.Role)"}
    $results+="PASS: $($item.Role) login + workspace"
  foreach($view in @('overview','registration','plan','assignment','leave','attendance','tasks','reports')){
   $page=$client.GetAsync('/Program?view='+$view).GetAwaiter().GetResult();$html=$page.Content.ReadAsStringAsync().GetAwaiter().GetResult()
   if([int]$page.StatusCode -ne 200 -or !$html.Contains('data-initial-view="'+$view+'"') -or !$html.Contains('aria-label="Program menüsü"')){throw "View failed: $($item.Role)/$view"}
   $results+="PASS: $($item.Role) direct $view + common sidebar"
  }
  $management=$client.GetAsync('/Program?view=management').GetAwaiter().GetResult()
  $expected=if($item.Role -in @('SUPER','FACULTY')){200}else{403}
  if([int]$management.StatusCode -ne $expected){throw "Management authorization failed: $($item.Role)"}
  $results+="PASS: $($item.Role) management server authorization ($expected)"
  $paths=if($item.Role -eq 'STUDENT'){@('/Kayit','/Yoklama')}elseif($item.Role -in @('SUPER','FACULTY')){@('/Admin','/Uyeler','/Admin/Units','/Yoklama')}else{@()}
  foreach($path in $paths){
   $page=$client.GetAsync($path).GetAwaiter().GetResult();$html=$page.Content.ReadAsStringAsync().GetAwaiter().GetResult()
   if([int]$page.StatusCode -ne 200 -or !$html.Contains('aria-label="Program menüsü"') -or !$html.Contains('class="nav-item workspace-user"')){throw "Shared shell failed: $($item.Role)$path"}
   $results+="PASS: $($item.Role) $path + common header/sidebar"
  }
 }finally{$client.Dispose();$handler.Dispose()}
}
$results


