using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;

namespace MayBi;

internal sealed partial class MayDockCoordinator
{
    internal void EditAppGroup(Window owner,MayDockAppGroupKind kind,string? identity=null,Shortcut? seed=null)
    {
        if(disposed||fixture)return;
        var current=identity==null?null:DockAppGroupPolicy.Find(Settings,identity);
        if(identity!=null&&current==null)return;
        var draft=new MayDockAppGroup{Id=current?.Id??Guid.NewGuid().ToString("N"),Name=current?.Name??Localization.Text(kind==MayDockAppGroupKind.Folder?"Application folder":"Launch set"),Kind=current?.Kind??kind,
            ShowInDock=current?.ShowInDock??true,ShowInLibrary=current?.ShowInLibrary??true,Items=current==null?[]:DockAppGroupPolicy.Members(Settings,current).ToList()};
        if(seed!=null&&DockPinPolicy.Valid(seed)&&!draft.Items.Any(a=>DockPinPolicy.Identity(a).Equals(DockPinPolicy.Identity(seed),StringComparison.OrdinalIgnoreCase)))draft.Items.Add(DockAppGroupPolicy.Copy(seed));
        var editor=new MayDockAppGroupEditor(app,owner,draft);
        if(editor.ShowDialog()==true&&DockAppGroupPolicy.Save(Settings,draft)){app.ChangeSettings();Library?.RefreshCollection();}
    }
    internal void ManageAppGroups(Window owner)
    {
        if(disposed||fixture)return;
        new MayDockAppGroupManager(app,this,owner).ShowDialog();
    }
    internal void OpenAppGroup(Window owner,string identity)
    {
        if(disposed||fixture)return;
        var group=DockAppGroupPolicy.Find(Settings,identity);if(group==null)return;
        if(group.Kind==MayDockAppGroupKind.LaunchSet){LaunchAppGroup(identity);return;}
        var contents=new MayDockAppGroupContents(app,this,owner,group);
        contents.ShowDialog();
        if(contents.EditRequested)EditAppGroup(owner,group.Kind,identity);
        else if(contents.LaunchAllRequested)LaunchAppGroup(identity);
        else if(contents.Selected is {} selected)Open(selected);
    }
    internal async void LaunchAppGroup(string identity)
    {
        if(disposed||fixture)return;
        var group=DockAppGroupPolicy.Find(Settings,identity);if(group==null)return;
        // Snapshot before launching: settings refreshes and app discoveries
        // must never mutate the sequence that the person explicitly selected.
        // One after another: the windows come up in the chosen order.
        foreach(var item in DockAppGroupPolicy.Members(Settings,group).ToArray())await OpenAsync(item);
    }
    internal void AddToAppGroup(string identity,Shortcut item)
    {if(!disposed&&!fixture&&DockAppGroupPolicy.Add(Settings,identity,item)){app.ChangeSettings();Library?.RefreshCollection();}}
    internal void RemoveAppGroup(string identity)
    {if(!disposed&&!fixture&&DockAppGroupPolicy.Remove(Settings,identity)){app.ChangeSettings();Library?.RefreshCollection();}}
    internal async void OpenFilesWithApp(Shortcut item,string[] paths,bool enabled)
    {
        if(disposed||fixture||!enabled)return;
        try
        {
            var info=await ShellWorker.Run(()=>DockFileDropPolicy.CreateStartInfo(item,paths));
            if(disposed)return;
            if(info==null){app.Notify(Localization.Text("Files could not be opened"),Localization.Text("Choose an installed desktop app and existing local files. This app may not support file drops."));return;}
            if(!await app.Launch(()=>{WindowsEnvironment.Refresh();Process.Start(info)?.Dispose();})||disposed)return;
            RecordLibraryLaunch(item);RefreshAfterAction();
        }
        catch(Exception ex){if(!disposed){app.Store.Log(ex);app.Notify(Localization.Text("Files could not be opened"),Localization.Text("The chosen app could not open these files."));}}
    }
}
