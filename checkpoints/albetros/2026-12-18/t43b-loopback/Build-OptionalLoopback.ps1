$ErrorActionPreference='Stop'
$cp='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$prior=Join-Path $cp 'Source-v6-FullPlay-20261217'
$priorBuild=Join-Path $cp 'Build-v6-FullPlay-20261217'
$new=Join-Path $cp 'Source-v8-OptionalLoopback-20261218'
$newBuild=Join-Path $cp 'Build-v8-OptionalLoopback-20261218'
$script=Join-Path $cp 'Prepare-Native5987Loopback-v2.ps1'
$oldScript=Join-Path $cp 'Prepare-Native5987Loopback.ps1'
if((Test-Path $new) -or (Test-Path $newBuild) -or (Test-Path $script)){throw 'Existing v8 candidate: no overwrite'}
Copy-Item -LiteralPath $prior -Destination $new -Recurse -Force
New-Item -ItemType Directory -Path $newBuild -Force|Out-Null
foreach($f in Get-ChildItem $priorBuild -File){
 if($f.Name -in @('ClassicEvolution.IntegratedLauncher.exe','launcher.lock','launcher-result.log','launch-native5987.log')){continue}
 Copy-Item $f.FullName (Join-Path $newBuild $f.Name) -Force
}
$p=Join-Path $new 'PrivateEndpoint.cs'
$s=[IO.File]::ReadAllText($p)
$old='if (String.IsNullOrEmpty(requested)) return "127.0.0.1";'
if(-not $s.Contains($old)){throw 'PrivateEndpoint source drift'}
$s=$s.Replace($old,$old+[Environment]::NewLine+'        if (String.Equals(requested,"127.0.0.1",StringComparison.Ordinal)) return "127.0.0.1";')
[IO.File]::WriteAllText($p,$s,(New-Object Text.UTF8Encoding($false)))
$p=Join-Path $new 'IntegratedAlbetrosLifecycle.cs'
$s=[IO.File]::ReadAllText($p)
$old='BindAddress=PrivateEndpoint.Resolve("169.254.68.168");'
$newCode='BindAddress=PrivateEndpoint.Resolve(String.IsNullOrEmpty(Environment.GetEnvironmentVariable("CE_CP03_BIND_IP")) ? "169.254.68.168" : Environment.GetEnvironmentVariable("CE_CP03_BIND_IP"));'
if(-not $s.Contains($old)){throw 'Lifecycle default binding drift'}
$s=$s.Replace($old,$newCode)
[IO.File]::WriteAllText($p,$s,(New-Object Text.UTF8Encoding($false)))
$p=Join-Path $new 'Program.Native5987.cs'
$s=[IO.File]::ReadAllText($p)
$old='if(BindAddress=="127.0.0.1")throw new InvalidOperationException("Isolated private adapter required");'
if(-not $s.Contains($old)){throw 'Child explicit-loopback restriction changed'}
$s=$s.Replace($old,'// PrivateEndpoint.Resolve validates either explicit loopback or isolated link-local bind.')
[IO.File]::WriteAllText($p,$s,(New-Object Text.UTF8Encoding($false)))
$p=Join-Path $new 'Launcher.rsp'
$s=[IO.File]::ReadAllText($p)
if(-not($s.Contains($prior) -and $s.Contains($priorBuild))){throw 'Build RSP drift'}
$s=$s.Replace($prior,$new).Replace($priorBuild,$newBuild)
[IO.File]::WriteAllText($p,$s,(New-Object Text.UTF8Encoding($false)))
$net=[IO.File]::ReadAllText($oldScript)
$oldTarget='$target='+"'169.254.68.168'"
if(-not $net.Contains($oldTarget)){throw 'Portproxy script target drift'}
$net=$net.Replace($oldTarget,('$target='+"'127.0.0.1'"))
$net=$net.Replace("'PORTPROXY_ENTRIES=';ProxyLines",("'PORTPROXY_CONNECT_TARGET='+$target"+[Environment]::NewLine+" 'PORTPROXY_ENTRIES=';ProxyLines"))
[IO.File]::WriteAllText($script,$net,(New-Object Text.UTF8Encoding($false)))
$t=$null;$errs=$null
[System.Management.Automation.Language.Parser]::ParseFile($script,[ref]$t,[ref]$errs)|Out-Null
if($errs.Count){throw 'Portproxy v2 parser failed'}
$fixture=@'
using System;
class Probe {
 static int tests=0,failed=0;
 static void Check(string name,bool ok){tests++;if(!ok)failed++;Console.WriteLine((ok?"PASS ":"FAIL ")+name);}
 static bool Rejected(string ip) { try { PrivateEndpoint.Resolve(ip); return false; }catch(InvalidOperationException){return true;} }
 static int Main(){
  Check("explicit_loopback",PrivateEndpoint.Resolve("127.0.0.1")=="127.0.0.1");
  Check("bad_public_reject",Rejected("8.8.8.8"));
  Check("bad_loopback_alias_reject",Rejected("127.0.0.2"));
  Check("bad_any_reject",Rejected("0.0.0.0"));
  Check("bad_ipv6_reject",Rejected("::1"));
  Check("bad_text_reject",Rejected("host.example"));
  Check("missing_link_local_reject",Rejected("169.254.1.222"));
  Console.WriteLine("BIND_TEST="+(tests-failed)+"/"+tests);
  return failed==0?0:1;
 }
}
'@
$f=Join-Path $new 'LoopbackBindFixture.cs'
[IO.File]::WriteAllText($f,$fixture,(New-Object Text.UTF8Encoding($false)))
$csc='C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
& $csc /nologo /warnaserror+ /target:exe /r:System.Core.dll ("/out:"+(Join-Path $newBuild 'LoopbackBindFixture.exe')) (Join-Path $new 'PrivateEndpoint.cs') $f
if($LASTEXITCODE){throw 'Loopback bind fixture compile failed'}
& (Join-Path $newBuild 'LoopbackBindFixture.exe')
if($LASTEXITCODE){throw 'Loopback bind fixture failed'}
& dotnet 'C:\Program Files\dotnet\sdk\9.0.321\Roslyn\bincore\csc.dll' ('@'+(Join-Path $new 'Launcher.rsp'))
if($LASTEXITCODE){throw 'v8 launcher build failed'}
$exe=Join-Path $newBuild 'ClassicEvolution.IntegratedLauncher.exe'
if(-not(Test-Path $exe)){throw 'No v8 binary'}
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $script -Action Check
if($LASTEXITCODE){throw 'Portproxy Check failed'}
'V8_BUILD_SHA256='+(Get-FileHash $exe).Hash
'PORTPROXY_APPLY_EXECUTED=NO'
'LIVE_SERVERS_UNCHANGED'
