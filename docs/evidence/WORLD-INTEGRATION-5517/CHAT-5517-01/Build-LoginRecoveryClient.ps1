$ErrorActionPreference='Stop'
Set-Location -LiteralPath 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\Source'
& 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\dotnet\dotnet.exe' format whitespace 'src\OpenConquer.Client\OpenConquer.Client.csproj' --no-restore --include 'src\OpenConquer.Client\UI\Login\Credentials\LoginCredentialInput.cs' 'src\OpenConquer.Client\UI\Login\LoginScreen.cs' 'src\OpenConquer.Client\ClientSession.cs'
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
& 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\dotnet\dotnet.exe' build 'src\OpenConquer.Client\OpenConquer.Client.csproj' -c Release --no-restore '-p:OpenConquerCatalogAuthorityFile=D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\REUSE-MOVEMENT-09\StableRealm\Public\authority.json' '-p:ClassicChatArtworkRoot=D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\ChatHudAssets' 2>&1 | Tee-Object 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\LoginRecoveryClientBuild.log'
exit $LASTEXITCODE
