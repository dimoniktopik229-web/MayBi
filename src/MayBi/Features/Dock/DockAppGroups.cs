using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

public enum MayDockAppGroupKind { Folder, LaunchSet }

// Groups are display collections, never shell launch destinations. Every member
// retains its real shortcut, even if it later disappears from the app catalog.
public sealed class MayDockAppGroup
{
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string Name {get;set;}="";
    public MayDockAppGroupKind Kind {get;set;}
    public List<Shortcut> Items {get;set;}=[];
    public bool ShowInDock {get;set;}=true;
    public bool ShowInLibrary {get;set;}=true;
}

public sealed partial class Settings
{
    public List<MayDockAppGroup> MayDockAppGroups {get;set;}=[];
    public bool MayDockFileDropEnabled {get;set;}=true;
}

internal static class DockAppGroupPolicy
{
    internal const int MaxGroups=60,MaxItems=60;
    private static StringComparer Match=>StringComparer.OrdinalIgnoreCase;
    internal static string Identity(MayDockAppGroup group)=>"group:"+group.Id;
    internal static bool IsGroupId(string? id)=>id is {Length:38}&&id.StartsWith("group:",StringComparison.OrdinalIgnoreCase)&&Guid.TryParseExact(id[6..],"N",out _);
    internal static bool Valid(MayDockAppGroup? group)=>group!=null&&Guid.TryParseExact(group.Id,"N",out _)&&DockPersonalization.ValidName(group.Name)&&Enum.IsDefined(group.Kind);
    internal static Shortcut Copy(Shortcut source)=>new(){Name=source.Name,Target=source.Target,AppId=source.AppId};
    internal static IReadOnlyList<Shortcut> Members(Settings settings,MayDockAppGroup group)=>(group.Items??[]).Where(DockPinPolicy.Valid).DistinctBy(DockPinPolicy.Identity,Match).Take(MaxItems).Select(Copy).ToArray();
    internal static MayDockAppGroup? Find(Settings settings,string id)=>IsGroupId(id)?settings.MayDockAppGroups.FirstOrDefault(g=>Match.Equals(Identity(g),id)):null;
    internal static void Normalize(Settings settings)
    {
        settings.MayDockAppGroups=(settings.MayDockAppGroups??[]).Where(Valid).DistinctBy(g=>g.Id,Match).Take(MaxGroups).ToList();
        foreach(var group in settings.MayDockAppGroups){group.Id=group.Id.ToLowerInvariant();group.Name=group.Name.Trim();group.Items=Members(settings,group).ToList();}
    }
    internal static bool Save(Settings settings,MayDockAppGroup draft)
    {
        if(!Valid(draft))return false;
        var existing=Find(settings,Identity(draft));
        if(existing==null&&settings.MayDockAppGroups.Count>=MaxGroups)return false;
        var saved=new MayDockAppGroup{Id=draft.Id.ToLowerInvariant(),Name=draft.Name.Trim(),Kind=draft.Kind,ShowInDock=draft.ShowInDock,ShowInLibrary=draft.ShowInLibrary,Items=Members(settings,draft).ToList()};
        if(existing==null)settings.MayDockAppGroups.Add(saved);else settings.MayDockAppGroups[settings.MayDockAppGroups.IndexOf(existing)]=saved;
        return true;
    }
    internal static bool Add(Settings settings,string id,Shortcut item)
    {
        var group=Find(settings,id);
        if(group==null||!DockPinPolicy.Valid(item)||group.Items.Count>=MaxItems||group.Items.Any(x=>Match.Equals(DockPinPolicy.Identity(x),DockPinPolicy.Identity(item))))return false;
        group.Items.Add(Copy(item));return true;
    }
    internal static bool Remove(Settings settings,string id)=>IsGroupId(id)&&settings.MayDockAppGroups.RemoveAll(g=>Match.Equals(Identity(g),id))>0;
    internal static string Signature(Settings settings)=>string.Join("|",settings.MayDockAppGroups.Select(g=>$"{Identity(g)}#{g.Name}#{g.Kind}#{g.ShowInDock}#{g.ShowInLibrary}:"+string.Join(";",g.Items.Select(a=>DockPinPolicy.Identity(a)+"#"+a.Name))));
}
