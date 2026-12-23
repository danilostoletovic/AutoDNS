namespace AutoDNS;

sealed class Form1:Form
{
    readonly Label state=new(){TextAlign=ContentAlignment.MiddleRight};
    readonly Button toggle=new(){Font=new Font("Segoe UI",15,FontStyle.Bold),FlatStyle=FlatStyle.Flat};
    readonly ComboBox provider=new(){DropDownStyle=ComboBoxStyle.DropDownList};
    readonly Label ipLabel=new(){Text="Server IPs"};
    readonly Label urlLabel=new(){Text="DoH URL"};
    readonly TextBox ips=new(){PlaceholderText="IPv4 and IPv6 addresses, comma separated"};
    readonly TextBox url=new(){PlaceholderText="https://resolver.example/dns-query"};
    readonly Label network=new(){AutoEllipsis=true};
    readonly Label message=new();
    readonly Button test=new(){Text="&Test connection"};
    readonly Button apply=new(){Text="&Apply changes"};
    State current=State.Empty;
    bool working;
    bool stateKnown;
    readonly bool dark=SystemInformation.HighContrast?false:
        Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is 0;

    public Form1()
    {
        Text="AutoDNS";
        Icon=new Icon(typeof(Form1).Assembly.GetManifestResourceStream("AutoDNS.Assets.AutoDNS.ico")!);
        Font=new Font("Segoe UI",10);
        AutoScaleDimensions=new SizeF(96,96);
        AutoScaleMode=AutoScaleMode.Dpi;
        FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        BackColor=dark?Color.FromArgb(31,33,38):SystemColors.Window;
        ForeColor=dark?Color.White:SystemColors.WindowText;
        ClientSize=new Size(436,440);
        void Add(Control c,string name,int y,int h,int x=24,int w=388)
        {
            c.AccessibleName=name;
            c.SetBounds(x,y,w,h);
            if(c is not Label && c is not ComboBox && dark) c.BackColor=Color.FromArgb(53,57,65);
            Controls.Add(c);
        }
        Add(new Label{Text="AutoDNS",Font=new Font("Segoe UI",20,FontStyle.Bold)},"AutoDNS",16,46,24,220);
        Add(state,"Private DNS state",20,36,244,168);
        Add(toggle,"Toggle private DNS",74,60);
        Add(new Label{Text="DNS provider"},"DNS provider",151,23);
        Add(provider,"DNS provider",177,30);
        provider.Items.AddRange(Provider.All.Select(p=>p.Name).ToArray());
        Add(ipLabel,"DNS addresses",219,28,24,113);
        Add(ips,"Server addresses",216,30,139,273);
        Add(urlLabel,"DoH endpoint",255,28,24,113);
        Add(url,"HTTPS endpoint",252,30,139,273);
        Add(network,"Network configuration",222,68);
        Add(message,"Result",300,65);
        Add(test,"Test connection",380,38,24,188);
        Add(apply,"Apply selected provider",380,38,224,188);
        provider.SelectedIndexChanged+=(_,_)=>Arrange();
        ips.TextChanged+=(_,_)=>UpdateActions();
        url.TextChanged+=(_,_)=>UpdateActions();
        toggle.Click+=async (_,_)=>await Run(current.Enabled?owner=>Program.Change(null,owner):null);
        apply.Click+=async (_,_)=>await Run(null);
        test.Click+=async (_,_)=>await Run(_=>Connectivity.Test()?"Windows DNS lookup passed.":"Lookup failed. Check your connection or sign in to the network.");
        FormClosing+=(_,e)=>e.Cancel=working;
        RefreshState(null);
        var selected=current.Selected??Provider.All[0];
        provider.SelectedIndex=Math.Max(0,Array.FindIndex(Provider.All,p=>p.Name==selected.Name));
        if(selected.Name=="Custom"){ ips.Text=selected.Addresses; url.Text=selected.Endpoint; }
    }

    void Arrange()
    {
        bool custom=provider.SelectedIndex==4;
        ipLabel.Visible=urlLabel.Visible=ips.Visible=url.Visible=custom;
        int offset=custom?76:0;
        int ScaleY(int v)=>(int)Math.Round(v*toggle.Width/388.0);
        ClientSize=new Size(ClientSize.Width,ScaleY(440+offset));
        network.Top=ScaleY(222+offset);
        message.Top=ScaleY(290+offset);
        test.Top=apply.Top=ScaleY(380+offset);
        UpdateActions();
    }

    internal static bool Complete(bool custom,string addresses,string endpoint)=>
        !custom || (!string.IsNullOrWhiteSpace(addresses) && !string.IsNullOrWhiteSpace(endpoint));

    bool HasInput=>provider.SelectedIndex>=0 && Complete(provider.SelectedIndex==4,ips.Text,url.Text);

