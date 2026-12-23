namespace AutoDNS;

sealed class Transaction(Func<Link,Config> read,Action<Link,Config> write,Action<State> save,Func<bool> test)
{
    void Replace(Link link,Config expected,Config target)
    {
        var live=read(link);
        if(live.Same(target)) return;
        if(!live.Same(expected)) throw new InvalidOperationException($"External DNS change on {link}. Review manually.");
        write(link,target);
        if(!read(link).Same(target)) throw new InvalidOperationException($"DNS verification failed on {link}.");
    }

    public State Enable(State old,Provider provider,Link[] links)
    {
        if(old.Pending) throw new InvalidOperationException("Retry restoration first.");
        if(links.Length==0) throw new InvalidOperationException("Connect physical Wi-Fi or Ethernet first.");
        if(old.Entries.Any(e=>!links.Contains(e.Link)))
            throw new InvalidOperationException("Reconnect missing adapters before switching providers.");
        List<Entry> plan=[];
        foreach(var link in links)
        {
            var live=read(link);
            var previous=old.Entries.SingleOrDefault(e=>e.Link==link);
            if(previous!=null && !live.Same(previous.Applied))
                throw new InvalidOperationException($"DNS changed outside AutoDNS on {link}.");
            plan.Add(new(link,previous?.Original??live,provider.For(link.V6),live));
        }
        State staged=new(provider,plan,"Interrupted. Retry restore.",true);
        save(staged);
        List<Entry> attempted=[];
        try
        {
            foreach(var e in plan)
            {
                if(!read(e.Link).Same(e.Before!)) throw new InvalidOperationException("Network changed. Retry.");
                attempted.Add(e);
                Replace(e.Link,e.Before!,e.Applied);
            }
            if(!test()) throw new InvalidOperationException("DNS lookup failed. Check connection or captive portal.");
            if(plan.Any(e=>!read(e.Link).Same(e.Applied))) throw new InvalidOperationException("Settings changed during verification.");
            State done=new(provider,plan.Select(e=>e with{Before=null}).ToList(),"Strict DoH verified. Windows lookup passed.");
            save(done);
            return done;
        }
        catch(Exception error)
        {
            var failed=new List<Entry>();
            attempted.Reverse();
            foreach(var e in attempted)
            {
                try { Replace(e.Link,e.Applied,e.Before!); }
                catch { failed.Add(e); }
            }
            var outcome=failed.Count==0 ? old with{Result=error.Message+" Previous settings retained."} :
                new State(old.Selected??provider,old.Entries.Where(x=>failed.All(f=>f.Link!=x.Link)).Concat(failed).ToList(),
                    "Rollback incomplete. Retry restore. "+error.Message,true);
            save(outcome);
            throw new InvalidOperationException(outcome.Result);
        }
    }

    public State Disable(State old,Link[] available)
    {
        if(!old.Enabled) return old;
        var pending=new List<Entry>();
        string? reason=null;
        foreach(var e in old.Entries)
        {
            try
            {
                if(!available.Contains(e.Link)) throw new InvalidOperationException("Reconnect missing adapter.");
                var expected=e.Before!=null && read(e.Link).Same(e.Before)?e.Before:e.Applied;
                Replace(e.Link,expected,e.Original);
            }
            catch(Exception ex) { pending.Add(e); reason??=ex.Message; }
        }
        State result=new(old.Selected,pending,reason==null?"Original DNS restored.":"Retry restore. "+reason,reason!=null);
        save(result);
        if(reason!=null) throw new InvalidOperationException(result.Result);
        return result;
    }
}
