$ErrorActionPreference='Stop'
$asm=[Reflection.Assembly]::LoadFrom('D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517\IsolatedRuntime-LOGIN-RECOVERY-5517\Albetros.Game\bin\Debug\Albetros.Game.exe')
$type=$asm.GetType('Albetros.Game.Legacy5517FrameBuffer',$true)
$push=$type.GetMethod('Push',[Reflection.BindingFlags]'Instance,NonPublic')
function New-Buffer { [Activator]::CreateInstance($type,$true) }
function Frame([int]$len,[int]$op) {
    $a=New-Object byte[] ($len+8)
    [BitConverter]::GetBytes([uint16]$len).CopyTo($a,0)
    [BitConverter]::GetBytes([uint16]$op).CopyTo($a,2)
    [Text.Encoding]::ASCII.GetBytes('TQClient').CopyTo($a,$len)
    return ,$a
}
function Check([bool]$ok,[string]$name){if(!$ok){throw $name};Write-Output "PASS $name"}
$script:seen=New-Object 'System.Collections.Generic.List[byte[]]'
$dispatch=[Action[byte[]]]{param([byte[]]$frame) $script:seen.Add($frame)}
$a=Frame 968 1134
$b=Frame 38 10010
$joined=[byte[]]($a+$b)
$buf=New-Buffer
Check ($push.Invoke($buf,[object[]]@([byte[]]$joined[0..1],$dispatch))) 'partial header accepted'
Check ($script:seen.Count -eq 0) 'partial header no dispatch'
Check ($push.Invoke($buf,[object[]]@([byte[]]$joined[2..300],$dispatch))) 'partial payload accepted'
Check ($script:seen.Count -eq 0) 'partial payload no dispatch'
Check ($push.Invoke($buf,[object[]]@([byte[]]$joined[301..($joined.Length-1)],$dispatch))) 'coalesced completion accepted'
Check ($script:seen.Count -eq 2) 'two frames dispatched once'
Check ([BitConverter]::ToUInt16($script:seen[0],2) -eq 1134 -and [BitConverter]::ToUInt16($script:seen[1],2) -eq 10010) 'FIFO order'
$buf=New-Buffer
Check (!$push.Invoke($buf,[object[]]@([byte[]]@(255,255,0,0),$dispatch))) 'oversize rejected'
Check (!$push.Invoke($buf,[object[]]@([byte[]]$b[0..($b.Length-1)],$dispatch))) 'failed buffer cannot resume'
$buf=New-Buffer
$bad=Frame 38 10010
$bad[$bad.Length-1]=0
Check (!$push.Invoke($buf,[object[]]@([byte[]]$bad[0..($bad.Length-1)],$dispatch))) 'invalid footer rejected'
$buf=New-Buffer
$max=Frame 1024 1134
Check ($push.Invoke($buf,[object[]]@([byte[]]$max[0..($max.Length-1)],$dispatch))) 'bounded maximum frame accepted'
Check ($script:seen.Count -eq 3) 'invalid frames never dispatched'
$player=$asm.GetType('Albetros.Game.Player',$true)
$complete=$player.GetMethod('CompleteNativeSend',[Reflection.BindingFlags]'Static,NonPublic')
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
public static class LoginRecoveryWriteFixture {
    public static List<int> Offsets = new List<int>();
    public static Func<byte[],int,int,int> Sender() {
        return (bytes, offset, length) => { Offsets.Add(offset); return Math.Min(3,length); };
    }
}
'@
$send=[LoginRecoveryWriteFixture]::Sender()
Check ($complete.Invoke($null,[object[]]@([byte[]](1..8),$send)) -eq 8 -and ([LoginRecoveryWriteFixture]::Offsets -join ',') -eq '0,3,6') 'short writes completed in order'
Write-Output 'SERVER TOTAL 13 PASS'
