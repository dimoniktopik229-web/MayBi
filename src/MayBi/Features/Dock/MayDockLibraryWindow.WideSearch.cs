using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace MayBi;

// "Also found": settings and files that match the library search, shown in a
// calm strip under the applications. The strip takes its own row, so the app
// grid shrinks to make room instead of sliding under it.
internal sealed partial class MayDockLibraryWindow
{
    private const int MoreSettings=4,MoreFiles=5;
    private Border? moreResults;
    private StackPanel? moreSettingsColumn,moreFilesColumn;
    private DispatcherTimer? moreTimer;
    private int moreRevision;

    private Border BuildMoreResults()
    {
        var columns=new Grid{Margin=new(16,12,16,12)};
        columns.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});columns.ColumnDefinitions.Add(new(){Width=new GridLength(24)});columns.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        moreSettingsColumn=new StackPanel();moreFilesColumn=new StackPanel();
        Grid.SetColumn(moreFilesColumn,2);columns.Children.Add(moreSettingsColumn);columns.Children.Add(moreFilesColumn);
        moreResults=new Border{Child=columns,Background=Fill,BorderBrush=Line,BorderThickness=new(1),CornerRadius=new(14),Margin=new(0,14,0,0),MaxWidth=900,
            HorizontalAlignment=HorizontalAlignment.Stretch,Visibility=Visibility.Collapsed};
        UI.LocalizedName(moreResults,"Also found");
        moreTimer=new DispatcherTimer(DispatcherPriority.Background,Dispatcher){Interval=TimeSpan.FromMilliseconds(160)};
        moreTimer.Tick+=(_,_)=>{moreTimer.Stop();UpdateMoreResults();};
        return moreResults;
    }

    private void QueueMoreResults()
    {
        if(moreResults==null||moreTimer==null)return;
        // The rows of the previous words stay painted for the short wait but open nothing any more.
        moreRevision++;moreResults.IsHitTestVisible=false;
        if(!Filtering||!app.Settings.MayDockLibrarySearchMore||coordinator.Fixture){moreTimer.Stop();moreResults.Visibility=Visibility.Collapsed;return;}
        moreTimer.Stop();moreTimer.Start();
    }

    private async void UpdateMoreResults()
    {
        if(moreResults==null||moreSettingsColumn==null||moreFilesColumn==null||closed)return;
        int revision=moreRevision;string query=search.Text;
        IReadOnlyList<SettingsSearchItem> settings=[];IReadOnlyList<string> found=[];
        try
        {
            settings=MayDockLibraryWideSearch.MatchSettings(MayDockLibraryWideSearch.SettingsIndex(),query,MoreSettings);
            var reading=MayDockLibraryWideSearch.Files();
            // The first look through the folders takes a while: the previous answer must not stand there meanwhile.
            if(!reading.IsCompleted)moreResults.Visibility=Visibility.Collapsed;
            var paths=await reading;
            if(revision!=moreRevision||closed)return;
            found=await System.Threading.Tasks.Task.Run(()=>MayDockLibraryWideSearch.MatchFiles(paths,query,MoreFiles));
        }
        catch(Exception ex){app.Store.Log(ex);}
        if(revision!=moreRevision||closed||!Filtering)return;
        FillMore(moreSettingsColumn,"Settings",settings.Select(item=>MoreRow(Localization.Text(item.Title),SettingsPath(item),"settings",()=>OpenSettingResult(item),null)));
        FillMore(moreFilesColumn,"Files",found.Select(path=>MoreRow(Path.GetFileName(path),Path.GetDirectoryName(path)??"",FileGlyph(path),()=>OpenFile(path),()=>RevealFile(path))));
        moreSettingsColumn.Visibility=settings.Count>0?Visibility.Visible:Visibility.Collapsed;
        moreFilesColumn.Visibility=found.Count>0?Visibility.Visible:Visibility.Collapsed;
        bool any=settings.Count+found.Count>0;
        // With one column only, let it use the whole strip.
        Grid.SetColumnSpan(moreSettingsColumn,found.Count==0?3:1);
        Grid.SetColumn(moreFilesColumn,settings.Count==0?0:2);Grid.SetColumnSpan(moreFilesColumn,settings.Count==0?3:1);
        moreResults.Visibility=any?Visibility.Visible:Visibility.Collapsed;moreResults.IsHitTestVisible=true;
    }

    private static void FillMore(StackPanel column,string heading,IEnumerable<FrameworkElement> rows)
    {
        column.Children.Clear();
        column.Children.Add(new TextBlock{Text=Localization.Text(heading),Foreground=Muted,FontSize=12,FontWeight=FontWeights.SemiBold,Margin=new(8,0,0,6)});
        foreach(var row in rows)column.Children.Add(row);
    }

    // A row belongs to the words it was found for: mouse, keyboard and menu do nothing after they changed.
    internal static Action ForRevision(Func<int> revision,Action act){int mine=revision();return ()=>{if(revision()==mine)act();};}

    private Button MoreRow(string title,string detail,string glyph,Action open,Action? reveal)
    {
        open=ForRevision(()=>moreRevision,open);if(reveal!=null)reveal=ForRevision(()=>moreRevision,reveal);
        var button=ButtonFrame(title,false);button.Height=40;button.Margin=new(0,1,0,1);button.HorizontalAlignment=HorizontalAlignment.Stretch;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        var line=new Grid{Margin=new(8,0,8,0),VerticalAlignment=VerticalAlignment.Center};
        line.ColumnDefinitions.Add(new(){Width=GridLength.Auto});line.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        var icon=Icons.Create(glyph,16,Muted);icon.Margin=new(0,0,10,0);icon.VerticalAlignment=VerticalAlignment.Center;line.Children.Add(icon);
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var name=new TextBlock{Text=title,Foreground=Ink,FontSize=13,TextTrimming=TextTrimming.CharacterEllipsis};ApplySearchHighlight(name,title);text.Children.Add(name);
        if(detail.Length>0)text.Children.Add(new TextBlock{Text=detail,Foreground=Muted,FontSize=11,TextTrimming=TextTrimming.CharacterEllipsis});
        Grid.SetColumn(text,1);line.Children.Add(text);
        button.SizeChanged+=(_,e)=>line.Width=Math.Max(0,e.NewSize.Width-2);
        button.Content=line;button.ToolTip=detail.Length>0?title+"\n"+detail:title;
        button.Click+=(_,_)=>open();
        if(reveal!=null)
        {
            button.ContextMenuOpening+=(_,e)=>
            {
                e.Handled=true;
                var choice=new ContextMenu{PlacementTarget=button,Background=Accessibility.HighContrast?SystemColors.WindowBrush:GlassTransparency.Apply(UI.Brush("#1D2732"),minimumAlpha:.3),Foreground=Ink,BorderBrush=Line};
                AddMenu(choice,"Open",open);AddMenu(choice,"Open file location",reveal);PresentMenu(button,choice);
            };
            button.ContextMenu=new ContextMenu();
        }
        return button;
    }

    private static string SettingsPath(SettingsSearchItem item)=>SettingsWindow.SearchResultPath(item);

    private static string FileGlyph(string path)=>Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp" or ".webp" or ".heic"=>"image",
        ".mp3" or ".wav" or ".flac" or ".m4a" or ".ogg"=>"music",
        _=>"file-text"
    };

    private void OpenSettingResult(SettingsSearchItem item)
    {
        Close();
        app.ShowSettings();app.ActiveSettingsWindow?.OpenSettingsSearchResult(item);
    }

    private void OpenFile(string path)
    {
        if(!File.Exists(path)){app.Notify(Localization.Text("Could not open item"),Localization.Text("The file is no longer there."));return;}
        Close();
        try{Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
        catch(Exception ex){app.Notify(Localization.Text("Could not open item"),ex.Message);}
    }

    private void RevealFile(string path)
    {
        if(!ExplorerLaunch.TryRevealItem(path))app.Notify(Localization.Text("Could not open item"),Localization.Text("The folder could not be opened."));
    }
}
