$ErrorActionPreference='Stop'
$cp='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$src=Join-Path $cp 'Source-v9-AssistPinned-20261218'
$build=Join-Path $cp 'Build-v9-AssistPinned-20261218'
$stage='D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218'
$manifest=Join-Path $stage 'original-client-manifest.txt'
$p=Join-Path $src 'BlockedInstallationPins.cs'
if(-not(Test-Path $p)){throw 'Prepared source absent'}
$s=[IO.File]::ReadAllText($p)
$old='ManifestHash="7B540348E7895E1A4375CEF1CE59ACDA27BA2FC4541F56A9170CD"'
$rx=[regex]'ManifestHash="[0-9A-F]{64}"'
if($rx.Matches($s).Count -ne 2){throw 'Unexpected 2-manifest-pin shape'}
$hash=(Get-FileHash $manifest -Algorithm SHA256).Hash
$s=$rx.Replace($s,'ManifestHash="'+$hash+'"',1)
[IO.File]::WriteAllText($p,$s,(New-Object Text.UTF8Encoding($false)))
Copy-Item $manifest (Join-Path $build 'original-client-manifest.txt') -Force
$client=Join-Path $stage 'Client'
[IO.File]::WriteAllText((Join-Path $build 'new-generation-local.txt'),$client+[Environment]::NewLine,(New-Object Text.UTF8Encoding($false)))
$p=Join-Path $src 'Launcher.rsp'
$rsp=[IO.File]::ReadAllText($p)
$oldSrc=Join-Path $cp 'Source-v8-OptionalLoopback-20261218'
$oldBuild=Join-Path $cp 'Build-v8-OptionalLoopback-20261218'
if(-not($rsp.Contains($oldSrc) -and $rsp.Contains($oldBuild))){throw 'RSP expected v8 paths missing'}
$rsp=$rsp.Replace($oldSrc,$src).Replace($oldBuild,$build)
[IO.File]::WriteAllText($p,$rsp,(New-Object Text.UTF8Encoding($false)))
$log=Join-Path $stage 'Assist-V9-Build.log'
& dotnet 'C:\Program Files\dotnet\sdk\9.0.321\Roslyn\bincore\csc.dll' ('@'+$p) 2>&1|Set-Content $log
if($LASTEXITCODE){Get-Content $log -Tail 5;throw 'Launcher compilation failed'}
$exe=Join-Path $build 'ClassicEvolution.IntegratedLauncher.exe'
if(-not(Test-Path $exe)){throw 'Compiled launcher missing'}
'COMPILE=PASS'
'V9_BUILD_SHA256='+(Get-FileHash $exe -Algorithm SHA256).Hash
'MANIFEST_SHA256='+$hash
'OTHER_UNSIGNED=STRICT_REJECT'
