$ErrorActionPreference='Stop'
$b=$PSScriptRoot
$stage=Join-Path $b 'ChatControlsResumeServer'
$fixture=Join-Path $b 'ChatSocketFixture'
$runtime='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517\IsolatedRuntime-CHAT-INTEGRATED-QA\Albetros.Game\bin\Debug'
New-Item -ItemType Directory $fixture -Force | Out-Null
Get-ChildItem -LiteralPath $runtime -File -Filter '*.dll' | Where-Object Name -notmatch '^(mscorlib|System(\..*)?|Microsoft.CSharp)\.dll$' | Copy-Item -Destination $fixture
Copy-Item -LiteralPath "$stage\Build\Albetros.Game.exe" -Destination $fixture -Force
$rsp=@('/nostdlib+','/langversion:7.3','/platform:x86','/target:exe',('/out:"'+$fixture+'\ChatSocketFixture.exe"'))
$rsp+=Get-Content "$stage\Game.rsp" | Where-Object {$_ -like '/reference:*'}
$rsp+='/reference:"'+$fixture+'\Albetros.Game.exe"'
$rsp+='"'+$b+'\ChatSocketFixture.cs"'
[IO.File]::WriteAllLines("$fixture\Fixture.rsp",[string[]]$rsp,[Text.UTF8Encoding]::new($false))
$d='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\dotnet\dotnet.exe'
$csc='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\dotnet\sdk\10.0.403\Roslyn\bincore\csc.dll'
& $d $csc "@$fixture\Fixture.rsp" 2>&1 | Tee-Object "$b\ChatSocketFixtureBuild.log"
if($LASTEXITCODE -ne 0){throw 'fixture compile failed'}
Push-Location $fixture
try{& "$fixture\ChatSocketFixture.exe" 2>&1 | Tee-Object "$b\ChatSocketFixture.log";if($LASTEXITCODE -ne 0){throw 'fixture failed'}}finally{Pop-Location}
