$ErrorActionPreference='Stop'
$root='D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client'
$dest='D:\CQ GPT\ClientCandidates\5987-ArchiveReference\StaticEvidence-20261218\V10-StagedPE.json'
$allowed=@('.exe','.dll','.ocx','.drv','.sys','.ax','.cpl','.scr')
$files=@(Get-ChildItem -LiteralPath $root -Recurse -File | Where-Object {$_.Extension.ToLowerInvariant() -in $allowed})
$rows=@(foreach($f in $files){
 $sig=Get-AuthenticodeSignature -LiteralPath $f.FullName
 [pscustomobject]@{Relative=$f.FullName.Substring($root.Length+1);SHA256=(Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash;Size=$f.Length;Status=$sig.Status.ToString()}
})
[IO.File]::WriteAllText($dest,($rows|ConvertTo-Json -Depth 5),(New-Object Text.UTF8Encoding($false)))
'PE_SCANNED='+$rows.Count
'NOTSIGNED='+@($rows |Where-Object Status -eq 'NotSigned').Count
'SIGNED_UNKNOWN='+@($rows |Where-Object Status -eq 'UnknownError').Count
