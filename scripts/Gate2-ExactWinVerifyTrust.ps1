[CmdletBinding()]
param()
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$repo='D:\CQ GPT\ConquerOnlineGPT-CP03'
$stage='D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client'
$archive='D:\CQ GPT\ClientCandidates\5987-ArchiveReference\selected-reference\app'
$official6090='D:\CQ GPT\ClientCandidates\6090-ReadOnlyQualification'
$original='D:\CQ GPT\conqer clients\-NewGeneration-'
$pinSource=Join-Path $repo 'src\ClassicEvolution.NativeBaseline\Launcher\BlockedInstallationPins.cs'
$sourceText=Get-Content -LiteralPath $pinSource -Raw
$pinMatch=[regex]::Match($sourceText,'BootstrapHash="([A-F0-9]{64})"')
if(-not $pinMatch.Success){throw 'Pinned bootstrap hash unavailable'}
$pin=$pinMatch.Groups[1].Value
$cs=@'
using System;
using System.Runtime.InteropServices;
public static class ClassicWinTrustEvidence {
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
  struct TrustFile {
    public UInt32 Size;
    [MarshalAs(UnmanagedType.LPWStr)] public string Path;
    public IntPtr FileHandle, KnownSubject;
  }
  [StructLayout(LayoutKind.Sequential)]
  struct TrustData {
    public UInt32 Size;
    public IntPtr PolicyData, SipData;
    public UInt32 UIChoice, RevocationChecks, UnionChoice;
    public IntPtr FileInfo;
    public UInt32 StateAction;
    public IntPtr StateData, UrlReference;
    public UInt32 ProviderFlags, UIContext;
    public IntPtr SignatureSettings;
  }
  [DllImport("wintrust.dll",ExactSpelling=true)]
  static extern Int32 WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);
  public static string Code(string path) {
    var fi=new TrustFile{Size=(UInt32)Marshal.SizeOf(typeof(TrustFile)),Path=path};
    IntPtr mem=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(TrustFile)));
    try {
      Marshal.StructureToPtr(fi,mem,false);
      var a=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
      var d=new TrustData{
        Size=(UInt32)Marshal.SizeOf(typeof(TrustData)),
        UIChoice=2,RevocationChecks=1,UnionChoice=1,FileInfo=mem,
        StateAction=1,ProviderFlags=0x80
      };
      Int32 code;
      try {code=WinVerifyTrust(new IntPtr(-1),ref a,ref d);}
      finally {d.StateAction=2;WinVerifyTrust(new IntPtr(-1),ref a,ref d);}
      return "0x"+unchecked((UInt32)code).ToString("X8");
    } finally {Marshal.DestroyStructure(mem,typeof(TrustFile));Marshal.FreeHGlobal(mem);}
  }
}
'@
Add-Type -TypeDefinition $cs -Language CSharp -ErrorAction Stop
function Info([string]$p,[string]$role) {
    if(-not(Test-Path -LiteralPath $p -PathType Leaf)){return [pscustomobject]@{role=$role;path=$p;exists=$false}}
    $digest=(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash
    $auth=(Get-AuthenticodeSignature -LiteralPath $p).Status.ToString()
    $wvt=[ClassicWinTrustEvidence]::Code($p)
    return [pscustomobject]@{role=$role;path=$p;exists=$true;sha256=$digest;winVerifyTrust=$wvt;
      authenticode=$auth;pinEqual=($digest -eq $pin)}
}
$files=@(
    (Info (Join-Path $stage 'Conquer.exe') 'STAGED_5987'),
    (Info (Join-Path $archive 'Conquer.exe') 'ARCHIVE_REFERENCE_5987'),
    (Info (Join-Path $original 'Conquer.exe') 'ORIGINAL_NEWGEN'),
    (Info (Join-Path $official6090 'Conquer.exe') 'OFFICIAL_6090')
)
foreach($n in @('Chat.dll','GameData.dll','NdSafeDll.dll','RoleView.dll','Net.dll',
    'DataThread.dll','ndist.dll','NDSound.dll','Assist.dll','C3_CORE_DLL.dll','graphic.dll','GraphicData.dll','Role3D.dll','TqPackage.dll','TqPackageWdf.dll','msvcp60.dll','Microsoft.VC90.MFC\mfcm90.dll')) {
    $files+=Info (Join-Path $stage $n) ('STAGED_'+$n)
    $files+=Info (Join-Path $archive $n) ('ARCHIVE_'+$n)
    $files+=Info (Join-Path $official6090 $n) ('PACKAGE_6090_'+$n)
}
$save=Join-Path $repo 'docs\inventory\gate2-verified-file-identity-20261222.json'
[pscustomobject]@{policyPin=$pin;stage=$stage;archive=$archive;official6090=$official6090;
    mode='read_only_winverifytrust_original_baseline_contract';files=$files} |
    ConvertTo-Json -Depth 5 |Set-Content -LiteralPath $save -Encoding UTF8
foreach($f in $files|Where-Object {$_.role -in @('STAGED_5987','ARCHIVE_REFERENCE_5987') -or $_.role -like 'STAGED_Chat*' -or $_.role -like 'STAGED_GameData*' -or $_.role -like 'STAGED_NdSafeDll*' -or $_.role -like 'STAGED_RoleView*'}) {
    "$($f.role) SHA=$($f.sha256) WVT=$($f.winVerifyTrust) PIN=$($f.pinEqual) PATH=$($f.path)"
}
'EVIDENCE='+$save
