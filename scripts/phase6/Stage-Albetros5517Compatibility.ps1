# Stage an opt-in 5517 response layout using the already reviewed login hardening stage.
# Does not activate or restart Albetros. No credentials or third-party source are committed.
param(
    [string]$Root = 'D:\CQ GPT\Albetros-Validation',
    [string]$StageName = 'Login5517-Compatibility-Stage'
)
$ErrorActionPreference='Stop'
$src=Join-Path $Root 'LoginHardening-Stage'
$stage=Join-Path $Root $StageName
if(Test-Path -LiteralPath $stage){throw 'Stage already exists'}
New-Item -ItemType Directory -Path $stage | Out-Null
$refs=@('Albetros.Core.dll','Albetros.Encryption.dll','Albetros.Game.exe','msvcrt.dll','MySqlHandler.dll','NHibernate.dll')
foreach($n in @('Account.cs','Database.cs','Kernel.cs','LoginServer.cs','Player.cs','Properties')+$refs){
    Copy-Item -LiteralPath (Join-Path $src $n) -Destination $stage -Recurse
}
$p=Join-Path $stage 'LoginServer.cs'
$s=[IO.File]::ReadAllText($p)
$old='            var packet = new byte[WireSize];'
$new=@'
            // Private 5517 compatibility mode. Preserve the previously tested
            // legacy 54-byte response unless explicitly enabled.
            bool standard5517 = string.Equals(Environment.GetEnvironmentVariable("ALBETROS_AUTH_5517"), "1", StringComparison.Ordinal);
            int actualSize = standard5517 ? DefinedSize : WireSize;
            response.Size = (ushort)actualSize;
            var packet = new byte[actualSize];
'@
if(([regex]::Matches($s,[regex]::Escape($old))).Count -ne 1 -or !$s.Contains('const int WireSize = 54;') -or !$s.Contains('const int DefinedSize = 36;')){throw 'Unexpected encoder source'}
[IO.File]::WriteAllText($p,$s.Replace($old,$new))
$csc='C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
$buildArgs=@('/nologo','/unsafe','/platform:x86','/target:exe',("/out:"+ (Join-Path $stage 'Albetros.Login.exe')))
$buildArgs+=@($refs|ForEach-Object{"/reference:"+(Join-Path $stage $_)})
$buildArgs+=@(Get-ChildItem -LiteralPath $stage -Recurse -File -Filter '*.cs'|ForEach-Object FullName)
& $csc @buildArgs
if($LASTEXITCODE -ne 0){throw 'Login build failed'}
$test=Join-Path $stage 'CompatibilityLayoutTest.cs'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Albetros5517CompatibilityLayoutTest.cs') -Destination $test
$testExe=Join-Path $stage 'CompatibilityLayoutTest.exe'
& $csc /nologo /unsafe /platform:x86 /target:exe ("/out:"+$testExe) ("/r:"+(Join-Path $stage 'Albetros.Core.dll')) ("/r:"+(Join-Path $stage 'Albetros.Login.exe')) $test
if($LASTEXITCODE -ne 0){throw 'Test build failed'}
& $testExe
if($LASTEXITCODE -ne 0){throw 'Layout test failed'}
Write-Output 'STAGED ONLY. No live process or database changes.'
