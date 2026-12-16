# CP03 v4: preserve the accepted v3 Game and compile only the isolated Login,
# launcher and local account tool. Never start the server or modify MySQL here.
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$root='D:\CQ GPT'
$repo=Split-Path -Parent $PSScriptRoot
$session=Join-Path $root 'Albetros-Validation\SessionIntegration-20261209'
$work=Join-Path $session 'LauncherCandidate\CP03'
$v3=Join-Path $work 'Runtime-v3'
$login=Join-Path $work 'Runtime-v4\Login'
$source=Join-Path $work 'Source-v4'
$build=Join-Path $work 'Build-v4'
$tool=Join-Path $work 'AccountTool-v4'
$compiler='F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe'
$security='C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8\System.Security.dll'
$helper=Join-Path $PSScriptRoot 'Cp03LocalGameCredential.cs'
$account=Join-Path $PSScriptRoot 'Cp03TestAccount.cs'
$utf=New-Object Text.UTF8Encoding($false)
function Hash($p){if(!(Test-Path -LiteralPath $p -PathType Leaf)){throw 'BUILD_INPUT_MISSING'};(Get-FileHash -LiteralPath $p).Hash}
function Pin($p,$h){if((Hash $p) -ne $h){throw 'BUILD_INPUT_HASH_MISMATCH'}}
function Exact($t,$a,$b){if([regex]::Matches($t,[regex]::Escape($a)).Count -ne 1){throw 'BUILD_SOURCE_CONTRACT_CHANGED'};$t.Replace($a,$b)}
function Compile($argsList,$code){
    $messages=& $compiler @argsList 2>&1
    if($LASTEXITCODE -ne 0){$messages|Select-Object -Last 8|Write-Host;throw $code}
}
function CopyPinned($from,$to){
    if((Get-Item -LiteralPath $from).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'BUILD_INPUT_REPARSE_POINT'}
    if(Test-Path -LiteralPath $to){
        if((Hash $from) -ne (Hash $to)){throw 'STAGED_FILE_MISMATCH'}
    }else{Copy-Item -LiteralPath $from -Destination $to}
    Pin $to (Hash $from)
}
if(@(Get-CimInstance Win32_Process -Filter "Name='Albetros.Game.exe' OR Name='Albetros.Login.exe' OR Name='ClassicEvolution.IntegratedLauncher.exe'").Count){throw 'SERVER_PROCESS_PRESENT'}
Pin $compiler 'CF32CB7E8E5691B962E1B6F92B03D87409DD9E7AFBED71C5BF77B8203CC56EE1'
Pin $security 'C867EE14FEF732C5803C67A5A00797EF62080B29CE71F6FB14E1AF325C8D2A3D'
$accepted=Get-Content -LiteralPath (Join-Path $repo 'checkpoints\albetros\2026-12-16\CP03-StartStopAcceptance.json') -Raw|ConvertFrom-Json
if($accepted.Start -ne 'PASS' -or $accepted.Stop -ne 'PASS'){throw 'V3_ACCEPTANCE_MISSING'}
Pin (Join-Path $v3 'Game\Albetros.Game.exe') $accepted.Pins.GameSHA256
Pin (Join-Path $v3 'Login\Albetros.Game.exe') $accepted.Pins.GameSHA256
Pin (Join-Path $v3 'Login\Albetros.Login.exe') $accepted.Pins.LoginSHA256
Pin (Join-Path $v3 'Game\MySqlHandler.dll') $accepted.Pins.HandlerSHA256
Pin (Join-Path $v3 'Login\MySqlHandler.dll') $accepted.Pins.HandlerSHA256
Pin (Join-Path $work 'Build-v3\ClassicEvolution.IntegratedLauncher.exe') $accepted.Pins.LauncherSHA256
Pin (Join-Path $v3 'Game\MySql.Data.dll') '5A2B1859C64F4DB13705705E97F8437556C354A1C5FFD58A1CAFBCB56B22F347'
foreach($d in @($login,$source,$build,$tool)){
    $null=New-Item -ItemType Directory -Force -Path $d
    if((Get-Item -LiteralPath $d).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'STAGE_REPARSE_POINT'}
}
$manifest=Get-Content -LiteralPath (Join-Path $session 'SessionBuildInputs.json') -Raw|ConvertFrom-Json
foreach($row in $manifest.Rows|Where-Object {$_.Role -eq 'Login' -and $_.Kind -ne 'GeneratedGameReference'}){Pin $row.LocalPath $row.ExpectedSHA256}
# Staged Login contains no copied passwords, no private files, no logs.
foreach($f in Get-ChildItem -LiteralPath (Join-Path $v3 'Login') -File){
    if($f.Name -eq 'Albetros.Login.exe'){continue}
    if($f.Name -match '^(?:[^\\]+\.(?:dll|cfg|xml|config)|Albetros\.Game\.exe)$'){
        CopyPinned $f.FullName (Join-Path $login $f.Name)
    }
}
Pin (Join-Path $login 'cp03-db-scope.cfg') '1B85754AC0810947734286858E75C7636DAFC443C50935487CFA2C638C37F1E2'
$originalLogin=Join-Path $session 'MergedSource\Albetros.Login\LoginServer.cs'
Pin $originalLogin 'D8E3A77F92B8D567AA9E9A06B96E9BF59712147C588CAAFC9B9554F71180087E'
$t=[IO.File]::ReadAllText($originalLogin)
$t=Exact $t 'return account != null && account.UID != 0 &&' 'return account != null && account.UID != 0 && !Cp03LocalGameCredential.IsTestAccount(account.Username) && !Cp03LocalGameCredential.IsMarker(account.Password) &&'
$old='GetAsciiPassword(account.Password)'
if([regex]::Matches($t,[regex]::Escape($old)).Count -ne 2){throw 'NATIVE_PASSWORD_SOURCE_CONTRACT_CHANGED'}
$t=$t.Replace($old,'GetAsciiPassword(Cp03LocalGameCredential.ResolveNative(account.Username, account.Password, account.UID, (uint)account.Permission, AppDomain.CurrentDomain.BaseDirectory, Environment.GetEnvironmentVariable("ALBETROS_LOCAL_DB_CONNECTION")))')
$loginSource=Join-Path $source 'LoginServer.cs'
[IO.File]::WriteAllText($loginSource,$t,$utf)
$loginExe=Join-Path $login 'Albetros.Login.exe'
$rsp=@(foreach($line in Get-Content -LiteralPath (Join-Path $session 'Login.rsp') -TotalCount 300){
    if($line.StartsWith('/out:')){'/out:"'+$loginExe+'"'}
    elseif($line -eq ('"'+$originalLogin+'"')){'"'+$loginSource+'"'}
    elseif($line -match '^/reference:".+\\Build\\Albetros\.Game\.exe"$'){'/reference:"'+(Join-Path $v3 'Game\Albetros.Game.exe')+'"'}
    elseif($line -match '^/reference:".+\\MySqlHandler\.dll"$'){'/reference:"'+(Join-Path $v3 'Login\MySqlHandler.dll')+'"'}
    else{$line}
})+@('/reference:"'+$security+'"','"'+$helper+'"')
$rp=Join-Path $build 'Login.rsp'
[IO.File]::WriteAllLines($rp,[string[]]$rsp,$utf)
Compile @('/noconfig',('@'+$rp)) 'LOGIN_V4_BUILD_FAILED'
$loginHash=Hash $loginExe
$sourceV3=Join-Path $work 'Source-v3'
$launcherSourceHashes=[ordered]@{}
$launcherNames=@('Launcher.cs','IntegratedAlbetrosLifecycle.cs','OriginalBaseline.cs','NewGenerationProfile.cs','NewGenerationInstallation.cs','OriginalRepair.cs','BoundPort.cs','PrivateEndpoint.cs','BlockedInstallationPins.cs','Program.Native5987.cs','Cp03Smoke.cs')
foreach($name in $launcherNames){
    $from=Join-Path $sourceV3 $name
    $launcherSourceHashes[$name]=Hash $from
    [IO.File]::WriteAllText((Join-Path $source $name),[IO.File]::ReadAllText($from),$utf)
}
$p=Join-Path $source 'Program.Native5987.cs'
$t=[IO.File]::ReadAllText($p)
$t=Exact $t 'static string Dir(string role){return Path.Combine(Runtime,role);}' ('static string Dir(string role){return role=="Login"?@"'+$login+'":Path.Combine(Runtime,role);}')
$t=Exact $t ([string]$accepted.Pins.LoginSHA256) $loginHash
[IO.File]::WriteAllText($p,$t,$utf)
$launcher=Join-Path $build 'ClassicEvolution.IntegratedLauncher.exe'
$rsp=@(foreach($line in Get-Content -LiteralPath (Join-Path $work 'Launcher-v2.rsp') -TotalCount 100){
    if($line.StartsWith('/out:')){'/out:"'+$launcher+'"'}
    elseif($line.StartsWith('"'+$sourceV3+'\')){$line.Replace($sourceV3+'\',$source+'\')}
    elseif($line -match '^/reference:"(.+)"$'){
        $path=$Matches[1];$rows=@($manifest.Rows|Where-Object {$_.LocalPath -eq $path -and $_.Kind -eq 'Reference'})
        if(!$rows.Count){throw 'LAUNCHER_REFERENCE_NOT_PINNED'}
        foreach($row in $rows){Pin $path $row.ExpectedSHA256}
        $line
    }else{$line}
})
$rp=Join-Path $build 'Launcher.rsp'
[IO.File]::WriteAllLines($rp,[string[]]$rsp,$utf)
Compile @('/noconfig',('@'+$rp)) 'LAUNCHER_V4_BUILD_FAILED'
foreach($dll in Get-ChildItem -LiteralPath (Join-Path $work 'Build-v3') -File -Filter '*.dll'){
    CopyPinned $dll.FullName (Join-Path $build $dll.Name)
}
CopyPinned (Join-Path $work 'Build-v3\ClassicEvolution.IntegratedLauncher.exe.config') ($launcher+'.config')
foreach($dll in Get-ChildItem -LiteralPath (Join-Path $v3 'Game') -File -Filter '*.dll'){
    CopyPinned $dll.FullName (Join-Path $tool $dll.Name)
}
$refs=@()
foreach($name in 'mscorlib.dll','System.dll','System.Core.dll','System.Data.dll'){
    $row=@($manifest.Rows|Where-Object {$_.Role -eq 'Game' -and $_.Kind -eq 'Reference' -and [IO.Path]::GetFileName($_.LocalPath) -eq $name})
    if($row.Count -ne 1){throw 'ACCOUNT_REFERENCE_NOT_PINNED'}
    Pin $row[0].LocalPath $row[0].ExpectedSHA256
    $refs+=('/reference:'+$row[0].LocalPath)
}
$exe=Join-Path $tool 'Cp03TestAccount.exe'
Compile (@('/noconfig','/nostdlib+','/target:exe','/platform:x86','/deterministic+',('/out:'+$exe),('/reference:'+(Join-Path $tool 'MySql.Data.dll')),('/reference:'+$security))+$refs+@($helper,$account)) 'ACCOUNT_TOOL_BUILD_FAILED'
CopyPinned (Join-Path $v3 'Game\Albetros.Game.exe.config') ($exe+'.config')
$check=& $exe --self-test
if($LASTEXITCODE -ne 0 -or ($check -join '') -ne 'ACCOUNT_POLICY_FIXTURE_PASS:14'){Write-Host ($check -join ' ');throw 'ACCOUNT_DPAPI_FIXTURE_FAILED'}
$result=[ordered]@{Status='PASS';Build='PASS';Fixture='PASS:14';GameReused=$true;GameSHA256=[string]$accepted.Pins.GameSHA256;LoginSHA256=$loginHash;LauncherSHA256=(Hash $launcher);ToolSHA256=(Hash $exe);HelperSHA256=(Hash $helper);AccountSourceSHA256=(Hash $account);BuildScriptSHA256=(Hash $PSCommandPath);LauncherV3SourceHashes=$launcherSourceHashes;Runtime='UNVERIFIED';Provision='NOT_RUN';Play='UNVERIFIED'}
[IO.File]::WriteAllText((Join-Path $work 'account-v4-build.json'),($result|ConvertTo-Json -Depth 4),$utf)
[pscustomobject]$result
