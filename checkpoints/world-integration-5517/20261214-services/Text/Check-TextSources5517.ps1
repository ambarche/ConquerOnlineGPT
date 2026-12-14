$ErrorActionPreference='Stop'
$w=$PSScriptRoot
$base=Split-Path $w
$enc=[Text.UTF8Encoding]::new($false)
function HashText([string]$file) {
    $s=[IO.File]::ReadAllText($file).Replace([string][char]13,'').TrimEnd([char]10)+[char]10
    $hash=[Security.Cryptography.SHA256]::Create()
    try { [BitConverter]::ToString($hash.ComputeHash($enc.GetBytes($s))).Replace('-','') } finally { $hash.Dispose() }
}
if ((HashText "$w\LabelsToText.json") -ne '5754c6fe34c1e9991f40eb39ce86e18cebcc35ea58b0201be4aae3cf49d447be' -or
    (HashText "$w\LabelsToText.patch") -ne '2ffba44c7bae5ad9ae8f578547598fe46440797fe835cadb7882d975d4688557') {throw 'Combined source artifact mismatch'}
$rows=Get-Content "$w\LabelsToText.json" -Raw | ConvertFrom-Json
foreach($m in $rows) {
    $root=if ($m.path.StartsWith('Source/')){$base}else{$w}
    $file=Join-Path $root $m.path
    if((HashText $file) -ne $m.after){throw "Source mismatch $file"}
    "SOURCE_PASS $($m.path) $($m.after)"
}
$verified=0
foreach($entry in @(
  @{Folder='Integrated5517-20261214C';Slices=@('LabelBounds','LabelProbe','LabelTiming','LabelBody')},
  @{Folder='Integrated5517-20261214D';Slices=@('ModelCenters')},
  @{Folder='Integrated5517-20261214E';Slices=@('WorldText','TextProbe')}
)){
  $dir=Join-Path $base $entry.Folder
  foreach($name in $entry.Slices) {
    foreach($m in (Get-Content "$dir\$name.json" -Raw |ConvertFrom-Json)) {
      if($m.path.Contains('..') -or $m.path -notmatch '^(Source/src/OpenConquer.Client/|ProbeProject/|Input/)[a-zA-Z0-9./_]+$'){throw 'Unexpected file'}
      $backup=Join-Path "$dir\Before\$name" $m.path
      if((HashText $backup) -ne $m.before){throw "Backup mismatch $backup"}
      $verified++
    }
  }
}
"BACKUPS_PASS count=$verified CURRENT=$($rows.Count)"