    void UpdateActions()
    {
        provider.Enabled=ips.Enabled=url.Enabled=test.Enabled=!working;
        apply.Enabled=!working && stateKnown && HasInput;
        toggle.Enabled=!working && (current.Enabled || stateKnown && HasInput);
    }

    async Task Run(Func<nint,string?>? action)
    {
        if(working || action==null && (!stateKnown || !HasInput)) return;
        var owner=Handle;
        var focused=ActiveControl;
        working=true;
        UpdateActions();
        message.Text="Checking settings…";
        string? result;
        try
        {
            // Snapshot input on the UI thread before the UAC round trip.
            if(action==null)
            {
                var p=Provider.All[provider.SelectedIndex];
                if(p.Name=="Custom") p=new("Custom",ips.Text.Trim(),url.Text.Trim());
                result=await Task.Run(()=>Program.Change(p.Validate(),owner));
            }
            else result=await Task.Run(()=>action(owner));
        }
        catch(Exception ex){result=ex.Message;}
        finally { working=false; }
        RefreshState(result??"Cancelled. DNS settings unchanged.");
        if(focused?.CanSelect==true) ActiveControl=focused;
    }

    public static string Status()
    {
        var s=Preferences.Read();
        var lines=new List<string>{s.Pending?"RESTORE PENDING":s.Enabled?"Managed • "+s.Selected?.Name:"OFF",s.Result};
        var all=NetworkAdapters.List();
        try { NetworkAdapters.Guard(all); }
        catch(Exception ex) { lines.Add("Changes blocked: "+ex.Message); }
        foreach(var a in all.Where(a=>a.Physical))
        {
            lines.Add(a.Name+(a.Online?" connected":" offline"));
            foreach(var l in a.Links)
            {
                var live=Native.Read(l);
                var e=s.Entries.Find(x=>x.Link==l);
                lines.Add($"{l} {live.Summary} {string.Join(" ",live.Encryption.Select(d=>d.Template))} "+
                    (e==null?"unmanaged":live.Same(e.Applied)?"matches":"changed"));
            }
        }
        return string.Join(Environment.NewLine,lines);
    }

    void RefreshState(string? result)
    {
        try
        {
            current=Preferences.Read();
            var adapters=NetworkAdapters.List().Where(a=>a.Physical).ToArray();
            var active=adapters.Where(a=>a.Online).ToArray();
            var live=adapters.Where(a=>a.Online || current.Entries.Any(e=>e.Link.Id==a.Id)).SelectMany(a=>a.Links).ToDictionary(l=>l,Native.Read);
            bool changed=current.Entries.Any(e=>!live.TryGetValue(e.Link,out var c) || !c.Same(e.Applied));
            bool uncovered=active.SelectMany(a=>a.Links).Any(l=>current.Entries.All(e=>e.Link!=l));
            bool warning=current.Pending || changed || current.Enabled && uncovered;
            state.Text=warning?"CHECK DNS":current.Enabled?"ON  ·  "+current.Selected?.Name:"OFF";
            toggle.Text=current.Pending?"Retry restore":current.Enabled?"Turn OFF":"Turn ON";
            toggle.BackColor=SystemInformation.HighContrast?SystemColors.Highlight:Color.FromArgb(0,94,166);
            toggle.ForeColor=SystemColors.HighlightText;
            toggle.FlatAppearance.BorderSize=0;
            stateKnown=true;
            apply.Visible=current.Enabled && !current.Pending && !changed;
            test.Width=current.Enabled && !current.Pending && !changed?apply.Width:toggle.Width;
            network.Text=active.Length==0?"No connected physical Wi-Fi or Ethernet":
                string.Join(", ",active.Select(a=>a.Name))+"\n"+
                (changed?"Settings changed or adapter missing. Check --status.":
                current.Enabled?uncovered?"New connection. Apply to include it.":"Strict DNS over HTTPS · "+current.Selected?.Name:
                string.Join("\n",active[0].Links.Select(l=>(l.V6?"IPv6  ":"IPv4  ")+live[l].Summary)));
            bool showNotice=!current.Pending && (string.IsNullOrEmpty(result) || current.Enabled && result==current.Result);
            message.ForeColor=showNotice && !SystemInformation.HighContrast
                ? (dark?Color.Silver:Color.DimGray) : ForeColor;
            message.Text=showNotice?"Turning AutoDNS off restores your previous DNS settings.":
                string.IsNullOrEmpty(result)?current.Result:result;
        }
        catch(Exception ex)
        {
            state.Text="UNKNOWN";
            toggle.Text="Check DNS";
            stateKnown=false; if(current.Enabled) toggle.Text="Retry restore"; apply.Visible=false;
            message.ForeColor=ForeColor;
            message.Text=ex.Message;
        }
        UpdateActions();
    }
}
