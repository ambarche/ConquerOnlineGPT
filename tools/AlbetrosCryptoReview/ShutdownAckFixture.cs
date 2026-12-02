using System;
using System.Diagnostics;
using System.Reflection;
using Albetros.Core;
internal static class ShutdownAckFixture
{
    static int count;
    static void Check(bool value){if(!value)throw new Exception("assert "+(count+1));count++;}
    static int Child(string mode)
    {
        string nonce;
        if(!ShutdownAck.TryRequest(Console.ReadLine(),out nonce))return 2;
        if(mode=="none")return 0;
        if(mode=="wrong")nonce=Guid.NewGuid().ToString("N");
        if(mode=="role"){ShutdownAck.Emit("Game",nonce);return 0;}
        if(mode=="pid"){Console.WriteLine(ShutdownAck.Line("Login",nonce,1));return 0;}
        ShutdownAck.Emit("Login",nonce);
        return mode=="fail"?1:0;
    }
    static bool Run(string mode)
    {
        var info=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"child "+mode){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,CreateNoWindow=true};
        using(var child=new Process{StartInfo=info})
        {
            var receipt=new ShutdownReceipt();
            child.OutputDataReceived+=(s,e)=>receipt.Observe(e.Data);
            if(!child.Start())throw new Exception("child start");
            child.BeginOutputReadLine();
            child.StandardInput.WriteLine(receipt.Begin("Login",child.Id));child.StandardInput.Close();
            return receipt.WaitForExitAndReceipt(child,1500);
        }
    }
    static int Main(string[] args)
    {
        if(args.Length==2&&args[0]=="child")return Child(args[1]);
        string nonce;
        Check(ShutdownAck.TryRequest("/quit "+Guid.NewGuid().ToString("N"),out nonce));
        Check(!ShutdownAck.TryRequest("/quit",out nonce));
        Check(!ShutdownAck.TryRequest("/quit "+new string('0',32),out nonce));
        Check(Run("ok"));Check(!Run("none"));Check(!Run("wrong"));Check(!Run("role"));Check(!Run("pid"));Check(!Run("fail"));
        Console.WriteLine("PASS_COUNT="+count);return 0;
    }
}