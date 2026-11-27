# Stage a bounded Albetros login fix without replacing a running server.
# Requires the previously reviewed and locally compiled Runtime-Local copy.
param(
    [string]$Root = 'D:\CQ GPT\Albetros-Validation',
    [string]$StageName = 'LoginHardening-Stage'
)
$ErrorActionPreference = 'Stop'
$src = Join-Path $Root 'Runtime-Local\Albetros.Login'
$stage = Join-Path $Root $StageName
if (Test-Path -LiteralPath $stage) { throw 'Stage already exists; no overwrite' }
New-Item -ItemType Directory -Path $stage | Out-Null
[xml]$proj = Get-Content -LiteralPath (Join-Path $src 'Albetros.Login.csproj')
$files = @($proj.Project.ItemGroup.Compile | ForEach-Object {$_.Include} | Where-Object {$_})
if ($files.Count -ne 6) { throw 'Unexpected compile item count' }
foreach ($f in $files) {
    $to = Join-Path $stage $f
    New-Item -ItemType Directory -Path (Split-Path $to) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $src $f) -Destination $to
}
$file = Join-Path $stage 'LoginServer.cs'
$s = [IO.File]::ReadAllText($file)
$pat = '(?m)^\s*Console\.Write(?:Line)?\([^\r\n]*\bpassword\b[^\r\n]*\);[^\r\n]*'
if ([regex]::Matches($s,$pat,'IgnoreCase').Count -ne 1) { throw 'Unexpected credential log count' }
$s = [regex]::Replace($s,$pat,'                        // Do not log credentials.','IgnoreCase')
$needle = 'user.Send(&response, response.Size);'
if ([regex]::Matches($s,[regex]::Escape($needle)).Count -ne 3) { throw 'Unexpected send count' }
$s = $s.Replace($needle,'SendAuthResponse(user, response);')
$anchor = '        public override void OnError('
if (!$s.Contains($anchor)) { throw 'Missing helper anchor' }
$helper = @'
        internal static byte[] EncodeAuthResponse(AuthResponsePacket response)
        {
            const int DefinedSize = 36;
            const int WireSize = 54;
            if (sizeof(AuthResponsePacket) != DefinedSize || response.Size != WireSize || response.Type != 1055)
                throw new InvalidOperationException("Unexpected auth response layout");
            var packet = new byte[WireSize];
            System.Runtime.InteropServices.Marshal.Copy((IntPtr)(&response), packet, 0, DefinedSize);
            return packet;
        }

        private static void SendAuthResponse(Player user, AuthResponsePacket response)
        {
            byte[] packet = EncodeAuthResponse(response);
            user.Send(packet, packet.Length);
        }

'@
$s = $s.Replace($anchor,$helper+$anchor)
[IO.File]::WriteAllText($file,$s)
$bin = Join-Path $src 'bin\Debug'
$refs = @('Albetros.Core.dll','Albetros.Encryption.dll','Albetros.Game.exe','msvcrt.dll','MySqlHandler.dll','NHibernate.dll')
foreach ($f in $refs) { Copy-Item -LiteralPath (Join-Path $bin $f) -Destination $stage }
$csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
$buildArgs = @('/nologo','/unsafe','/platform:x86','/target:exe',('/out:'+(Join-Path $stage 'Albetros.Login.exe')))
$buildArgs += @($refs | ForEach-Object {'/reference:'+(Join-Path $stage $_)})
$buildArgs += @($files | ForEach-Object {Join-Path $stage $_})
& $csc @buildArgs
if ($LASTEXITCODE -ne 0) { throw 'Login build failed' }
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'AlbetrosAuthResponseLayoutTest.cs') -Destination (Join-Path $stage 'AuthResponseLayoutTest.cs')
& $csc /nologo /platform:x86 /unsafe /target:exe ('/out:'+(Join-Path $stage 'AuthResponseLayoutTest.exe')) ('/reference:'+(Join-Path $stage 'Albetros.Core.dll')) ('/reference:'+(Join-Path $stage 'Albetros.Login.exe')) (Join-Path $stage 'AuthResponseLayoutTest.cs')
if ($LASTEXITCODE -ne 0) { throw 'Test build failed' }
& (Join-Path $stage 'AuthResponseLayoutTest.exe')
if ($LASTEXITCODE -ne 0) { throw 'Layout tests failed' }
Write-Output 'STAGED ONLY: no running processes or database changes.'
