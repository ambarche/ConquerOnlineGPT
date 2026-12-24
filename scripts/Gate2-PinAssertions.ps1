[CmdletBinding()]
param()
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$root='D:\CQ GPT\ConquerOnlineGPT-CP03'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$build=Join-Path $root "$relayOutput\ClassicEvolution.Native"
$stage='D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client'
$players=Join-Path $root "$relayOutput\ClassicEvolution.Launcher"
$exe=Join-Path $players 'ClassicEvolution.Launcher.exe'
$hostName=[Security.Principal.WindowsIdentity]::GetCurrent().Name
if($hostName.EndsWith('\WDAGUtilityAccount',[StringComparison]::OrdinalIgnoreCase)){
  throw 'This negative test must run on the HOST, not Sandbox'
}
$assembly=[Reflection.Assembly]::LoadFrom($exe)
$kind=$assembly.GetType('Launcher',$true)
$flags=[Reflection.BindingFlags]::Static -bor [Reflection.BindingFlags]::NonPublic
$expired=$kind.GetMethod('ApprovedLegacyExpiredCertificateFile',$flags)
$unsigned=$kind.GetMethod('ApprovedLegacyUnsignedOfficialFile',$flags)
$owner=$kind.GetMethod('OwnerApprovedFile',$flags)
$trust=$kind.GetMethod('VerifyOriginalExecutableTrust',$flags)
if(-not ($expired -and $unsigned -and $owner -and $trust)){throw 'Compiled trust gates missing'}
$results=New-Object 'System.Collections.Generic.List[object]'
function Case([string]$name,[bool]$condition) {
   $script:results.Add([pscustomobject]@{name=$name;pass=$condition})
}
function Allowed($method,[string]$path,[string]$name) {
   return [bool]$method.Invoke($null,[object[]]@($path,$name))
}
# The two files the owner allowed, each only with its own hash, name and Windows verdict.
$badDigest=[uint32]2148098064; $noSignature=[uint32]2148204800   # 0x80096010, 0x800B0100
$conquerFile=Join-Path $stage 'Conquer.exe'; $assistFile=Join-Path $stage 'Assist.dll'
function OwnerAllowed([string]$path,[string]$name,[uint32]$verdict) { return [bool]$owner.Invoke($null,[object[]]@($path,$name,$verdict)) }
function WindowsRefuses([string]$path,[string]$name) { try { [void]$trust.Invoke($null,[object[]]@($path,$name)); return $false } catch { return $true } }
Case 'owner_Conquer_exact_SHA' (OwnerAllowed $conquerFile 'Conquer.exe' $badDigest)
Case 'owner_Assist_exact_SHA' (OwnerAllowed $assistFile 'Assist.dll' $noSignature)
Case 'owner_files_other_verdict_rejected' (-not (OwnerAllowed $conquerFile 'Conquer.exe' $noSignature) -and -not (OwnerAllowed $assistFile 'Assist.dll' $badDigest))
Case 'owner_files_other_name_rejected' (-not (OwnerAllowed $assistFile 'Net.dll' $noSignature) -and -not (OwnerAllowed $assistFile 'Conquer.exe' $badDigest) -and -not (OwnerAllowed $conquerFile 'Assist.dll' $noSignature))
Case 'owner_files_pass_the_real_check' (-not (WindowsRefuses $conquerFile 'Conquer.exe') -and -not (WindowsRefuses $assistFile 'Assist.dll'))
Case 'owner_files_elsewhere_refused' (@('Net.dll','sub\Assist.dll','Conquer.exe'|Where-Object {-not (WindowsRefuses $assistFile $_)}).Count -eq 0 -and @('Net.dll','sub\Conquer.exe','Assist.dll'|Where-Object {-not (WindowsRefuses $conquerFile $_)}).Count -eq 0)
$built=@([IO.File]::ReadAllLines((Join-Path $players 'original-client-manifest.txt'))|Where-Object {$_ -match '(^79065DABFE9160D3)|(\|(.*\\)?Conquer\.exe$)'})
Case 'manifest_names_the_owner_Conquer_once' ($built.Count -eq 1 -and $built[0] -ceq '2108607E86735C49F5FEA050F045A2373C9F9038762AC8499DA4702F98978916|Conquer.exe')
# The places of the windows belong to the same patch as Conquer.exe; without [0-634] Forging opens with size 0.
# A signed update that the owner's launcher installed in this copy counts too; its list has the same "hash|path".
$lists=@((Join-Path $players 'original-client-manifest.txt'),(Join-Path $stage 'update-state\installed.txt')|Where-Object {Test-Path -LiteralPath $_})
$iniClient=if ($relayOutput -eq 'build-next') { Join-Path $root 'build-next\Client' } else { $stage }
$gui=@('GUI.ini','GUI800X600.ini'|Where-Object {
   $file=Join-Path $iniClient "ini\$_"; $line=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash+"|ini\$_"
   @(Select-String -LiteralPath $lists -SimpleMatch $line).Count -ge 1 -and
   @(Select-String -LiteralPath $file -Pattern '^\[(0-634|634-5179|335-2280)\]').Count -eq 3 })
