param([string]$Server='localhost',[string]$Database='IskurVerification_DatabaseDesign_20261021')
$ErrorActionPreference='Stop'
if($Database -notmatch '^IskurVerification_[A-Za-z0-9_]{1,75}$'){throw 'Tasarım çıktısı yalnız sentetik veritabanından üretilir.'}
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$output=Join-Path $root 'docs/veritabani-tasarimi'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$connection=[Data.SqlClient.SqlConnection]::new("Server=$Server;Database=$Database;Integrated Security=True;TrustServerCertificate=True")
function Query([string]$sql){$command=$connection.CreateCommand();$command.CommandText=$sql;$table=[Data.DataTable]::new();$adapter=[Data.SqlClient.SqlDataAdapter]::new($command);[void]$adapter.Fill($table);$adapter.Dispose();$command.Dispose();return ,$table}
try{
 $connection.Open()
 $tables=Query "SELECT name FROM sys.tables WHERE (name LIKE 'Program%' AND name NOT LIKE '%MigrationHistory') OR name IN('Staff','Students','StudentAccountLink','LegacyMember') ORDER BY name"
 $columns=Query @'
SELECT t.name TableName,c.name Name,ty.name BaseType,
 CASE WHEN ty.name IN('nvarchar','nchar') THEN ty.name+'('+CASE WHEN c.max_length=-1 THEN 'max' ELSE CONVERT(varchar(8),c.max_length/2) END+')'
 WHEN ty.name IN('varchar','char','varbinary') THEN ty.name+'('+CASE WHEN c.max_length=-1 THEN 'max' ELSE CONVERT(varchar(8),c.max_length) END+')'
 WHEN ty.name IN('decimal','numeric') THEN ty.name+'('+CONVERT(varchar(4),c.precision)+','+CONVERT(varchar(4),c.scale)+')' ELSE ty.name END SqlType,
 c.is_nullable Nullable,c.is_identity IsIdentity,dc.definition DefaultValue,
 CASE WHEN EXISTS(SELECT 1 FROM sys.index_columns ic JOIN sys.indexes i ON i.object_id=ic.object_id AND i.index_id=ic.index_id WHERE ic.object_id=c.object_id AND ic.column_id=c.column_id AND i.is_primary_key=1) THEN 1 ELSE 0 END IsPk,
 CASE WHEN EXISTS(SELECT 1 FROM sys.foreign_key_columns fk WHERE fk.parent_object_id=c.object_id AND fk.parent_column_id=c.column_id) THEN 1 ELSE 0 END IsFk
FROM sys.tables t JOIN sys.columns c ON c.object_id=t.object_id JOIN sys.types ty ON ty.user_type_id=c.user_type_id
LEFT JOIN sys.default_constraints dc ON dc.object_id=c.default_object_id ORDER BY t.name,c.column_id
'@
 $foreign=Query @'
SELECT f.name Name,t.name Child,c.name ChildColumn,p.name Parent,pc.name ParentColumn,c.is_nullable Nullable,f.is_disabled Disabled,f.is_not_trusted NotTrusted,f.delete_referential_action_desc DeleteAction
FROM sys.foreign_keys f JOIN sys.foreign_key_columns fc ON fc.constraint_object_id=f.object_id
JOIN sys.tables t ON t.object_id=f.parent_object_id JOIN sys.tables p ON p.object_id=f.referenced_object_id
JOIN sys.columns c ON c.object_id=t.object_id AND c.column_id=fc.parent_column_id
JOIN sys.columns pc ON pc.object_id=p.object_id AND pc.column_id=fc.referenced_column_id ORDER BY t.name,f.name,fc.constraint_column_id
'@
 $indexes=Query @'
SELECT t.name TableName,i.name Name,i.is_unique IsUnique,i.is_primary_key IsPk,i.filter_definition Filter,
 STRING_AGG(CONVERT(nvarchar(max),c.name),', ') WITHIN GROUP(ORDER BY ic.key_ordinal) Columns
FROM sys.indexes i JOIN sys.tables t ON t.object_id=i.object_id JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0
JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id GROUP BY t.name,i.name,i.is_unique,i.is_primary_key,i.filter_definition ORDER BY t.name,i.name
'@
 $checks=Query 'SELECT t.name TableName,c.name Name,c.definition Definition,c.is_disabled Disabled,c.is_not_trusted NotTrusted FROM sys.check_constraints c JOIN sys.tables t ON t.object_id=c.parent_object_id ORDER BY t.name,c.name'
 $dictionary=[Text.StringBuilder]::new("# Fiziksel veri sözlüğü`n`nSQL Server sys.tables/sys.columns/sys.foreign_keys metadata çıktısıdır. Kaynak: $Database. Örnek kişi verisi bu dosyada yer almaz. Tarih: 21 Ekim 2026.`n`n")
 $mermaid=[Text.StringBuilder]::new("erDiagram`n")
 $metadata=@()
 foreach($table in $tables.Rows){
  $name=[string]$table.name;$fields=@($columns.Rows | Where-Object TableName -eq $name);$relations=@($foreign.Rows | Where-Object Child -eq $name);$tableIndexes=@($indexes.Rows | Where-Object TableName -eq $name)
  [void]$dictionary.AppendLine("## $name`n`n| Alan | SQL türü | NULL | Anahtar / özellik | Varsayılan |`n|---|---|---|---|---|")
  $fieldMetadata=@()
  [void]$mermaid.AppendLine("    $name {")
  foreach($field in $fields){
   $keys=@();if($field.IsPk){$keys+='PK'};if($field.IsFk){$keys+='FK'}
   $flags=$keys -join ', ';if($field.IsIdentity){$flags+=' IDENTITY'}
   $default=if($field.DefaultValue -is [DBNull]){''}else{([string]$field.DefaultValue).Replace('|','&#124;')}
   [void]$dictionary.AppendLine("| $($field.Name) | $($field.SqlType) | $(if($field.Nullable){'Evet'}else{'Hayır'}) | $flags | $default |")
   if($keys.Count -gt 0 -or $field.Name -in @('StudentNo','Name','Year','Month','Date','Start','End','From','Until','Role','State','Hours')){[void]$mermaid.AppendLine("        $($field.BaseType) $($field.Name) $($keys -join ', ')".TrimEnd())}
   $fieldMetadata+=@{name=[string]$field.Name;type=[string]$field.SqlType;pk=[bool]$field.IsPk;fk=[bool]$field.IsFk;nullable=[bool]$field.Nullable}
  }
  [void]$mermaid.AppendLine('    }')
  foreach($fk in $relations){[void]$dictionary.AppendLine("`nFK **$($fk.Name)**: $($fk.ChildColumn) → $($fk.Parent).$($fk.ParentColumn); silme: $($fk.DeleteAction); etkin: $(-not $fk.Disabled); doğrulanmış: $(-not $fk.NotTrusted).")}
  foreach($index in $tableIndexes){[void]$dictionary.AppendLine("`nİndeks **$($index.Name)** ($($index.Columns)); benzersiz: $([bool]$index.IsUnique).")}
  foreach($check in @($checks.Rows | Where-Object TableName -eq $name)){[void]$dictionary.AppendLine("`nCHECK **$($check.Name)**: ``$($check.Definition)``.")}
  [void]$dictionary.AppendLine()
  $metadata+=@{name=$name;columns=$fieldMetadata}
 }
 $names=@($tables.Rows | ForEach-Object name)
 $edges=@()
 foreach($fk in $foreign.Rows){if($fk.Child -notin $names -or $fk.Parent -notin $names){continue}
  $unique=@($indexes.Rows | Where-Object {$_.TableName -eq $fk.Child -and $_.IsUnique -and $_.Columns -eq $fk.ChildColumn}).Count -gt 0
  $parentCard=if($fk.Nullable){'o|'}else{'||'};$childCard=if($unique){'o|'}else{'o{'}
  [void]$mermaid.AppendLine("    $($fk.Parent) $parentCard--$childCard $($fk.Child) : $($fk.ChildColumn)")
  $edges+=@{parent=[string]$fk.Parent;child=[string]$fk.Child;column=[string]$fk.ChildColumn;nullable=[bool]$fk.Nullable;unique=$unique}
 }
 Set-Content (Join-Path $output 'veri-sozlugu.md') $dictionary.ToString() -Encoding utf8
 Set-Content (Join-Path $output 'er-diyagrami.mmd') $mermaid.ToString() -Encoding utf8
 @{database=$Database;tables=$metadata;relations=$edges} | ConvertTo-Json -Depth 8 | Set-Content (Join-Path $output 'sema-metadata.json') -Encoding utf8
 Write-Output "$($metadata.Count) tablo ve $($edges.Count) fiziksel FK veri sözlüğüne ve ER kaynağına aktarıldı."
}finally{$connection.Dispose()}
