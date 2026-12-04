param([ValidateSet('Test','Restore')][string]$Mode='Test',[switch]$CheckOnly)
$ErrorActionPreference='Stop'
$p='D:\CQ GPT\conqer clients\-NewGeneration-\ini\Info.ini'
$backup=$p+'.before-away30-test-20261204'
$normal='9A8B962F947174EE93260F533D35FD3A9855F772310DD732BED54BEA54F152BA'
$test='D24BCA6C8E1B826D69417551975CD8BF85F17555650259EBBB70F2C90932CB80'
if((Get-FileHash -LiteralPath $backup).Hash -ne $normal){throw 'Backup hash mismatch'}
$current=(Get-FileHash -LiteralPath $p).Hash
if($current -ne $normal -and $current -ne $test){throw 'Unexpected Info.ini; no overwrite'}
$enc=[Text.Encoding]::GetEncoding(28591)
$original=[IO.File]::ReadAllBytes($backup)
if($Mode -eq 'Test'){
  $t=$enc.GetString($original)
  $rx='(?m)^(\[TempLeave\]\r?\nTimeMilliSec=)900000(?=\r?$)'
  if([regex]::Matches($t,$rx).Count -ne 1){throw 'Idle section mismatch'}
  $bytes=$enc.GetBytes([regex]::Replace($t,$rx,'130000'))
  $target=$test
  $ms=30000
}else{
  $bytes=$original
  $target=$normal
  $ms=900000
}
$sha=[Security.Cryptography.SHA256]::Create()
if([BitConverter]::ToString($sha.ComputeHash($bytes)).Replace('-','') -ne $target){throw 'Candidate hash mismatch'}
if($CheckOnly){Write-Output "AWAY_CONFIG_PRECHECK_PASS timeout_ms=$ms";exit 0}
if(Get-Process -Name Conquer -ErrorAction SilentlyContinue){throw 'Close all Conquer clients normally first'}
if($current -ne $target){
  if((Get-FileHash -LiteralPath $p).Hash -ne $current){throw 'Info.ini changed during preflight'}
  $tmp=$p+'.away-test.tmp'
  if(Test-Path -LiteralPath $tmp){throw 'Unexpected temporary file'}
  try{
    [IO.File]::WriteAllBytes($tmp,$bytes)
    $swap=$p+'.away-test.swap'
    if(Test-Path -LiteralPath $swap){throw 'Unexpected swap backup'}
    [IO.File]::Replace($tmp,$p,$swap)
    if((Get-FileHash -LiteralPath $p).Hash -ne $target){throw 'Replacement hash mismatch; swap retained'}
    Remove-Item -LiteralPath $swap
  }finally{if(Test-Path -LiteralPath $tmp){Remove-Item -LiteralPath $tmp}}
}
if((Get-FileHash -LiteralPath $p).Hash -ne $target){throw 'Final hash mismatch'}
Write-Output "AWAY_CONFIG_PASS timeout_ms=$ms"
