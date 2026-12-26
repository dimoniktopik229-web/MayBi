using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

// Steam games in File Explorer as rows of the Appearance tab (mockup mk35-31).
public sealed partial class SettingsWindow
{
    private IEnumerable<UIElement> WindowsSteamCards(CheckBox toggle)
    {
        CheckBox Switch(string name,string id,bool value,Action<bool> stage)
        {
            var check=GeneralSwitch(value,stage);
            UI.LocalizedName(check,name);AutomationProperties.SetAutomationId(check,id);
            return check;
        }
        Border Choice(string name,string id,string[] keys,string[] labels,string current,Action<string> stage)
        {
            var choice=StartChoice(name,Array.ConvertAll(labels,Localization.Text),Math.Max(0,Array.IndexOf(keys,current)),index=>stage(keys[index]));
            AutomationProperties.SetAutomationId(choice,id);
            return CardRow(RowLayout(RowHeading(RowBadge(name),RowTitle(name),""),choice,pills:true));
        }
        TextBox Words(string name,string id,string value,int length,double width,Action<string> stage)
        {
            var input=UI.Input(name,value,"");
            input.MaxLength=length;input.Width=width;input.Margin=new(0);AutomationProperties.SetAutomationId(input,id);
            input.TextChanged+=(_,_)=>{stage(input.Text);Save();};
            return input;
        }
        // A collection: how many or how long, then whether it is shown at all.
        Border Collection(string name,string field,bool shown,Action<bool> stage,int number=0,int maximum=0,string unit="",Action<int>? stageNumber=null)
        {
            var check=Switch(name,"steam-explorer-collection-"+field,shown,stage);
            var side=new StackPanel{Orientation=Orientation.Horizontal};
            if(stageNumber!=null)
            {
                var input=Words(name,"steam-explorer-collection-limit-"+field,number.ToString(CultureInfo.InvariantCulture),3,64,text=>
                {
                    if(int.TryParse(text.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out int parsed)&&parsed>=1&&parsed<=maximum)stageNumber(parsed);
                });
                var after=UI.Caption(unit,12,SettingsTheme.Quiet);after.Margin=new(8,0,14,0);after.VerticalAlignment=VerticalAlignment.Center;
                input.IsEnabled=shown;
                check.Checked+=(_,_)=>input.IsEnabled=true;check.Unchecked+=(_,_)=>input.IsEnabled=false;
                side.Children.Add(input);side.Children.Add(after);
            }
            side.Children.Add(check);
            return CardRow(name,"",side);
        }

        var icon=Words("Navigation pane icon","steam-explorer-navigation-icon",Draft.SteamExplorerNavigationIcon,260,260,value=>Draft.SteamExplorerNavigationIcon=value);
        Border EntryNameAndIcon()
        {
            var choose=PagePill("Choose icon¦win",()=>
            {
                var dialog=new Microsoft.Win32.OpenFileDialog{Filter="ICO, EXE, DLL|*.ico;*.exe;*.dll",CheckFileExists=true};
                if(dialog.ShowDialog(this)==true)icon.Text=dialog.FileName;
            });
            choose.IsEnabled=!app.DiagnosticMode;AutomationProperties.SetAutomationId(choose,"steam-explorer-choose-icon");
            var name=Words("Games entry name","steam-explorer-name",Draft.SteamExplorerGamesName,80,170,value=>Draft.SteamExplorerGamesName=value);
            return CardRow("Entry name and icon¦win","Leave empty for Games.",Side(name,choose));
        }
        var status=UI.Caption("",12,SettingsTheme.Quiet);
        status.Margin=new(RowTextInset+2,0,0,6);
        Accessibility.Live(status);
        Button refresh=null!,open=null!;
        refresh=PagePill("Refresh¦win",()=>_=Refresh());
        AutomationProperties.SetAutomationId(refresh,"steam-explorer-refresh");AutomationProperties.SetName(refresh,Localization.Text("Refresh Steam library"));
        open=PagePill("Open in File Explorer",()=>_=Show());
        AutomationProperties.SetAutomationId(open,"steam-explorer-open");
        refresh.IsEnabled=open.IsEnabled=!app.DiagnosticMode&&app.Settings.SteamExplorerEnabled;
        async Task Refresh()
        {
            if(app.DiagnosticMode||!app.Settings.SteamExplorerEnabled)return;
            refresh.IsEnabled=false;
            Accessibility.Announce(status,Localization.Text("Looking for installed Steam games…"));
            try
            {
                var result=await app.RefreshSteamExplorerAsync();
                Accessibility.Announce(status,result?.GameCount>0?Localization.Format("Installed Steam games: {0}",result.GameCount):Localization.Text("No installed Steam games found."));
            }
            catch(Exception error){app.Store.Log(error);Accessibility.Announce(status,Localization.Text("Could not update the Steam games folder."));}
            finally{refresh.IsEnabled=app.Settings.SteamExplorerEnabled;}
        }
        async Task Show()
        {
            if(app.DiagnosticMode||!app.Settings.SteamExplorerEnabled)return;
            open.IsEnabled=false;
            try
            {
                bool opened=await Task.Run(()=>SteamExplorerIntegration.TryOpenRegisteredFolder(app.Store.DirectoryPath));
                Accessibility.Announce(status,Localization.Text(opened?"Opened Steam in File Explorer.":"The Steam section is unavailable in File Explorer."));
            }
            catch(Exception error){app.Store.Log(error);Accessibility.Announce(status,Localization.Text("The Steam section is unavailable in File Explorer."));}
            finally{open.IsEnabled=app.Settings.SteamExplorerEnabled;}
        }

        UI.LocalizedName(toggle,"Show Steam games");
        var games=PageCard("Steam games in File Explorer¦win",
            CardRow("Show Steam games","Folders with games on the left of File Explorer.",toggle),
            SteamExplorerPicture());
        var look=PageCard("Look in File Explorer¦win",
            Choice("How to show","steam-explorer-layout",["steam","games"],["Steam entry¦win","Games entry¦win"],Draft.SteamExplorerLayout,value=>Draft.SteamExplorerLayout=value),
            Choice("Where in the side panel","steam-explorer-position",["top","aboveThisPC","bottom"],["At the top","Above This PC","At the bottom"],Draft.SteamExplorerPosition,value=>Draft.SteamExplorerPosition=value),
            Choice("Game picture","steam-explorer-artwork",["icon","cover"],["Icon¦win","Cover¦win"],Draft.SteamExplorerIconStyle,value=>Draft.SteamExplorerIconStyle=value),
            EntryNameAndIcon());
        appearanceRare.Add(CardRow("Entry icon","",icon));
        var collections=PageCard("Game collections¦win",
            Collection("Recently played","recent",Draft.SteamExplorerShowRecent,value=>Draft.SteamExplorerShowRecent=value,Draft.SteamExplorerRecentDays,365,Localization.Text("days¦win"),value=>Draft.SteamExplorerRecentDays=value),
            Collection("Never played","never",Draft.SteamExplorerShowNeverPlayed,value=>Draft.SteamExplorerShowNeverPlayed=value),
            Collection("Not played for a while","stale",Draft.SteamExplorerShowStale,value=>Draft.SteamExplorerShowStale=value,Draft.SteamExplorerStaleMonths,120,Localization.Text("months¦win"),value=>Draft.SteamExplorerStaleMonths=value),
            Collection("Largest games","largest",Draft.SteamExplorerShowBiggest,value=>Draft.SteamExplorerShowBiggest=value,Draft.SteamExplorerBiggestCount,100,Localization.Text("games¦win"),value=>Draft.SteamExplorerBiggestCount=value),
            Collection("Update pending","updates",Draft.SteamExplorerShowUpdates,value=>Draft.SteamExplorerShowUpdates=value),
            CardRow("Games not to show","Steam game numbers, separated by commas.",Words("Excluded Steam AppIDs","steam-explorer-exclusions",Draft.SteamExplorerExcludedAppIds,1024,230,value=>Draft.SteamExplorerExcludedAppIds=value)),
            CardRow("Remove the shortcuts when turned off","",Switch("Remove generated shortcuts when disabled","steam-explorer-cleanup",Draft.SteamExplorerCleanupOnDisable,value=>Draft.SteamExplorerCleanupOnDisable=value)),
            CardRow("Game list","",Side(refresh,open)),
            status);
        return [games,look,collections];
    }

