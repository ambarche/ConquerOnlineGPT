using System;
using System.Collections.Generic;
using Albetros.Core;
internal static class CoordinatedShutdownFixture
{
    static int count;
    static void Check(bool ok) { if (!ok) throw new Exception("assert " + (count + 1)); count++; }
    static void Main()
    {
        var steps = new List<string>();
        Action stop = () => steps.Add("stop"), close = () => steps.Add("close"), save = () => steps.Add("save"), barrier = () => steps.Add("barrier"), finish = () => steps.Add("finish");
        ShutdownSequence.Run(stop, () => {steps.Add("drain"); return true;}, close, new[]{save}, new[]{barrier}, finish);
        Check(string.Join(",",steps) == "stop,drain,close,save,barrier,finish");
        steps.Clear();
        try { ShutdownSequence.Run(stop, () => false, close, new[]{save}, new[]{barrier}, finish); throw new Exception("missing timeout"); } catch (TimeoutException) {}
        Check(string.Join(",",steps) == "stop");
        steps.Clear();
        try { ShutdownSequence.Run(stop, () => true, close, new Action[]{() => {throw new InvalidOperationException();},save}, new[]{barrier}, finish); throw new Exception("missing aggregate"); } catch (AggregateException e) { Check(e.InnerExceptions.Count == 1); }
        Check(string.Join(",",steps) == "stop,close,save,barrier");
        steps.Clear();
        try { ShutdownSequence.Run(stop, () => true, () => {throw new Exception("close");}, new[]{save}, new Action[]{() => {throw new Exception("commit");}}, finish); throw new Exception("missing aggregate"); } catch (AggregateException e) { Check(e.InnerExceptions.Count == 2); }
        Check(string.Join(",",steps) == "stop,save");
        steps.Clear();
        ShutdownSequence.StopPair(() => { steps.Add("login"); return true; }, () => { steps.Add("game"); return true; });
        Check(string.Join(",",steps) == "login,game");
        steps.Clear();
        try { ShutdownSequence.StopPair(() => false, () => {steps.Add("game"); return true;}); throw new Exception("missing failure"); } catch (InvalidOperationException) {}
        Check(steps.Count == 0);
        try { ShutdownSequence.StopPair(() => true, () => false); throw new Exception("missing failure"); } catch (InvalidOperationException) { Check(true); }
        Console.WriteLine("PASS_COUNT=" + count);
    }
}