Case 'forging_window_has_a_place' ($gui.Count -eq 2)
$pages=@('OperateWeb.ini','Common.ini','Compatible.ini','Cn_Res.ini','flashLogin.ini'|Where-Object {
   $file=Join-Path $iniClient "ini\$_"; $line=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash+"|ini\$_"
   @(Select-String -LiteralPath $lists -SimpleMatch $line).Count -ge 1 -and -not (Select-String -LiteralPath $file -SimpleMatch 'newgenerationco.com') })
Case 'no_page_of_a_stranger' ($pages.Count -eq 5)
Case 'NdSafeDll_official6090' (Allowed $expired (Join-Path $stage 'NdSafeDll.dll') 'NdSafeDll.dll')
$patch5986=@('Chat.dll','GameData.dll','RoleView.dll')
Case 'patch5986_3_exact_SHA' (@($patch5986|Where-Object {Allowed $expired (Join-Path $stage $_) $_}).Count -eq 3)
Case 'patch5986_swapped_names_rejected' (@(foreach($file in $patch5986){foreach($name in $patch5986){if($file -ne $name -and (Allowed $expired (Join-Path $stage $file) $name)){$name}}}).Count -eq 0)
Case 'Net_rejected' (-not (Allowed $unsigned (Join-Path $stage 'Net.dll') 'Net.dll'))
Case 'DataThread_official6090' (Allowed $unsigned (Join-Path $stage 'DataThread.dll') 'DataThread.dll')
Case 'engine_official6090' (Allowed $unsigned (Join-Path $stage 'C3_CORE_DLL.dll') 'C3_CORE_DLL.dll')
$fake=Join-Path $build 'Assist.changed.tmp'
try {
    [IO.File]::WriteAllBytes($fake,[byte[]](1,2,3,4,5,6,7))
    Case 'patch5986_modified_rejected' (@($patch5986|Where-Object {Allowed $expired $fake $_}).Count -eq 0)
    Case 'owner_files_modified_rejected' (-not (OwnerAllowed $fake 'Assist.dll' $noSignature) -and -not (OwnerAllowed $fake 'Conquer.exe' $badDigest) -and (WindowsRefuses $fake 'Assist.dll') -and (WindowsRefuses $fake 'Conquer.exe'))
} finally { if(Test-Path $fake){Remove-Item -LiteralPath $fake -Force} }
# Start contract: same argument as the old launcher, pinned Server.dat, any PC as server, and no contact with the public login
# address before the game server answers. A listener takes the place of the game server.
$pin=$assembly.GetType('OriginalClientPin',$true); $anyStatic=$flags -bor [Reflection.BindingFlags]::Public
function Pin([string]$name) { return $pin.GetField($name,$anyStatic).GetRawConstantValue() }
$ask=$kind.GetMethod('AskServers',$flags)
$gameServer=New-Object Net.Sockets.TcpListener ([Net.IPAddress]::Loopback),0; $gameServer.Start(); $gamePort=$gameServer.LocalEndpoint.Port
function Refusal([string]$address,[int[]]$ports) { return [string]$ask.Invoke($null,[object[]]@($address,$ports,'127.0.0.1',$gamePort)) }
Case 'start_arguments' ((Pin 'Arguments') -ceq 'blacknull' -and (Pin 'EndpointConfiguration') -ceq 'Server.dat' -and (Pin 'EndpointAddress') -ceq '184.175.115.24')
$files=New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::OrdinalIgnoreCase)
$files.Add('Server.dat',(Get-FileHash (Join-Path $stage 'Server.dat') -Algorithm SHA256).Hash)
$endpoint=$kind.GetMethod('VerifyNewGenerationEndpoint',$flags); $accepted=$true
try { [void]$endpoint.Invoke($null,[object[]]@($stage,$files.PSObject.BaseObject)) } catch { $accepted=$false }
Case 'endpoint_file_accepted' ($accepted -and @(Select-String -LiteralPath (Join-Path (Split-Path $stage) 'original-client-manifest.txt') -SimpleMatch ($files['Server.dat']+'|Server.dat')).Count -eq 1)
$listener=New-Object Net.Sockets.TcpListener ([Net.IPAddress]::Loopback),0
$listener.Start(); $port=$listener.LocalEndpoint.Port
Case 'local_login_accepted' ((Refusal '127.0.0.1' @($port)) -eq '')
$listener.Stop()
Case 'closed_login_port_rejected' ((Refusal '127.0.0.1' @($port)) -like '*does not answer*')
$login=[Reflection.Assembly]::LoadFrom((Join-Path $build 'Albetros.Login.exe')).GetType('Albetros.Login.LoginServer',$true)
$second=[Activator]::CreateInstance($login,[object[]]@($port,'127.0.0.2'))
Case 'login_listens_on_second_address' ((Refusal '127.0.0.2' @($port)) -eq '' -and (Refusal '127.0.0.1' @($port)) -like '*does not answer*')
$gameServer.Stop(); $stranger=New-Object Net.Sockets.TcpListener ([Net.IPAddress]::Loopback),0; $stranger.Start()
$alone=Refusal '127.0.0.1' @($stranger.LocalEndpoint.Port); Start-Sleep -Milliseconds 200
Case 'stranger_is_not_contacted_without_our_game_server' ($alone -like 'The game server does not answer*' -and -not $stranger.Pending())
$stranger.Stop()
# The game may change its own settings and logs between two starts, never a program or data file.
$tree=$kind.GetMethod('CheckOriginalTree',$flags); $game=Join-Path ([IO.Path]::GetTempPath()) ('ce-tree-'+[Guid]::NewGuid().ToString('N'))
function Put([string]$name,[string]$text) { $file=Join-Path $game $name; [void][IO.Directory]::CreateDirectory((Split-Path $file)); [IO.File]::WriteAllText($file,$text) }
function TreeRefusal {
   try { [void]$tree.Invoke($null,[object[]]@($game.PSObject.BaseObject,$approved.PSObject.BaseObject,$none.PSObject.BaseObject)); return '' } catch { return $_.Exception.GetBaseException().Message }
}
$none=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
$approved=New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::OrdinalIgnoreCase)
try {
   Put 'version.dat' '5987'; Put 'ini\GameSetup.ini' 'a'; Put 'ini\info.ini' 'a'; Put 'Server.dat' 'x'
   foreach($name in 'version.dat','ini\GameSetup.ini','ini\info.ini','Server.dat'){ $approved.Add($name,(Get-FileHash (Join-Path $game $name) -Algorithm SHA256).Hash) }
   $first=TreeRefusal
   Put 'ini\GameSetup.ini' 'changed by the game'; Put 'debug\2026_12_22.log' 'x'; Put 'Log\Champions_EU\4282592\setup.ini' 'x'; Put 'screenshot\1.bmp' 'x'
   foreach($name in 'Log\Champions_EU\0\CHAT\ChatLog.log','Log\0\Setup.ini','debug.log','leavewordsystem.log','ini\MsgBoxEx.ini','ini\chatSetup.ini','temp\Slient_1.tmp'){ Put $name 'x' }
   Case 'second_play_accepted' ($first -eq '' -and (TreeRefusal) -eq '')
   Put 'debug\x.dll' 'x'; Case 'program_in_log_folder_rejected' ((TreeRefusal) -like '*Unexpected original client file: debug\x.dll*'); [IO.File]::Delete((Join-Path $game 'debug\x.dll'))
   Put 'Log\Champions_EU\0\CHAT\x.exe' 'x'; Case 'program_in_chat_folder_rejected' ((TreeRefusal) -like '*Unexpected original client file: Log\Champions_EU\0\CHAT\x.exe*'); [IO.File]::Delete((Join-Path $game 'Log\Champions_EU\0\CHAT\x.exe'))
   Put 'debug\x.bat' 'x'; $script=TreeRefusal; [IO.File]::Delete((Join-Path $game 'debug\x.bat')); Put 'Log\Champions_EU\rules.lua' 'x'
   Case 'script_in_log_folder_rejected' ($script -like '*Unexpected original client file: debug\x.bat*' -and (TreeRefusal) -like '*Log\Champions_EU\rules.lua*'); [IO.File]::Delete((Join-Path $game 'Log\Champions_EU\rules.lua'))
   Put 'ini\new.ini' 'x'; Case 'unknown_file_rejected' ((TreeRefusal) -like '*Unexpected original client file: ini\new.ini*'); [IO.File]::Delete((Join-Path $game 'ini\new.ini'))
   Put 'ini\info.ini' 'b'; Case 'changed_data_rejected' ((TreeRefusal) -like '*integrity check failed: ini\info.ini*')
   # A file that matched before is read again, also when its size and time look the same.
   Put 'ini\info.ini' 'a'; $again=TreeRefusal; $time=[IO.File]::GetLastWriteTimeUtc((Join-Path $game 'ini\info.ini')); Put 'ini\info.ini' 'c'; [IO.File]::SetLastWriteTimeUtc((Join-Path $game 'ini\info.ini'),$time)
   Case 'matched_files_are_checked_again' ($again -eq '' -and (TreeRefusal) -like '*integrity check failed: ini\info.ini*')
   # The four screen modes of the client, in a copy of its own settings file.
   $settings=[string](Join-Path $game 'ini\GameSetup.ini'); [IO.File]::Copy((Join-Path $stage 'ini\GameSetup.ini'),$settings,$true)
   $readMode=$kind.GetMethod('ReadScreenMode',$flags); $saveMode=$kind.GetMethod('SaveScreenMode',$flags); $modes=@()
   $before=@([IO.File]::ReadAllLines($settings)|Where-Object {$_ -notmatch '^(ScrWidth|ScrHeight|FullScrType|ScreenModeRecord)='})
   foreach($mode in 0..3){
      [void]$saveMode.Invoke($null,[object[]]@($settings.PSObject.BaseObject,$mode))
      $lines=[IO.File]::ReadAllLines($settings); $modes+=(($lines -match '^(ScrWidth|ScrHeight|FullScrType|ScreenModeRecord)=') -replace '.*=','') -join ','
      if($readMode.Invoke($null,[object[]]@(,$settings.PSObject.BaseObject)) -ne $mode){$modes+='read back wrong'}
   }
   $after=@([IO.File]::ReadAllLines($settings)|Where-Object {$_ -notmatch '^(ScrWidth|ScrHeight|FullScrType|ScreenModeRecord)='})
   Case 'four_screen_modes' (($modes -join ' ') -eq '800,600,1,0 800,600,0,1 1024,768,1,2 1024,768,0,3' -and ($before -join '|') -ceq ($after -join '|'))
   # A closed game is not in the list any more; another process with the same number is not the game. The old record of one game,
   # two numbers on two lines, is still read.
   $record=[string](Join-Path $game 'client-process.txt'); $tracked=$kind.GetMethod('RunningClients',$flags); $me=[Diagnostics.Process]::GetCurrentProcess(); $began=$me.StartTime.ToUniversalTime().Ticks
   function Tracked([string[]]$lines) { if($lines){[IO.File]::WriteAllLines($record,$lines)}; $found=@($tracked.Invoke($null,[object[]]@(,[string]$game))); if($found.Count){$found[0].Key}else{0} }
   Case 'closed_client_is_noticed' ((Tracked) -eq 0 -and (Tracked @("$($me.Id)","$began")) -eq $me.Id -and (Tracked @("$($me.Id)","$($began-1)")) -eq 0 -and (Tracked @('4',"$began")) -eq 0 -and (Tracked @('2147483644',"$began")) -eq 0)
   # Every game, the first and the later ones, gets its start only from OriginalStartInfo, which asks the servers. Nothing is started here.
   # The owner's server may be live. Reserve a loopback endpoint without listening on it.
   $gameHostField=$kind.GetField('GameHost',$flags)
   $savedHost=$gameHostField.GetValue($null)
   $closedGame=New-Object Net.Sockets.TcpClient
   try {
      $closedGame.Client.ExclusiveAddressUse=$true
      $closedGame.Client.Bind([Net.IPEndPoint]::new([Net.IPAddress]::Parse('127.0.0.3'),(Pin 'GamePort')))
      $gameHostField.SetValue($null,$closedGame.Client.LocalEndPoint.Address.ToString())
      $refused=''; try { [void]$kind.GetMethod('OriginalStartInfo',$flags).Invoke($null,[object[]]@(,[string]$conquerFile)) } catch { $refused=$_.Exception.GetBaseException().Message }
   } finally {
      $closedGame.Close()
      $gameHostField.SetValue($null,$savedHost)
   }
   Case 'every_game_only_beside_running_servers' ($refused -like '*server does not answer*' -and -not $kind.GetMethod('StartSecondClient',$flags) -and -not (Test-Path (Join-Path $players 'ClassicEvolution.Launcher.Test.exe')))
} finally { [IO.Directory]::Delete($game,$true) }
if($results.Count -ne 33 -or @($results|Where-Object {-not $_.pass}).Count){
   $results|Where-Object {-not $_.pass}|ForEach-Object {'FAIL '+$_.name}
   throw 'Owner Part A Assist/negative test failed'
}
$results|ConvertTo-Json -Depth 3 |Set-Content -LiteralPath (Join-Path $build 'Gate2.PinAssertions.json') -Encoding UTF8
Write-Output 'PIN_ASSERTIONS=33/33 OWNER_FILES_ONLY_BY_EXACT_HASH'
