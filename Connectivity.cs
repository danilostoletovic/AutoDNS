using System.Runtime.InteropServices;

namespace AutoDNS;

static class Connectivity
{
    [DllImport("dnsapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int DnsQuery_W(string name,ushort type,uint options,nint extra,out nint records,nint reserved);
    [DllImport("dnsapi.dll")]
    static extern void DnsRecordListFree(nint records,int freeType);

    static bool Lookup()
    {
        // DNS_QUERY_BYPASS_CACHE | DNS_QUERY_NO_HOSTS_FILE | DNS_QUERY_TREAT_AS_FQDN
        int error=DnsQuery_W("www.microsoft.com.",1,0x1048,0,out var records,0);
        if(records!=0) DnsRecordListFree(records,1);
        return error==0 && records!=0;
    }

    public static bool Test()
    {
        try { return Task.Run(Lookup).WaitAsync(TimeSpan.FromSeconds(7)).GetAwaiter().GetResult(); }
        catch(TimeoutException) { return false; }
    }
}
