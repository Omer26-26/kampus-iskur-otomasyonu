$ErrorActionPreference='Stop'
$checks=0
foreach($role in @('SUPER','HEAD','ADVISOR','STUDENT')) {
    $session=New-Object Microsoft.PowerShell.Commands.WebRequestSession
    $login=Invoke-WebRequest 'http://localhost:5196/Iskur' -WebSession $session
    $token=[regex]::Match($login.Content,'name="__RequestVerificationToken"[^>]*value="([^"]+)"').Groups[1].Value
    $fields=@{__RequestVerificationToken=$token}
    if($role -eq 'STUDENT') {
        $fixture=Get-Content "$PSScriptRoot/../docs/vize/kanitlar/2026-11-02/vize-http-fixture.json" -Raw | ConvertFrom-Json
        $fields['LoginModel.Email']=$fixture.StudentNo;$fields['LoginModel.Password']='123456';$path='/Iskur/Login'
    } else {$fields['username']=$role.ToLowerInvariant()+'_test@selcuk.edu.tr';$fields['password']='abcdef';$path='/Login/Index'}
    $null=Invoke-WebRequest ('http://localhost:5196'+$path) -Method Post -Body $fields -WebSession $session
    $page=Invoke-WebRequest 'http://localhost:5196/Program?view=overview' -WebSession $session
    if(!$page.Content.Contains('data-user-role="'+$role+'"') -or !$page.Content.Contains('overview-grid') -or !$page.Content.Contains('institutional-workspace.css')) {throw "$role overview failed"}
    Write-Output "PASS: $role overview render and stylesheet";$checks++
    if($role -eq 'STUDENT') {
        $leave=Invoke-WebRequest 'http://localhost:5196/Program?view=leave' -WebSession $session
        if(!$leave.Content.Contains('leave-balance-strip') -or !$leave.Content.Contains('minlength="10" maxlength="500"')) {throw 'Leave UI failed'}
        Write-Output 'PASS: student leave balance and reason constraints';$checks++
    }
}
Write-Output "RESULT: $checks HTTP checks passed"
