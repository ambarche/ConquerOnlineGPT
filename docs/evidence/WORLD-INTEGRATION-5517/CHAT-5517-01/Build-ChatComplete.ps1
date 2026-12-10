$ErrorActionPreference='Stop'
$b=$PSScriptRoot
$d='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\dotnet\dotnet.exe'
& $d 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\dotnet\sdk\10.0.403\Roslyn\bincore\csc.dll' "@$b\ChatCompleteServer\Game.rsp" 2>&1 | Tee-Object "$b\ChatCompleteServer\Build.log"
if($LASTEXITCODE -ne 0){throw 'Game compile failed'}
Push-Location "$b\Source"
try {
& $d format whitespace 'src\OpenConquer.Client\OpenConquer.Client.csproj' --no-restore --include 'src\OpenConquer.Client\World\WorldServicesView.cs'
if($LASTEXITCODE -ne 0){throw 'Format failed'}
& $d build 'src\OpenConquer.Client\OpenConquer.Client.csproj' -c Release --no-restore '-p:OpenConquerCatalogAuthorityFile=D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\REUSE-MOVEMENT-09\StableRealm\Public\authority.json' "-p:ClassicChatArtworkRoot=$b\ChatHudAssets" 2>&1 | Tee-Object "$b\ChatCompleteClientBuild.log"
if($LASTEXITCODE -ne 0){throw 'Client compile failed'}
} finally {Pop-Location}
