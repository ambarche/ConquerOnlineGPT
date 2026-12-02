using System;
namespace Albetros.Core
{
    internal static unsafe class ManagedMemory
    {
        internal static void* Copy(void* dst,void* src,int length)
        {
            if(length<0)throw new ArgumentOutOfRangeException("length");
            if(length==0)return dst;
            if(dst==null||src==null)throw new ArgumentNullException(dst==null?"dst":"src");
            Buffer.MemoryCopy(src,dst,length,length);
            return dst;
        }
        internal static void* Fill(void* dst,byte fill,int length)
        {
            if(length<0)throw new ArgumentOutOfRangeException("length");
            if(length==0)return dst;
            if(dst==null)throw new ArgumentNullException("dst");
            byte* p=(byte*)dst;
            for(int i=0;i<length;i++)p[i]=fill;
            return dst;
        }
    }
}
