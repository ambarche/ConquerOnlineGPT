$ErrorActionPreference='Stop'
$base='D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218'
$client=Join-Path $base 'Client'
$manifest=Join-Path $base 'original-client-manifest.txt'
if(-not(Test-Path $manifest)){throw 'Source manifest missing'}
$originalHash=(Get-FileHash $manifest -Algorithm SHA256).Hash
$exclude=@('Flash.ocx','GameInput.dll','GameRole.dll','ndCompress.dll','Microsoft.VC90.CRT\msvcm90.dll','Microsoft.VC90.MFC\mfcm90u.dll','mfc42.dll','tqwea.dll')
$exclusions=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
foreach($name in $exclude){$null=$exclusions.Add($name)}
$sourceLines=@(Get-Content $manifest)
$selected=New-Object 'System.Collections.Generic.List[string]'
$count=0
foreach($line in $sourceLines){
 if($line -notmatch '^[0-9A-F]{64}\|(.+)$'){throw 'Malformed previous manifest'}
 $rel=$Matches[1]
 if($exclusions.Contains($rel)){$count++;continue}
 $selected.Add($line)
}
if($count -ne $exclude.Count){throw "Cannot prove exact missing manifest entries ($count)"}
foreach($relative in $exclude){
 $f=Join-Path $client $relative
 if(-not(Test-Path -LiteralPath $f -PathType Leaf)){throw "Missing file before exclusion $relative"}
 Remove-Item -LiteralPath $f -Force -ErrorAction Stop
 'REMOVED_UNUSED_OR_BANNED='+$relative
}
$utf8=New-Object Text.UTF8Encoding($false)
[IO.File]::WriteAllText($manifest,([string]::Join([Environment]::NewLine,$selected)+[Environment]::NewLine),$utf8)
$files=@(Get-ChildItem -LiteralPath $client -Recurse -File)
if($files.Count -ne $selected.Count){throw "Manifest/file mismatch $($files.Count)/$($selected.Count)"}
if((Get-FileHash (Join-Path $client 'Conquer.exe') -Algorithm SHA256).Hash -ne '79065DABFE9160D3BC472E6551DB43851E53277C07ABF019A69D061CD91CD223'){throw 'Original entry pin not preserved'}
foreach($relative in @('-NewGeneration-.exe','CSV1Hook.dll','CSV3Hook.dll','Flash.ocx')){
 if(Test-Path -LiteralPath (Join-Path $client $relative)){throw "Banned path remains $relative"}
}
'INITIAL_MANIFEST_SHA256='+$originalHash
'FINAL_MANIFEST_SHA256='+(Get-FileHash $manifest -Algorithm SHA256).Hash
'FINAL_FILE_COUNT='+$files.Count
'NO_ORIGINAL_CLIENT_MODIFICATION'
