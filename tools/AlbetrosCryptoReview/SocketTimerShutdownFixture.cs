using System;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using Albetros.Core;
using Albetros.Core.Network;

internal static class SocketTimerShutdownFixture
{
    static int count;
    static void Check(bool ok){if(!ok)throw new Exception("assert "+(count+1));count++;}
    sealed class Probe : AsyncServer
    {
        public readonly CountdownEvent Accepted = new CountdownEvent(2);
        public readonly ManualResetEvent Entered = new ManualResetEvent(false);
        public readonly ManualResetEvent Release = new ManualResetEvent(false);
        public int Errors;
        public Probe() : base(0) {}
        public int Port { get { var field=typeof(AsyncServer).GetField("Server",BindingFlags.Instance|BindingFlags.NonPublic);return ((IPEndPoint)((Socket)field.GetValue(this)).LocalEndPoint).Port; } }
        public override bool OnClientConnect(ref IClientWrapper client){Accepted.Signal();return true;}
        public override void OnPacketReceive(IClientWrapper client, byte[] buffer){Entered.Set();Release.WaitOne();}
        public override void OnError(IClientWrapper client,Exception e){Interlocked.Increment(ref Errors);}
    }
    static void Main()
    {
        var probe=new Probe();
        using(var a=new TcpClient())
        using(var b=new TcpClient())
        using(var tick=new ManualResetEvent(false))
        {
            try{
                probe.Start();
                a.Connect(IPAddress.Loopback,probe.Port);b.Connect(IPAddress.Loopback,probe.Port);
                Check(probe.Accepted.Wait(3000));
                var timer=ShutdownTimers.Create(state=>ShutdownWork.Gate.Run(()=>tick.Set()),null,10,Timeout.Infinite);
                Check(tick.WaitOne(3000));
                a.GetStream().WriteByte(1);
                Check(probe.Entered.WaitOne(3000));
                ShutdownWork.Gate.Stop();probe.StopAccepting();
                Check(!ShutdownWork.Gate.WaitForDrain(10));
                probe.Release.Set();
                Check(ShutdownWork.Gate.WaitForDrain(3000));
                probe.CloseClients();ShutdownTimers.DisposeAll();
                b.ReceiveTimeout=3000; bool peerClosed=false; try { peerClosed=b.GetStream().ReadByte()==-1; } catch(System.IO.IOException error) { var socketError=error.InnerException as SocketException; peerClosed=socketError!=null && socketError.SocketErrorCode==SocketError.ConnectionReset; } Check(peerClosed);
                bool disposed=false;try{timer.Change(10,Timeout.Infinite);}catch(ObjectDisposedException){disposed=true;}
                Check(disposed);
                Check(!ShutdownWork.Gate.Run(()=>{throw new Exception("post-stop work");}));
            }finally{probe.Release.Set();probe.StopAccepting();probe.CloseClients();ShutdownTimers.DisposeAll();}
        }
        Console.WriteLine("PASS_COUNT="+count);
    }
}