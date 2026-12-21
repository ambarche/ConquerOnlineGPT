[CmdletBinding()]
param()
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$root='D:\CQ GPT\conqer clients\-NewGeneration-'
$repo='D:\CQ GPT\ConquerOnlineGPT-CP03'
$signTool='C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\signtool.exe'
if(-not(Test-Path -LiteralPath $signTool)){throw 'Windows SDK signtool missing'}
$names=@('Chat.dll','GameData.dll','NdSafeDll.dll','RoleView.dll','Conquer.exe')
$report=@()
foreach($name in $names){
    $path=Join-Path $root $name
    if(-not(Test-Path -LiteralPath $path)){throw "Trust input missing: $name"}
    $oldPreference=$ErrorActionPreference; $ErrorActionPreference="Continue"; try { $logLines=@(& $signTool verify /pa /all /v $path 2>&1 | ForEach-Object { [string]$_ }) } finally { $ErrorActionPreference=$oldPreference }
    $exitCode=$LASTEXITCODE
    $detail=@($logLines | Where-Object {$_ -match 'SignTool Error|Successfully verified|verified:|No signature|certificate chain|hash|digest|expired'} | Select-Object -Last 5)
    $signature=Get-AuthenticodeSignature -LiteralPath $path
    $report+=[pscustomobject][ordered]@{
       file=$name
       verifyExit=$exitCode
       authenticodeStatus=[string]$signature.Status
       signer=if($signature.SignerCertificate){$signature.SignerCertificate.Subject}else{''}
       sha256=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
       diagnostic=@($detail)
       digestIntactProven=($exitCode -eq 0 -and [string]$signature.Status -eq 'Valid')
    }
}
$log='D:\CQ GPT\ConquerOnlineGPT-CP03\docs\inventory\cp03-signtool-batch-20261222.json'
$report|ConvertTo-Json -Depth 5|Set-Content -LiteralPath $log -Encoding UTF8
foreach($row in $report){
    Write-Output ("{0}: signtool={1} authenticode={2} digestProven={3}" -f $row.file,$row.verifyExit,$row.authenticodeStatus,$row.digestIntactProven)
}
Write-Output ('EVIDENCE='+$log)
