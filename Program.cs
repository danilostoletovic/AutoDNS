using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.Json;

[assembly: System.Runtime.InteropServices.DefaultDllImportSearchPaths(System.Runtime.InteropServices.DllImportSearchPath.System32)]
namespace AutoDNS;

static class Program
{
    static bool Admin=>new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    public static Provider? Parse(string[] args)
    {
        if(args is ["--restore"]) return null;
        if(args is ["--apply",var value] && value.Length<=4096)
        {
            var p=JsonSerializer.Deserialize<Provider>(Convert.FromBase64String(value));
            if(p?.Name!=null && p.Addresses!=null && p.Endpoint!=null) return p.Validate();
        }
        throw new ArgumentException("Invalid command or provider.");
    }

    const int Cancelled=1223;

    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct ShellRequest
    {
        public int Size,Mask;
        public nint Owner;
        public string Verb,File,Parameters,Directory;
        public int Show;
        public nint Instance,IdList,Class,ClassKey;
        public int HotKey;
        public nint Icon,Process;
    }

    [DllImport("shell32.dll",EntryPoint="ShellExecuteExW",ExactSpelling=true,SetLastError=true)]
    static extern bool ShellExecuteEx(ref ShellRequest request);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern uint WaitForSingleObject(Microsoft.Win32.SafeHandles.SafeProcessHandle process,uint timeout);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetExitCodeProcess(Microsoft.Win32.SafeHandles.SafeProcessHandle process,out int code);

    // Read ERROR_CANCELLED directly so declining UAC never throws in the debugger.
    static int Launch(string exe,string arguments)
    {
        var request=new ShellRequest
        {
            Size=Marshal.SizeOf<ShellRequest>(),Mask=0x40|0x100|0x400, // process handle, synchronous launch, no shell error dialog
            Verb="runas",File=exe,Parameters=arguments,Directory=Environment.SystemDirectory,Show=1
        };
        if(!ShellExecuteEx(ref request))
        {
            int error=Marshal.GetLastWin32Error();
            if(error==Cancelled) return Cancelled;
            throw new System.ComponentModel.Win32Exception(error);
        }
        using var handle=new Microsoft.Win32.SafeHandles.SafeProcessHandle(request.Process,true);
        if(handle.IsInvalid) throw new InvalidOperationException("Cannot track the administrator process.");
        if(WaitForSingleObject(handle,uint.MaxValue)!=0 || !GetExitCodeProcess(handle,out int code))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        return code;
    }

    static int Elevated(Provider? provider)
    {
        if(!Admin) throw new UnauthorizedAccessException("Administrator consent required.");
        using var mutex=new Mutex(false,@"Global\AutoDNS.Configuration.1");
        try { if(!mutex.WaitOne(0)) throw new InvalidOperationException("Another change is running."); }
        catch(AbandonedMutexException) { }
        try
        {
            var old=Preferences.Read();
            var adapters=NetworkAdapters.List();
            NetworkAdapters.Guard(adapters);
            var eligible=adapters.Where(a=>a.Physical).ToArray();
            var tx=new Transaction(Native.Read,Native.Write,Preferences.Commit,Connectivity.Test);
            if(provider==null) tx.Disable(old,eligible.SelectMany(a=>a.Links).ToArray());
            else
            {
                if(!eligible.Any(a=>a.Online)) throw new InvalidOperationException("Connect Wi-Fi or Ethernet first.");
                var links=eligible.Where(a=>a.Online || old.Entries.Any(e=>e.Link.Id==a.Id)).SelectMany(a=>a.Links).ToArray();
                if(MessageBox.Show($"Set strict DNS on these adapters: {string.Join(", ",eligible.Where(a=>links.Any(l=>l.Id==a.Id)).Select(a=>a.Name))}?\n\n{provider.Endpoint}\n{provider.Addresses}\n\nExisting DNS settings will be replaced for all users. DNS may stop if HTTPS is blocked. Turn OFF to restore.",
                    "AutoDNS • Confirm provider",MessageBoxButtons.OKCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.OK)
                    return Cancelled;
                tx.Enable(old,provider,links);
            }
            return 0;
        }
        finally { mutex.ReleaseMutex(); }
    }

    static int LaunchOnSta(string exe,string arguments)
    {
        if(Path.GetFileNameWithoutExtension(exe).Equals("dotnet",StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Launch AutoDNS.exe to change settings.");
        if(Thread.CurrentThread.GetApartmentState()==ApartmentState.STA) return Launch(exe,arguments);
        var completion=new TaskCompletionSource<int>();
        var thread=new Thread(()=>
        {
            try { completion.SetResult(Launch(exe,arguments)); }
            catch(Exception error) { completion.SetException(error); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.GetAwaiter().GetResult();
    }

    public static string? Change(Provider? provider)=>Change(provider,LaunchOnSta);

    internal static string? Change(Provider? provider,Func<string,string,int> launch)
    {
        if(provider==null && !Preferences.Read().Enabled) return "No managed settings.";
        var arguments=provider==null?"--restore":"--apply "+Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(provider.Validate()));
        var exe=Environment.ProcessPath!;
        int exitCode=launch(exe,arguments);
        if(exitCode==Cancelled) return null;
        var state=Preferences.Read();
        if(!Admin)
        {
            try { Preferences.Mirror(Preferences.FileName,state); }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException)
            {
                if(exitCode==0) return state.Result+" Local copy failed. Machine record retained.";
            }
        }
        if(exitCode!=0) throw new InvalidOperationException("Change failed. Review current settings.");
        if(provider==null?state.Enabled:state.Pending || !state.Enabled || state.Selected!=provider)
            throw new InvalidOperationException("Cannot confirm machine state. Check Windows DNS.");
        return state.Result;
    }

    [STAThread]
    static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        try
        {
            switch(args)
            {
                case []: Application.Run(new Form1()); break;
                case ["--self-test"]: SelfTests.Run(); break;
                case ["--status"]: Console.WriteLine(Form1.Status()); break;
                case ["--test-dns"]:
                    if(!Connectivity.Test()) throw new InvalidOperationException("Windows DNS lookup failed or timed out.");
                    Console.WriteLine("Windows DNS lookup passed."); break;
                case ["--disable"]:
                    var result=Change(null);
                    Console.WriteLine(result??"Cancelled. DNS settings unchanged.");
                    return result==null?1:0;
                case ["--render-ui",var path]:
                    Directory.CreateDirectory(path);
                    using(var form=new Form1())
                    {
                        form.StartPosition=FormStartPosition.Manual; form.Location=new Point(-20000,-20000); form.ShowInTaskbar=false; form.Show(); form.Update();
                        using var image=new Bitmap(form.Width,form.Height);
                        form.DrawToBitmap(image,form.ClientRectangle with{Size=form.Size});
                        image.Save(Path.Combine(path,"AutoDNS.png"));
                        form.Controls.OfType<ComboBox>().Single().SelectedIndex=4;
                        using var custom=new Bitmap(form.Width,form.Height);
                        form.DrawToBitmap(custom,new Rectangle(Point.Empty,form.Size));
                        custom.Save(Path.Combine(path,"Custom.png"));
                    }
                    break;
                default: return Elevated(Parse(args));
            }
            return 0;
        }
        catch(Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            if(args is ["--restore"] or ["--apply",_] && Admin && ex is not OperationCanceledException)
                MessageBox.Show(ex.Message,"AutoDNS",MessageBoxButtons.OK,MessageBoxIcon.Error);
            return ex is ArgumentException or FormatException?2:1;
        }
    }
}
