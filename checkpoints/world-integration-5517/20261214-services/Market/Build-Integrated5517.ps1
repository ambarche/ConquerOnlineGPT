$ErrorActionPreference='Stop'
$w=$PSScriptRoot
$r=Split-Path $w
$ref="$r\NpcHudFullCorrection-20261212"
$old="$r\NpcHudCorrection-20261212"
$src="$r\Source\src"
$enc=[Text.UTF8Encoding]::new($false)
function Read($p){[IO.File]::ReadAllText($p).Replace([string][char]13,'')}
function One($t,$a,$n){$a=$a.Replace([string][char]13,'');$n=$n.Replace([string][char]13,'');if([regex]::Matches($t,[regex]::Escape($a)).Count -ne 1){throw "Anchor mismatch: $a"};$t.Replace($a,$n)}
function Save($p,$t){[IO.File]::WriteAllText($p,$t,$enc)}
function CopyTree($a,$b){& robocopy.exe $a $b /E /COPY:DAT /R:1 /W:1 /NFL /NDL /NJH /NJS /NP|Out-Null;if($LASTEXITCODE -ge 8){throw "Copy failed $a"}}
$rsp=Read "$ref\Server\Game.rsp"
foreach($f in 'PacketHandler.cs','Npc.cs','Equipment.cs'){$rsp=One $rsp "$old\Server\$f" "$w\Server\$f"}
foreach($f in 'Player.cs','Monster.cs','Albetros.Game.exe'){$rsp=One $rsp "$ref\Server\$f" "$w\Server\$f"}
$rsp=One $rsp 'D:\CQ GPT\Albetros-Validation\ManagedLegacyIntegration-Checkpoint02-20261206\Source\Albetros.Game\GameServer.cs' "$w\Server\GameServer.cs"
$rsp=One $rsp 'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\WORLD-INTEGRATION-01\Source\Database\Database.cs' "$w\Server\Database.cs"
$rsp=One $rsp 'D:\CQ GPT\Albetros-Validation\ManagedLegacyIntegration-Checkpoint02-20261206\Source\Albetros.Game\Handlers\Items\Shops.cs' "$w\Server\Shops.cs"
$rsp=One $rsp 'D:\CQ GPT\Albetros-Validation\ManagedLegacyIntegration-Checkpoint02-20261206\Source\Albetros.Game\Objects\PlayerShop.cs' "$w\Server\PlayerShop.cs"
& "$w\Extract-LadyLuck.ps1"
$rsp+=[Environment]::NewLine+'/resource:"'+$w+'\LocalArt\LadyLuck5517.txt",ClassicEvolution.LadyLuck5517.txt'+[Environment]::NewLine
Save "$w\Server\Game.rsp" $rsp
$dotnet="$r\..\dotnet\dotnet.exe";$csc="$r\..\dotnet\sdk\10.0.403\Roslyn\bincore\csc.dll"
$env:DOTNET_CLI_HOME="$r\..\dotnet-home"
$authority="$r\..\REUSE-MOVEMENT-09\StableRealm\Public\authority.json"
$chat="$r\ChatEmotionArtwork-Verified";$npc="$r\OriginalNpcDialog-20261212\Artwork";$index="$r\OriginalNpcVisual-20261212\NpcVisual5517.tsv"
$motion="$r\DeathReviveMotion-20261212\RoleMotion5517.txt"
$expected=(Get-Content "$old\EmbeddedResourceHashes.txt"|Where-Object {$_ -like 'ClassicEvolution.MonsterMotion5517.txt *'}).Split(' ')[-1]
if((Get-FileHash $motion).Hash -ne $expected){$motion="$r\OriginalMonsterMotion-20261212\MonsterMotion5517.txt"}
if((Get-FileHash $motion).Hash -ne $expected){throw 'Motion pin mismatch'}
& "$w\Extend-RoleMotion.ps1" -BaseIndex $motion
$motion="$w\LocalArt\RoleMotionCombat.txt"
$combatHash='9F937EF9BFF50486F55FDB692992D68E95EA5B37ABEA3560BBF164B0E8D67EF1'
if((Get-FileHash -LiteralPath $motion).Hash -ne $combatHash){throw 'Combat motion pin mismatch'}
& "$w\Index-Shops.ps1"
$shopHash='06E4718DA315ED128B45B9341CEB4CA1C40392DEB2551F1E93537A539F0C1583'
if((Get-FileHash "$w\LocalArt\Merchant5517.txt").Hash -ne $shopHash){throw 'Merchant data drift'}
$ui=@{
 'Dialog11-0'='8CC30F889BA9627A9C09B5D9ECB7640BFAC8481A3E41E95B9EE7EAFDAEA0196F'
 'Dialog6-0'='C6B9E38837BFCEF47BA35A749C8B3E7583C35F5F92CD1F055299939DA80B7105'
 'Dialog7-0'='EC37E782CEDB15EF186EDD55806D4048CEA198FB7EEDCD52945D3234E11DBBFB'
 'Dialog12-0'='9515F65863B166FD7762567DC177A456DDC3A2215E5E8F34F6825C7E737350AD'
 'Face42-0'='964FF50895475ACFDB0967A56172CFFB2A0382222EA4576D15821F6D5AE630A6'
 'Face1-0'='C8EAB7A403A4BD5BACE645C774D1E53962660E4634160E5640E79F94826EA8EC'
 'Face7-0'='05A35B721AAFE3D3B3095B05070D88F4A5DC429D134D65AE3C742A1C8C3D026B'
}
$expectedResources=@(Get-Content "$old\EmbeddedResourceHashes.txt")
$expectedResources=@($expectedResources | ForEach-Object {if($_ -eq "ClassicEvolution.MonsterMotion5517.txt $expected"){"ClassicEvolution.MonsterMotion5517.txt $combatHash"}else{$_}})
if($expectedResources.Count -ne 359){throw 'Unexpected original manifest'}
$expectedResources+="ClassicEvolution.Merchant5517.txt $shopHash"
foreach($key in $ui.Keys) {
 if((Get-FileHash -LiteralPath "$w\LocalArt\$key.dds").Hash -ne $ui[$key]){throw "Original UI hash mismatch $key"}
 $expectedResources+="ClassicEvolution.WorldUI.$key.dds $($ui[$key])"
}
$roleRoot='D:\CQ GPT\5517 client\c3'
foreach($pair in @{
 'mesh\601000.c3'='429DB5CAE6F1DA68A44E68A206954629B2EBB303D4AE227CD5CB352794B6ACC0'
 'texture\601000.dds'='16443C50FD391C61D9D14DC9E7DB5083AD02ADF320A810D17F9829D9997F0558'
}.GetEnumerator()){
 if((Get-FileHash -LiteralPath "$roleRoot\$($pair.Key)").Hash -ne $pair.Value){throw "Retail model hash mismatch $($pair.Key)"}
 $expectedResources+="ClassicEvolution.Role.$([IO.Path]::GetFileName($pair.Key)) $($pair.Value)"
}
Set-Location "$r\Source"
& $dotnet build "$src\OpenConquer.Client\OpenConquer.Client.csproj" -c Release --no-restore --nologo "-p:OpenConquerCatalogAuthorityFile=$authority" "-p:ClassicChatArtworkRoot=$chat" "-p:ClassicNpcArtworkRoot=$npc" "-p:ClassicRetailRoleRoot=$roleRoot" "-p:ClassicWorldArtworkRoot=$w\LocalArt" "-p:ClassicNpcVisualIndex=$index" "-p:ClassicMonsterMotionIndex=$motion" *> "$w\ClientBuild.log"
$ce=$LASTEXITCODE;Get-Content "$w\ClientBuild.log" -Tail 25;"CLIENT_EXIT=$ce"
if($ce -ne 0){exit $ce}
& $dotnet $csc "@$w\Server\Game.rsp" *> "$w\GameBuild.log"
$ge=$LASTEXITCODE;Get-Content "$w\GameBuild.log";"GAME_EXIT=$ge"
if($ge -ne 0){exit $ge}
$game=(Get-FileHash "$w\Server\Albetros.Game.exe").Hash
$launcherSource=Read "$ref\Server\Program.IsolatedLoopback5517.cs"
$oldGame='46852B17A60363EE783123D6458EBAF59638E089DBF77C0367BC992BC21176C5'
if([regex]::Matches($launcherSource,$oldGame).Count -ne 2){throw 'Launcher game pin mismatch'}
Save "$w\Server\Program.IsolatedLoopback5517.cs" ($launcherSource.Replace($oldGame,$game))
$lr=Read "$ref\Server\Launcher.rsp"
$lr=One $lr ('/out:"'+$ref+'\Server\StartAlbetros.Loopback5517.exe"') ('/out:"'+$w+'\Server\StartAlbetros.Loopback5517.exe"')
$lr=One $lr ('"'+$ref+'\Server\Program.IsolatedLoopback5517.cs"') ('"'+$w+'\Server\Program.IsolatedLoopback5517.cs"')
Save "$w\Server\Launcher.rsp" $lr
& $dotnet $csc "@$w\Server\Launcher.rsp" *> "$w\LauncherBuild.log"
$le=$LASTEXITCODE;Get-Content "$w\LauncherBuild.log";"LAUNCHER_EXIT=$le"
if($le -ne 0){exit $le}
$resource=& powershell.exe -NoProfile -File "$old\Read-EmbeddedResourceHashes.ps1" "$src\OpenConquer.Client\bin\Release\net10.0\OpenConquer.Client.dll"
if($LASTEXITCODE -ne 0 -or $resource.Count -ne 369 -or (Compare-Object $expectedResources $resource)){throw 'Embedded resource hash mismatch'}
"EMBEDDED_RESOURCES_PASS=$($resource.Count)"
Get-FileHash "$src\OpenConquer.Client\bin\Release\net10.0\OpenConquer.Client.dll","$src\OpenConquer.Networking\bin\Release\net10.0\OpenConquer.Networking.dll","$w\Server\Albetros.Game.exe","$w\Server\StartAlbetros.Loopback5517.exe"|ForEach-Object {"$($_.Hash) $($_.Path)"}
