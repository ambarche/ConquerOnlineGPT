[CmdletBinding()]
param()
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$repo='D:\CQ GPT\ConquerOnlineGPT-CP03'
$stage='D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client'
$status=Join-Path $repo 'docs\STATUS.md'
$receipt=Join-Path $repo 'docs\inventory\gate2-partA-step1-runtime-20261222.json'
if(Test-Path $receipt){throw 'Step 1 receipt exists; never repeat staging removal'}
$targets=@('msvcp60.dll','Microsoft.VC90.MFC\mfcm90.dll')
$rows=@()
foreach($rel in $targets){
  $f=Join-Path $stage $rel
  if(-not(Test-Path -LiteralPath $f -PathType Leaf)){throw "Required STAGED input missing: $rel"}
  $sha=(Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash
  $sig=Get-AuthenticodeSignature -LiteralPath $f
  $ver=(Get-Item -LiteralPath $f).VersionInfo.FileVersion
  $rows+=[pscustomobject]@{name=$rel;originalStagedPath=$f;beforeSHA256=$sha;beforeVersion=$ver;beforeSignature=[string]$sig.Status}
}
$alternates=@()
foreach($f in @('C:\Windows\SysWOW64\msvcp60.dll','C:\Windows\System32\msvcp60.dll')){
  if(Test-Path $f){
    $a=Get-AuthenticodeSignature -LiteralPath $f
    $alternates+=[pscustomobject]@{
      path=$f;version=(Get-Item $f).VersionInfo.FileVersion;status=[string]$a.Status;
      signer=if($a.SignerCertificate){$a.SignerCertificate.Subject}else{''};
      sha256=(Get-FileHash $f -Algorithm SHA256).Hash
    }
  }
}
if(@($alternates|Where-Object {$_.path -match 'SysWOW64' -and $_.status -eq 'Valid'}).Count -ne 1){
  throw 'No Valid x86-compatible Microsoft-signed msvcp60 alternative: refuse stage removal'
}
$mfc=@(Get-ChildItem 'C:\Windows\WinSxS' -Directory -Filter '*vc90.mfc*' -ErrorAction SilentlyContinue |
  ForEach-Object {Join-Path $_.FullName 'mfcm90.dll'} | Where-Object {Test-Path $_})
$mfcalts=@()
foreach($p in $mfc){
  $sig=Get-AuthenticodeSignature $p
  $mfcalts+=[pscustomobject]@{path=$p;version=(Get-Item $p).VersionInfo.FileVersion;
    status=[string]$sig.Status;signer=if($sig.SignerCertificate){$sig.SignerCertificate.Subject}else{''}}
}
foreach($rel in $targets){
  $f=Join-Path $stage $rel
  if(-not $f.StartsWith($stage+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Stage root violation'}
  Remove-Item -LiteralPath $f -Force
  if(Test-Path -LiteralPath $f){throw 'Staged-only deletion not applied'}
}
$report=[ordered]@{
 unit='PART A step1';stagedOnlyRemoval=@($rows);systemAlternatives=$alternates;
 mfc90SignedWinSxSAlternatives=$mfcalts;
 msvcp60SystemSignedConfirmed=$true;
 mfcm90ReplacementSignedConfirmed=@($mfcalts|Where-Object status -eq 'Valid').Count -gt 0;
 loaderResolution='UNVERIFIED: no Conquer.exe launch or activation-context runtime trace permitted in Part A';
 noOriginalModified=$true;noClientExecuted=$true;stageCopyRemovalComplete=$true
}
$report|ConvertTo-Json -Depth 6|Set-Content -LiteralPath $receipt -Encoding UTF8
$lines=[IO.File]::ReadAllLines($status)
if($lines.Count -ne 60 -or -not $lines[2].Contains('PART A IN PROGRESS')){throw 'STATUS gate drift'}
$lines[2]='2. PART A IN PROGRESS — step 1 staged msvcp60/mfcm90 copies removed; SysWOW64 msvcp60 Valid, mfcm90 signed SxS replacement and runtime DLL resolution UNVERIFIED. NEXT step 2 revoked DLL staged cleanup; no Part C.'
[IO.File]::WriteAllLines($status,$lines,(New-Object Text.UTF8Encoding($false)))
& git -C $repo add docs/STATUS.md docs/inventory/gate2-partA-step1-runtime-20261222.json scripts/Gate2-PartA-Step1.ps1
if($LASTEXITCODE){throw 'Git add failed'}
& git -C $repo diff --cached --check
if($LASTEXITCODE){throw 'Git whitespace check failed'}
& git -C $repo commit -m 'Part A step1 remove staged runtime copies; document signed system and MFC uncertainty'
if($LASTEXITCODE){throw 'Git commit failed'}
& git -C $repo push origin HEAD:main
if($LASTEXITCODE){throw 'Git push failed'}
'STEP1_CHECKPOINT='+(& git -C $repo rev-parse --short HEAD)
'STAGED_REMOVED=msvcp60.dll,mfcm90.dll SIGNED_MSVCP60=Valid SXS_MFC90=UNVERIFIED'
