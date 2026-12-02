using System;
using System.Linq;
using System.Threading.Tasks;
using Albetros.Core;
internal static unsafe class Fixture
{
    static int passed;
    static void Check(bool b,string name){if(!b)throw new Exception(name);Console.WriteLine("PASS "+name);passed++;}
    static bool Reject(Action action){try{action();return false;}catch(ArgumentException){return true;}catch(InvalidOperationException){return true;}}
    static int Main(){
        byte[] a=Enumerable.Range(0,40).Select(i=>(byte)i).ToArray(),b=new byte[40];
        fixed(byte* p=a,q=b){
            Check(ManagedMemory.Copy(q+2,p+3,20)==q+2&&b[1]==0&&b[2]==3&&b[21]==22&&b[22]==0,"copy exact bytes and guards");
            Check(ManagedMemory.Fill(q+4,0xA5,8)==q+4&&b[3]==4&&b[4]==0xA5&&b[11]==0xA5&&b[12]==13,"fill exact bytes and guards");
            ManagedMemory.Copy(p+2,p,12);Check(a[2]==0&&a[13]==11,"overlap copy");
        }
        Check(ManagedMemory.Copy(null,null,0)==null&&ManagedMemory.Fill(null,0,0)==null,"zero length");
        Check(Reject(()=>ManagedMemory.Copy(null,null,-1))&&Reject(()=>ManagedMemory.Fill(null,0,1)),"invalid arguments");
        var f=new PersistenceFailures();int completed=0;Parallel.For(0,64,i=>f.Run(()=>System.Threading.Interlocked.Increment(ref completed)));f.RequireSuccess();Check(completed==64,"successful save completion");
        var original=new InvalidOperationException("synthetic commit failure");
        try{f.Run(()=>{throw original;});throw new Exception("missing propagation");}catch(InvalidOperationException e){Check(object.ReferenceEquals(e,original),"commit exception propagated");}
        try{f.RequireSuccess();throw new Exception("missing failure");}catch(InvalidOperationException e){Check(object.ReferenceEquals(e.InnerException,original),"sticky persistence barrier");}
        f.Run(()=>{});Check(Reject(f.RequireSuccess),"later success does not hide earlier failure");
        Console.WriteLine("PASS_COUNT="+passed);return 0;
    }
}
