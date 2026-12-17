using System;
namespace Structures { public struct ProficiencySpellStructure {public ushort ID;public byte Level;public uint Exp;public ProficiencySpellStructure(ushort id,byte level,uint exp){ID=id;Level=level;Exp=exp;}} }
class FirstHit {
 internal static bool TryAdvanceNativeProgress(Structures.ProficiencySpellStructure prior, uint amount,
            uint threshold, bool proficiency, out Structures.ProficiencySpellStructure next)
        {
            next=prior;
            if(amount==0 || prior.ID==0 || prior.Exp>int.MaxValue || (!proficiency && threshold==0) ||
                prior.Level>=(proficiency?20:byte.MaxValue)) return false;
            ulong total=(ulong)prior.Exp+amount;
            // Preserve original strict proficiency threshold and inclusive skill threshold.
            if(proficiency?total>threshold:total>=threshold)
            {
                total-=threshold;
                next.Level++;
            }
            if(total>int.MaxValue) return false;
            next.Exp=(uint)total;
            return true;
        }
 static int n;
 static void Assert(bool ok,string text){if(!ok)throw new Exception(text);n++;}
 static int Main(){try{
 var first=new Structures.ProficiencySpellStructure(555,0,0);Structures.ProficiencySpellStructure next;
 Assert(TryAdvanceNativeProgress(first,0u+1u,100,true,out next)&&next.Level==0&&next.Exp==1,"first hit credit");
 Assert(TryAdvanceNativeProgress(first,100,100,true,out next)&&next.Level==0&&next.Exp==100,"strict threshold");
 Assert(TryAdvanceNativeProgress(first,101,100,true,out next)&&next.Level==1&&next.Exp==1,"level up");
 Assert(!TryAdvanceNativeProgress(first,0,100,true,out next),"zero reject");
 Assert(!TryAdvanceNativeProgress(first,uint.MaxValue,100,true,out next),"overflow reject");
 var old=new Structures.ProficiencySpellStructure(555,0,30);
 Assert(TryAdvanceNativeProgress(old,10,100,true,out next)&&next.Exp==40,"existing no reset");
 Assert(TryAdvanceNativeProgress(old,71,100,true,out next)&&next.Level==1&&next.Exp==1,"existing level up");
 Console.WriteLine("T52_FIRST_HIT_SOURCE_FIXTURE_PASS "+n);return 0;
 }catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}}
}