namespace AutoDNS;
static class SelfTests
{
    public static void Run()
    {
        int count=0;
        void Check(bool valid){if(!valid) throw new Exception($"Check {count+1} failed"); count++;}
        void Reject(Action action)
        {
            try { action(); }
            catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or FormatException){count++;return;}
            throw new Exception($"Expected rejection {count+1}");
        }
        var first=Provider.All[0];
        Check(!Form1.Complete(true,"",""));
        Check(!Form1.Complete(true,"  ",first.Endpoint));
        Check(!Form1.Complete(true,first.Addresses,"\t"));
        Check(Form1.Complete(true,first.Addresses,first.Endpoint));
        Check(Form1.Complete(false,"",""));
        Check(Program.Change(first,(_,_)=>1223)==null);
        Check(Program.Parse(["--apply",Convert.ToBase64String(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(first))])==first);
        Check(Program.Parse(["--restore"])==null);
        Reject(()=>NetworkAdapters.Guard([new Adapter(Guid.NewGuid(),"VPN",true,false,true,[])]));
        Reject(()=>(first with {Name="Other"}).Validate());
        foreach(var p in Provider.All.Take(4))
            foreach(bool v in new[]{false,true}) Check(p.Validate().For(v).Encryption.Length==2);
        foreach(string ip in new[]{"127.0.0.1","::","fe80::1","1.2","1.2.3.999","::ffff:1.1.1.1"})
            Reject(()=>Provider.Canonical(ip));
        foreach(string url in new[]{"http://bad.test/dns","https://a@bad.test/dns","https://bad.test/","https://bad.test/dns#x"})
            Reject(()=>new Provider("Custom","1.1.1.1",url).Validate());
        Reject(()=>Program.Parse(["--restore","extra"]));
        Reject(()=>Program.Parse(["--apply","!"]));
        Check(NetworkAdapters.Suspect("Hyper-V Ethernet") && !NetworkAdapters.Suspect("Intel Wi-Fi"));
        var a=new Link(Guid.NewGuid(),false);
        var b=new Link(a.Id,true);
        Config manual=new("8.8.8.8",[new(0,1,null)]), automatic=new("",[]);
        Dictionary<Link,Config> data=new(){{a,manual},{b,automatic}};
        State saved=State.Empty;
        bool connected=true,fail=false,rollback=false;
        var tx=new Transaction(l=>data[l],(l,c)=>{
            if(fail && l==b || rollback && l==a && c.Same(manual)) throw new InvalidOperationException();
            data[l]=c;
        },s=>saved=s,()=>connected);
        Link[] links=[a,b];
        tx.Enable(saved,first,links);
        connected=false;
        Reject(()=>tx.Enable(saved,Provider.All[2],links));
        Check(data[a].Same(first.For(false)) && saved.Selected==first);
        connected=true;
        tx.Enable(saved,Provider.All[2],links);
        Check(saved.Entries[0].Original.Same(manual) && data[b].Same(Provider.All[2].For(true)));
        var file=Path.Combine(Directory.CreateTempSubdirectory().FullName,"preferences.json");
        try
        {
            Preferences.Mirror(file,State.Empty);
            Preferences.Mirror(file,saved);
            var copy=System.Text.Json.JsonSerializer.Deserialize<State>(File.ReadAllText(file))!;
            Check(copy.Entries[0].Original.Same(manual) && copy.Selected==Provider.All[2]);
        }
        finally { File.Delete(file); Directory.Delete(Path.GetDirectoryName(file)!); }
        data[b]=first.For(true);
        Reject(()=>tx.Disable(saved,links));
        Check(saved.Pending && data[a].Same(manual) && data[b].Same(first.For(true)));
        data[b]=Provider.All[2].For(true);
        tx.Disable(saved,links);
        Check(!saved.Enabled && data[b].Same(automatic));
        connected=false;
        Reject(()=>tx.Enable(saved,first,links));
        Check(data[a].Same(manual) && data[b].Same(automatic));
        connected=true;
        fail=true;
        Reject(()=>tx.Enable(saved,first,links));
        Check(!saved.Enabled && data[a].Same(manual));
        rollback=true;
        Reject(()=>tx.Enable(saved,first,links));
        Check(saved.Pending && saved.Entries.Count==1);
        rollback=false;
        tx.Disable(saved,links);
        Check(!saved.Enabled && data[a].Same(manual));
        Console.WriteLine($"{count} checks passed.");
    }
}
