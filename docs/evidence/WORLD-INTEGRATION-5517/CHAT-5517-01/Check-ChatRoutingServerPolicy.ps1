$ErrorActionPreference='Stop'
$b=$PSScriptRoot
$runtime='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517\IsolatedRuntime-CHAT-5517-01'
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $runtime 'Albetros.Game\bin\Debug\Albetros.Game.exe'))
$type=$asm.GetType('Albetros.Game.PacketHandler',$true)
$flags=[Reflection.BindingFlags]'Static, NonPublic'
$self=$type.GetMethod('LegacyWhisperSelf',$flags)
$reply=$type.GetMethod('NativeWhisperReply',$flags)
function Check([bool]$ok,[string]$name){if(!$ok){throw $name};Write-Output "PASS $name"}
Check ($self.Invoke($null,[object[]]@('test','TEST'))) 'case-insensitive self rejection predicate'
Check (!$self.Invoke($null,[object[]]@('test','other'))) 'different character predicate'
Check ($reply.Invoke($null,[object[]]@($false,$false,$false)) -eq 'This character does not exist.') 'missing character reply'
Check ($reply.Invoke($null,[object[]]@($false,$false,$true)) -eq 'This player is offline.') 'offline character reply'
Check ($reply.Invoke($null,[object[]]@($false,$false,$null)) -eq 'Player status is temporarily unavailable.') 'database unavailable distinct from missing'
Write-Output 'SERVER TOTAL 5 PASS'
