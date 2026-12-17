$ErrorActionPreference='Stop'
$cp='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$stage='D:\CQ GPT\ClientCandidates\5987-FullPlayStage-20261217'
$root=Join-Path $stage 'Client'
$manifest=Join-Path $stage 'original-client-manifest.txt'
$prevSrc=Join-Path $cp 'Source-v5-Pinned5987'
$src=Join-Path $cp 'Source-v6-FullPlay-20261217'
$prevBuild=Join-Path $cp 'Build-v5-Pinned5987'
$build=Join-Path $cp 'Build-v6-FullPlay-20261217'
$rollback=Join-Path $cp 'Build-v5-Recovery'
if(-not(Test-Path $manifest -PathType Leaf) -or (Get-Item $manifest).Length -lt 2000000){throw 'Full manifest not yet completed'}
if(-not(Test-Path $root -PathType Container) -or -not(Test-Path (Join-Path $root 'Server.dat'))){throw 'Full stage unavailable'}
if(Test-Path $src){throw 'Source-v6-FullPlay exists; do not overwrite'}
if(Test-Path $build){throw 'Build-v6-FullPlay exists; do not overwrite'}
if((Get-FileHash (Join-Path $root 'Conquer.exe') -Algorithm SHA256).Hash -ne '79065DABFE9160D3BC472E6551DB43851E53277C07ABF019A69D061CD91CD223'){throw 'Staged executable pin mismatch'}
$rollbackHash=(Get-FileHash (Join-Path $rollback 'ClassicEvolution.IntegratedLauncher.exe') -Algorithm SHA256).Hash
Copy-Item -LiteralPath $prevSrc -Destination $src -Recurse -Force
New-Item -ItemType Directory -Path $build -Force|Out-Null
foreach($f in Get-ChildItem -LiteralPath $rollback -File){
 if($f.Name -in @('ClassicEvolution.IntegratedLauncher.exe','launcher.lock','launcher-result.log','launch-native5987.log','new-generation-local.txt','original-client-manifest.txt')){continue}
 Copy-Item -LiteralPath $f.FullName -Destination (Join-Path $build $f.Name)
}
Copy-Item -LiteralPath $manifest -Destination (Join-Path $build 'original-client-manifest.txt')
[IO.File]::WriteAllText((Join-Path $build 'new-generation-local.txt'),$root+[Environment]::NewLine,(New-Object Text.UTF8Encoding($false)))
$manifestHash=(Get-FileHash $manifest -Algorithm SHA256).Hash
$p=Join-Path $src 'BlockedInstallationPins.cs';$s=[IO.File]::ReadAllText($p)
$rx=[regex]'ManifestHash="[0-9A-F]{64}"'
if($rx.Matches($s).Count -lt 1 -or -not $s.Contains('EndpointConfiguration=""')){throw 'Pins source drift'}
$s=$rx.Replace($s,('ManifestHash="'+$manifestHash+'"'),1).Replace('EndpointConfiguration=""','EndpointConfiguration="Server.dat"')
[IO.File]::WriteAllText($p,$s,(New-Object Text.UTF8Encoding($false)))
$p=Join-Path $src 'NewGenerationProfile.cs';$s=[IO.File]::ReadAllText($p)
$s=$s.Replace('// The signed launcher declares a publisher-supported config that was','// The owner-selected archived Server.dat is byte-pinned; its encoded endpoint')
$s=$s.Replace('// independently qualified for these endpoints. The existing manifest','// mapping remains UNVERIFIED. The existing manifest')
[IO.File]::WriteAllText($p,$s,(New-Object Text.UTF8Encoding($false)))
$p=Join-Path $src 'Launcher.cs';$s=[IO.File]::ReadAllText($p)
$a='Require(args.Length==0,"Unsupported arguments.");';$b='bool autoStartStored=args.Length==1&&args[0]=="--cp03-start-stored"; Require(args.Length==0||autoStartStored,"Unsupported arguments.");'
if(-not $s.Contains($a) -or -not $s.Contains('InstallIntegratedServerControls(form,status,verify,play,check);')){throw 'Launcher source drift'}
$s=$s.Replace($a,$b).Replace('InstallIntegratedServerControls(form,status,verify,play,check);','InstallIntegratedServerControls(form,status,verify,play,check,autoStartStored);')
[IO.File]::WriteAllText($p,$s,(New-Object Text.UTF8Encoding($false)))
$p=Join-Path $src 'IntegratedAlbetrosLifecycle.cs';$s=[IO.File]::ReadAllText($p)
foreach($needle in @('Button play, Action check)','if(MessageBox.Show(form,','        timer.Start();')){
 if(-not $s.Contains($needle)){throw "Integrated lifecycle source drift: $needle"}
}
$s=$s.Replace('Button play, Action check)','Button play, Action check, bool autoStartStored)')
$s=$s.Replace('if(MessageBox.Show(form,','if(!autoStartStored && MessageBox.Show(form,')
$s=$s.Replace('        timer.Start();','        if(autoStartStored) form.Shown+=delegate {form.BeginInvoke(new Action(delegate {start.PerformClick();}));};'+[Environment]::NewLine+'        timer.Start();')
[IO.File]::WriteAllText($p,$s,(New-Object Text.UTF8Encoding($false)))
$p=Join-Path $src 'Launcher.rsp';$s=[IO.File]::ReadAllText($p)
if(-not $s.Contains($prevSrc) -or -not $s.Contains($prevBuild)){throw 'Launcher rsp source drift'}
$s=$s.Replace($prevSrc,$src).Replace($prevBuild,$build)
[IO.File]::WriteAllText($p,$s,(New-Object Text.UTF8Encoding($false)))
& dotnet 'C:\Program Files\dotnet\sdk\9.0.321\Roslyn\bincore\csc.dll' ('@'+$p)
if($LASTEXITCODE -ne 0){throw "Build failed $LASTEXITCODE"}
$produced=Join-Path $build 'ClassicEvolution.IntegratedLauncher.exe'
if(-not(Test-Path $produced)){throw 'No launcher build produced'}
if((Get-FileHash (Join-Path $rollback 'ClassicEvolution.IntegratedLauncher.exe') -Algorithm SHA256).Hash -ne $rollbackHash){throw 'Rollback build changed'}
'V6_LAUNCHER_SHA256='+(Get-FileHash $produced -Algorithm SHA256).Hash
'V6_MANIFEST_SHA256='+$manifestHash
'ROLLBACK_SHA256='+$rollbackHash
'V6_BUILD_PASS'
'DPAPI_NONINTERACTIVE_MODE=--cp03-start-stored'
'Server.dat pinned, native endpoint layout UNVERIFIED'