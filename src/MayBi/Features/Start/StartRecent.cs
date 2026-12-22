using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace MayBi;

internal sealed record StartRecentItem(string Name,string Path,string Kind,DateTime At);
internal static class StartRecent
{
    // Follows what Windows Start lists under Recommended: apps newly added to the
    // Start menu and recently opened files, under the same Windows privacy switches.
    // Read-only and bounded; network targets are never touched.
    internal const int MaximumRead=30,AddedAppDays=7;
    internal static StartRecentItem[] Read()
    {
        var items=new List<StartRecentItem>();
        object? shell=null;
        try
        {
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!);
            if(Switch(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","Start_TrackDocs",true))ReadFiles(shell!,items);
            if(Switch(@"Software\Microsoft\Windows\CurrentVersion\Start","ShowRecentList",true))ReadAddedApps(shell!,items);
        }
        catch(Exception ex)when(ex is System.Runtime.InteropServices.COMException or IOException or UnauthorizedAccessException or System.Security.SecurityException){}
        finally{if(shell!=null)System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);}
        return OrderAndLimit(items);
    }

    internal static StartRecentItem[] OrderAndLimit(IEnumerable<StartRecentItem> items)=>
        items.OrderByDescending(i=>i.At).DistinctBy(i=>i.Path,StringComparer.OrdinalIgnoreCase).Take(MaximumRead).ToArray();

    private static bool Switch(string key,string value,bool missing)
    {
        using var branch=Registry.CurrentUser.OpenSubKey(key);
        return branch?.GetValue(value) is int number?number!=0:missing;
    }

    private static string Target(object shell,string link)
    {
        object? shortcut=null;
        try{shortcut=((dynamic)shell).CreateShortcut(link);return (string)((dynamic)shortcut!).TargetPath??"";}
        catch(Exception ex)when(ex is System.Runtime.InteropServices.COMException or ArgumentException){return "";}
        finally{if(shortcut!=null)System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shortcut);}
    }

    private static void ReadFiles(object shell,List<StartRecentItem> items)
    {
        bool hideExtensions=Switch(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","HideFileExt",true);
        var links=new DirectoryInfo(Environment.GetFolderPath(Environment.SpecialFolder.Recent));
        int found=0;
        foreach(var link in links.EnumerateFiles("*.lnk").OrderByDescending(f=>f.LastWriteTime).Take(120))
        {
            string target=Target(shell,link.FullName);
            // Folders and links to settings pages are not listed by Start.
            if(target.Length==0||target.StartsWith(@"\\")||!File.Exists(target))continue;
            string name=hideExtensions?System.IO.Path.GetFileNameWithoutExtension(target):System.IO.Path.GetFileName(target);
            items.Add(new(name,target,"Recently opened",link.LastWriteTime));
            if(++found==MaximumRead)break;
        }
    }

    private static void ReadAddedApps(object shell,List<StartRecentItem> items)
    {
        var options=new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=true,MaxRecursionDepth=3};
        foreach(var folder in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms})
        {
            var root=new DirectoryInfo(Environment.GetFolderPath(folder));
            if(!root.Exists)continue;
            foreach(var link in root.EnumerateFiles("*.lnk",options).Where(f=>f.CreationTime>DateTime.Now.AddDays(-AddedAppDays)).Take(40))
            {
                string name=System.IO.Path.GetFileNameWithoutExtension(link.Name),target=Target(shell,link.FullName);
                if(!target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||name.Contains("uninstall",StringComparison.OrdinalIgnoreCase)
                    ||name.Contains("удал",StringComparison.OrdinalIgnoreCase))continue;
                items.Add(new(name,link.FullName,"Recently installed",link.CreationTime));
            }
        }
    }

    // The same wording Start uses next to an item.
    internal static string When(DateTime at,DateTime now)
    {
        var age=now-at;
        if(at.Date==now.Date&&at.TimeOfDay==TimeSpan.Zero)return Localization.Text("Today");
        if(age<TimeSpan.FromMinutes(1)&&age>-TimeSpan.FromMinutes(1))return Localization.Text("Just now");
        if(age>TimeSpan.Zero&&age<TimeSpan.FromHours(1))return (int)age.TotalMinutes+" "+Localization.Text("min ago");
        if(at.Date==now.Date&&age>TimeSpan.Zero)return (int)age.TotalHours+" "+Localization.Text("h ago");
        if(at.Date==now.Date.AddDays(-1))return Localization.Text("Yesterday")+", "+at.ToString("t",Localization.DisplayCulture);
        return at.ToString("d MMM",Localization.DisplayCulture);
    }
}

