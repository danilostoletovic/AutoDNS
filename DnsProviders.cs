using System.Net;
using System.Net.Sockets;

namespace AutoDNS;

record Provider(string Name, string Addresses, string Endpoint)
{
    public static readonly Provider[] All =
    [
        new("Cloudflare","1.1.1.1,1.0.0.1,2606:4700:4700::1111,2606:4700:4700::1001","https://cloudflare-dns.com/dns-query"),
        new("Google Public DNS","8.8.8.8,8.8.4.4,2001:4860:4860::8888,2001:4860:4860::8844","https://dns.google/dns-query"),
        new("Quad9","9.9.9.9,149.112.112.112,2620:fe::fe,2620:fe::9","https://dns.quad9.net/dns-query"),
        new("AdGuard DNS","94.140.14.14,94.140.15.15,2a10:50c0::ad1:ff,2a10:50c0::ad2:ff","https://dns.adguard-dns.com/dns-query"),
        new("Custom","","")
    ];

    public static string Canonical(string value)
    {
        if (!IPAddress.TryParse(value,out var ip) || IPAddress.IsLoopback(ip) ||
            (ip.AddressFamily == AddressFamily.InterNetwork
                ? ip.ToString()!=value || ip.GetAddressBytes()[0] is 0 or >=224
                : ip.IsIPv4MappedToIPv6 || ip.IsIPv6Multicast || ip.IsIPv6LinkLocal ||
                  ip.Equals(IPAddress.IPv6Any) || value.Contains('%')))
            throw new ArgumentException("Enter valid unicast DNS addresses.");
        return ip.ToString();
    }

    public Provider Validate()
    {
        if (Name!="Custom" && !All.Contains(this)) throw new ArgumentException("Unknown provider.");
        if (Endpoint.Length>512 || Endpoint.Any(c=>c<=32 || c>=127 || c is '\\' or '"' or '#' or '?' or '@') ||
            !Uri.TryCreate(Endpoint,UriKind.Absolute,out var u) || u.Scheme!="https" ||
            !u.IsDefaultPort || u.HostNameType!=UriHostNameType.Dns || !u.Host.Contains('.') ||
            u.AbsolutePath=="/" || !u.IsWellFormedOriginalString())
            throw new ArgumentException("Use an HTTPS URL with a hostname and path, without credentials or query.");
        var list=Addresses.Split([',',' '],StringSplitOptions.RemoveEmptyEntries).Select(Canonical).ToArray();
        if (list.Length is <1 or >8 || list.Distinct().Count()!=list.Length)
            throw new ArgumentException("Enter 1–8 distinct server addresses.");
        return this with { Addresses=string.Join(',',list) };
    }

    public Config For(bool v6)
    {
        var ips=Addresses.Split(',').Where(x=>x.Contains(':')==v6).ToArray();
        if (ips.Length==0) throw new ArgumentException($"Missing IPv{(v6?6:4)} resolver.");
        return new(string.Join(',',ips),ips.Select((_,i)=>new Doh(i,2,Endpoint)).ToArray());
    }
}

record Doh(int Index, ulong Flags, string? Template);
record Config(string Servers, Doh[] Encryption)
{
    public bool Same(Config other)=>Servers==other.Servers && Encryption.SequenceEqual(other.Encryption);
    public string Summary=>Servers==""?"Automatic":Servers+" · "+
        (Encryption.Length==Servers.Split(',').Length && Encryption.All(x=>x.Flags==2)?"Strict DoH":
        Encryption.Length>0?"Check encryption":"No explicit DoH");
}
record Link(Guid Id,bool V6)
{
    public override string ToString()=>$"{Id:B} IPv{(V6?6:4)}";
}
