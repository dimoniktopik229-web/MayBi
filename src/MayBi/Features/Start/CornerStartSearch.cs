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

// The searches that are switched on. An open search asks again as soon as they change.
internal readonly record struct StartSearchSources(bool Apps,bool Files)
{
    internal static StartSearchSources Of(Settings settings)=>new(settings.StartSearchApps,settings.StartSearchEverything);
}
internal static class StartAppSearch
{
    // The programs known from before answer at once, however old they are; installs and uninstalls since then
    // arrive with the background read. With programs switched off nobody asks the shared list from here.
    internal static async Task Load(SharedAppCatalog catalog,Func<bool> wanted,Action<IReadOnlyList<InstalledApp>> show,CancellationToken token)
    {
        if(!wanted())return;
        if(catalog.Known is {} known)show(known);
        show(await catalog.FreshAsync(token));
    }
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
    private IReadOnlyList<InstalledApp> installedApps=Array.Empty<InstalledApp>();
    private string[] fileResults=Array.Empty<string>();
    private string fileQuery="",fileStatus="";
    private StartSearchSources searchSources;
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
        if(opened && search.Text.Trim().Length>0 && searchSources!=StartSearchSources.Of(app.Settings))QueueSearch();
    }
    private void QueueSearch()
    {
        CancelSearchRequest();searchSources=StartSearchSources.Of(app.Settings);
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
        try{await StartAppSearch.Load(SharedAppCatalog.Current,()=>app.Settings.StartSearchApps,Show,token);}
        catch(OperationCanceledException){throw;}
        catch(Exception ex){if(!disposed)app.Store.Log(ex);}
        // Only a real difference draws the rows again.
        void Show(IReadOnlyList<InstalledApp> apps)
        {
            if(!CurrentSearch(query,token) || SharedAppCatalog.Same(installedApps,apps))return;
            installedApps=apps;RenderEntries();
        }
    }
    private async Task LoadFileResults(string query,CancellationToken token)
    {
        if(!app.Settings.StartSearchEverything || query.Length<2 || diagnostic)return;
        var result=await EverythingSearch.Find(app.Store.DirectoryPath,query,token);
        if(!CurrentSearch(query,token) || !app.Settings.StartSearchEverything)return;
        fileQuery=query;fileResults=result.Paths;fileStatus=result.Status;
        if(fileResults.Length>0 || fileStatus.Length>0)RenderEntries();
    }
    private void AppendSearchResults(StartSearchQuery matcher,Shortcut[] pinned,(string Name,string Icon,Action Open)[] tools)
    {
        string query=matcher.Text;
        SearchExtraCount=0;if(query.Length==0)return;
        var palette=MayFinderAppearance.Live;var preferred=app.Settings.StartPreferredAppVariants;
        var apps=StartAppSearch.Match(app.Settings.StartSearchApps?installedApps:Array.Empty<InstalledApp>(),matcher,preferred);
        // A pinned program is found once, not again as an installed one.
        var pinnedIds=pinned.Select(DockPinPolicy.Identity).ToHashSet(StringComparer.OrdinalIgnoreCase);
        apps=apps.Where(found=>!pinnedIds.Contains(DockPinPolicy.Identity(found.ToShortcut()))).ToArray();
        var paths=app.Settings.StartSearchEverything && fileQuery==query?fileResults:Array.Empty<string>();
        void Heading(string text)=>entries.Children.Add(SearchHeading(text,palette));
        if(pinned.Length+apps.Length>0)Heading("Programs");
        foreach(var saved in pinned)
        {
            var row=SearchResult(saved.Name,Localization.Text("Application"),StartCards.AppTile(saved,SearchTile,!diagnostic||diagnosticIcons,palette),()=>ShortcutService.Open(saved),
                "pinned:"+saved.AppId+"|"+saved.Target+"|"+saved.Name);
            row.DataContext=saved;entries.Children.Add(row);
        }
        var variants=apps.GroupBy(a=>a.Name,StringComparer.CurrentCultureIgnoreCase).Where(g=>g.Skip(1).Any())
            .Select(g=>g.Key).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        foreach(var appEntry in apps)
        {
            var shortcut=appEntry.ToShortcut();
            bool showVariant=variants.Contains(appEntry.Name);
            bool isPreferred=showVariant&&StartAppSearch.IsPreferred(appEntry,preferred);
            string detail=showVariant?StartAppSearch.VariantDetail(appEntry):Localization.Text("Application");
            if(isPreferred)detail=Localization.Format("Preferred · {0}",detail);
            var row=SearchResult(appEntry.Name,detail,StartCards.AppTile(shortcut,SearchTile,!diagnostic||diagnosticIcons,palette),()=>ShortcutService.Open(shortcut),"app:"+appEntry.Identity);
            if(showVariant)
            {
                System.Windows.Automation.AutomationProperties.SetName(row,appEntry.Name+" · "+detail);
                if(appEntry.ExecutablePath!=null)row.ToolTip=detail+"\n"+Localization.Format("Shortcut: {0}",appEntry.Target);
                row.ContextMenu=CreatePreferredAppMenu(row,appEntry,isPreferred);
            }
            entries.Children.Add(row);SearchExtraCount++;
        }
        if(paths.Length>0)Heading("Files");
        AppendFileSearchResults(paths);
        var settings=StartUniversalSearch.Settings(matcher);
        if(settings.Length>0)Heading("MayBi settings");
        foreach(var item in settings)
        {
            var result=item;
            entries.Children.Add(SearchResult(Localization.Text(item.Title),SettingsWindow.SearchResultPath(item).Replace("  /  "," › "),StartCards.Tile("settings",SettingTile,SearchTile),
                ()=>{app.ShowSettings(result.Category);app.ActiveSettingsWindow?.OpenSettingsSearchResult(result);},"settings:"+item.Title));SearchExtraCount++;
        }
        var commands=StartUniversalSearch.Actions(matcher,tools.Select(tool=>tool.Name));
        if(tools.Length+commands.Length>0)Heading("MayBi tools");
        foreach(var tool in tools)
            entries.Children.Add(SearchResult(Localization.Text(tool.Name),Localization.Text("Open MayBi tool"),ToolTile(tool.Name=="MayBi tools"?"grid":tool.Icon),tool.Open,"tool:"+tool.Name));
        foreach(var command in commands)
        {
            var target=command;
            string icon=MayBiTools.Entries.FirstOrDefault(tool=>tool.Id==command.Id).Icon??command.Id switch{"files"=>"folder","timer" or "focus"=>"timer","notifications"=>"remind",_=>"grid"};
            entries.Children.Add(SearchResult(Localization.Text(command.Title),Localization.Text("Open MayBi tool"),ToolTile(icon),()=>{if(target.Id=="notifications")app.OpenNotifications();else app.OpenStartFeature(target.Id);},"action:"+command.Id));SearchExtraCount++;
        }
        TextBlock Note(string text){var note=StartCards.Text(text,13,StartCards.Muted(palette),FontWeights.Normal);note.TextWrapping=TextWrapping.Wrap;note.Margin=new(12,12,12,4);MayFinderAppearance.Preserve(note);entries.Children.Add(note);return note;}
        if(app.Settings.StartSearchEverything && fileQuery==query && fileStatus.Length>0)
        {
            Note(fileStatus);
            Action connect=()=>app.ShowSettings("StartMenu");var setup=UI.CaptionButton("Connect Everything",()=>Run(connect));setup.Margin=new(12,4,12,4);entries.Children.Add(setup);RegisterSearchResult(setup,connect,"everything",primary:false);
        }
        if(!app.Settings.StartSearchEverything)Note(Localization.Text("File search needs Everything. Apps, settings and MayBi actions remain available."));
        if(app.Settings.StartSearchWeb)
        {
            Heading("Internet");Action openWeb=()=>StartWebSearch.Open(app.Settings,query);
            var web=SearchResult(query,Localization.Format("Search in {0}",app.Settings.StartSearchEngine),StartCards.Tile("search",WebTile,SearchTile),openWeb,"web");
            web.ToolTip=Localization.Text("Ctrl+Enter searches the web in your selected browser.");web.Margin=new(0,0,0,10);entries.Children.Add(web);
        }
        empty.Visibility=Visibility.Collapsed;SelectSearchRow();
    }
    private static readonly System.Windows.Media.Brush SettingTile=StartCards.Gradient("#F79A63","#E0663A"),ToolFill=StartCards.Gradient("#AE8BFF","#7B55E0"),WebTile=StartCards.Gradient("#4AA3FF","#1F6FD6");
    private double SearchTile=>FromDock?44:38;
    private FrameworkElement ToolTile(string icon)=>StartCards.Tile(icon,ToolFill,SearchTile);
    private void RegisterSearchResult(Button button,Action action,string identity,bool primary=true)
    {
        searchRows.Add((identity,button));
        if(primary&&firstSearchAction==null){firstSearchAction=action;firstSearchButton=button;}
        button.IsKeyboardFocusedChanged+=(_,_)=>SelectSearchRow();
        button.PreviewKeyDown+=SearchResultKey;
    }
    private string? BeginSearchRender(string query)
    {
        if(searchPathMenu is {IsOpen:true} menu)menu.IsOpen=false;
        string? focused=query==renderedQuery && opened?searchRows.FirstOrDefault(row=>row.Button.IsKeyboardFocusWithin).Identity:null;
        if(query!=renderedQuery){searchScroll?.ScrollToTop();selectedSearchPaths.Clear();searchBatchStatus="";}
        renderedQuery=query;searchRows.Clear();searchKeys.Clear();firstSearchAction=null;firstSearchButton=null;SetSearchMode(query.Length>0);return focused;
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
