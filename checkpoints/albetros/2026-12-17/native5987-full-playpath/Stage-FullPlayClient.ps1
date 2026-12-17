$ErrorActionPreference='Stop'
$source='D:\CQ GPT\ClientCandidates\5987-Repair-Isolated-20261217\-NewGeneration-\-NewGeneration-'
$base='D:\CQ GPT\ClientCandidates\5987-FullPlayStage-20261217'
$dest=Join-Path $base 'Client'
$pinRoot='D:\CQ GPT\ClientCandidates\5987-PinnedStage-20261217'
$reference='D:\CQ GPT\ClientCandidates\5987-ArchiveReference\selected-reference\app\Conquer.exe'
$expected='79065DABFE9160D3BC472E6551DB43851E53277C07ABF019A69D061CD91CD223'
if(-not (Test-Path $source -PathType Container)){throw 'Isolated unpacked seed missing'}
if((Get-FileHash $reference -Algorithm SHA256).Hash -ne $expected){throw 'ArchiveReference pin failed'}
if(Test-Path $base){throw 'FullPlayStage exists: no overwrite'}
New-Item -ItemType Directory -Path $dest -Force|Out-Null
'COPY_FROM_ISOLATED_EXTRACT_ONLY; PRIMARY_CLIENT_NOT_READ'
& robocopy.exe $source $dest /E /XJ /COPY:DAT /DCOPY:DAT /R:0 /W:0 /NP /NFL /NDL /NJH /NJS
$rc=$LASTEXITCODE
if($rc -ge 8){throw "ROBOCOPY_FAIL=$rc"}
'ROBOCOPY_EXIT='+$rc
$overlay=@('Conquer.exe','Server.dat','version.dat','ini\common.ini','ini\emoneyShopV2.ini','ini\itemtype.dat','ini\ItemtypeSub.dat')
foreach($rel in $overlay){$from=if($rel -eq 'Conquer.exe'){$reference}else{Join-Path $pinRoot $rel};if(-not(Test-Path $from -PathType Leaf)){throw "Overlay source missing $rel"};$to=Join-Path $dest $rel;[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))|Out-Null;Copy-Item -LiteralPath $from -Destination $to -Force;if((Get-FileHash $from -Algorithm SHA256).Hash -ne (Get-FileHash $to -Algorithm SHA256).Hash){throw "Overlay mismatch $rel"}}
'OVERLAY_PINNED_FILES='+$overlay.Count
$manifest=Join-Path $base 'original-client-manifest.txt'
$utf8=New-Object System.Text.UTF8Encoding($false)
$writer=New-Object IO.StreamWriter($manifest,$false,$utf8)
$sha=[Security.Cryptography.SHA256]::Create()
$seen=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
$count=0
try{
 $all=@(Get-ChildItem -LiteralPath $dest -Recurse -File -Force -ErrorAction Stop | Sort-Object FullName)
 foreach($f in $all){
  if(($f.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0){throw "Unexpected reparse file: $($f.FullName)"}
  $relative=$f.FullName.Substring($dest.Length+1)
  if($relative -match '[\r\n|]' -or -not $seen.Add($relative)){throw 'Invalid/duplicate manifest entry'}
  $stream=[IO.File]::Open($f.FullName,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::Read)
  try{$digest=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','')}finally{$stream.Dispose()}
  $writer.WriteLine($digest+'|'+$relative)
  $count++
  if($count % 10000 -eq 0){'HASHED_FILES='+$count}
 }
}finally{$writer.Dispose();$sha.Dispose()}
'FULL_STAGE_COUNT='+$count
'FULL_STAGE_MANIFEST_SHA256='+(Get-FileHash $manifest -Algorithm SHA256).Hash
'FULL_STAGE_PINNED_ENTRY_SHA256='+(Get-FileHash (Join-Path $dest 'Conquer.exe') -Algorithm SHA256).Hash
'FULL_STAGE_ROOT='+$dest
'NOTE=WinSxS VC90 closure is OS-managed; not copied from OS.'
'CLIENT_NOT_EXECUTED'