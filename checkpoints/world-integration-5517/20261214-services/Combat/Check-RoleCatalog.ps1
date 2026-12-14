$ErrorActionPreference='Stop'
$r=Split-Path $PSScriptRoot
$root='D:\CQ GPT\5517 client'
$w=$PSScriptRoot
$out="$w\LocalArt"
New-Item -ItemType Directory -Force -Path "$w\MotionArtProbe",$out|Out-Null
$enc=[Text.UTF8Encoding]::new($false)
$project=@'
<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup>
<ItemGroup><Reference Include="OpenConquer.Content"><HintPath>../../Candidate-NpcHudMonsterVitals5517/OpenConquer.Content.dll</HintPath></Reference></ItemGroup>
</Project>
'@
$code=@'
using System.Security.Cryptography;
using OpenConquer.Content;
using OpenConquer.Content.Ani;
using OpenConquer.Content.Images;
var src=PackagedClientContentSource.Open(args[0]);
var catalog=OpenConquer.Content.Mesh.C3RoleCatalog.Load(src);
foreach(ulong key in new ulong[]{222000320,224000320,233000320,233000401,233000100,104000270,104000340,104000320,3601320,3601401})
 Console.WriteLine($"ARCHIVE {key} "+(catalog.TryResolveMotionPath("body",key,out var resolved)?resolved:"UNRESOLVED"));
foreach(var family in new[]{"0001","0002","0003","0004","monster/222","monster/224","monster/108","monster/133","monster/104N"})
foreach(var action in (family.StartsWith("monster")?new[]{100,101,310,320,340,401}:new[]{320,401}))
{
 string path=family.StartsWith("monster")?$"c3/{family}/{action}.c3":$"c3/{family}/601/{action}.c3";
 if(!src.TryOpenRead(path,ContentLookupMode.PackageOnly,out var stream)) {Console.WriteLine("MISSING "+path);continue;}
 using(stream) Console.WriteLine($"{Convert.ToHexString(SHA256.HashData(stream))} {path} {stream.Position}");
}
'@
[IO.File]::WriteAllText("$w\MotionArtProbe\MotionArtProbe.csproj",$project,$enc)
[IO.File]::WriteAllText("$w\MotionArtProbe\Program.cs",$code,$enc)
$env:DOTNET_CLI_HOME="$r\..\dotnet-home"
& "$r\..\dotnet\dotnet.exe" build "$w\MotionArtProbe\MotionArtProbe.csproj" -c Release --nologo
if($LASTEXITCODE){exit $LASTEXITCODE}
& "$r\..\dotnet\dotnet.exe" "$w\MotionArtProbe\bin\Release\net10.0\MotionArtProbe.dll" $root $out | Tee-Object -FilePath "$w\MotionArt.sha256"
exit $LASTEXITCODE
