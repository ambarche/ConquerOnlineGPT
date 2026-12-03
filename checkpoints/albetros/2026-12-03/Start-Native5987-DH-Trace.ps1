$ErrorActionPreference='Stop'
$base=Split-Path -Parent $MyInvocation.MyCommand.Path
$client='D:\CQ GPT\conqer clients\-NewGeneration-\Conquer.exe'
$pin='2108607E86735C49F5FEA050F045A2373C9F9038762AC8499DA4702F98978916'
if((Get-FileHash -LiteralPath $client).Hash -ne $pin){throw 'Client executable hash mismatch.'}
$matches=@(Get-Process -Name Conquer -ErrorAction SilentlyContinue | Where-Object {$_.Path -eq $client})
if($matches.Count -ne 1){throw 'Open exactly one NewGeneration client first. Do not log in until the debugger is attached.'}
$pkg=Get-AppxPackage -Name Microsoft.WinDbg | Select-Object -First 1
if(!$pkg){throw 'WinDbg package not installed.'}
$cdb=Join-Path $pkg.InstallLocation 'x86\cdb.exe'
if(!(Test-Path -LiteralPath $cdb)){throw 'x86 debugger unavailable.'}
$script=Join-Path $base 'Native5987-DH-Trace.cdb'
$log=Join-Path $base ('native-dh-trace-'+(Get-Date -Format yyyyMMdd-HHmmss)+'.log')
Write-Host 'Attaching to pinned local client. Retry test1 on Champions_EU once trace starts.'
Write-Host 'If the debugger stops unexpectedly, use qd to detach; do not use q (terminates client).'
& $cdb -p $matches[0].Id -cf $script -logo $log
Write-Host "Trace file: $log"
