using Microsoft.Win32;
using System.Text.Json;

namespace AutoDNS;

record Entry(Link Link,Config Original,Config Applied,Config? Before=null);
record State(Provider? Selected,List<Entry> Entries,string Result,bool Pending=false)
{
    public bool Enabled=>Entries.Count!=0;
    public static State Empty=>new(null,[],"");
}

static class Preferences
{
    const string Key=@"SOFTWARE\Danilo Stoletovic\AutoDNS";
    public static string FileName=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AutoDNS","preferences.json");

    // Machine state is authoritative. No elevated operation opens a user-provided file.
    public static State Read()
    {
        using var key=Registry.LocalMachine.OpenSubKey(Key);
        if(key==null) return State.Empty;
        return JsonSerializer.Deserialize<State>((string?)key.GetValue("Recovery")??"null")
            ??throw new InvalidDataException("Recovery record missing. Check DNS manually.");
    }

    public static void Commit(State state)
    {
        using var key=Registry.LocalMachine.CreateSubKey(Key);
        key.SetValue("Recovery",JsonSerializer.Serialize(state),RegistryValueKind.String);
        key.Flush();
    }

    public static void Mirror(string path,State state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp=path+"."+Guid.NewGuid().ToString("N");
        try
        {
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                JsonSerializer.Serialize(stream,state);
                stream.Flush(true);
            }
            File.Move(temp,path,true);
        }
        finally { File.Delete(temp); }
    }
}
