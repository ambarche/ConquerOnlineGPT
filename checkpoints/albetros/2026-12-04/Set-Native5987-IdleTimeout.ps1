param([switch]$CheckOnly)
$ErrorActionPreference='Stop'
$p='D:\CQ GPT\conqer clients\-NewGeneration-\ini\Info.ini'
$expected='87068D15BFEF9814785C44D08A371B3FBB56C1E811EFAD92491773636A9E26F4'
$encoding=[Text.Encoding]::GetEncoding(28591)
$original=[IO.File]::ReadAllBytes($p)
$text=$encoding.GetString($original)
$nl=[Environment]::NewLine
$suffix=[Text.Encoding]::ASCII.GetBytes($nl+'[TempLeave]'+$nl+'TimeMilliSec=900000'+$nl)
$backup=$p+'.before-native5987-idle-20261204'
if(Test-Path -LiteralPath $backup){
 if((Get-FileHash -LiteralPath $backup).Hash -ne $expected){throw 'Unexpected backup hash'}
 $expectedBytes=[byte[]]([IO.File]::ReadAllBytes($backup)+$suffix)
 if([Convert]::ToBase64String($original) -eq [Convert]::ToBase64String($expectedBytes)){Write-Output 'NATIVE_IDLE_CONFIG_ALREADY_APPLIED';exit 0}
 throw 'Unexpected client config; not overwritten'
}
if((Get-FileHash -LiteralPath $p).Hash -ne $expected -or $text -match '(?im)^\s*\[TempLeave\]\s*$'){throw 'Client config changed; no modification'}
if($CheckOnly){Write-Output 'NATIVE_IDLE_CONFIG_PRECHECK_PASS';exit 0}
if(Get-Process -Name Conquer -ErrorAction SilentlyContinue){throw 'Close Conquer normally before changing its client config'}
Copy-Item -LiteralPath $p -Destination $backup
[IO.File]::WriteAllBytes($p,[byte[]]($original+$suffix))
$actual=[IO.File]::ReadAllBytes($p)
if([Convert]::ToBase64String($actual) -ne [Convert]::ToBase64String([byte[]]($original+$suffix))){throw 'Client config verification failed'}
Write-Output 'NATIVE_IDLE_CONFIG_APPLIED timeout_ms=900000'
