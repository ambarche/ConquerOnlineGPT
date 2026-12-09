$ErrorActionPreference='Stop'
$b='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479'
$c="$b\SessionIntegration06-Client-20261209-162505"
$dest="$b\WORLD-INTEGRATION-03-AvailableMaps"
$expected='9BCDBC52BC6BB984CA6C01E78043501DCE7110770A6323F63948805BA2717A94'
if ((Get-FileHash "$dest\manifest.json" -Algorithm SHA256).Hash -ne $expected) { throw 'Manifest changed; verify content again' }
Set-Location -LiteralPath $c
& "$c\OpenConquer.Client.exe" --content-root "$dest\payload" 2>&1 | Tee-Object "$b\WORLD-INTEGRATION-03-Probe\Client-WorldEntry.log"
