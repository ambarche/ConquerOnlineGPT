$src=@"
using System; using System.Runtime.InteropServices; public class TrustCodeProbe { [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] public struct F { public uint Size; [MarshalAs(UnmanagedType.LPWStr)] public string Path; public IntPtr Handle,Subject; } [StructLayout(LayoutKind.Sequential)] public struct D { public uint Size; public IntPtr Policy,Sip; public uint Ui,Revocation,Union; public IntPtr File; public uint Action; public IntPtr State,Url; public uint Flags,Context; public IntPtr Signature; } [DllImport("wintrust.dll", ExactSpelling=true)] public static extern int WinVerifyTrust(IntPtr window,ref Guid action,ref D data); public static uint Check(string path){F f=new F{Size=(uint)Marshal.SizeOf(typeof(F)),Path=path}; IntPtr ptr=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(F)));try{Marshal.StructureToPtr(f,ptr,false);Guid a=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");D d=new D{Size=(uint)Marshal.SizeOf(typeof(D)),Ui=2,Revocation=1,Union=1,File=ptr,Action=1,Flags=0x80};int ret;try{ret=WinVerifyTrust(new IntPtr(-1),ref a,ref d);}finally{d.Action=2;WinVerifyTrust(new IntPtr(-1),ref a,ref d);}return unchecked((uint)ret);}finally{Marshal.DestroyStructure(ptr,typeof(F));Marshal.FreeHGlobal(ptr);}}}
"@; Add-Type -TypeDefinition $src; $ErrorActionPreference='Stop'
$stage='D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client'
$root='D:\CQ GPT\ClientCandidates\5987-ArchiveReference\StaticEvidence-20261218'
$results=@(foreach($f in Get-ChildItem -LiteralPath $stage -File -Recurse) {
 if($f.Extension.ToLowerInvariant() -notin @('.exe','.dll','.ocx','.drv','.sys','.ax','.cpl','.scr')){continue}
 $relative=$f.FullName.Substring($stage.Length+1)
 $value=[TrustCodeProbe]::Check($f.FullName)
 $hash=(Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash
 $conquer=($relative -eq 'Conquer.exe' -and $value -eq [Convert]::ToUInt32('800B0101',16) -and $hash -eq '79065DABFE9160D3BC472E6551DB43851E53277C07ABF019A69D061CD91CD223')
 $ok=($value -eq [uint32]0 -or $conquer)
 [pscustomobject]@{Relative=$relative;Result=('0x{0:X8}' -f $value);SHA256=$hash;Pass=$ok}
})
$fail=@($results |Where-Object { -not $_.Pass })
[IO.File]::WriteAllText((Join-Path $root 'V10-Trust-Preflight.json'),($results|ConvertTo-Json -Depth 4),(New-Object Text.UTF8Encoding($false)))
$lines=@($fail|Sort-Object Relative|ForEach-Object {$_.Relative+' '+$_.Result})
[IO.File]::WriteAllLines((Join-Path $root 'V10-AllFailures-Offline.txt'),[string[]]$lines,(New-Object Text.UTF8Encoding($false)))
'V10_READONLY_PE_COUNT='+$results.Count
'V10_READONLY_FAILURES='+$fail.Count
'V10_READONLY_FAILURE_REPORT='+ (Join-Path $root 'V10-AllFailures-Offline.txt')
'THIS_IS_NOT_LAUNCHER_VERIFY'
'CONQUER_ACTUAL_TRUST='+(@($results|Where-Object Relative -eq 'Conquer.exe'|Select-Object -ExpandProperty Result) -join ',')
'NO_CLIENT_EXECUTION'