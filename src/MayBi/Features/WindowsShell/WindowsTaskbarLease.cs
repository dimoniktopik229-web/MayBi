using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

// A small, atomic local recovery record. No taskbar preferences/registry edits.
// Handles are JSON integers rather than IntPtr, and are always revalidated by
// the native backend against class, Explorer image, PID and process start time.
internal sealed class WindowsTaskbarLease(string directory) : ITaskbarLease
{
    private readonly string path=Path.Combine(directory,"windows-taskbar-recovery.json");
    internal sealed record Entry(long Handle,uint ProcessId,long StartedTicks,string ClassName);
    public TaskbarWindow[] Load()
    {
        if(!File.Exists(path))return [];
        var info=new FileInfo(path);
        if(info.Length>64*1024 || (info.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Invalid taskbar recovery record.");
        var entries=JsonSerializer.Deserialize<Entry[]>(File.ReadAllText(path))??throw new IOException("Invalid taskbar recovery record.");
        if(entries.Length>64 || entries.Any(e=>e.Handle==0 || e.ProcessId==0 || e.StartedTicks<=0 || !NativeTaskbarWindows.IsTaskbarClass(e.ClassName)))throw new IOException("Invalid taskbar recovery record.");
        return entries.Select(e=>new TaskbarWindow(new IntPtr(e.Handle),new(e.ProcessId,e.StartedTicks),true,e.ClassName)).DistinctBy(e=>e.Handle).ToArray();
    }
    public void Save(TaskbarWindow[] windows)
    {
        if(windows.Length==0){if(File.Exists(path))File.Delete(path);return;}
        string temp=path+".tmp-"+Guid.NewGuid().ToString("N");
        try
        {
            var entries=windows.Select(w=>new Entry(w.Handle.ToInt64(),w.Owner.ProcessId,w.Owner.StartedTicks,w.ClassName)).ToArray();
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.WriteThrough))
            {JsonSerializer.Serialize(file,entries);file.Flush(true);}
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
