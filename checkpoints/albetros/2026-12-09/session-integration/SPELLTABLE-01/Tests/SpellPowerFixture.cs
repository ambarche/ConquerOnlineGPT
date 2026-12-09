using System;
using System.IO;
using Albetros.Game;
internal static class SpellPowerFixture
{
    static int passed;
    static void Check(bool value,string label) { if(!value)throw new Exception(label); Console.WriteLine("PASS "+label);passed++; }
    static SpellInformation Restore(){return new SpellInformation{ID=1105,Level=0,Sort=SpellSort.Heal,Target=SpellTarget.Self,NeedXP=1};}
    static bool Reject(SpellInformation s,int value){try{s.SetDatabasePower(value);return false;}catch(InvalidDataException e){return e.Message.Contains("column=power")&&e.Message.Contains("value="+value);}}
    static int Main(){
        var s=Restore();s.SetDatabasePower(-32768);
        Check(s.RestoreFullHealth && s.Power==0 && s.PowerPercent==0,"exact Restore sentinel");
        Check(s.RestoreAmount(25,100)==75,"missing health");
        Check(s.RestoreAmount(100,100)==0,"full health");
        Check(s.RestoreAmount(120,100)==0,"over max");
        Check(s.RestoreAmount(0,100)==0,"no revival");
        Check(s.RestoreAmount(1,uint.MaxValue)==uint.MaxValue-1,"uint upper boundary");
        s=new SpellInformation{ID=1000};s.SetDatabasePower(0);Check(!s.RestoreFullHealth&&s.Power==0&&s.PowerPercent==1,"ordinary zero");
        s.SetDatabasePower(1500);Check(s.Power==1500&&s.PowerPercent==5f,"ordinary percent");
        s.SetDatabasePower(65535);Check(s.Power==65535,"UInt16 max");
        Check(Reject(s,65536),"reject oversized");
        Check(Reject(s,-1),"reject negative");
        Check(Reject(s,-32768),"reject other spell sentinel");
        s=Restore();s.Level=1;Check(Reject(s,-32768),"reject wrong level");
        s=Restore();s.Sort=1;Check(Reject(s,-32768),"reject wrong sort");
        s=Restore();s.Target=1;Check(Reject(s,-32768),"reject wrong target");
        s=Restore();s.Multi=true;Check(Reject(s,-32768),"reject multi");
        s=Restore();s.NeedXP=0;Check(Reject(s,-32768),"reject missing XP contract");
        s=Restore();s.SetDatabasePower(-32768);s.SetDatabasePower(7);Check(!s.RestoreFullHealth&&s.Power==7&&s.RestoreAmount(1,100)==0,"no stale flag");
        Console.WriteLine("SPELL_POWER_FIXTURE_PASS "+passed);return 0;
    }
}