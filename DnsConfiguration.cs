using System.ComponentModel;
using System.Runtime.InteropServices;

namespace AutoDNS;

// netioapi.h, DNS_INTERFACE_SETTINGS3. Only write NameServer and its indexed DoH properties.
static unsafe class Native
{
    struct Settings
    {
        public uint Version;
        public ulong Flags;
        public nint Domain, Servers, Search;
        public uint Registration, RegisterName, Llmnr, QueryName;
        public nint Profile;
        public uint DisableQueries;
        public nint Supplemental;
        public uint Count;
        public Property* Props;
        public uint ProfileCount;
        public nint ProfileProps;
    }
    struct Property { public int Version, Index, Type; public Encryption* Value; }
    struct Encryption { public nint Template; public ulong Flags; }

    [DllImport("iphlpapi.dll")] static extern int GetInterfaceDnsSettings(Guid id,ref Settings s);
    [DllImport("iphlpapi.dll")] static extern int SetInterfaceDnsSettings(Guid id,ref Settings s);
    [DllImport("iphlpapi.dll")] static extern void FreeInterfaceDnsSettings(ref Settings s);
    static Settings Init(Link l)=>new(){Version=3,Flags=l.V6?1UL:0};
    static void Check(int error) { if(error!=0) throw new Win32Exception(error); }

    public static Config Read(Link l)
    {
        var s=Init(l);
        Check(GetInterfaceDnsSettings(l.Id,ref s));
        try
        {
            var ips=(Marshal.PtrToStringUni(s.Servers)??"").Split([',',' '],StringSplitOptions.RemoveEmptyEntries)
                .Select(Provider.Canonical).ToArray();
            if(!string.IsNullOrWhiteSpace(Marshal.PtrToStringUni(s.Profile)) || s.ProfileCount!=0 ||
               ips.Length>32 || ips.Any(x=>x.Contains(':')!=l.V6) || s.Count>ips.Length)
                throw new InvalidOperationException("Profile DNS or unsupported settings detected. No overwrite.");
            var entries=new List<Doh>();
            for(int i=0;i<s.Count;i++)
            {
                var p=s.Props[i];
                if(p.Type!=1 || p.Version!=1 || p.Value==null || p.Index<0 || p.Index>=ips.Length ||
                   entries.Any(x=>x.Index==p.Index) || p.Value->Flags>15)
                    throw new InvalidOperationException("Unsupported DNS property. No overwrite.");
                entries.Add(new(p.Index,p.Value->Flags,Marshal.PtrToStringUni(p.Value->Template)));
            }
            return new(string.Join(',',ips),entries.OrderBy(x=>x.Index).ToArray());
        }
        finally { FreeInterfaceDnsSettings(ref s); }
    }

    public static void Write(Link link,Config value)
    {
        var s=Init(link);
        s.Flags|=2;
        int n=value.Encryption.Length;
        Property* props=stackalloc Property[n];
        Encryption* data=stackalloc Encryption[n];
        int allocated=0;
        try
        {
            s.Servers=Marshal.StringToHGlobalUni(value.Servers);
            if(n>0)
            {
                s.Flags|=0x1000;
                s.Count=(uint)n;
                s.Props=props;
                for(int i=0;i<n;i++)
                {
                    var d=value.Encryption[i];
                    data[i]=new(){Template=Marshal.StringToHGlobalUni(d.Template),Flags=d.Flags};
                    allocated++;
                    props[i]=new(){Version=1,Index=d.Index,Type=1,Value=data+i};
                }
            }
            Check(SetInterfaceDnsSettings(link.Id,ref s));
        }
        finally
        {
            Marshal.FreeHGlobal(s.Servers);
            for(int i=0;i<allocated;i++) Marshal.FreeHGlobal(data[i].Template);
        }
    }
}