internal sealed partial class CornerStartWindow
{
    private StartRecentItem[] recent=Array.Empty<StartRecentItem>();
    internal IReadOnlyList<StartRecentItem> RecentItems=>recent;
    internal event Action? RecentItemsChanged;
    private bool recentBusy,recentExpanded,recentNeedsRender;
    private DateTime recentRead;
    internal void SetRecentFixture(StartRecentItem[] items){AcceptRecent(items);RenderPendingRecent();}
    private void AcceptRecent(StartRecentItem[] items)
    {
        if(recent.SequenceEqual(items))return;
        recent=items;recentNeedsRender=true;
        RecentItemsChanged?.Invoke();
    }
    private void RenderPendingRecent()
    {
        if(recentNeedsRender && !disposed && opened && app.Settings.StartContentEnabled && search.Text.Trim().Length==0)RenderEntries();
    }
    private async void QueueRecent()
    {
        // A scan may have finished during the previous close. Render its result
        // on the next open, even when the read is still inside the cache TTL.
        RenderPendingRecent();
        if(!app.Settings.StartContentEnabled||diagnostic||recentBusy||DateTime.UtcNow-recentRead<TimeSpan.FromSeconds(30))return;recentBusy=true;
        try{var items=await System.Threading.Tasks.Task.Run(StartRecent.Read);if(disposed)return;AcceptRecent(items);recentRead=DateTime.UtcNow;
            // Let the opening animation finish before changing the visible list.
            if(recentNeedsRender){await System.Threading.Tasks.Task.Delay(380);RenderPendingRecent();}}
        catch(Exception ex){if(!disposed)app.Store.Log(ex);}finally{recentBusy=false;}
    }
    private void RenderRecent()
    {
        if(!app.Settings.StartContentEnabled)return;
        recentNeedsRender=false;
        if(StartContentVisual(recent,app.Settings,MayFinderAppearance.Live,!diagnostic||diagnosticIcons,recentExpanded,
            ()=>{recentExpanded=!recentExpanded;RenderEntries();},
            item=>Run(()=>ShortcutService.Open(new(){Name=item.Name,Target=item.Path}))) is {} visual)
            RecentTarget.Children.Add(visual);
    }
    private bool diagnosticIcons;
    // Layout checks need the real program icons that diagnostics otherwise skip.
    internal StartRecentItem[] ShowRecentSample(StartRecentItem[] items,bool icons=true){var previous=recent;diagnosticIcons=icons;recent=items;RenderEntries();return previous;}
    internal static System.Windows.FrameworkElement? StartContentVisual(IEnumerable<StartRecentItem> items,Settings settings,
        MayFinderAppearance.Palette palette,bool shellIcons=false,bool expanded=false,Action? toggle=null,Action<StartRecentItem>? open=null)
    {
        if(!settings.StartContentEnabled)return null;
        var visible=StartContent.Visible(items,settings,expanded);
        if(!StartContent.ShowRecent(settings,visible.Length))return null;
        bool recommended=settings.StartContentMode=="Recommended";
        var group=new System.Windows.Controls.StackPanel{Margin=new(0,0,0,4)};
        group.Children.Add(SectionHeader("Recent items",recommended?null:expanded?"Show less":"History",toggle,palette));
        var grid=new System.Windows.Controls.Grid();System.Windows.Automation.AutomationProperties.SetAutomationId(grid,"StartRecommendations");grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new());
        for(int i=0;i<visible.Length;i++)
        {
            if(i%2==0)grid.RowDefinitions.Add(new(){Height=System.Windows.GridLength.Auto});
            var item=visible[i];var shortcut=new Shortcut{Name=item.Name,Target=item.Path};
            // Start shows only the time for files and says when an app is new.
            string note=item.Kind=="Recently installed"?Localization.Text(item.Kind):StartRecent.When(item.At,DateTime.Now);
            var button=UI.Button(item.Name,()=>open?.Invoke(item));button.ToolTip=item.Name+"\n"+note;button.MinWidth=0;button.MinHeight=38;button.Padding=new(9,3,8,3);button.Margin=new(0,0,i%2==0?6:0,6);
            button.Background=CornerStartVisual.RecentTile(palette,settings);button.BorderBrush=palette.Line;button.BorderThickness=new(.5);button.Tag=new System.Windows.CornerRadius(12);
            button.HorizontalContentAlignment=System.Windows.HorizontalAlignment.Stretch;
            var row=new System.Windows.Controls.Grid();row.ColumnDefinitions.Add(new(){Width=new System.Windows.GridLength(28)});row.ColumnDefinitions.Add(new());
            var iconHost=new System.Windows.Controls.Grid{Width=20,Height=20,HorizontalAlignment=System.Windows.HorizontalAlignment.Left,VerticalAlignment=System.Windows.VerticalAlignment.Center};
            var fallback=StartLineIcons.Create(item.Kind=="Downloaded"?"download":item.Kind=="Recently installed"?"grid":"notes",18,ThemePalette.LiveAccentBrush(ThemeSurface.Start,settings));iconHost.Children.Add(fallback);
            if(shellIcons){var icon=new ShortcutIcon(shortcut){Width=20,Height=20};icon.AvailabilityChanged+=loaded=>fallback.Visibility=loaded?System.Windows.Visibility.Collapsed:System.Windows.Visibility.Visible;iconHost.Children.Add(icon);}
            row.Children.Add(iconHost);var labels=new System.Windows.Controls.StackPanel{VerticalAlignment=System.Windows.VerticalAlignment.Center};System.Windows.Controls.Grid.SetColumn(labels,1);
            var name=UI.Text(item.Name,11.5,palette.Ink);name.TextWrapping=System.Windows.TextWrapping.NoWrap;name.TextTrimming=System.Windows.TextTrimming.CharacterEllipsis;labels.Children.Add(name);
            var detail=UI.Caption(note,10,palette.Muted);detail.TextWrapping=System.Windows.TextWrapping.NoWrap;detail.TextTrimming=System.Windows.TextTrimming.CharacterEllipsis;detail.Text=note;labels.Children.Add(detail);
            row.Children.Add(labels);button.Content=row;
            System.Windows.Controls.Grid.SetRow(button,i/2);System.Windows.Controls.Grid.SetColumn(button,i%2);grid.Children.Add(button);
        }
        group.Children.Add(grid);
        if(visible.Length==0){var text=UI.Caption("Recent files and new apps will appear here.",11,palette.Muted);text.Margin=new(0,2,0,10);group.Children.Add(text);}
        return group;
    }
}