    // File Explorer with the games section on the left: our own drawing, invented games, no store covers.
    private static Border SteamExplorerPicture()
    {
        TextBlock Words(string text,string color="#E8E8EA")=>new(){Text=Localization.Text(text),FontSize=11.5,Foreground=UI.Brush(color),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        FrameworkElement Folder(string fill)=>new System.Windows.Shapes.Path{Data=System.Windows.Media.Geometry.Parse("M0,1 H5 L7,3 H14 V12 H0 Z"),Fill=UI.Brush(fill),Margin=new(0,0,7,0),VerticalAlignment=VerticalAlignment.Center};
        StackPanel Place(double indent,string arrow,FrameworkElement icon,string name)=>new(){Orientation=Orientation.Horizontal,Height=22,Margin=new(indent,0,0,0),Children=
        {
            new TextBlock{Text=arrow,Width=14,FontSize=10,Foreground=UI.Brush("#9A9BA2"),VerticalAlignment=VerticalAlignment.Center},icon,Words(name)
        }};
        var side=new StackPanel{Width=230,Margin=new(8,8,0,0)};
        FrameworkElement Mark(string code,string fill)=>new TextBlock{Text=code,FontFamily=new("Segoe Fluent Icons, Segoe MDL2 Assets"),FontSize=13,Foreground=UI.Brush(fill),Width=20,VerticalAlignment=VerticalAlignment.Center};
        side.Children.Add(new Border{Background=UI.Brush("#33353B"),Child=Place(0,"⌄",Mark("\uE7FC","#4FB3F0"),"Steam")});
        foreach(var name in new[]{"Update pending","Recently played","Never played","Largest games"})side.Children.Add(Place(22,"",Folder("#F2C14E"),name));
        side.Children.Add(Place(0,"›",Mark("\uE7F4","#4FB3F0"),"This PC¦sample"));
        side.Children.Add(Place(0,"›",Mark("\uE774","#6BC0E8"),"Network¦sample"));
        var games=new StackPanel{Margin=new(20,8,8,0)};
        // Each invented game has a tiny picture of its own.
        FrameworkElement Cover(string code,string from,string to)=>new Border{Width=15,Height=15,CornerRadius=new(3),Margin=new(0,0,7,0),VerticalAlignment=VerticalAlignment.Center,
            Background=new System.Windows.Media.LinearGradientBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(from),(System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(to),45),
            Child=new TextBlock{Text=code,FontFamily=new("Segoe Fluent Icons, Segoe MDL2 Assets"),FontSize=9,Foreground=System.Windows.Media.Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
        foreach(var (name,code,from,to) in new[]{("Iron Harbor","\uE7E3","#8A93A8","#3D4A63"),("Meadow Keepers","\uE909","#7FCB6A","#2F7D4F"),("Star Courier","\uE734","#F0C33C","#8A5A14"),("Night Rally","\uE804","#E0605A","#6E2230"),
            ("Paper Kingdoms","\uE7C1","#C99BE0","#5E3E8C"),("Deep Signal","\uEC05","#4FC3CF","#175A73"),("Lantern Road","\uE706","#F2A45C","#8C4B22"),("Cloud Foundry","\uE753","#8FB0F0","#3B5599")})
            games.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Height=20,Children={Cover(code,from,to),Words(name)}});
        var body=new DockPanel();
        DockPanel.SetDock(side,Dock.Left);body.Children.Add(side);
        body.Children.Add(new Border{BorderThickness=new(1,0,0,0),BorderBrush=UI.Brush("#24FFFFFF"),Child=games});
        return new Border{Height=182,Margin=new(RowTextInset,2,0,6),CornerRadius=new(12),ClipToBounds=true,Background=UI.Brush("#191A1C"),BorderBrush=UI.Brush("#24FFFFFF"),BorderThickness=new(1),Child=body,IsHitTestVisible=false};
    }
}
