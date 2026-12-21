using System;
using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;

partial class Program
{
    // Windows IP Helper: IPv4 TCP_TABLE_OWNER_PID_LISTENER.
    // No socket connection or endpoint probe is performed.
    [DllImport("iphlpapi.dll", ExactSpelling=true)]
    static extern uint GetExtendedTcpTable(IntPtr table, ref uint size,
        [MarshalAs(UnmanagedType.Bool)] bool order, uint family, int tableClass, uint reserved);

    static bool OwnedPorts(Process owner, params int[] ports)
    {
        if(owner==null || owner.HasExited || ports==null || ports.Length==0) return false;
        IPAddress ip;
        if(!IPAddress.TryParse(BindAddress,out ip) || ip.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork) return false;
        uint address=BitConverter.ToUInt32(ip.GetAddressBytes(),0);
        uint pid=(uint)owner.Id;
        uint size=0;
        const uint insufficient=122, maxBytes=16*1024*1024;
        if(GetExtendedTcpTable(IntPtr.Zero,ref size,false,2,3,0)!=insufficient) return false;
        for(int attempt=0;attempt<3;attempt++)
        {
            if(size<4 || size>maxBytes) return false;
            uint allocated=size;
            IntPtr table=Marshal.AllocHGlobal((int)allocated);
            try
            {
                uint result=GetExtendedTcpTable(table,ref size,false,2,3,0);
                if(result==insufficient) continue;
                if(result!=0 || size<4 || size>allocated) return false;
                int count=Marshal.ReadInt32(table);
                const int rowBytes=24;
                if(count<0 || (long)count*rowBytes+4>size) return false;
                var matched=new System.Collections.Generic.HashSet<int>();
                for(int i=0;i<count;i++)
                {
                    int offset=4+i*rowBytes;
                    uint state=unchecked((uint)Marshal.ReadInt32(table,offset));
                    uint local=unchecked((uint)Marshal.ReadInt32(table,offset+4));
                    uint rawPort=unchecked((uint)Marshal.ReadInt32(table,offset+8));
                    uint actualPid=unchecked((uint)Marshal.ReadInt32(table,offset+20));
                    int port=(int)(((rawPort&255)<<8)|((rawPort>>8)&255));
                    if(state==2 && local==address && actualPid==pid) matched.Add(port);
                }
                foreach(int port in ports) if(!matched.Contains(port)) return false;
                return !owner.HasExited;
            }
            finally { Marshal.FreeHGlobal(table); }
        }
        return false;
    }
}