using OpenConquer.Client.World;
using OpenConquer.Content;
using OpenConquer.Content.Map;
int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;Console.WriteLine("PASS "+name);}
var src=PackagedClientContentSource.Open(args[0]);var g=GameMapContent.Load(src,GameMapCatalog.Load(src),1002).CellGrid;
bool Pass(int x,int y)=>x>=0&&y>=0&&x<g.Width&&y<g.Height&&g.GetCell(x,y).PassabilityFlag==0;
Check(Pass(430,361)&&!Pass(422,353),"actual rejected jump target blocked");
var m=new WorldMovementIntent();Check(!m.TrySetRoute(430,361,422,353,Pass),"blocked destination declined");
Check(!m.TrySetRoute(430,361,470,361,Pass),"distance bound");
bool Toy(int x,int y)=>x>=0&&x<8&&y>=0&&y<8&&!(x==3&&y<5);
Check(m.TrySetRoute(1,1,5,1,Toy)&&m.RouteLength>4,"detour around wall");
int count=m.RouteLength;int cx=1,cy=1;uint tick=1000;
for(int i=0;i<count;i++){
 Check(m.TryGetWalk(cx,cy,tick,out byte dir,out int nx,out int ny)&&Toy(nx,ny),"detour step "+i);
 m.Sent(nx,ny,tick,false);if(i==0)Check(!m.TryGetWalk(cx,cy,tick+500,out _,out _,out _),"one outstanding command");
 m.ObservePosition(nx,ny);cx=nx;cy=ny;tick+=500;
}
Check((cx,cy)==(5,1)&&m.RouteLength==0,"detour arrived");
m=new();Check(m.TrySetRoute(1,1,5,1,Toy),"replan seed");
Check(m.TryGetWalk(1,1,1000,out _,out int ex,out int ey),"replan first step");
m.Sent(ex,ey,1000,false);Check(m.TrySetRoute(1,1,1,6,Toy),"retarget pending step");
m.ObservePosition(ex,ey);Check(m.TryGetWalk(ex,ey,1500,out _,out _,out _),"retarget uses acknowledged origin");
m.Correct();Check(m.RouteLength==0&&!m.TryGetWalk(ex,ey,2000,out _,out _,out _),"correction clears route");
m=new();Check(!m.TrySetRoute(1,1,5,1,(x,y)=>x==1&&y==1||x==5&&y==1),"unreachable destination");
bool found=false;
for(int x=410;x<450&&!found;x++)for(int y=340;y<385&&!found;y++){
 if(!Pass(x,y))continue;
 for(int dx=4;dx<=10&&!found;dx++){
 if(!Pass(x+dx,y)||Enumerable.Range(1,dx-1).All(k=>Pass(x+k,y)))continue;
 m=new();if(!m.TrySetRoute(x,y,x+dx,y,Pass)||m.RouteLength<=dx)continue;
 int tx=x+dx;cx=x;cy=y;tick=1000;var route=new List<string>();route.Add($"{cx},{cy}");
 while(m.TryGetWalk(cx,cy,tick,out _,out int nx,out int ny)){
 if(!Pass(nx,ny))throw new Exception("blocked route step");
 m.Sent(nx,ny,tick,false);m.ObservePosition(nx,ny);cx=nx;cy=ny;route.Add($"{cx},{cy}");tick+=500;
 }
 if((cx,cy)!=(tx,y))throw new Exception("not arrived");
 File.WriteAllLines(args[1],route);Console.WriteLine("ACTUAL_MAP_ROUTE "+string.Join(" -> ",route));found=true;
 }
}
Check(found,"actual Twin City obstacle detour");
Console.WriteLine($"ROUTING_PASS checks={checks}");
