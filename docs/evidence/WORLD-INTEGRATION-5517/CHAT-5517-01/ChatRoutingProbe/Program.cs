using System.Reflection;
using OpenConquer.Client.World;
int n=0;
void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);n++;}
var type=typeof(WorldServicesView);
var channels=((uint Channel,string Name,bool Enabled)[])type.GetField("s_channels",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null)!;
Check(channels.Select(c=>c.Name).SequenceEqual(new[]{"Talk","Whisper","Team","Guild","Clan","Friend","World","Service"}),"eight menu rows in explicit order");
Check(channels.Select(c=>c.Channel).Distinct().Count()==8,"unique channel IDs");
Check(WorldServicesView.IsChannelEnabled(2021),"World selectable");
Check(!WorldServicesView.IsChannelEnabled(2006)&&!WorldServicesView.IsChannelEnabled(2014),"unverified routes not selectable");
Check(!WorldServicesView.IsChannelEnabled(999999),"unknown channel disabled");
Check(WorldServicesView.TryResolveChat("WorldTest",2021,"",out var ch,out var dest,out var msg,out _)&&ch==2021&&dest=="ALLUSERS"&&msg=="WorldTest","World message resolves");
Check(!WorldServicesView.TryResolveChat("ClanTest",2006,"",out _,out _,out _,out var notice)&&notice.Length>0,"Clan route rejected");
Check(!WorldServicesView.TryResolveChat("ServiceTest",2014,"",out _,out _,out _,out notice)&&notice.Length>0,"Service route rejected");
var top=type.GetMethod("ChannelMenuTop",BindingFlags.Static|BindingFlags.NonPublic)!;
Check((int)top.Invoke(null,new object[]{600})! ==353&&(int)top.Invoke(null,new object[]{768})! ==521,"menu fits both logical resolutions");
Console.WriteLine($"CLIENT TOTAL {n} PASS");
