using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MayBi;

internal static class StartAppSearch
{
    internal static InstalledApp[] Match(IEnumerable<InstalledApp> apps,string query)=>Match(apps,new StartSearchQuery(query));
    internal static InstalledApp[] Match(IEnumerable<InstalledApp> apps,StartSearchQuery query,IReadOnlyDictionary<string,string>? preferred=null)
    {
        return apps.Where(a=>query.Match(a.Name))
            .OrderByDescending(a=>query.TitleRank(a.Name)).ThenBy(a=>a.Name,StringComparer.CurrentCultureIgnoreCase)
            .ThenByDescending(a=>IsPreferred(a,preferred))
            .DistinctBy(a=>a.Identity,StringComparer.OrdinalIgnoreCase).Take(8).ToArray();
    }
    internal static bool IsPreferred(InstalledApp entry,IReadOnlyDictionary<string,string>? preferred)
        => preferred!=null&&preferred.TryGetValue(entry.Name,out var identity)&&identity.Equals(entry.Identity,StringComparison.OrdinalIgnoreCase);
    internal static string VariantDetail(InstalledApp entry)
    {
        string source=entry.ExecutablePath??entry.AppId??entry.Target;
        return string.IsNullOrWhiteSpace(entry.FileVersion)?source:Localization.Format("Version {0} · {1}",entry.FileVersion.Trim(),source);
    }
}
internal sealed partial class CornerStartWindow
{
    private readonly CancellationTokenSource searchLifetime=new();
    private CancellationTokenSource? searchRequest;
    private Task<IReadOnlyList<InstalledApp>>? catalogTask;
    private long catalogStamp;
    private IReadOnlyList<InstalledApp> installedApps=Array.Empty<InstalledApp>();
    private string[] fileResults=Array.Empty<string>();
    private string fileQuery="",fileStatus="";
    private bool searchEverythingEnabled;
    private Action? firstSearchAction;
    private readonly List<(string Identity,Button Button)> searchRows=new();
    private string renderedQuery="";
    private ScrollViewer? searchScroll;
    internal int SearchExtraCount {get;private set;}
    internal Button? FirstSearchNavigationButton=>searchRows.Count==0?null:searchRows[0].Button;
    internal void SetSearchFixture(InstalledApp[] apps){installedApps=apps;}
    internal void SetFileSearchFixture(string query,string[] paths,string status=""){fileQuery=query;fileResults=paths;fileStatus=status;RenderEntries();}
    private void CancelSearchRequest()
    {
        var pending=searchRequest;searchRequest=null;pending?.Cancel();pending?.Dispose();
    }
    private void RefreshSearchSettings()
    {
        if(opened && search.Text.Trim().Length>0 && searchEverythingEnabled!=app.Settings.StartSearchEverything)QueueSearch();
    }
    private void QueueSearch()
    {
        CancelSearchRequest();searchEverythingEnabled=app.Settings.StartSearchEverything;
        // A new request must not display file paths/status left by an earlier visit to the same query.
        fileQuery=fileStatus="";fileResults=Array.Empty<string>();
        string query=search.Text.Trim();if(query.Length==0 || !opened)return;
        searchRequest=CancellationTokenSource.CreateLinkedTokenSource(searchLifetime.Token);
        _=LoadSearch(query,searchRequest.Token);
    }
    private async Task LoadSearch(string query,CancellationToken token)
    {
        try
        {
            await Task.Delay(180,token);
            // A slow Windows app catalogue must not delay independent Everything results.
            await Task.WhenAll(LoadAppResults(query,token),LoadFileResults(query,token));
            if(CurrentSearch(query,token))app.PetEvent(PetCue.Search);
        }
        catch(OperationCanceledException){}
        catch(Exception ex){if(!disposed)app.Store.Log(ex);}
    }
    private bool CurrentSearch(string query,CancellationToken token)=>!token.IsCancellationRequested && !disposed && opened && search.Text.Trim()==query;
    private async Task LoadAppResults(string query,CancellationToken token)
    {
        if(diagnostic)return;
        // Installed apps change (installs/uninstalls), so a finished catalogue is refreshed once it is a few minutes old.
        if(catalogTask is {IsCompleted:true} && Environment.TickCount64-catalogStamp>5*60*1000)catalogTask=null;
        if(catalogTask==null)catalogStamp=Environment.TickCount64;
        var pending=catalogTask??=new WindowsAppCatalog().DiscoverAsync(searchLifetime.Token);
        IReadOnlyList<InstalledApp> found;
        try{found=await pending.WaitAsync(token);}
        catch(OperationCanceledException){throw;}
        catch{if(ReferenceEquals(catalogTask,pending))catalogTask=null;return;}
        if(!CurrentSearch(query,token) || ReferenceEquals(installedApps,found))return;
        installedApps=found;RenderEntries();
    }
    private async Task LoadFileResults(string query,CancellationToken token)
    {
        if(!app.Settings.StartSearchEverything || query.Length<2 || diagnostic)return;
        var result=await EverythingSearch.Find(app.Store.DirectoryPath,query,token);
        if(!CurrentSearch(query,token) || !app.Settings.StartSearchEverything)return;
        fileQuery=query;fileResults=result.Paths;fileStatus=result.Status;
        if(fileResults.Length>0 || fileStatus.Length>0)RenderEntries();
    }
    private void AppendSearchResults(StartSearchQuery matcher,IEnumerable<string> visibleToolTitles)
    {
        string query=matcher.Text;
        SearchExtraCount=0;if(query.Length==0)return;
        var preferred=app.Settings.StartPreferredAppVariants;
        var apps=StartAppSearch.Match(app.Settings.StartSearchApps?installedApps:Array.Empty<InstalledApp>(),matcher,preferred);
        var paths=app.Settings.StartSearchEverything && fileQuery==query?fileResults:Array.Empty<string>();
        void Heading(string text){var label=UI.Caption(text,11,UI.Muted);label.Margin=new(0,8,0,9);entries.Children.Add(label);}
        if(apps.Length>0)Heading("Applications");
        var variants=apps.GroupBy(a=>a.Name,StringComparer.CurrentCultureIgnoreCase).Where(g=>g.Skip(1).Any())
            .Select(g=>g.Key).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        foreach(var appEntry in apps)
        {
            var shortcut=appEntry.ToShortcut();
            bool showVariant=variants.Contains(appEntry.Name);
            bool isPreferred=showVariant&&StartAppSearch.IsPreferred(appEntry,preferred);
            string detail=showVariant?StartAppSearch.VariantDetail(appEntry):Localization.Text("Application");
            if(isPreferred)detail=Localization.Format("Preferred · {0}",detail);
            var row=SearchRow(appEntry.Name,detail,shortcut,()=>ShortcutService.Open(shortcut),identity:"app:"+appEntry.Identity);
            if(showVariant)
            {
                System.Windows.Automation.AutomationProperties.SetName(row,appEntry.Name+" · "+detail);
                if(appEntry.ExecutablePath!=null)row.ToolTip=detail+"\n"+Localization.Format("Shortcut: {0}",appEntry.Target);
                row.ContextMenu=CreatePreferredAppMenu(row,appEntry,isPreferred);
            }
            entries.Children.Add(row);SearchExtraCount++;
        }
        if(paths.Length>0)Heading("Files · Everything");
        AppendFileSearchResults(paths);
        var settings=StartUniversalSearch.Settings(matcher);
        if(settings.Length>0)Heading("Settings");
        foreach(var item in settings)
        {
            var result=item;entries.Children.Add(SearchRow(Localization.Text(item.Title),Localization.Text("MayBi settings"),new(){Name=item.Title,Target="ms-settings:"},()=>{app.ShowSettings(result.Category);app.ActiveSettingsWindow?.OpenSettingsSearchResult(result);},identity:"settings:"+item.Title));SearchExtraCount++;
        }
        var commands=StartUniversalSearch.Actions(matcher,visibleToolTitles);
        if(commands.Length>0)Heading("MayBi actions");
        foreach(var command in commands)
        {
            var target=command;entries.Children.Add(SearchRow(Localization.Text(command.Title),Localization.Text("Open MayBi tool"),new(){Name=command.Title,Target="ms-settings:"},()=>{if(target.Id=="notifications")app.OpenNotifications();else app.OpenStartFeature(target.Id);},identity:"action:"+command.Id));SearchExtraCount++;
        }
        if(app.Settings.StartSearchEverything && fileQuery==query && fileStatus.Length>0)
        {
            var status=UI.Caption(fileStatus,11,UI.Muted);status.Margin=new(0,10,0,7);entries.Children.Add(status);
            Action connect=()=>app.ShowSettings("StartMenu");var setup=UI.CaptionButton("Connect Everything",()=>Run(connect));setup.FontSize=11;entries.Children.Add(setup);RegisterSearchResult(setup,connect,"everything",primary:false);
        }
        if(!app.Settings.StartSearchEverything){var unavailable=UI.Caption("File search needs Everything. Apps, settings and MayBi actions remain available.",11,UI.Muted);unavailable.Margin=new(0,8,0,5);entries.Children.Add(unavailable);}
        Heading("Search the web");
        Action openWeb=()=>StartWebSearch.Open(app.Settings,query);
        var web=UI.Button(Localization.Format("Search in {0}",app.Settings.StartSearchEngine)+" · "+query,()=>Run(openWeb));
        web.HorizontalContentAlignment=HorizontalAlignment.Left;web.Margin=new(0,0,0,8);web.ToolTip=Localization.Text("Ctrl+Enter searches the web in your selected browser.");if(app.Settings.StartSearchWeb){entries.Children.Add(web);RegisterSearchResult(web,openWeb,"web");}
        empty.Visibility=Visibility.Collapsed;
    }
    private Button SearchRow(string name,string detail,Shortcut shortcut,Action action,bool minimal=false,string? identity=null)
    {
        var button=SearchRowVisual(name,detail,shortcut,()=>Run(action),minimal,true,MayFinderAppearance.Live);
        if(identity!=null)RegisterSearchResult(button,action,identity);MayFinderAppearance.Apply(button);return button;
    }
    private static Button SearchRowVisual(string name,string detail,Shortcut shortcut,Action action,bool minimal,bool shellIcons,MayFinderAppearance.Palette palette)
    {
        var button=UI.Button(name,action);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Margin=new(0,0,0,5);button.Padding=new(10,9,10,9);button.ToolTip=detail;
        if(minimal){button.Background=System.Windows.Media.Brushes.Transparent;button.Padding=new(6,3,6,3);button.Margin=new(0,0,0,2);button.MinHeight=32;button.Tag=new CornerRadius(10);button.ToolTip=name+"\n"+detail;}
        var row=new DockPanel();var iconHost=new Grid{Width=minimal?22:28,Height=minimal?22:28,Margin=new(0,0,10,0)};var fallback=StartGlyphs.Create(StartGlyphs.Kind(shortcut,"arrow"),minimal?20:24);iconHost.Children.Add(fallback);
        if(shellIcons&&!StartGlyphs.Custom(shortcut)){var icon=new ShortcutIcon(shortcut){Width=minimal?20:28,Height=minimal?20:28,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};icon.AvailabilityChanged+=loaded=>fallback.Visibility=loaded?Visibility.Collapsed:Visibility.Visible;iconHost.Children.Add(icon);}row.Children.Add(iconHost);
        var labels=new Grid();if(!minimal){labels.RowDefinitions.Add(new(){Height=GridLength.Auto});labels.RowDefinitions.Add(new(){Height=GridLength.Auto});}else{labels.ColumnDefinitions.Add(new());labels.ColumnDefinitions.Add(new(){Width=GridLength.Auto});}var title=UI.Text(name,12,palette.Ink);title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;labels.Children.Add(title);
        var subtitle=UI.Text(detail,10,palette.Muted);subtitle.TextWrapping=TextWrapping.NoWrap;subtitle.TextTrimming=TextTrimming.CharacterEllipsis;if(minimal){Grid.SetColumn(subtitle,1);subtitle.Margin=new(10,0,0,0);subtitle.VerticalAlignment=VerticalAlignment.Center;}else Grid.SetRow(subtitle,1);labels.Children.Add(subtitle);row.Children.Add(labels);button.Content=row;
        return button;
    }
    private void RegisterSearchResult(Button button,Action action,string identity,bool primary=true)
    {
        searchRows.Add((identity,button));
        if(primary)firstSearchAction??=action;
        button.PreviewKeyDown+=SearchResultKey;
    }
    private string? BeginSearchRender(string query)
    {
        if(searchPathMenu is {IsOpen:true} menu)menu.IsOpen=false;
        string? focused=query==renderedQuery && opened?searchRows.FirstOrDefault(row=>row.Button.IsKeyboardFocusWithin).Identity:null;
        if(query!=renderedQuery){searchScroll?.ScrollToTop();selectedSearchPaths.Clear();searchBatchStatus="";}
        renderedQuery=query;searchRows.Clear();firstSearchAction=null;return focused;
    }
    private void RestoreSearchFocus(string? identity)
    {
        if(identity==null)return;
        var button=searchRows.FirstOrDefault(row=>row.Identity==identity).Button;
        if(button==null || !button.Focus())search.Focus();else button.BringIntoView();
    }
    private void SearchResultKey(object sender,KeyEventArgs e)
    {
        if(!opened || renderedQuery.Length==0 || sender is not Button button)return;
        if(e.Key==Key.Enter && Keyboard.Modifiers==ModifierKeys.Control && app.Settings.StartSearchWeb){string query=renderedQuery;Run(()=>StartWebSearch.Open(app.Settings,query));e.Handled=true;return;}
        if(Keyboard.Modifiers!=ModifierKeys.None || e.Key is not (Key.Up or Key.Down))return;
        int current=searchRows.FindIndex(row=>ReferenceEquals(row.Button,button));if(current<0)return;
        int next=current+(e.Key==Key.Down?1:-1);
        if(next<0)search.Focus();else if(next<searchRows.Count){var target=searchRows[next].Button;target.Focus();target.BringIntoView();}
        e.Handled=true;
    }
    private void SearchKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Down && Keyboard.Modifiers==ModifierKeys.None && FirstSearchNavigationButton is Button first){first.Focus();first.BringIntoView();e.Handled=true;}
        else if(e.Key==Key.Enter && (Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Control) && search.Text.Trim().Length>0)
        {
            string query=search.Text.Trim();if(Keyboard.Modifiers==ModifierKeys.Control){if(app.Settings.StartSearchWeb)Run(()=>StartWebSearch.Open(app.Settings,query));}else if(firstSearchAction!=null)Run(firstSearchAction);e.Handled=true;
        }
    }
}
