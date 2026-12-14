$ErrorActionPreference='Stop'
$w=$PSScriptRoot
$r=Split-Path $w
New-Item -ItemType Directory -Force -Path "$w\ContentProbe"|Out-Null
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
using OpenConquer.Content.Mesh;
using OpenConquer.Content.Images;
var src=PackagedClientContentSource.Open(args[0]);
if(!C3RoleCatalog.Load(src).TryResolve("r_weapon",601000,out var parts))throw new InvalidDataException("601000");
foreach(var part in parts)
foreach(var path in new[]{part.MeshPath,part.TexturePath})
foreach(var mode in new[]{ContentLookupMode.PackageOnly,ContentLookupMode.LooseOnly}){
 if(src.TryOpenRead(path,mode,out var s)){
  using(s) Console.WriteLine($"{mode} {path} {s.Length} {Convert.ToHexString(SHA256.HashData(s))}");
 } else Console.WriteLine($"{mode} {path} absent");
}
'@
[IO.File]::WriteAllText("$w\ContentProbe\ContentProbe.csproj",$project,$enc)
[IO.File]::WriteAllText("$w\ContentProbe\Program.cs",$code,$enc)
$env:DOTNET_CLI_HOME="$r\..\dotnet-home"
& "$r\..\dotnet\dotnet.exe" build "$w\ContentProbe\ContentProbe.csproj" -c Release --nologo
if($LASTEXITCODE){exit $LASTEXITCODE}
& "$r\..\dotnet\dotnet.exe" "$w\ContentProbe\bin\Release\net10.0\ContentProbe.dll" "$r\..\WORLD-INTEGRATION-03-AvailableMaps\payload" | Tee-Object -FilePath "$w\ContentProbe.log"
exit $LASTEXITCODE
