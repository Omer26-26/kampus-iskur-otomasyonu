$ErrorActionPreference='Stop'
$database='IskurVerification_RelationalCore_R2_20261020'
if(!$database.StartsWith('IskurVerification_')){throw 'Yalnız sentetik ortam'}
$db=[System.Data.SqlClient.SqlConnection]::new("Server=localhost;Database=$database;Integrated Security=True;TrustServerCertificate=True")
$db.Open()
$cmd=$db.CreateCommand();$cmd.CommandText='SELECT TOP(1) p.* FROM ProgramMonthlyPlan p WHERE EXISTS(SELECT 1 FROM ProgramPlannedDay d JOIN ProgramProgramAttendance a ON a.PlannedDayId=d.Id WHERE d.PlanId=p.Id)'
$table=[System.Data.DataTable]::new();$adapter=[System.Data.SqlClient.SqlDataAdapter]::new($cmd);[void]$adapter.Fill($table);if($table.Rows.Count-ne1){throw 'Devamlı sentetik plan bulunamadı'};$original=$table.Rows[0]
Add-Type -AssemblyName System.Net.Http
$handler=[Net.Http.HttpClientHandler]::new();$handler.AllowAutoRedirect=$false;$handler.CookieContainer=[Net.CookieContainer]::new();$client=[Net.Http.HttpClient]::new($handler);$client.BaseAddress=[Uri]'http://localhost:5189'
function Fields($values){$dictionary=[Collections.Generic.Dictionary[string,string]]::new();foreach($key in $values.Keys){$dictionary[$key]=[string]$values[$key]};return [Net.Http.FormUrlEncodedContent]::new($dictionary)}
function Token($html){[regex]::Match($html,'name="__RequestVerificationToken"[^>]*value="([^"]+)"').Groups[1].Value}
try{
    $html=$client.GetAsync('/Iskur').GetAwaiter().GetResult().Content.ReadAsStringAsync().GetAwaiter().GetResult()
    $login=$client.PostAsync('/Login/Index',(Fields @{username='super@example.invalid';password='Synthetic-Web-Only-2026!';__RequestVerificationToken=(Token $html)})).GetAwaiter().GetResult();if($login.StatusCode-ne302){throw 'Giriş başarısız'}
    $html=$client.GetAsync('/Program').GetAwaiter().GetResult().Content.ReadAsStringAsync().GetAwaiter().GetResult();$token=Token $html
    $reply=$client.PostAsync('/Program/ApprovePlan',(Fields @{id=$original.Id;approve='false';note='DIAGNOSTIC ONLY - restore after test';__RequestVerificationToken=$token})).GetAwaiter().GetResult()
    $cmd=$db.CreateCommand();$cmd.CommandText='SELECT State FROM ProgramMonthlyPlan WHERE Id=@id';[void]$cmd.Parameters.AddWithValue('@id',$original.Id);$state=$cmd.ExecuteScalar()
    $csv=$client.GetAsync("/Program/Report?year=$($original.Year)&month=$($original.Month)&export=true").GetAwaiter().GetResult().Content.ReadAsStringAsync().GetAwaiter().GetResult()
    $result=[ordered]@{RecordedPlanRejectionHttp=[int]$reply.StatusCode;RecordedPlanStateAfterRejection=$state;RejectedMonthStillInCsv=$csv.Contains(('"{0}-{1:00}"' -f $original.Year,$original.Month))}
    $reply=$client.PostAsync('/Program/ApprovePlan',(Fields @{id=$original.Id;approve='true';note='DIAGNOSTIC ONLY - restore after test';__RequestVerificationToken=$token})).GetAwaiter().GetResult()
    $result.ReapprovalOfDecidedRecordedPlanHttp=[int]$reply.StatusCode
    $result | ConvertTo-Json | Set-Content docs/flow-audit-business-evidence.json
    $result
}finally{
    # Testi başlatmadan önce okunan satırın durum, karar ve anlık görüntüsü aynen geri yüklenir.
    $restore=$db.CreateCommand();$restore.CommandText='UPDATE ProgramMonthlyPlan SET State=@state,ApprovedBy=@by,ChangedAt=@at,ProfileSnapshot=@snapshot WHERE Id=@id'
    foreach($pair in @(@('@state','State'),@('@by','ApprovedBy'),@('@at','ChangedAt'),@('@snapshot','ProfileSnapshot'),@('@id','Id'))){[void]$restore.Parameters.AddWithValue($pair[0],$original[$pair[1]])}
    [void]$restore.ExecuteNonQuery();$db.Dispose();$client.Dispose();$handler.Dispose()
}
