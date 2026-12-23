using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace AutoDNS;

record Adapter(Guid Id,string Name,bool Online,bool Physical,bool Vpn,Link[] Links);

static class NetworkAdapters
{
    [DllImport("iphlpapi.dll")] static extern int GetIfEntry2(ref Row row);
    // MIB_IF_ROW2 prefix through InterfaceAndOperStatusFlags, with space for counters.
    [StructLayout(LayoutKind.Explicit,Size=1536)]
    struct Row
    {
        [FieldOffset(8)] public int Index;
        [FieldOffset(12)] public Guid Id;
        [FieldOffset(1152)] public byte Flags;
    }

    public static bool Suspect(string name)=>new[]{"wi-fi direct","vpn","virtual","hyper-v","wsl","docker","loopback",
        "tap-","tunnel","wireguard","tailscale","zerotier","fortinet","anyconnect","globalprotect","wintun"}
        .Any(x=>name.Contains(x,StringComparison.OrdinalIgnoreCase));

    public static Adapter[] List()
    {
        var result=new List<Adapter>();
        foreach(var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if(!Guid.TryParse(nic.Id,out var id)) continue;
            var type=nic.NetworkInterfaceType;
            var props=nic.GetIPProperties();
            List<Link> links=[];
            if(nic.Supports(NetworkInterfaceComponent.IPv4)) links.Add(new(id,false));
            if(nic.Supports(NetworkInterfaceComponent.IPv6)) links.Add(new(id,true));
            var row=new Row{Index=nic.Supports(NetworkInterfaceComponent.IPv4)?props.GetIPv4Properties().Index:nic.Supports(NetworkInterfaceComponent.IPv6)?props.GetIPv6Properties().Index:0};
            var name=nic.Name+" "+nic.Description;
            bool hardware=type is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet &&
                !Suspect(name) && row.Index!=0 && GetIfEntry2(ref row)==0 && row.Id==id && (row.Flags&3)==1;
            bool vpn=type is NetworkInterfaceType.Ppp or NetworkInterfaceType.Tunnel ||
                (!hardware && type==NetworkInterfaceType.Ethernet &&
                (props.GatewayAddresses.Count>0 || props.DnsAddresses.Count>0 && (Suspect(name) || props.UnicastAddresses.Any(x=>!x.Address.IsIPv6LinkLocal))));
            result.Add(new(id,nic.Name,nic.OperationalStatus==OperationalStatus.Up,hardware,vpn,links.ToArray()));
        }
        return result.ToArray();
    }

    [DllImport("netapi32.dll",CharSet=CharSet.Unicode)]
    static extern int NetGetJoinInformation(string? server,out nint name,out int status);
    [DllImport("netapi32.dll")] static extern int NetApiBufferFree(nint buffer);

    public static void Guard(Adapter[] adapters)
    {
        if(adapters.Any(a=>a.Online && a.Vpn))
            throw new InvalidOperationException("Disconnect VPN or virtual gateway and retry.");
        int error=NetGetJoinInformation(null,out var name,out var status);
        if(name!=0) NetApiBufferFree(name);
        if(error!=0 || status is 0 or 3) throw new InvalidOperationException("Domain or unknown management state. Contact IT.");
        foreach(string path in new[]{
            @"SOFTWARE\Policies\Microsoft\Windows NT\DNSClient",
            @"SYSTEM\CurrentControlSet\Services\Dnscache\Parameters\DnsPolicyConfig",
            @"SOFTWARE\Microsoft\PolicyManager\current\device\ADMX_DnsClient",
            @"SYSTEM\CurrentControlSet\Control\CloudDomainJoin\JoinInfo",
            @"SOFTWARE\Microsoft\Provisioning\OMADM\Accounts"})
        {
            using var key=Registry.LocalMachine.OpenSubKey(path);
            if(key!=null && (key.ValueCount>0 || key.SubKeyCount>0))
                throw new InvalidOperationException("DNS policy or device management detected. Contact IT.");
        }
    }
}
