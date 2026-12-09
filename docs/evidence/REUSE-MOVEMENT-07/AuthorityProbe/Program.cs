using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
foreach(var path in args.Take(2)){
 using var f=File.OpenRead(path); using var pe=new PEReader(f); var md=pe.GetMetadataReader();
 var found=false;
 foreach(var h in md.ManifestResources){
  var r=md.GetManifestResource(h);
  if(md.GetString(r.Name)!="OpenConquer.Client.Startup.Catalog.Authority.json" || !r.Implementation.IsNil)continue;
  var reader=pe.GetSectionData(pe.PEHeaders.CorHeader!.ResourcesDirectory.RelativeVirtualAddress).GetReader((int)r.Offset,pe.PEHeaders.CorHeader.ResourcesDirectory.Size-(int)r.Offset);
  byte[] bytes=reader.ReadBytes(reader.ReadInt32());
  Console.WriteLine($"{path}: SHA256={Convert.ToHexString(SHA256.HashData(bytes))}");
  if(path==args[0] && args.Length>2)File.WriteAllBytes(args[2],bytes);
  found=true;
 }
 if(!found)Console.WriteLine($"{path}: AUTHORITY_ABSENT");
}
