$ErrorActionPreference='Stop'
$cp='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$prior=Join-Path $cp 'Source-v8-OptionalLoopback-20261218'
$priorBuild=Join-Path $cp 'Build-v8-OptionalLoopback-20261218'
$src=Join-Path $cp 'Source-v9-AssistPinned-20261218'
$build=Join-Path $cp 'Build-v9-AssistPinned-20261218'
$stage='D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218'
$client=Join-Path $stage 'Client'
$pin='11971E631029049041E053D40337E5A80C3E09A13E5A57E681868E57D0BB8568'
$manifest=Join-Path $stage 'original-client-manifest.txt'
$reference='D:\CQ GPT\conqer clients\6090\Assist.dll'
if((Test-Path $src) -or (Test-Path $build)){throw 'V9 candidate exists, refusing overwrite'}
if((Get-FileHash (Join-Path $client 'Assist.dll') -Algorithm SHA256).Hash -ne $pin){throw 'Stage Assist hash mismatch'}
if((Get-FileHash $reference -Algorithm SHA256).Hash -ne $pin){throw '6090 Assist independent hash mismatch'}
$entry=Get-Content $manifest | Where-Object {$_ -eq "$pin|Assist.dll"}
if(@($entry).Count -ne 1){throw 'Staged manifest Assist digest is not exact'}
foreach($banned in @('CSV1Hook.dll','CSV3Hook.dll','-NewGeneration-.exe')){
 if(Test-Path (Join-Path $client $banned)){throw "Banned staged file: $banned"}
}
Copy-Item $prior $src -Recurse -Force
New-Item -ItemType Directory $build -Force|Out-Null
foreach($f in Get-ChildItem $priorBuild -File){
 if($f.Name -in @('ClassicEvolution.IntegratedLauncher.exe','launcher.lock','launcher-result.log','launch-native5987.log','new-generation-local.txt','original-client-manifest.txt')){continue}
 Copy-Item $f.FullName (Join-Path $build $f.Name) -Force
}
$p=Join-Path $src 'OriginalBaseline.cs'
$s=[IO.File]::ReadAllText($p)
$needle='        return result==0;'
if(([regex]::Matches($s,[regex]::Escape($needle))).Count -ne 1){throw 'Trust gate source drift'}
$replace=@'
        string fileName=Path.GetFileName(relative);
        if(String.Equals(fileName,"CSV1Hook.dll",StringComparison.OrdinalIgnoreCase) ||
           String.Equals(fileName,"CSV3Hook.dll",StringComparison.OrdinalIgnoreCase) ||
           String.Equals(fileName,"-NewGeneration-.exe",StringComparison.OrdinalIgnoreCase))
           return false;
        if(String.Equals(relative,"Assist.dll",StringComparison.OrdinalIgnoreCase))
           return result==unchecked((int)0x800B0100) &&
              Matches(path,"11971E631029049041E053D40337E5A80C3E09A13E5A57E681868E57D0BB8568");
        return result==0;
'@
$s=$s.Replace($needle,$replace.TrimEnd())
[IO.File]::WriteAllText($p,$s,(New-Object Text.UTF8Encoding($false)))
$p=Join-Path $src 'BlockedInstallationPins.cs'
$s=[IO.File]::ReadAllText($p)
$rx=[regex]'ManifestHash="[0-9A-F]{64}"'
if($rx.Matches($s).Count -ne 1){throw 'Manifest pin shape changed'}
$hash=(Get-FileHash $manifest -Algorithm SHA256).Hash
$s=$rx.Replace($s,'ManifestHash="'+$hash+'"',1)
[IO.File]::WriteAllText($p,$s,(New-Object Text.UTF8Encoding($false)))
Copy-Item $manifest (Join-Path $build 'original-client-manifest.txt')
[IO.File]::WriteAllText((Join-Path $build 'new-generation-local.txt'),$client+[Environment]::NewLine,(New-Object Text.UTF8Encoding($false)))
$p=Join-Path $src 'Launcher.rsp'
$s=[IO.File]::ReadAllText($p)
if(-not($s.Contains($prior) -and $s.Contains($priorBuild))){throw 'Build RSP mapping changed'}
$s=$s.Replace($prior,$src).Replace($priorBuild,$build)
[IO.File]::WriteAllText($p,$s,(New-Object Text.UTF8Encoding($false)))
& dotnet 'C:\Program Files\dotnet\sdk\9.0.321\Roslyn\bincore\csc.dll' ('@'+$p) 2>&1 | Set-Content (Join-Path $stage 'Assist-V9-Build.log')
if($LASTEXITCODE -ne 0){Get-Content (Join-Path $stage 'Assist-V9-Build.log') -Tail 4;throw 'V9 compile failed'}
$exe=Join-Path $build 'ClassicEvolution.IntegratedLauncher.exe'
if(-not(Test-Path $exe)){throw 'Built launcher missing'}
'V9_BUILD_SHA256='+(Get-FileHash $exe -Algorithm SHA256).Hash
'V9_MANIFEST_SHA256='+$hash
'PINNED_ASSIST_EXACT_ONLY'
'STAGE_IMMUTABLE'
'OTHER_UNSIGNED_NOT_ALLOWED'
