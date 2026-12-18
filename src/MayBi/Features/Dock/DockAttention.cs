using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MayBi;

// Retain only sender metadata, never notification content.
internal sealed record DockSender(ExternalNotificationIdentity Identity,string Name,string Exe="");

internal static class DockAttention
{
    internal static bool Enabled(Settings s)=>s.ExternalNotifications&&s.DockNotificationBadges;
    internal static string Label(int n)=>n<=0?"":n>99?"99+":n.ToString();
    internal static bool Bounce(bool enabled,bool game,bool fullscreen,bool reduced)=>enabled&&!game&&!fullscreen&&!reduced;
    private static bool Same(string? a,string? b)=>!string.IsNullOrWhiteSpace(a)&&string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    // Desktop apps send toasts under an identity without "!" that only their Start menu shortcut knows.
    internal static bool NeedsTarget(DockSender sender)=>sender.Exe.Length==0&&!WindowsAppCatalog.ValidAppId(sender.Identity.AppId)
        &&AppIconCache.NotificationIdentity(sender.Identity.AppId)&&!ExternalNotificationPolicy.IsOwn(sender.Name,sender.Identity.AppId);
    internal static DockEntry? Match(DockSender sender,IReadOnlyList<DockEntry> entries,IReadOnlyDictionary<string,string>? links=null)
    {
        string id=sender.Identity.AppId;
        if(ExternalNotificationPolicy.IsOwn(sender.Name,id))return null;
        var direct=entries.FirstOrDefault(e=>Same(id,e.Shortcut.AppId))
            ?? entries.FirstOrDefault(e=>e.Windows.Any(w=>Same(id,w.AppId)));
        if(direct!=null)return direct;
        var path=string.IsNullOrWhiteSpace(sender.Exe)?id:sender.Exe;
        if(Path.IsPathFullyQualified(path)&&path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
        {
            var file=entries.FirstOrDefault(e=>Same(path,e.Shortcut.Target)||e.Windows.Any(w=>Same(path,w.Path))
                ||links!=null&&links.TryGetValue(e.Id,out var key)&&Same(key,DockPinPolicy.Key(path)));
            if(file!=null)return file;
        }
        if(Same(sender.Name,"App"))return null;
        return entries.FirstOrDefault(e=>Same(sender.Name,e.Shortcut.Name)||e.Windows.Any(w=>Same(sender.Name,w.Name)));
    }

    internal static Dictionary<string,int> Counts(Settings s,DockSender[] snapshot,DockEntry[] entries,
        HashSet<ExternalNotificationIdentity> read,IntPtr foreground,IReadOnlyDictionary<string,string>? links=null)
    {
        var result=new Dictionary<string,int>();
        if(!Enabled(s))return result;
        foreach(var sender in snapshot)
        {
            if(read.Contains(sender.Identity)||Match(sender,entries,links) is not {} entry)continue;
            if(entry.Windows.Any(w=>w.Handle==foreground)){read.Add(sender.Identity);continue;}
            result[entry.Id]=result.GetValueOrDefault(entry.Id)+1;
        }
        return result;
    }
}
