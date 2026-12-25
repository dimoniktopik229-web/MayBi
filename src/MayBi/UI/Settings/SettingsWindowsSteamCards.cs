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
            EntryNameAndIcon(),
            RareSettings("Icon file path¦win","A local ICO, EXE or DLL path and an optional icon number.",PageCard(null,CardRow("Entry icon","",icon))));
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

    // File Explorer with the games section on the left: our own drawing, no store covers.
    private static Border SteamExplorerPicture()
    {
        TextBlock Words(string text,double size,string color="#E8E8EA")=>new(){Text=Localization.Text(text),FontSize=size,Foreground=UI.Brush(color),VerticalAlignment=VerticalAlignment.Center};
        StackPanel Place(string glyph,string name,bool chosen)=>new(){Orientation=Orientation.Horizontal,Margin=new(0,0,0,2),Children=
        {
            new Border{Width=12,Height=10,CornerRadius=new(2),Margin=new(10,0,8,0),Background=UI.Brush(glyph)},
            Words(name,11,chosen?"#FFFFFF":"#B9BAC0")
        }};
        var side=new StackPanel{Width=150,Margin=new(0,10,0,0),Children={Place("#5597DB","Home¦sample",false),Place("#C58DF9","Pictures¦sample",false),Place("#7C5CF0","Games¦win",true),Place("#8F9098","This PC¦sample",false)}};
        var folders=new WrapPanel{Margin=new(14,12,0,0)};
        foreach(var (name,color) in new[]{("Recently played","#4A90E2"),("Never played","#7C5CF0"),("Largest games","#E2A24A"),("Update pending","#3FB28F")})
            folders.Children.Add(new StackPanel{Width=96,Margin=new(0,0,8,0),Children=
            {
                new Border{Width=54,Height=40,CornerRadius=new(6),Background=UI.Brush(color),HorizontalAlignment=HorizontalAlignment.Center},
                new TextBlock{Text=Localization.Text(name),FontSize=10.5,Foreground=UI.Brush("#D6D7DC"),TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,Margin=new(0,5,0,0)}
            }});
        var body=new DockPanel();
        DockPanel.SetDock(side,Dock.Left);body.Children.Add(side);
        body.Children.Add(new Border{BorderThickness=new(1,0,0,0),BorderBrush=UI.Brush("#24FFFFFF"),Child=folders});
        return new Border{Height=128,Margin=new(RowTextInset,2,0,6),CornerRadius=new(12),Background=UI.Brush("#1F2023"),BorderBrush=UI.Brush("#24FFFFFF"),BorderThickness=new(1),Child=body,IsHitTestVisible=false};
    }
}
