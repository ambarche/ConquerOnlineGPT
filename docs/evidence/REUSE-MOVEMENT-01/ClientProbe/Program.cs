using OpenConquer.Content;
using OpenConquer.Content.Map;
using OpenConquer.Networking.Game.Login;
var source=PackagedClientContentSource.Open(args[0]);
var map=GameMapContent.Load(source,GameMapCatalog.Load(source),1002);
var g=map.CellGrid;
Console.WriteLine($"CLIENT_MAP {map.ArchivePath} dimensions={g.Width}x{g.Height}");
foreach(var (x,y) in new (int,int)[]{(523,354),(518,355),(523,362),(519,348),(514,346)}) {
 var c=g.GetCell(x,y);
 Console.WriteLine($"CLIENT_CELL {x},{y} flag={c.PassabilityFlag} elevation={c.Elevation}");
}
using(var w=new StreamWriter(args[1])) {w.WriteLine($"{g.Width},{g.Height}");for(int y=0;y<g.Height;y++){for(int x=0;x<g.Width;x++)w.Write(g.GetCell(x,y).PassabilityFlag==0?'0':'1');w.WriteLine();}}
foreach(var (x,y) in new (ushort,ushort)[]{(518,355),(523,362)}) {
 byte[] packet=new byte[38];GameWorldAction10010.WriteGroundJump(packet,10000041,x,y,523,354,1002,2000);
 File.WriteAllBytes(Path.Combine(args[2],$"jump-{x}-{y}.bin"),packet.Concat(new byte[8]).ToArray());
}
byte[] reply=new byte[38];GameWorldAction10010.WriteCorrectionReply(reply,10000041,523,354,7,1002,2000);
File.WriteAllBytes(Path.Combine(args[2],"correction.bin"),reply.Concat(new byte[8]).ToArray());
