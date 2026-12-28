using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace MayBi;

internal sealed record StartRecentItem(string Name,string Path,string Kind,DateTime At);
internal static class StartRecent
{
    // Background-only, bounded scans. No recursive traversal or network shortcut resolution.
    internal static StartRecentItem[] Read()
    {
        var items=new List<StartRecentItem>();
        void Folder(string folder,string kind,bool shortcut)
        {
            try{foreach(var path in Directory.EnumerateFiles(folder).Take(1500))try{var file=new FileInfo(path);if(shortcut&&!file.Extension.Equals(".lnk",StringComparison.OrdinalIgnoreCase))continue;if(file.Extension is ".tmp" or ".crdownload" or ".part")continue;items.Add(new(shortcut?System.IO.Path.GetFileNameWithoutExtension(path):file.Name,path,kind,shortcut?file.LastWriteTime:file.CreationTime));}catch(IOException){}catch(UnauthorizedAccessException){}}
            catch(IOException){}catch(UnauthorizedAccessException){}
        }
        Folder(Environment.GetFolderPath(Environment.SpecialFolder.Recent),"Recently opened",true);
        Folder(DownloadArrivals.KnownFolder(),"Downloaded",false);
        foreach(var hive in new[]{Registry.CurrentUser,Registry.LocalMachine})
        foreach(string branch in new[]{@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"})
        try
        {
            using var root=hive.OpenSubKey(branch);if(root==null)continue;
            foreach(string key in root.GetSubKeyNames().Take(1500))try
            {
                using var app=root.OpenSubKey(key);string? name=app?.GetValue("DisplayName") as string,date=app?.GetValue("InstallDate") as string,icon=app?.GetValue("DisplayIcon") as string;
                if(name==null||!DateTime.TryParseExact(date,"yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var at)||at<DateTime.Today.AddDays(-30))continue;
                string path=(icon??"").Split(',')[0].Trim('"');if(!System.IO.Path.IsPathFullyQualified(path)||path.StartsWith(@"\\")||!path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||!File.Exists(path))continue;
                items.Add(new(name,path,"Recently installed",at));
            }catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}
        }catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}
        return items.OrderByDescending(i=>i.At).DistinctBy(i=>i.Path,StringComparer.OrdinalIgnoreCase).GroupBy(i=>i.Kind).SelectMany(g=>g.Take(3)).ToArray();
    }
}

internal sealed partial class CornerStartWindow
{
    private StartRecentItem[] recent=Array.Empty<StartRecentItem>();
    private bool recentBusy,recentExpanded,recentNeedsRender;
    private DateTime recentRead;
    internal void SetRecentFixture(StartRecentItem[] items){AcceptRecent(items);RenderPendingRecent();}
    private void AcceptRecent(StartRecentItem[] items)
    {
        if(recent.SequenceEqual(items))return;
        recent=items;recentNeedsRender=true;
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
        if(StartContentVisual(recent,app.Settings,MayFinderAppearance.Live,!diagnostic,recentExpanded,
            ()=>{recentExpanded=!recentExpanded;RenderEntries();},
            item=>Run(()=>ShortcutService.Open(new(){Name=item.Name,Target=item.Path}))) is {} visual)
            entries.Children.Add(visual);
    }
    internal static System.Windows.FrameworkElement? StartContentVisual(IEnumerable<StartRecentItem> items,Settings settings,
        MayFinderAppearance.Palette palette,bool shellIcons=false,bool expanded=false,Action? toggle=null,Action<StartRecentItem>? open=null)
    {
        if(!settings.StartContentEnabled)return null;
        var visible=StartContent.Visible(items,settings,expanded);
        if(settings.StartContentMode=="Recommended")return RecommendedVisual(visible,palette,shellIcons,open);
        var group=new System.Windows.Controls.StackPanel{Margin=new(0,0,0,8)};
        var header=new System.Windows.Controls.DockPanel{Margin=new(0,0,0,6)};
        var all=UI.CaptionButton(expanded?"Show less":"All",()=>toggle?.Invoke());all.FontSize=11;all.Padding=new(5,2,5,2);all.MinHeight=22;all.Margin=new(0);all.Background=System.Windows.Media.Brushes.Transparent;all.Foreground=palette.Ink;System.Windows.Controls.DockPanel.SetDock(all,System.Windows.Controls.Dock.Right);header.Children.Add(all);header.Children.Add(UI.Caption("Recent",11,palette.Muted));group.Children.Add(header);
        if(!expanded && visible.Length>0)
        {
            var strip=new System.Windows.Controls.StackPanel{Orientation=System.Windows.Controls.Orientation.Horizontal};
            foreach(var item in visible)
            {
                var button=UI.Button(item.Name,()=>open?.Invoke(item));button.MaxWidth=145;button.MinHeight=30;button.Padding=new(8,4,8,4);
                button.Margin=new(0,0,5,0);button.Background=CornerStartVisual.RecentTile(palette,settings);button.BorderBrush=palette.Line;button.BorderThickness=new(.5);button.Tag=new System.Windows.CornerRadius(9);button.ToolTip=item.Name+"\n"+Localization.Text(item.Kind);
                var row=new System.Windows.Controls.DockPanel();var icon=StartLineIcons.Create(item.Kind=="Downloaded"?"download":item.Kind=="Recently installed"?"grid":"notes",16,palette.Ink);
                icon.Margin=new(0,0,6,0);row.Children.Add(icon);
                var name=UI.Text(item.Name,10,palette.Ink);name.TextWrapping=System.Windows.TextWrapping.NoWrap;name.TextTrimming=System.Windows.TextTrimming.CharacterEllipsis;name.VerticalAlignment=System.Windows.VerticalAlignment.Center;row.Children.Add(name);button.Content=row;strip.Children.Add(button);
            }
            var horizontal=new System.Windows.Controls.ScrollViewer{Content=strip,Margin=new(0,0,7,0),HorizontalScrollBarVisibility=System.Windows.Controls.ScrollBarVisibility.Auto,VerticalScrollBarVisibility=System.Windows.Controls.ScrollBarVisibility.Disabled,CanContentScroll=false};
            System.Windows.Automation.AutomationProperties.SetAutomationId(horizontal,"StartRecentStrip");group.Children.Add(horizontal);return group;
        }
        foreach(var item in visible)
        {
            var shortcut=new Shortcut{Name=item.Name,Target=item.Path};
            group.Children.Add(SearchRowVisual(item.Name,Localization.Text(item.Kind),shortcut,()=>open?.Invoke(item),true,shellIcons,palette));
        }
        if(visible.Length==0){var text=UI.Caption("Recent apps and downloads will appear here.",11,palette.Muted);text.Margin=new(0,2,0,12);group.Children.Add(text);}
        return group;
    }
    private static System.Windows.FrameworkElement RecommendedVisual(StartRecentItem[] visible,MayFinderAppearance.Palette palette,bool shellIcons,Action<StartRecentItem>? open)
    {
        var group=new System.Windows.Controls.StackPanel{Margin=new(0,0,0,8)};
        var title=UI.Caption("Recommended",11,palette.Muted);title.Margin=new(0,0,0,4);group.Children.Add(title);
        var grid=new System.Windows.Controls.Grid();System.Windows.Automation.AutomationProperties.SetAutomationId(grid,"StartRecommendations");grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new());
        for(int i=0;i<visible.Length;i++)
        {
            if(i%2==0)grid.RowDefinitions.Add(new(){Height=System.Windows.GridLength.Auto});
            var item=visible[i];var shortcut=new Shortcut{Name=item.Name,Target=item.Path};
            // Keep both text lines within the existing Start viewport after the
            // unchanged widgets. The natural two-line label is about 28 DIPs;
            // a compact 32-DIP row retains the full metadata and click target.
            var button=UI.Button(item.Name,()=>open?.Invoke(item));button.ToolTip=item.Name+"\n"+Localization.Text(item.Kind);button.MinHeight=32;button.Padding=new(6,1,6,1);button.Margin=new(0,0,i%2==0?6:0,2);button.Background=System.Windows.Media.Brushes.Transparent;button.HorizontalContentAlignment=System.Windows.HorizontalAlignment.Stretch;button.Tag=new System.Windows.CornerRadius(10);
            var row=new System.Windows.Controls.Grid();row.ColumnDefinitions.Add(new(){Width=new System.Windows.GridLength(30)});row.ColumnDefinitions.Add(new());
            var iconHost=new System.Windows.Controls.Grid{Width=24,Height=24,HorizontalAlignment=System.Windows.HorizontalAlignment.Left,VerticalAlignment=System.Windows.VerticalAlignment.Center};
            var fallback=StartGlyphs.Create(item.Kind=="Recently installed"?"arrow":"file-text",22);iconHost.Children.Add(fallback);
            if(shellIcons){var icon=new ShortcutIcon(shortcut){Width=24,Height=24};icon.AvailabilityChanged+=loaded=>fallback.Visibility=loaded?System.Windows.Visibility.Collapsed:System.Windows.Visibility.Visible;iconHost.Children.Add(icon);}
            row.Children.Add(iconHost);var labels=new System.Windows.Controls.StackPanel{VerticalAlignment=System.Windows.VerticalAlignment.Center};System.Windows.Controls.Grid.SetColumn(labels,1);
            var name=UI.Text(item.Name,12,palette.Ink);name.TextWrapping=System.Windows.TextWrapping.NoWrap;name.TextTrimming=System.Windows.TextTrimming.CharacterEllipsis;labels.Children.Add(name);
            var detail=UI.Caption(item.Kind,10,palette.Muted);detail.TextWrapping=System.Windows.TextWrapping.NoWrap;detail.TextTrimming=System.Windows.TextTrimming.CharacterEllipsis;detail.Margin=new(0,2,0,0);labels.Children.Add(detail);row.Children.Add(labels);button.Content=row;
            System.Windows.Controls.Grid.SetRow(button,i/2);System.Windows.Controls.Grid.SetColumn(button,i%2);grid.Children.Add(button);
        }
        group.Children.Add(grid);if(visible.Length==0){var empty=UI.Caption("Local apps and files will appear here.",11,palette.Muted);empty.Margin=new(0,2,0,12);group.Children.Add(empty);}return group;
    }
}
