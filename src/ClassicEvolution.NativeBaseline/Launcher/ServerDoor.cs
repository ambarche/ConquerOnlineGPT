using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;

// Only in the server program: the one door for players on other PCs. Login and Game keep listening where they do now, on addresses
// that no other PC reaches; the door connects a player to these ports and to nothing else. It is closed until the owner opens it.
// It changes nothing in the firewall, the router or Windows. Login and Game see the address of this PC for everybody who comes in here.
internal static class ServerDoor
{
    internal static readonly int[] Ports={9959,9960,OriginalClientPin.GamePort,UpdateList.Port};

    internal static Passage Open(IPAddress address,int port,IPAddress inside,int[] ports)
    {
        return new Passage(address,port,1000,200,client=>Answer(client,inside,ports));
    }

    static async Task Answer(TcpClient client,IPAddress inside,int[] ports)
    {
        var asked=new byte[Passage.AskLength];
        if(!await Passage.Fill(client,asked,5000).ConfigureAwait(false)) return;
        int port=Passage.Asked(asked);
        if(port==0) return;
        TcpClient server=null;
        if(Array.IndexOf(ports,port)>=0)
        {
            try { server=await Passage.Connect(inside,port,3000).ConfigureAwait(false); }
            catch(SocketException) { /* that server is off */ }
            catch(IOException) { }
        }
        using(server)
        {
            await client.GetStream().WriteAsync(new[]{(byte)(server!=null?1:0)},0,1).ConfigureAwait(false);
            if(server!=null) await Passage.Join(client,server).ConfigureAwait(false);
        }
    }

    // The addresses of this PC where other PCs can come in: home network or VPN. Not the two of the game, not the ones that Windows
    // makes up itself without a network.
    internal static List<string> Addresses()
    {
        var found=new List<string>();
        foreach(var card in NetworkInterface.GetAllNetworkInterfaces())
        {
            if(card.OperationalStatus!=OperationalStatus.Up || card.NetworkInterfaceType==NetworkInterfaceType.Loopback) continue;
            foreach(var entry in card.GetIPProperties().UnicastAddresses)
            {
                string address=entry.Address.ToString();
                if(entry.Address.AddressFamily==AddressFamily.InterNetwork && !address.StartsWith("169.254.",StringComparison.Ordinal) &&
                    address!=OriginalClientPin.EndpointAddress) found.Add(address+"  ("+card.Name+")");
            }
        }
        return found;
    }
}
