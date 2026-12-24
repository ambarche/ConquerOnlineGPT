using System;
partial class Program {
    internal static int Cp03Smoke() {
        string pass=Environment.GetEnvironmentVariable("CE_CP03_SMOKE_PASSWORD");
        Environment.SetEnvironmentVariable("CE_CP03_SMOKE_PASSWORD",null);
        if(String.IsNullOrEmpty(pass))return 2;
        bool started=false, stopped=false;
        try {
            StartServerPair(pass,"Champions_EU","520");
            started=IntegratedReady();
            if(started)Log("CP03_START_READY");
        } catch(Exception e){Log("CP03_START_FAIL "+Program.StopDiagnostic(e));}
        finally {
            pass=null;
            try {if(HasIntegratedChildren)stopped=StopServerPair();}catch(Exception e){Log("CP03_STOP_FAIL "+Program.StopDiagnostic(e));}
        }
        if(started&&stopped&&!HasIntegratedChildren&&!Port(5816)&&!Port(9959)&&!Port(9960)){
            Log("CP03_START_STOP_PASS");return 0;
        }
        Log("CP03_START_STOP_UNVERIFIED");return 1;
    }
}