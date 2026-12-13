$ErrorActionPreference='Stop'
$r=Split-Path $PSScriptRoot
$root='D:\CQ GPT\5517 client'
$w=$PSScriptRoot
$out="$w\LocalArt"
foreach($f in @{'ani\Control.ani'='A1DB47BAAEB2F75EEA3B5216378F97D713C2AFEAEFE05EC02E6F584794532D27';'ini\GUI.ini'='9820AB992E9E8AEA5BF8DA570D7BAB6F2F4E8225A483BA5BB19B4A8FAA5CD027';'ini\GUI800X600.ini'='384D9FDCD3F650CD22E7B63D53F162F52D3BBBADB648F79DD8E7600501F093A3'}.GetEnumerator()){if((Get-FileHash "$root\$($f.Key)").Hash -ne $f.Value){throw 'Retail reference drift'}}
New-Item -ItemType Directory -Force -Path "$w\ArtProbe",$out|Out-Null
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
var assets=Path.GetFullPath(args[1]);
var ctrl=AniIndexFile.Load(src,"ani/Control.Ani",ContentLookupMode.LooseThenPackage);
var faces=AniIndexFile.Load(src,"ani/NpcFace.Ani",ContentLookupMode.LooseThenPackage);
foreach(var id in new[]{"Dialog6","Dialog7","Dialog12","Dialog27","Dialog31","Dialog53","Main3_RoleBG","Dialog9","Face1","Face7"})
{
 var section=(id.StartsWith("Face")?faces:ctrl).GetRequiredSection(id);
 for(int i=0;i<section.FrameCount;i++)
 {
  var path=section.FramePaths[i].Replace('\\','/');
  byte[] bytes=ContentReader.ReadRequiredBytes(src,path,ContentLookupMode.LooseThenPackage,4194304);
  var im=DdsImageReader.Decode(bytes,allowLegacyMissingLinearSize:true);
  string name=id+"-"+i;
  File.WriteAllBytes(Path.Combine(assets,name+".dds"),bytes);
  Console.WriteLine($"{Convert.ToHexString(SHA256.HashData(bytes))} {name} {path} {im.Width}x{im.Height}");
  using var w=new BinaryWriter(File.Create(Path.Combine(assets,name+".bmp")));
  var pixels=im.Pixels.Span;
  w.Write((ushort)0x4D42);w.Write(54+pixels.Length);w.Write(0);w.Write(54);w.Write(40);
  w.Write(im.Width);w.Write(-im.Height);w.Write((ushort)1);w.Write((ushort)32);w.Write(0);w.Write(pixels.Length);
  for(int k=0;k<4;k++)w.Write(0);
  for(int k=0;k<pixels.Length;k+=4){w.Write(pixels[k+2]);w.Write(pixels[k+1]);w.Write(pixels[k]);w.Write(pixels[k+3]);}
 }
}
'@
[IO.File]::WriteAllText("$w\ArtProbe\ArtProbe.csproj",$project,$enc)
[IO.File]::WriteAllText("$w\ArtProbe\Program.cs",$code,$enc)
$env:DOTNET_CLI_HOME="$r\..\dotnet-home"
& "$r\..\dotnet\dotnet.exe" build "$w\ArtProbe\ArtProbe.csproj" -c Release --nologo
if($LASTEXITCODE){exit $LASTEXITCODE}
& "$r\..\dotnet\dotnet.exe" "$w\ArtProbe\bin\Release\net10.0\ArtProbe.dll" $root $out | Tee-Object -FilePath "$w\LocalArt.sha256"
exit $LASTEXITCODE
