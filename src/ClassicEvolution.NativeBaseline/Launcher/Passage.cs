using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// How a player on another PC reaches the game (docs/DECISION.md, part S5); the shared half of both programs. The server program has
// one door (ServerDoor.cs), the launcher takes the connections of the unchanged client on its own PC and carries them there
// (LauncherRoad.cs). The one connecting to the door sends CEDOOR and the wanted port, two bytes, high byte first. The door answers
// 1 when that server took the connection, otherwise 0. After a 1 all bytes pass unchanged in both directions.
internal sealed class Passage : IDisposable
{
    internal const int DoorPort=18766;
    const string Greeting="CEDOOR";
    internal const int AskLength=8;

    readonly TcpListener listener;
    readonly Func<TcpClient,Task> serve;
    readonly int most,mostEach;
    readonly Dictionary<TcpClient,IPAddress> open=new Dictionary<TcpClient,IPAddress>();
    bool closed; // under the lock of "open"

    internal int Port { get { return ((IPEndPoint)listener.LocalEndpoint).Port; } }
    internal int Count { get { lock(open) return open.Count; } }

    // most: connections at one time; mostEach: of them from one address.
    internal Passage(IPAddress address,int port,int most,int mostEach,Func<TcpClient,Task> serve)
    {
        this.serve=serve; this.most=most; this.mostEach=mostEach;
        listener=new TcpListener(address,port) { ExclusiveAddressUse=true };
        listener.Start();
        new Thread(Accept) { IsBackground=true,Name="Passage" }.Start();
    }

    // Ends the connections too: a closed door lets nobody stay.
    public void Dispose()
    {
        TcpClient[] left;
        lock(open) { closed=true; left=open.Keys.ToArray(); }
        listener.Stop();
        foreach(var client in left) client.Close();
    }

    void Accept()
    {
        while(true)
        {
            TcpClient client;
            try { client=listener.AcceptTcpClient(); }
            catch(Exception) { lock(open) if(closed) return; Thread.Sleep(100); continue; }
            bool taken=false;
            try
            {
                var from=((IPEndPoint)client.Client.RemoteEndPoint).Address;
                lock(open)
                {
                    taken=!closed && open.Count<most && open.Values.Count(x=>x.Equals(from))<mostEach;
                    if(taken) open.Add(client,from);
                }
            }
            catch(SocketException) { /* gone already */ }
            if(taken) { var running=Serve(client); } else client.Close();
        }
    }

    async Task Serve(TcpClient client)
    {
        try { Prepare(client); await serve(client).ConfigureAwait(false); }
        catch(Exception) { /* ends only this connection */ }
        finally { lock(open) open.Remove(client); client.Close(); }
    }

    static void Prepare(TcpClient client)
    {
        client.NoDelay=true;
        // A PC that went off is noticed after about two minutes without a sign.
        var alive=new byte[12];
        BitConverter.GetBytes(1).CopyTo(alive,0); BitConverter.GetBytes(60000).CopyTo(alive,4); BitConverter.GetBytes(6000).CopyTo(alive,8);
        client.Client.IOControl(IOControlCode.KeepAliveValues,alive,null);
    }

    internal static async Task<TcpClient> Connect(IPAddress address,int port,int milliseconds)
    {
        var client=new TcpClient(AddressFamily.InterNetwork);
        try
        {
            var connecting=client.ConnectAsync(address,port);
            if(await Task.WhenAny(connecting,Task.Delay(milliseconds)).ConfigureAwait(false)!=connecting) throw new IOException("No answer.");
            await connecting.ConfigureAwait(false);
            Prepare(client);
            return client;
        }
        catch { client.Close(); throw; }
    }

    // The whole buffer in time, or false; then the caller closes the connection.
    internal static async Task<bool> Fill(TcpClient client,byte[] buffer,int milliseconds)
    {
        var stream=client.GetStream(); var limit=Task.Delay(milliseconds);
        for(int count=0;count<buffer.Length;)
        {
            var reading=stream.ReadAsync(buffer,count,buffer.Length-count);
            if(await Task.WhenAny(reading,limit).ConfigureAwait(false)!=reading) return false;
            int read=await reading.ConfigureAwait(false);
            if(read<=0) return false;
            count+=read;
        }
        return true;
    }

    static byte[] Ask(int port)
    {
        var bytes=new byte[AskLength];
        Encoding.ASCII.GetBytes(Greeting).CopyTo(bytes,0); bytes[6]=(byte)(port>>8); bytes[7]=(byte)port;
        return bytes;
    }
    // The wanted port, or 0 when it is not our launcher that asks.
    internal static int Asked(byte[] bytes)
    {
        return bytes.Length==AskLength && Encoding.ASCII.GetString(bytes,0,Greeting.Length)==Greeting?bytes[6]<<8|bytes[7]:0;
    }

    // A connection through the door to that server, or null when the door says no.
    internal static async Task<TcpClient> Through(IPAddress door,int doorPort,int wanted)
    {
        var client=await Connect(door,doorPort,4000).ConfigureAwait(false);
        bool good=false;
        try
        {
            var ask=Ask(wanted); var answer=new byte[1];
            await client.GetStream().WriteAsync(ask,0,ask.Length).ConfigureAwait(false);
            good=await Fill(client,answer,5000).ConfigureAwait(false) && answer[0]==1;
            return good?client:null;
        }
        finally { if(!good) client.Close(); }
    }

    // Both directions, until one side ends; the other one then has five seconds for its last bytes.
    internal static async Task Join(TcpClient one,TcpClient other)
    {
        Task there=Copy(one,other),back=Copy(other,one),both=Task.WhenAll(there,back);
        await Task.WhenAny(there,back).ConfigureAwait(false);
        await Task.WhenAny(both,Task.Delay(5000)).ConfigureAwait(false);
    }
    static async Task Copy(TcpClient from,TcpClient to)
    {
        try { await from.GetStream().CopyToAsync(to.GetStream(),16384).ConfigureAwait(false); }
        catch(Exception) { /* the connection broke; the other side hears it now */ }
        try { to.Client.Shutdown(SocketShutdown.Send); }
        catch(Exception) { /* closed already */ }
    }

    // Windows lets a socket bind only to an address of this PC. Nothing is sent.
    internal static bool IsAddressOfThisPc(string address)
    {
        try
        {
            using(var probe=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp))
                probe.Bind(new IPEndPoint(IPAddress.Parse(address),0));
            return true;
        }
        catch(SocketException) { return false; }
    }

    // After Windows was asked for addresses. Goes on as soon as they are there, whatever the asked program still does.
    // ended: true when that program is over (Windows then needs a moment), false when it said no.
    internal static bool AwaitAddresses(Func<bool> there,System.Threading.Tasks.Task<bool> ended,int limit,System.Threading.CancellationToken stop)
    {
        var time=System.Diagnostics.Stopwatch.StartNew();
        long end=limit; bool over=false;
        while(true)
        {
            stop.ThrowIfCancellationRequested();
            if(there()) return true;
            if(!over && ended.IsCompleted)
            {
                if(!ended.Result) return false;
                over=true; end=Math.Min(end,time.ElapsedMilliseconds+5000);
            }
            if(time.ElapsedMilliseconds>=end) return false;
            stop.WaitHandle.WaitOne(250);
        }
    }
}
