using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Changes every slider, switch and list on every page of an isolated profile and follows each one through
// draft, Cancel, Apply, the stored file and a reopened window. "--settings-pages=A,B" limits the pages and
// "Search" among them opens every search result. Writes controls.tsv, search.tsv and 1230x750 shots.
internal static class SettingsControlsAudit
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        island.Hide();
        app.Settings.UiLanguage="ru";Localization.Configure(app.Settings);
        app.Settings.ReduceMotion=true;app.Settings.SettingsShowAll=true;
        // Without these two, loading the stored file runs the one-time upgrade and undoes a choice made here.
        app.Settings.IslandRedesignApplied=app.Settings.ThemeMigrated=true;app.ChangeSettings();
        string pristine=JsonSerializer.Serialize(app.Settings);
        var rows=new List<string>{"page\ttab\tkind\tname\tenabled\thit\tdraft\tapply\tpreview\tstored\treopened\tcancel\tnotInUndo"};
        var undoKeys=(HashSet<string>)typeof(SettingsWindow).GetField("UndoKeys",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null)!;
        string[] pages=Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith("--settings-pages=",StringComparison.Ordinal)) is {} asked
            ?asked["--settings-pages=".Length..].Split(','):SettingsWindow.SidebarDestinations();
        // "--audit-shard=1/3" takes every third page, so several machines can share the work.
        if(Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith("--audit-shard=",StringComparison.Ordinal)) is {} shard)
        {
            var part=shard["--audit-shard=".Length..].Split('/').Select(int.Parse).ToArray();
            pages=pages.Where((_,i)=>i%part[1]==part[0]-1).ToArray();
        }

        SettingsWindow Open()
        {
            // Off every monitor, so a run never covers the owner's screen.
            var opened=new SettingsWindow(app){Width=1230,Height=750,ShowActivated=false,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-20000,Top=0};
            typeof(SettingsWindow).GetField("fittingBounds",Hidden)!.SetValue(opened,true);
            opened.Show();return opened;
        }
        async Task Settle(Window w){await Task.Delay(90);w.UpdateLayout();}
        void Restore()
        {
            var saved=JsonSerializer.Deserialize<Settings>(pristine)!;
            foreach(var property in typeof(Settings).GetProperties().Where(p=>p.CanRead&&p.SetMethod?.IsPublic==true))
                property.SetValue(app.Settings,property.GetValue(saved));
            app.ChangeSettings();
        }
        async Task Go(SettingsWindow w,string id,int tab)
        {
            w.OpenCategory(id);await Settle(w);
            var tabs=Tabs(w);
            if(tab<0||tab>=tabs.Length)return;
            tabs[tab].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Settle(w);
        }
        static Expander[] Cards(SettingsWindow w)=>Diagnostics.Descendants((FrameworkElement)typeof(SettingsWindow).GetField("page",Hidden)!.GetValue(w)!)
            .OfType<Expander>().ToArray();
        // Pages group their settings in cards where opening one closes the others, so each card is read on its own.
        async Task<FrameworkElement[]> Controls(SettingsWindow w,int card)
        {
            var cards=Cards(w);
            if(card>=0)
            {
                if(card>=cards.Length)return [];
                cards[card].IsExpanded=true;await Task.Delay(120);w.UpdateLayout();
                foreach(var inner in Diagnostics.Descendants(cards[card]).OfType<Expander>().ToArray())inner.IsExpanded=true;
                await Task.Delay(60);w.UpdateLayout();
            }
            // A card may show its settings in a panel outside itself, so read the whole window.
            return Diagnostics.Descendants(w).OfType<FrameworkElement>()
                .Where(c=>c is Slider or ToggleButton or ComboBox&&c.IsVisible&&UI.Identity(c)!="Show all settings").ToArray();
        }

        var window=Open();await Task.Delay(500);
        try
        {
            foreach(string id in pages)
            {
                if(id=="Search")continue;
                Restore();await Go(window,id,-1);
                Shot(window,Path.Combine(directory,id+".png"));
                int tabCount=Math.Max(1,Tabs(window).Length);
                for(int tab=0;tab<tabCount;tab++)
                {
                    Restore();await Go(window,id,tab);
                    if(tab>0)Shot(window,Path.Combine(directory,id+"-tab"+tab+".png"));
                    int cardCount=Cards(window).Length;
                    var seen=new HashSet<string>();
                    check($"INFO {id}/{tab}: {cardCount} cards",true);
                    for(int card=-1;card<cardCount;card++)
                    {
                    Restore();await Go(window,id,tab);
                    int count=(await Controls(window,card)).Length;
                    check($"INFO {id}/{tab} card {card}: {count} controls",true);
                    for(int i=0;i<count;i++)
                    {
                        Restore();await Go(window,id,tab);
                        var all=await Controls(window,card);if(i>=all.Length)break;
                        if(!seen.Add(all[i].GetType().Name+"|"+(UI.Identity(all[i])??$"#{card}.{i}")))continue;
                        var control=all[i];
                        string name=UI.Identity(control)??"";
                        string kind=control.GetType().Name;
                        try
                        {
                            control.BringIntoView();await Settle(window);
                            string hit=HitProblem(window,control);
                            if(!control.IsEnabled){rows.Add($"{id}\t{tab}\t{kind}\t{name}\tFalse\t{hit}\t\t\t\t\t");continue;}
                            var draft=(SettingsDraft)typeof(SettingsWindow).GetField("settingsDraft",Hidden)!.GetValue(window)!;
                            var apply=(Button)typeof(SettingsWindow).GetField("applyDraft",Hidden)!.GetValue(window)!;
                            var before=Snapshot(draft.Working);
                            int[] quiet=Preview(window);await Task.Delay(120);
                            int noise=Difference(quiet,Preview(window));
                            quiet=Preview(window);
                            if(!Change(control)){rows.Add($"{id}\t{tab}\t{kind}\t{name}\tTrue\t{hit}\tno-other-value\t\t\t\t");continue;}
                            object? wanted=Value(control);
                            await Task.Delay(260);window.UpdateLayout();
                            var keys=Changed(before,Snapshot(draft.Working));
                            bool canApply=apply.IsEnabled;
                            int delta=Difference(quiet,Preview(window));
                            string preview=delta>Math.Max(40,noise*2)?"changed":"same";
                            string stored="",reopened="",cancel="";
                            string outside=string.Join(",",keys.Where(k=>!undoKeys.Contains(k)));
                            if(canApply)
                            {
                                // Cancel first: the draft must come back untouched, then the same change is made again.
                                var discard=(Button)typeof(SettingsWindow).GetField("discardDraft",Hidden)!.GetValue(window)!;
                                discard.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Settle(window);
                                draft=(SettingsDraft)typeof(SettingsWindow).GetField("settingsDraft",Hidden)!.GetValue(window)!;
                                var kept=Changed(before,Snapshot(draft.Working));
                                cancel=kept.Length==0&&!apply.IsEnabled?"ok":"kept:"+string.Join(",",kept);
                                await Go(window,id,tab);
                                var fresh=(await Controls(window,card)).FirstOrDefault(c=>c.GetType()==control.GetType()&&(UI.Identity(c)??"")==name);
                                if(fresh==null||!Change(fresh)){rows.Add($"{id}\t{tab}\t{kind}\t{name}\tTrue\t{hit}\t{string.Join(",",keys)}\t{canApply}\t{preview}\t\tgone after Cancel\t{cancel}\t{outside}");continue;}
                                control=fresh;wanted=Value(control);await Task.Delay(260);window.UpdateLayout();
                                var expected=Snapshot(draft.Working);
                                apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Settle(window);
                                var disk=Snapshot(app.Store.Load<Settings>("settings"));
                                var lost=keys.Where(k=>!JsonNode.DeepEquals(disk[k],expected[k])).ToArray();
                                stored=lost.Length==0?"ok":"lost:"+string.Join(",",lost);
                                window.Close();window=Open();await Task.Delay(150);
                                await Go(window,id,tab);
                                var again=(await Controls(window,card)).FirstOrDefault(c=>c.GetType()==control.GetType()&&(UI.Identity(c)??"")==name);
                                reopened=again==null?"hidden: "+WhyHidden(window,control.GetType(),name):Equals(Value(again),wanted)?"ok":$"was {wanted} now {Value(again)}";
                            }
                            rows.Add($"{id}\t{tab}\t{kind}\t{name}\tTrue\t{hit}\t{string.Join(",",keys)}\t{canApply}\t{preview}\t{stored}\t{reopened}\t{cancel}\t{outside}");
                        }
                        catch(Exception error){rows.Add($"{id}\t{tab}\t{kind}\t{name}\tERROR {error.GetType().Name}: {error.Message.ReplaceLineEndings(" ")}");}
                    }
                    File.WriteAllLines(Path.Combine(directory,"controls.tsv"),rows);
                    }
                }
            }
        }
        finally{window.Close();Restore();File.WriteAllLines(Path.Combine(directory,"controls.tsv"),rows);}
        if(pages.Contains("Search"))
        {
            Restore();
            // Some results lead to settings that exist only once their feature is on.
            app.Settings.ClosedAmbient=app.Settings.LiquidGlass=true;
            app.Settings.CustomIslandWidgets=[new(){Name="Компьютер",Blocks=["cpu","ram","gpu"],Background="Dark",MetricFill=true}];
            app.ChangeSettings();
            var searched=Open();
            // Without a wallpaper engine the Wallpapers page is one line of text, with nothing to land on.
            using var walls=new WallpaperPageScenario(app,searched,directory);
            var results=new List<string>{"title\tcategory\tsection\tcontrol\tresult"};
            try
            {
                foreach(var item in SettingsWindow.BuildSettingsSearchIndex())
                {
                    string result;
                    try
                    {
                        searched.OpenSettingsSearchResult(item);await Task.Delay(250);searched.UpdateLayout();
                        // Every result must land on its own row; a whole page or section counts only when nothing narrower was asked for.
                        bool section=item.Section.Length==0||searched.SearchTarget?.IsVisible==true||Diagnostics.Descendants(searched).OfType<Border>().Any(b=>b.Tag as string==item.Section&&b.IsVisible);
                        result=item.Control.StartsWith("open-tool:",StringComparison.Ordinal)?"opens the tool"
                            :item.Control.Length==0?section?"page":"page without the section"
                            :searched.SearchTarget?.IsVisible==true?"ok":section?"section only":"missing";
                    }
                    catch(Exception error){result="ERROR "+error.GetType().Name+": "+error.Message.ReplaceLineEndings(" ");}
                    results.Add($"{item.Title}\t{item.Category}\t{item.Section}\t{item.Control}\t{result}");
                    File.WriteAllLines(Path.Combine(directory,"search.tsv"),results);
                }
                var astray=results.Skip(1).Where(row=>row.Split('\t')[^1] is not ("ok" or "page" or "opens the tool")).Select(row=>row.Split('\t')[0]).ToArray();
                check($"Search: {results.Count-1} results lead to their setting; astray: {string.Join(", ",astray)}",results.Count>1&&astray.Length==0);
            }
            finally{searched.Close();Restore();}
        }
        // How long one slider step keeps the window busy: a drag sends dozens of them.
        Restore();
        if(!pages.Contains("MayDock")){check($"Settings controls audit wrote {rows.Count-1} rows",rows.Count>1||pages.Contains("Search"));return;}
        var timed=Open();
        try
        {
            await Task.Delay(400);await Go(timed,"MayDock",0);
            foreach(var slider in Diagnostics.Descendants(timed).OfType<Slider>().Where(s=>s.IsVisible).Take(4).ToArray())
            {
                var clock=System.Diagnostics.Stopwatch.StartNew();
                for(int step=0;step<10;step++)
                {
                    slider.Value=Math.Clamp(slider.Value+(step%2==0?1:-1)*Math.Max(1,slider.TickFrequency),slider.Minimum,slider.Maximum);
                    timed.UpdateLayout();
                }
                check($"INFO {UI.Identity(slider)}: {clock.Elapsed.TotalMilliseconds/10:0} ms per step",true);
            }
        }
        finally{timed.Close();Restore();}
        check($"Settings controls audit wrote {rows.Count-1} rows",rows.Count>1);
    }

    // Says which ancestor keeps a setting out of sight after reopening, or that it is not built at all.
    private static string WhyHidden(Window window,Type type,string name)
    {
        var match=Diagnostics.Descendants(window).OfType<FrameworkElement>().FirstOrDefault(c=>c.GetType()==type&&(UI.Identity(c)??"")==name);
        if(match==null)return "not built";
        for(DependencyObject? at=match;at!=null;at=VisualTreeHelper.GetParent(at))
            if(at is UIElement{Visibility:not Visibility.Visible} hidden)
                return hidden.GetType().Name+" "+(hidden is FrameworkElement f?UI.Identity(f)??f.Name:"");
        return "visible now";
    }

    // Screenshots of every page at the top and after scrolling, off every monitor.
    internal static async Task Shots(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        island.Hide();
        app.Settings.UiLanguage="ru";Localization.Configure(app.Settings);app.Settings.ReduceMotion=true;app.Settings.SettingsShowAll=true;
        // One large widget, so that the Widgets page has its rows to show (mockup mk34-19-rows).
        if(app.Settings.CustomIslandWidgets.Count==0)app.Settings.CustomIslandWidgets=[new(){Name="Компьютер",Blocks=["cpu","ram","gpu"],Background="Dark",MetricFill=true}];
        // Pages 22, 24, 25, 27 and 29 are compared with their functions switched on, as the mockups draw them.
        app.Settings.ClipboardHistory=true;if(app.Settings.ClipboardExcludedApps.Count==0)app.Settings.ClipboardExcludedApps.AddRange(["KeePass.exe","Bank.exe"]);
        app.Settings.MusicDuckingEnabled=true;if(app.Settings.MusicDuckingApps.Count==0)app.Settings.MusicDuckingApps.AddRange(["Player.exe","Browser.exe"]);
        app.Settings.LocalActivityHistory=app.Settings.PersistNotificationHistory=true;app.Settings.UiSoundsEnabled=true;
        app.Settings.SmartDiskWarnings=app.Settings.SmartRamWarnings=app.Settings.SmartHungWarnings=true;
        app.Settings.HomePinnedSettings=["dock.library-icon-size","appearance.island-opacity","island.hover-preview"];app.ChangeSettings();
        // So that Home has its "Recent pages" to compare.
        app.Store.Save("recent-pages",new System.Collections.Generic.List<string>{"MayDock","Appearance","Motion","Layout"});
        var window=new SettingsWindow(app){Width=1230,Height=750,ShowActivated=false,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-20000,Top=0};
        typeof(SettingsWindow).GetField("fittingBounds",Hidden)!.SetValue(window,true);
        // A build machine's screen can be narrower than the window; Windows would then shrink it to the screen.
        window.SourceInitialized+=(_,_)=>System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(window).Handle)?.AddHook(AnySize);
        window.Show();
        try
        {
            await Task.Delay(300);
            window.Width=1231;window.Height=751;window.UpdateLayout();window.Width=1230;window.Height=750;
            await Task.Delay(300);
            check($"Settings shots are {((FrameworkElement)window.Content).ActualWidth:0} px wide",((FrameworkElement)window.Content).ActualWidth>=1200);
            var scroll=(ScrollViewer)typeof(SettingsWindow).GetField("settingsScroll",Hidden)!.GetValue(window)!;
            // "--settings-pages=Layout,Motion" shoots only those pages, so several runs can share the work.
            string[] wanted=Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith("--settings-pages=",StringComparison.Ordinal)) is {} pages
                ?pages["--settings-pages=".Length..].Split(','):SettingsWindow.SidebarDestinations();
            foreach(string id in wanted)
            {
                if(id=="Icons"){IconSheet(directory);continue;}
                if(id=="Wallpapers")
                {
                    using var wallpapers=new WallpaperPageScenario(app,window,directory);
                    await wallpapers.Run(app,window,directory,check);
                    window.OpenCategory("Home");await Task.Delay(100);
                    continue;
                }
                window.OpenCategory(id);await Task.Delay(450);window.UpdateLayout();
                if(id=="Home")
                {
                    var sections=Diagnostics.Descendants(scroll).OfType<UniformGrid>().Single(grid=>UI.Identity(grid)=="All sections");
                    // Mockup mk52: the preview is tall, the sections follow below it in one row.
                    check($"Home at 1230x750 shows all sections in one row ({sections.Columns} of {sections.Children.Count})",
                        sections.IsVisible&&sections.Columns==sections.Children.Count&&scroll.VerticalOffset==0);
                }
                foreach(var section in SettingsWindow.SettingTree(window).OfType<Border>().Where(b=>b.Tag is string&&b.IsVisible&&SettingsWindow.SettingTree(b).Any(x=>x is Slider or CheckBox or ComboBox or Button)))
                {
                    var tree=SettingsWindow.SettingTree(section).ToArray();
                    check($"INFO {id} | {section.Tag} | {Localization.Text((string)section.Tag)} | sliders {tree.OfType<Slider>().Count()} choices {tree.OfType<ComboBox>().Count()} switches {tree.OfType<CheckBox>().Count()} buttons {tree.OfType<Button>().Count()}",true);
                }
                string[] Tabs()=>Diagnostics.Descendants(window).OfType<Button>()
                    .Select(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)??"")
                    .Where(a=>a.StartsWith("maydock-tab-")||a.StartsWith("section-tab:")||a.StartsWith("window-tab-")||a.StartsWith("ai-tab:")||a.StartsWith("pet-tab:")||a.StartsWith("cursor-tab:")||a.StartsWith("music-tab:")||a.StartsWith("notice-tab:")||a.StartsWith("capsule-tab:")||a.StartsWith("application-tab:")||a.StartsWith("performance-tab:")||a.StartsWith("windows-tab:")).ToArray();
                var tabs=Tabs();
                for(int tab=0;tab<Math.Max(1,tabs.Length);tab++)
                {
                    if(tab>0)
                    {
                        Diagnostics.Descendants(window).OfType<Button>().First(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)==tabs[tab])
                            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        await Task.Delay(300);
                    }
                    string name=id+(tab==0?"":"-tab"+tab);
                    scroll.ScrollToVerticalOffset(0);await Task.Delay(150);window.UpdateLayout();
                    Shot(window,Path.Combine(directory,name+".png"));
                    for(int step=1;step<=24&&scroll.VerticalOffset<scroll.ScrollableHeight-16;step++)
                    {
                        double next=Math.Min(scroll.VerticalOffset+scroll.ViewportHeight*.85,scroll.ScrollableHeight);
                        scroll.ScrollToVerticalOffset(next);await Task.Delay(220);window.UpdateLayout();
                        Shot(window,Path.Combine(directory,name+"-s"+step+".png"));
                        check($"{name}: scroll stays at {next:0} (is {scroll.VerticalOffset:0})",Math.Abs(scroll.VerticalOffset-next)<2);
                    }
                    // The rare settings card of the page or tab, opened and read to its end.
                    var rare=SettingsWindow.SettingTree(window).OfType<Expander>()
                        .Where(part=>(UI.Identity(part)??"").StartsWith("Rare",StringComparison.Ordinal)&&part.Parent is FrameworkElement{IsVisible:true}).ToArray();
                    if(rare.Length>0)
                    {
                        foreach(var more in rare)more.IsExpanded=true;
                        await Task.Delay(400);window.UpdateLayout();
                        check($"INFO {name}: rare card {string.Join(", ",rare.Select(UI.Identity))}",true);
                        double top=scroll.VerticalOffset+rare[0].TransformToAncestor(scroll).Transform(new Point()).Y-90;
                        for(int step=0;step<=8;step++)
                        {
                            double next=Math.Clamp(top+step*scroll.ViewportHeight*.85,0,scroll.ScrollableHeight);
                            scroll.ScrollToVerticalOffset(next);await Task.Delay(220);window.UpdateLayout();
                            Shot(window,Path.Combine(directory,name+"-rare-s"+step+".png"));
                            if(next>=scroll.ScrollableHeight-1)break;
                        }
                        foreach(var more in rare)more.IsExpanded=false;
                        scroll.ScrollToVerticalOffset(0);await Task.Delay(150);
                    }
                }
                if(id=="Controls")
                {
                    // The states a tab does not show by itself: a combination used twice, recording, and the list of shortcuts.
                    void Press(string identity)=>Diagnostics.Descendants(window).OfType<Button>().First(b=>b.IsVisible&&UI.Identity(b)==identity).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    var draft=(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
                    void Call(string method)=>typeof(SettingsWindow).GetMethod(method,Hidden)!.Invoke(window,null);
                    draft.HotkeyEnabled=draft.VisibilityHotkeyEnabled=true;draft.HotkeyKey=draft.VisibilityHotkeyKey;Call("Save");
                    window.OpenCategory(id);await Task.Delay(300);Press("section-tab:Global hotkey");await Task.Delay(200);window.UpdateLayout();
                    Shot(window,Path.Combine(directory,id+"-conflict.png"));
                    var capsule=Diagnostics.Descendants(window).OfType<Border>().Single(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)=="changes-capsule");
                    check("A change shows the floating capsule with Apply",capsule.IsVisible&&Diagnostics.Descendants(capsule).OfType<Button>().Count(b=>b.IsVisible&&b.IsEnabled)>=3);
                    Press("Hotkey key");await Task.Delay(300);window.UpdateLayout();
                    Shot(window,Path.Combine(directory,id+"-recording.png"));
                    Call("DiscardSettingsDraft");await Task.Delay(100);
                    check("Without changes the capsule is gone",!capsule.IsVisible);
                    window.OpenCategory(id);await Task.Delay(300);Press("Open");await Task.Delay(300);window.UpdateLayout();
                    Shot(window,Path.Combine(directory,id+"-shortcuts.png"));
                    window.OpenCategory(id);await Task.Delay(100);
                }
                if(id=="WindowsIntegration")
                {
                    // Mockup mk35-31-bit draws the appearance tab with its functions on.
                    var draft=(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
                    void Call(string method)=>typeof(SettingsWindow).GetMethod(method,Hidden)!.Invoke(window,null);
                    draft.MayDockGenieAnimationEnabled=draft.NativeRunDialogEnabled=draft.SteamExplorerEnabled=true;
                    Call("Save");window.OpenCategory(id);await Task.Delay(300);
                    Diagnostics.Descendants(window).OfType<Button>().First(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)=="windows-tab:4")
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await Task.Delay(300);
                    for(int step=0;step<=12;step++)
                    {
                        scroll.ScrollToVerticalOffset(Math.Min(step*scroll.ViewportHeight*.85,scroll.ScrollableHeight));await Task.Delay(220);window.UpdateLayout();
                        Shot(window,Path.Combine(directory,id+"-filled-s"+step+".png"));
                        if(scroll.VerticalOffset>=scroll.ScrollableHeight-16)break;
                    }
                    Call("DiscardSettingsDraft");await Task.Delay(100);
                    // The player half of the media tab has no tab button of its own.
                    window.OpenCategory(id);await Task.Delay(300);
                    Diagnostics.Descendants(window).OfType<Button>().First(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)=="windows-tab:3")
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await Task.Delay(300);
                    ((Action<bool>)typeof(SettingsWindow).GetField("selectWindowsMediaView",Hidden)!.GetValue(window)!)(true);
                    for(int step=0;step<=4;step++)
                    {
                        scroll.ScrollToVerticalOffset(Math.Min(step*scroll.ViewportHeight*.85,scroll.ScrollableHeight));await Task.Delay(220);window.UpdateLayout();
                        Shot(window,Path.Combine(directory,id+"-player-s"+step+".png"));
                        if(scroll.VerticalOffset>=scroll.ScrollableHeight-16)break;
                    }
                    ((Action<bool>)typeof(SettingsWindow).GetField("selectWindowsMediaView",Hidden)!.GetValue(window)!)(false);
                }
                if(id is "ModeFeatures" or "IslandPet" or "Weather" or "MayDock" or "WidgetBuilder")
                {
                    // States the mockups draw that the plain profile does not have: a profile that is on with rules under it, a chosen city,
                    // hot corners switched on and squares of the colored look on the desktop.
                    var draft=(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
                    void Call(string method)=>typeof(SettingsWindow).GetMethod(method,Hidden)!.Invoke(window,null);
                    if(id=="ModeFeatures")
                    {
                        draft.ModeProfiles.First(item=>item.Id=="Normal").Values=ModeSnapshot.Capture(draft);
                        draft.LocalRulesEnabled=true;
                        draft.LocalModeRules.Add(new LocalModeRule{Name="Рабочие часы",Enabled=true,StartTime="09:00",EndTime="18:00"});
                        draft.LocalModeRules.Add(new LocalModeRule{Name="Вечер",Enabled=true,StartTime="21:00",EndTime="23:00",Target="Rest"});
                    }
                    else if(id=="MayDock"){draft.HotCornersEnabled=true;draft.HotCornerBottomLeft="Start";}
                    else if(id=="WidgetBuilder")
                    {
                        draft.MiniWidgetLook="Tile";draft.MiniWidgetValuesBelow=true;draft.MayFinderEdgeCpuEnabled=draft.MayFinderEdgeRamEnabled=draft.MayFinderEdgeGpuEnabled=draft.MayFinderEdgeNetworkEnabled=true;
                    }
                    else draft.WeatherCity="Душанбе";
                    Call("Save");window.OpenCategory(id);await Task.Delay(300);
                    if(id=="IslandPet")
                    {
                        Diagnostics.Descendants(window).OfType<Button>().First(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)=="pet-tab:reactions")
                            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        await Task.Delay(300);
                    }
                    // The screen with the corners stands on the dock's "Contents" tab.
                    if(id=="MayDock")
                    {
                        Diagnostics.Descendants(window).OfType<Button>().First(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)=="maydock-tab-1")
                            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        await Task.Delay(300);
                    }
                    for(int step=0;step<=20;step++)
                    {
                        scroll.ScrollToVerticalOffset(Math.Min(step*scroll.ViewportHeight*.85,scroll.ScrollableHeight));await Task.Delay(220);window.UpdateLayout();
                        Shot(window,Path.Combine(directory,id+"-filled-s"+step+".png"));
                        if(scroll.VerticalOffset>=scroll.ScrollableHeight-16)break;
                    }
                    Call("DiscardSettingsDraft");await Task.Delay(100);
                }
                if(id=="Visibility")await VisibilityScenario(window,directory);
                if(id=="ActivityCapsules")await CapsulesScenario(window,directory);
                if(id=="Content")await ContentScenario(app,window,directory,check);
                if(id=="Clipboard")await ClipboardScenario(app,window,directory,check);
                if(id=="Effects")await EffectsScenario(app,window,directory,check);
                if(id=="SettingsWindowAppearance")
                {
                    // Mockup v3-5 shows the window 30 % transparent with its card pointed at.
                    window.OpenCategory(id);await Task.Delay(400);window.UpdateLayout();
                    // By name: the small window in the preview has dials of its own.
                    var dial=SettingsWindow.SettingTree(window).OfType<ArcDial>().First(part=>System.Windows.Automation.AutomationProperties.GetName(part)==Localization.Text("Window transparency"));
                    dial.Value=30;
                    dial.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseEnterEvent});
                    await Task.Delay(400);window.UpdateLayout();
                    Shot(window,Path.Combine(directory,id+"-glass.png"));
                    typeof(SettingsWindow).GetMethod("DiscardSettingsDraft",Hidden)!.Invoke(window,null);await Task.Delay(100);
                }
                if(id=="Audio")await MusicScenario(app,window,directory,check);
                if(id=="Notifications")await NoticesScenario(app,window,directory,check);
                if(id=="SmartWarnings")await WarningsScenario(app,window,directory,check);
                if(id=="Cursors")await CursorsScenario(app,window,directory,check);
                if(id=="WidgetBuilder"){await WidgetRowsScenario(app,window,check);await WidgetsScenario(app,window,directory,check);}
                if(id=="Application")
                {
                    // The open language list lives in its own popup, so it gets its own picture (mockup mk53-lang).
                    window.OpenCategory(id);await Task.Delay(300);window.UpdateLayout();
                    if(tabs.Length>1){Diagnostics.Descendants(window).OfType<Button>().First(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)==tabs[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(300);window.UpdateLayout();}
                    var language=Diagnostics.Descendants(window).OfType<ComboBox>().First(box=>System.Windows.Automation.AutomationProperties.GetAutomationId(box)=="general-control:language");
                    language.IsDropDownOpen=true;await Task.Delay(400);
                    var list=(FrameworkElement)((System.Windows.Controls.Primitives.Popup)language.Template.FindName("PART_Popup",language)).Child;
                    var picture=new RenderTargetBitmap((int)list.ActualWidth,(int)list.ActualHeight,96,96,PixelFormats.Pbgra32);picture.Render(list);
                    var file=new PngBitmapEncoder();file.Frames.Add(BitmapFrame.Create(picture));
                    using(var stream=File.Create(Path.Combine(directory,"Application-language-list.png")))file.Save(stream);
                    check($"The language stays a dropdown with its four languages ({language.Items.Count})",language.Style!=SettingsChoiceMenu.SegmentsStyle&&language.Items.Count==4);
                    language.IsDropDownOpen=false;
                }
                if(id=="Application")await NeedLinksScenario(window,check);
                if(id=="CaptureTools")await CaptureScenario(app,window,directory,check);
                if(id=="DesktopTools")await ToolsScenario(app,window,directory,check);
                if(id=="OrganizationTools")await HistoryScenario(app,window,directory,check);
                if(id=="FrameGlow")await FrameGlowScenario(app,window,directory,check);
                if(id=="Colors")try{await ThemeMusicScenario(window,directory);}catch(Exception error){check("Theme extra shots: "+error.Message,false);}
            }
        }
        finally{File.WriteAllLines(Path.Combine(directory,"rows-without-art.txt"),SettingsWindow.RowsWithoutArt.Order());window.Close();}
    }

    // Page 18: open a tab in the preview, switch and move cards, discard, apply, and bring the old choice back.
    private static async Task ContentScenario(App app,SettingsWindow window,string directory,Action<string,bool> check)
    {
        var scroll=(ScrollViewer)typeof(SettingsWindow).GetField("settingsScroll",Hidden)!.GetValue(window)!;
        Settings Draft()=>(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
        void Call(string method,params object[] arguments)=>typeof(SettingsWindow).GetMethod(method,Hidden)!.Invoke(window,arguments);
        CheckBox Switch(string id)=>SettingsWindow.SettingTree(window).OfType<CheckBox>().First(box=>System.Windows.Automation.AutomationProperties.GetAutomationId(box)==id);
        Button Grip(string title)=>SettingsWindow.SettingTree(window).OfType<Button>().First(button=>button.IsVisible&&button.Content as string=="⠿"&&
            System.Windows.Automation.AutomationProperties.GetName(button)==Localization.Text("Drag to reorder ")+Localization.Text(title));
        string[] Tabs(Settings settings)=>settings.Widgets.Select(item=>IslandPanelPresentation.PageFor(item.Id)).Distinct().ToArray();
        async Task Settle(){await Task.Delay(700);window.UpdateLayout();}
        void Save(string name)=>Shot(window,Path.Combine(directory,"Content-"+name+".png"));

        window.OpenCategory("Content");await Settle();
        string[] before=Tabs(app.Settings);
        check("Widgets: every widget has one switch",app.Settings.Widgets.All(item=>SettingsWindow.SettingTree(window).OfType<CheckBox>()
            .Count(box=>System.Windows.Automation.AutomationProperties.GetAutomationId(box)==SettingsWindow.WidgetOrderPrefix+"widgets:"+item.Id)==1));
        foreach(string tab in new[]{"media","calendar","weather"})
        {
            Call("ShowContentTab",tab);await Settle();Save("preview-"+tab);
            check("Widgets: the preview opens the tab "+tab,Diagnostics.Descendants(window).OfType<FrameworkElement>().Any(part=>
                part.IsVisible&&System.Windows.Automation.AutomationProperties.GetAutomationId(part)=="settings-content-preview"&&
                Diagnostics.Descendants(part).OfType<FrameworkElement>().Any(island=>System.Windows.Automation.AutomationProperties.GetAutomationId(island)=="content-tab:"+tab)));
        }
        string tasks=SettingsWindow.WidgetOrderPrefix+"widgets:tasks";
        bool on=Switch(tasks).IsChecked==true;
        Switch(tasks).IsChecked=!on;await Settle();
        check("Widgets: a switch changes the draft only",Draft().Widgets.Find(item=>item.Id=="tasks")!.Enabled==!on&&app.Settings.Widgets.Find(item=>item.Id=="tasks")!.Enabled==on);
        Switch("widget-tab:media").IsChecked=false;await Settle();
        check("Widgets: the Music card switches the player and the volume together",Draft().Widgets.Where(item=>item.Id is "media" or "volume").All(item=>!item.Enabled)&&
            Switch(SettingsWindow.WidgetOrderPrefix+"widgets:volume").IsChecked==false);
        Switch(SettingsWindow.WidgetOrderPrefix+"widgets:volume").IsChecked=true;await Settle();
        check("Widgets: one part inside brings the card back alone",Switch("widget-tab:media").IsChecked==true&&!Draft().Widgets.Find(item=>item.Id=="media")!.Enabled);
        Call("DiscardSettingsDraft");await Settle();
        check("Widgets: cancel returns every switch",Switch(tasks).IsChecked==on&&Switch("widget-tab:media").IsChecked==true&&Draft().Widgets.Find(item=>item.Id=="media")!.Enabled);

        SettingsWindow.WidgetOrderMoveDown.Execute(null,Grip("Music"));await Settle();
        string[] moved=Tabs(Draft());
        check("Widgets: a card moves one place in the draft",Array.IndexOf(moved,"media")==Array.IndexOf(before,"media")+1&&Tabs(app.Settings).SequenceEqual(before));
        scroll.ScrollToVerticalOffset(0);await Settle();Save("moved");
        Call("CommitSettings");await Settle();
        var saved=app.Store.Load<Settings>("settings");saved.Normalize();
        check("Widgets: apply saves the order",Tabs(app.Settings).SequenceEqual(moved)&&Tabs(saved).SequenceEqual(moved));
        Call("UndoSettings");Call("CommitSettings");await Settle();
        check("Widgets: undo after apply returns the order",Tabs(app.Settings).SequenceEqual(before));

        window.OpenCategory("Content");await Settle();
        var add=SettingsWindow.SettingTree(window).OfType<Button>().First(button=>System.Windows.Automation.AutomationProperties.GetAutomationId(button)=="quick-access-add");
        add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Settle();
        check("Widgets: the add button shows every function",QuickAccessCatalog.Entries.All(entry=>Switch(SettingsWindow.WidgetOrderPrefix+"quick-access:"+entry.Id).IsVisible));
        add.BringIntoView();await Settle();Save("add");
        foreach(var more in SettingsWindow.SettingTree(window).OfType<Expander>().Where(part=>UI.Identity(part)=="Rare widget settings"))more.IsExpanded=true;
        await Settle();
        for(int step=1;step<=6;step++)
        {
            double next=Math.Min(scroll.ScrollableHeight,scroll.VerticalOffset+scroll.ViewportHeight*.85);
            if(next-scroll.VerticalOffset<16)break;
            scroll.ScrollToVerticalOffset(next);await Settle();Save("rare-s"+step);
        }
    }

    // Page 22: every setting through draft, cancel and apply; pins and clearing act on the real history of the test profile.
    private static async Task ClipboardScenario(App app,SettingsWindow window,string directory,Action<string,bool> check)
    {
        var scroll=(ScrollViewer)typeof(SettingsWindow).GetField("settingsScroll",Hidden)!.GetValue(window)!;
        Settings Draft()=>(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
        void Call(string method)=>typeof(SettingsWindow).GetMethod(method,Hidden)!.Invoke(window,null);
        T Named<T>(string name) where T:FrameworkElement=>SettingsWindow.SettingTree(window).OfType<T>().First(part=>UI.Identity(part)==name);
        Button ById(string id)=>SettingsWindow.SettingTree(window).OfType<Button>().First(part=>System.Windows.Automation.AutomationProperties.GetAutomationId(part)==id);
        int Pins()=>SettingsWindow.SettingTree(window).OfType<Button>().Count(part=>System.Windows.Automation.AutomationProperties.GetAutomationId(part).StartsWith("clipboard-unpin:",StringComparison.Ordinal));
        void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        async Task Settle(){await Task.Delay(700);window.UpdateLayout();}
        void Save(string name)=>Shot(window,Path.Combine(directory,"Clipboard-"+name+".png"));

        window.OpenCategory("Clipboard");await Settle();
        bool history=app.Settings.ClipboardHistory;
        Named<CheckBox>("Save text & image history locally").IsChecked=!history;await Settle();
        check("Clipboard: the history switch changes the draft only",Draft().ClipboardHistory==!history&&app.Settings.ClipboardHistory==history);
        Save(history?"off":"on");
        Call("DiscardSettingsDraft");await Settle();
        check("Clipboard: cancel returns the switch",Named<CheckBox>("Save text & image history locally").IsChecked==history);

        if(!history)Named<CheckBox>("Save text & image history locally").IsChecked=true;
        var count=Named<ComboBox>("How many clipboard items to keep");
        count.SelectedIndex=2;Named<CheckBox>("Keep copied pictures").IsChecked=false;Named<CheckBox>("Skip copied passwords").IsChecked=false;
        Draft().ClipboardExcludedApps.Clear();Draft().ClipboardExcludedApps.Add("keepass.exe");Call("Save");
        Call("CommitSettings");await Settle();
        var saved=app.Store.Load<Settings>("settings");saved.Normalize();
        check("Clipboard: apply saves every choice",new[]{app.Settings,saved}.All(s=>s.ClipboardHistory&&s.ClipboardKeepCount==100&&!s.ClipboardKeepImages&&!s.ClipboardSkipPasswords&&s.ClipboardExcludedApps.SequenceEqual(["keepass.exe"])));

        foreach(string text in new[]{"https://github.com/maybi","Meeting on Friday at 18:00, bring the documents","#F2A07C","One more line of text"})app.Productivity.IngestText(text);
        foreach(var clip in app.Productivity.Clips.Skip(1).ToArray())app.Productivity.ToggleClipPin(clip.Id);
        window.OpenCategory("Clipboard");await Settle();
        check("Clipboard: pinned items stand on the page",Pins()==3);
        ById("clipboard-unpin:"+app.Productivity.Clips.First(clip=>clip.Pinned).Id).BringIntoView();await Settle();Save("pinned");scroll.ScrollToVerticalOffset(scroll.ScrollableHeight);await Settle();Save("pinned-end");
        var pinnedCard=ById("clipboard-unpin:"+app.Productivity.Clips.First(clip=>clip.Pinned).Id);
        Click(pinnedCard);await Settle();
        check("Clipboard: the pin on a card lets the item go",Pins()==2&&app.Productivity.Clips.Count(clip=>clip.Pinned)==2);
        Click(ById("clipboard-clear"));await Settle();
        check("Clipboard: clearing asks first",app.Productivity.Clips.Count==4);
        scroll.ScrollToVerticalOffset(0);await Settle();Save("ask");
        Click(ById("clipboard-clear"));await Settle();
        check("Clipboard: clearing keeps the pinned items",app.Productivity.Clips.Count==2&&app.Productivity.Clips.All(clip=>clip.Pinned)&&!ById("clipboard-clear").IsEnabled);

        count=Named<ComboBox>("How many clipboard items to keep");count.SelectedIndex=4;await Settle();
        check("Clipboard: an own number opens its row",SettingsWindow.SettingTree(window).OfType<FrameworkElement>().Any(part=>System.Windows.Automation.AutomationProperties.GetAutomationId(part)=="clipboard-count"&&part.IsVisible));
        Save("own");
        foreach(var more in SettingsWindow.SettingTree(window).OfType<Expander>().Where(part=>UI.Identity(part)=="Rare clipboard settings"))more.IsExpanded=true;
        await Settle();scroll.ScrollToVerticalOffset(scroll.ScrollableHeight);await Settle();Save("rare");
        Call("DiscardSettingsDraft");await Settle();
    }

    // Page 16: the pointer tries an effect, a click chooses it; pauses, sliders and soft windows go through draft, cancel and apply.
    // "Theme & colors", "From music" (mockup mk64-5): the mockup draws the tab with the colours of the song switched on,
    // the player background from the cover too, so the preview and the part tiles wear the colours of "Sunset".
    private static async Task ThemeMusicScenario(SettingsWindow window,string directory)
    {
        var scroll=(ScrollViewer)typeof(SettingsWindow).GetField("settingsScroll",Hidden)!.GetValue(window)!;
        var draft=(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
        void Call(string method)=>typeof(SettingsWindow).GetMethod(method,Hidden)!.Invoke(window,null);
        draft.TrackColorsEnabled=true;draft.AlbumAccent=true;Call("Save");
        window.OpenCategory("Colors");await Task.Delay(400);
        Diagnostics.Descendants(window).OfType<Button>().First(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)=="section-tab:Colors from music")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(700);window.UpdateLayout();
        for(int step=0;step<=8;step++)
        {
            scroll.ScrollToVerticalOffset(Math.Min(step*scroll.ViewportHeight*.85,scroll.ScrollableHeight));await Task.Delay(500);window.UpdateLayout();
            Shot(window,Path.Combine(directory,"Colors-music-s"+step+".png"));
            if(scroll.VerticalOffset>=scroll.ScrollableHeight-16)break;
        }
        Call("DiscardSettingsDraft");await Task.Delay(100);
        // "Glass" (mockup mk64-3) with the lens switched on: where it shows, its strength and its tint.
        draft=(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
        draft.LiquidGlass=true;Call("Save");
        window.OpenCategory("Colors");await Task.Delay(400);
        Diagnostics.Descendants(window).OfType<Button>().First(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)=="section-tab:Glass lens")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(700);window.UpdateLayout();
        for(int step=0;step<=8;step++)
        {
            scroll.ScrollToVerticalOffset(Math.Min(step*scroll.ViewportHeight*.85,scroll.ScrollableHeight));await Task.Delay(400);window.UpdateLayout();
            Shot(window,Path.Combine(directory,"Colors-lens-s"+step+".png"));
            if(scroll.VerticalOffset>=scroll.ScrollableHeight-16)break;
        }
        Call("DiscardSettingsDraft");await Task.Delay(100);
        // The look "Glass by the wallpaper" chosen, coloured as the owner chose (plan, glass-wall; mockup mk65-glass).
        // The page reopens on the last tab, so go back to the first one ("Look"), where the looks are.
        window.OpenCategory("Colors");await Task.Delay(400);scroll.ScrollToVerticalOffset(0);
        Diagnostics.Descendants(window).OfType<Button>().FirstOrDefault(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b).StartsWith("section-tab:",StringComparison.Ordinal))
            ?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(500);window.UpdateLayout();
        // A missing tile must not stop the shots of the pages after this one.
        if(Diagnostics.Descendants(window).OfType<Button>().FirstOrDefault(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)=="appearance-pack-thumb:0") is not {} look)
        {Call("DiscardSettingsDraft");return;}
        look.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(900);window.UpdateLayout();scroll.ScrollToVerticalOffset(0);await Task.Delay(300);window.UpdateLayout();
        Shot(window,Path.Combine(directory,"Colors-wallglass.png"));
        Call("DiscardSettingsDraft");await Task.Delay(100);
    }

    private static async Task EffectsScenario(App app,SettingsWindow window,string directory,Action<string,bool> check)
    {
        var scroll=(ScrollViewer)typeof(SettingsWindow).GetField("settingsScroll",Hidden)!.GetValue(window)!;
        Settings Draft()=>(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
        void Call(string method,params object[] arguments)=>typeof(SettingsWindow).GetMethod(method,Hidden)!.Invoke(window,arguments);
        T ById<T>(string id) where T:FrameworkElement=>SettingsWindow.SettingTree(window).OfType<T>().First(part=>System.Windows.Automation.AutomationProperties.GetAutomationId(part)==id);
        T Named<T>(string name) where T:FrameworkElement=>SettingsWindow.SettingTree(window).OfType<T>().First(part=>UI.Identity(part)==name);
        void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        async Task Settle(){await Task.Delay(700);window.UpdateLayout();}
        void Save(string name)=>Shot(window,Path.Combine(directory,"Effects-"+name+".png"));
        string Playing()=>Diagnostics.Descendants(window).OfType<DesktopEffectLayer>().First(layer=>layer.IsVisible&&!layer.Still).Current.Kind;

        window.OpenCategory("Effects");await Settle();
        string before=app.Settings.DesktopEffect;
        foreach(string kind in new[]{"Rain","Sakura","Leaves","Fireflies","Stars","Fog"})
        {
            ById<Button>("effect-"+kind).RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseEnterEvent});await Settle();
            check("Effects: the pointer plays "+kind+" and chooses nothing",Playing()==kind&&Draft().DesktopEffect==before);
            Save("try-"+kind.ToLowerInvariant());
            ById<Button>("effect-"+kind).RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseLeaveEvent});
        }
        Click(ById<Button>("effect-Snow"));await Settle();
        check("Effects: a click changes the draft and the preview",Draft().DesktopEffect=="Snow"&&app.Settings.DesktopEffect==before&&Playing()=="Snow");
        Save("snow");
        // The card with the look of the snow, lit while the snow is chosen.
        SettingsWindow.SettingTree(window).OfType<FrameworkElement>().First(part=>System.Windows.Automation.AutomationProperties.GetAutomationId(part)=="effect-style-Depth").BringIntoView();
        await Settle();Save("snow-card");
        // The whole page with the snow chosen, so the lit cards can be compared with the mockup.
        for(int part=0;part<8;part++)
        {
            double offset=part*scroll.ViewportHeight*.6;
            scroll.ScrollToVerticalOffset(offset);await Settle();Save("snow-s"+part);
            if(offset>=scroll.ScrollableHeight)break;
        }
        Call("DiscardSettingsDraft");await Settle();
        check("Effects: cancel returns the choice",Draft().DesktopEffect==before);
        Click(ById<Button>("effect-Snow"));Click(ById<Button>("effect-style-Depth"));await Settle();
        check("Effects: the snow style changes in the draft alone",Draft().DesktopEffectParticleStyle=="Depth"&&app.Settings.DesktopEffectParticleStyle=="Soft");
        Save("style");
        Call("DiscardSettingsDraft");await Settle();

        Click(ById<Button>("effect-Snow"));
        bool full=app.Settings.DesktopEffectPauseFullscreen,wide=app.Settings.DesktopEffectPauseMaximized;
        Click(Named<Button>("Pause the effect under a maximized window"));
        ById<Slider>(nameof(Settings.DesktopEffectWind)).Value=40;ById<Slider>(nameof(Settings.DesktopEffectSpeed)).Value=150;
        Call("CommitSettings");await Settle();
        var saved=app.Store.Load<Settings>("settings");saved.Normalize();
        check("Effects: apply saves the effect, the sliders and one pause alone",new[]{app.Settings,saved}.All(s=>s.DesktopEffect=="Snow"&&s.DesktopEffectWind==40&&s.DesktopEffectSpeed==150&&s.DesktopEffectPauseMaximized!=wide&&s.DesktopEffectPauseFullscreen==full));
        Call("UndoSettings");Call("CommitSettings");await Settle();
        check("Effects: undo after apply returns everything",app.Settings.DesktopEffect==before&&app.Settings.DesktopEffectWind==0&&app.Settings.DesktopEffectPauseMaximized==wide);

        window.OpenCategory("Effects");await Settle();
        Click(ById<Button>("effect-Weather"));await Settle();
        check("Effects: the weather says what it shows now",ById<TextBlock>("effect-now").IsVisible);
        Named<CheckBox>("Soft windows when you drag them").IsChecked=true;await Settle();
        check("Effects: soft windows bring their own preview",Diagnostics.Descendants(window).OfType<WindowMotionPreview>().Any(part=>part.IsVisible)&&Draft().WindowMotionEnabled&&!app.Settings.WindowMotionEnabled);
        foreach(var more in SettingsWindow.SettingTree(window).OfType<Expander>().Where(part=>UI.Identity(part)=="Rare settings of soft windows"))more.IsExpanded=true;
        Named<ComboBox>("Kind of motion").SelectedIndex=3;await Settle();
        check("Effects: Throw opens the bounce switch",Draft().WindowMotionStyle=="Throw"&&Named<CheckBox>("Bounce off the screen edges").IsVisible);
        scroll.ScrollToVerticalOffset(scroll.ScrollableHeight);await Settle();Save("soft");
        scroll.ScrollToVerticalOffset(scroll.VerticalOffset-scroll.ViewportHeight*.8);await Settle();Save("soft-up");
        Call("DiscardSettingsDraft");await Settle();
    }

    // Page 17: a set, its size, a trail and a file of the user's own; the pointer shows without choosing.
    private static async Task CursorsScenario(App app,SettingsWindow window,string directory,Action<string,bool> check)
    {
        Settings Draft()=>(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
        void Call(string method,params object[] arguments)=>typeof(SettingsWindow).GetMethod(method,Hidden)!.Invoke(window,arguments);
        T ById<T>(string id) where T:FrameworkElement=>SettingsWindow.SettingTree(window).OfType<T>().First(part=>System.Windows.Automation.AutomationProperties.GetAutomationId(part)==id);
        void Click(string id)=>ById<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Point(string id,bool over)=>ById<Button>(id).RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=over?UIElement.MouseEnterEvent:UIElement.MouseLeaveEvent});
        string Caption()=>ById<TextBlock>("cursor-caption").Text;
        async Task Settle(){await Task.Delay(500);window.UpdateLayout();}
        void Save(string name)=>Shot(window,Path.Combine(directory,"Cursors-"+name+".png"));

        window.OpenCategory("Cursors");await Settle();
        string style=app.Settings.CursorStyle,before=Caption();
        Point("cursor-style-ComixRed",true);await Settle();
        check("Cursors: pointing at a set shows it and chooses nothing",Caption()!=before&&Draft().CursorStyle==style&&ById<Button>("cursor-style-ComixRed").Cursor!=System.Windows.Input.Cursors.Hand);
        Save("point");Point("cursor-style-ComixRed",false);
        Click("cursor-style-BibataAmber");await Settle();
        check("Cursors: a click changes the draft only",Draft().CursorStyle=="BibataAmber"&&app.Settings.CursorStyle==style);
        Save("set");
        Call("DiscardSettingsDraft");await Settle();
        check("Cursors: cancel returns the set",Draft().CursorStyle==style);

        Click("cursor-style-BibataAmber");await Settle();
        Click("cursor-tab:size");Click("cursor-size-64");await Settle();
        check("Cursors: a size tile moves the exact size",Draft().CursorSize==64&&ById<Slider>(nameof(Settings.CursorSize)).Value==64);
        Save("size");
        Click("cursor-tab:trail");ById<CheckBox>(nameof(Settings.CursorTrailEnabled)).IsChecked=true;await Settle();
        Point("cursor-trail-preset-Fire",true);await Settle();
        check("Cursors: pointing at a trail plays it and chooses nothing",ById<CursorTrailPreview>("cursor-trail-preview").IsVisible&&Draft().CursorTrailPreset!="Fire");
        Save("trail-point");Point("cursor-trail-preset-Fire",false);
        Click("cursor-trail-preset-Sparks");Click("cursor-trail-click-Burst");ById<Slider>(nameof(Settings.CursorTrailLength)).Value=150;await Settle();
        Save("trail");
        Call("CommitSettings");await Settle();
        var saved=app.Store.Load<Settings>("settings");saved.Normalize();
        check("Cursors: apply saves the set, the size and the trail",new[]{app.Settings,saved}.All(s=>s.CursorStyle=="BibataAmber"&&s.CursorSize==64&&s.CursorTrailEnabled&&s.CursorTrailPreset=="Sparks"&&s.CursorTrailClick=="Burst"&&s.CursorTrailLength==150));
        Call("UndoSettings");Call("CommitSettings");await Settle();
        check("Cursors: undo after apply returns everything",app.Settings.CursorStyle==style&&app.Settings.CursorSize!=64&&!app.Settings.CursorTrailEnabled);

        string file=Path.Combine(directory,"own-cursor.cur");
        File.WriteAllBytes(file,CursorSets.CursorFile("ComixGreen","Arrow",32,true).Data);
        window.OpenCategory("Cursors");await Settle();Click("cursor-tab:own");
        Call("SetOwnCursor","Arrow",file);await Settle();
        check("Cursors: an own file becomes the chosen cursor",Draft().CursorStyle==CursorSets.OwnStyle&&Draft().CursorOwnFiles.ContainsKey("Arrow")&&app.Settings.CursorOwnFiles.Count==0);
        Save("own");Click("cursor-tab:sets");await Settle();Save("own-sets");
        Call("DiscardSettingsDraft");await Settle();
        check("Cursors: cancel forgets the own file",Draft().CursorOwnFiles.Count==0&&Draft().CursorStyle==style);
        File.Delete(file);
    }

    // Page 26: looks of the player, the programs, lyrics, the wave and hints; pointing, cancel, apply and undo.
    private static async Task MusicScenario(App app,SettingsWindow window,string directory,Action<string,bool> check)
    {
        Settings Draft()=>(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
        void Call(string method,params object[] arguments)=>typeof(SettingsWindow).GetMethod(method,Hidden)!.Invoke(window,arguments);
        T ById<T>(string id) where T:FrameworkElement=>SettingsWindow.SettingTree(window).OfType<T>().First(part=>System.Windows.Automation.AutomationProperties.GetAutomationId(part)==id);
        void Click(string id)=>ById<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Point(string id,bool over)=>ById<Button>(id).RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=over?UIElement.MouseEnterEvent:UIElement.MouseLeaveEvent});
        var scroll=(ScrollViewer)typeof(SettingsWindow).GetField("settingsScroll",Hidden)!.GetValue(window)!;
        async Task Settle(){await Task.Delay(400);window.UpdateLayout();}
        void Save(string name)=>Shot(window,Path.Combine(directory,"Audio-"+name+".png"));

        app.Media.Remember("Sample.Player_x!App","Music player");app.Media.Remember("Sample.Messenger_x!App","Messenger");app.Media.Remember("chrome.exe","Google Chrome");
        window.OpenCategory("Audio");await Settle();Click("music-tab:0");
        var (icon,content)=(app.Settings.ClosedMediaIcon,app.Settings.ClosedMediaContent);
        Point("music-closed:ArtworkWaveform",true);await Settle();
        check("Music: pointing at a look shows it and chooses nothing",Draft().ClosedMediaIcon==icon&&Draft().ClosedMediaContent==content);
        Point("music-closed:ArtworkWaveform",false);
        Click("music-closed:ArtworkWaveform");Click("music-player:cover");await Settle();
        check("Music: tiles change the draft only",Draft() is {ClosedMediaIcon:"Artwork",ClosedMediaContent:"Waveform",AlbumAccent:true}&&app.Settings.ClosedMediaContent==content&&!app.Settings.AlbumAccent);
        check("Music: the rare lists follow the tile",ById<ComboBox>("Closed media icon").SelectedIndex==1&&ById<ComboBox>("Closed media content").SelectedIndex==1);
        Save("player");scroll.ScrollToEnd();await Settle();Save("player-open");
        Call("DiscardSettingsDraft");await Settle();
        check("Music: cancel returns the player",Draft().ClosedMediaContent==content&&!Draft().AlbumAccent);

        Click("music-tab:1");await Settle();
        check("Music: browsers share one row",app.Media.KnownApps.All(known=>known.Id!="chrome.exe"));
        ById<CheckBox>("music-app:Sample.Messenger_x!App").IsChecked=false;await Settle();
        check("Music: a program switched off joins the hidden ones",Draft().HiddenMediaApps.SequenceEqual(new[]{"Sample.Messenger_x!App"}));
        Save("sources");
        Click("music-tab:2");ById<CheckBox>("Show synced lyrics in the media panel").IsChecked=true;Click("music-lyrics:Karaoke");await Settle();
        check("Music: the way the words move is chosen",Draft() is {LyricsEnabled:true,LyricsAnimation:"Karaoke"});
        var words=(ScrollViewer)typeof(SettingsWindow).GetField("settingsScroll",Hidden)!.GetValue(window)!;
        words.ScrollToVerticalOffset(0);await Settle();Save("lyrics");
        words.ScrollToVerticalOffset(130);await Settle();Save("lyrics-mid");
        words.ScrollToVerticalOffset(words.ScrollableHeight);await Settle();Save("lyrics-end");words.ScrollToVerticalOffset(0);
        Click("music-tab:3");Click("music-wave:Envelope");await Settle();Save("wave");
        bool hint=Draft().ReactiveFeedback&&Draft().BrightnessFeedback;Click("music-hint:brightness");
        check("Music: the brightness tile is a switch",(Draft().ReactiveFeedback&&Draft().BrightnessFeedback)!=hint);
        Call("CommitSettings");await Settle();
        var saved=app.Store.Load<Settings>("settings");saved.Normalize();
        check("Music: apply saves programs, lyrics and the wave",new[]{app.Settings,saved}.All(s=>s.HiddenMediaApps.Count==1&&s.LyricsAnimation=="Karaoke"&&s.WaveformSource=="Envelope"));
        Call("UndoSettings");Call("CommitSettings");await Settle();
        check("Music: undo after apply returns everything",app.Settings.HiddenMediaApps.Count==0&&app.Settings.WaveformSource=="Spectrum");
        window.OpenSettingsSearchResult(new("Audio profiles","Audio","Audio behavior","Audio profiles",""));await Settle();
        check("Music: search opens the wave tab and its rare settings",SettingsWindow.SettingTree(window).OfType<Expander>().First(part=>UI.Identity(part)=="Rare sound settings").IsExpanded&&ById<Button>("music-wave:Spectrum").IsVisible);
        Save("rare");
    }

    // The capsule pictures of the mockup need a moved capsule and downloads kept in a capsule; the draft is thrown away.
    private static async Task CapsulesScenario(SettingsWindow window,string directory)
    {
        async Task Settle(){await Task.Delay(500);window.UpdateLayout();}
        Settings Draft()=>(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
        async Task Tab(int number)
        {
            window.OpenCategory("ActivityCapsules");await Settle();
            SettingsWindow.SettingTree(window).OfType<Button>().First(part=>System.Windows.Automation.AutomationProperties.GetAutomationId(part)=="capsule-tab:"+number)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Settle();
        }
        ContentPlaces.Set(Draft(),"downloads",ContentPlaces.Capsule);
        Draft().CapsulePositions["timer"]=[200,300];
        foreach(var (number,name) in new[]{(2,"moved"),(3,"in-capsule")})
        {
            await Tab(number);
            Shot(window,Path.Combine(directory,"ActivityCapsules-"+name+".png"));
        }
        typeof(SettingsWindow).GetMethod("DiscardSettingsDraft",Hidden)!.Invoke(window,null);await Settle();
    }

    // Page 2: the pictures of each tab with its switches on; the draft is thrown away afterwards.
    private static async Task VisibilityScenario(SettingsWindow window,string directory)
    {
        async Task Settle(){await Task.Delay(500);window.UpdateLayout();}
        window.OpenCategory("Visibility");await Settle();
        foreach(string tab in new[]{"Automatic tucking","Cinema mode","Island hide shortcuts","Automatic activity"})
        {
            SettingsWindow.SettingTree(window).OfType<Button>().First(part=>System.Windows.Automation.AutomationProperties.GetAutomationId(part)=="section-tab:"+tab)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Settle();
            // At the edge only the first switch is shown on; forced hiding shows its "video and games" choice.
            var boxes=SettingsWindow.SettingTree(window).OfType<CheckBox>().Where(box=>box.IsVisible&&box.IsEnabled&&UI.Identity(box).Length>0).ToArray();
            foreach(var box in tab=="Automatic tucking"?boxes.Take(1):boxes)box.IsChecked=true;
            if(tab=="Cinema mode"&&SettingsWindow.SettingTree(window).OfType<ComboBox>().FirstOrDefault(box=>box.IsVisible&&box.Items.Count==3) is {} hiding)hiding.SelectedIndex=1;
            await Settle();
            Shot(window,Path.Combine(directory,"Visibility-on-"+tab.Replace(' ','-')+".png"));
            typeof(SettingsWindow).GetMethod("DiscardSettingsDraft",Hidden)!.Invoke(window,null);await Settle();
            window.OpenCategory("Visibility");await Settle();
        }
    }

    // Page 28: looks, places, programs and quiet hours; cancel, apply and undo.
    private static async Task NoticesScenario(App app,SettingsWindow window,string directory,Action<string,bool> check)
    {
        Settings Draft()=>(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
        void Call(string method,params object[] arguments)=>typeof(SettingsWindow).GetMethod(method,Hidden)!.Invoke(window,arguments);
        T ById<T>(string id) where T:FrameworkElement=>SettingsWindow.SettingTree(window).OfType<T>().First(part=>System.Windows.Automation.AutomationProperties.GetAutomationId(part)==id);
        void Click(string id)=>ById<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Point(string id,bool over)=>ById<Button>(id).RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=over?UIElement.MouseEnterEvent:UIElement.MouseLeaveEvent});
        CheckBox Switch(string name)=>SettingsWindow.SettingTree(window).OfType<CheckBox>().First(box=>UI.Identity(box)==name);
        var scroll=(ScrollViewer)typeof(SettingsWindow).GetField("settingsScroll",Hidden)!.GetValue(window)!;
        async Task Settle(){await Task.Delay(500);window.UpdateLayout();}
        void Save(string name)=>Shot(window,Path.Combine(directory,"Notifications-"+name+".png"));
        Button Play()=>Diagnostics.Descendants(window).OfType<Button>().First(part=>part.IsVisible&&System.Windows.Automation.AutomationProperties.GetAutomationId(part)=="notice-play");

        window.OpenCategory("Notifications");await Settle();Click("notice-tab:0");await Settle();
        string look=app.Settings.NoticeLook;
        Point("notice-look:Line",true);await Settle();Save("line-tried");
        check("Notices: pointing at a look plays it and chooses nothing",Draft().NoticeLook==look);
        Point("notice-look:Line",false);Point("notice-queue:Stack",true);await Settle();Save("stack-tried");Point("notice-queue:Stack",false);
        Click("notice-look:Calm");Click("notice-queue:Queue");Click("notice-motion:Fade");await Settle();
        check("Notices: tiles change the draft only",Draft() is {NoticeLook:"Calm",NoticeQueue:"Queue",NotificationAnimation:"Fade"}&&app.Settings.NoticeLook==look&&app.Settings.NoticeQueue=="Stack");
        Play().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Settle();
        Save("look");scroll.ScrollToEnd();await Settle();Save("look-end");
        Call("DiscardSettingsDraft");await Settle();
        check("Notices: cancel returns the look",Draft().NoticeLook==look&&Draft().NoticeQueue=="Stack");

        Click("notice-tab:1");await Settle();
        ById<ComboBox>("notice-place:focus").SelectedIndex=1;ById<ComboBox>("notice-place:update").SelectedIndex=2;await Settle();
        check("Notices: every kind takes its own place",Draft().NoticePlaces is {Count:2} places&&places["focus"]=="Card"&&places["update"]=="Nowhere");
        Save("places");scroll.ScrollToVerticalOffset(420);await Settle();Save("places-more");scroll.ScrollToEnd();await Settle();Save("places-end");
        Switch("Timer finished").IsChecked=false;await Settle();
        check("Notices: a kind switched off altogether shows nowhere",ById<ComboBox>("notice-place:timer").SelectedIndex==2);
        ById<ComboBox>("notice-place:timer").SelectedIndex=0;await Settle();
        check("Notices: choosing a place switches the kind on",Draft().NotifyTimer&&Switch("Timer finished").IsChecked==true);

        Click("notice-tab:2");Switch("Notifications from other apps").IsChecked=true;await Settle();
        ById<ComboBox>("notification-app:Sample mail").SelectedIndex=3;ById<ComboBox>("notification-app:Sample calendar").SelectedIndex=4;await Settle();
        check("Notices: programs have rules of their own",Draft().ExternalNotificationPlaces["Sample mail"]=="List"&&Draft().ExternalNotificationMuted.Contains("Sample calendar"));
        Save("programs");scroll.ScrollToEnd();await Settle();Save("programs-end");

        Click("notice-tab:3");Switch("Scheduled quiet hours").IsChecked=true;await Settle();
        var band=SettingsWindow.SettingTree(window).OfType<QuietBand>().First();(int from,int to)=(band.Start,band.End);
        band.Move(true,from-1);band.Move(false,to+1);await Settle();
        check("Notices: the edges of the band set the hours",Draft().QuietStart==from-1&&Draft().QuietEnd==to+1);
        ById<ComboBox>("Pause notifications").SelectedIndex=2;await Settle();
        check("Notices: the pause has its end",Draft().NotificationsSnoozedUntil is {} until&&until>DateTimeOffset.UtcNow.AddMinutes(28)&&until<DateTimeOffset.UtcNow.AddMinutes(31));
        Save("quiet");
        ById<ComboBox>("Pause notifications").SelectedIndex=0;
        Call("CommitSettings");await Settle();
        var saved=app.Store.Load<Settings>("settings");saved.Normalize();
        check("Notices: apply saves places, rules and hours",new[]{app.Settings,saved}.All(s=>s.NoticePlaces.Count==2&&s.ExternalNotificationPlaces.Count==1&&s.ExternalNotificationMuted.Count==1&&s.QuietHours&&s.QuietStart==from-1));
        Call("UndoSettings");Call("CommitSettings");await Settle();
        check("Notices: undo after apply returns everything",app.Settings.NoticePlaces.Count==0&&app.Settings.ExternalNotificationPlaces.Count==0&&app.Settings.QuietStart==from);
        window.OpenSettingsSearchResult(new("Notification delivery","Notifications","Notifications","Notification delivery",""));await Settle();
        check("Notices: search opens the rare settings of its tab",SettingsWindow.SettingTree(window).OfType<Expander>().First(part=>UI.Identity(part)=="Rare notification delivery settings").IsExpanded&&ById<ComboBox>("notice-place:timer").IsVisible);
        Save("rare");
    }

    // Page 29: the places of three warnings, their limits and quiet hours.
    private static async Task WarningsScenario(App app,SettingsWindow window,string directory,Action<string,bool> check)
    {
        Settings Draft()=>(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
        void Call(string method,params object[] arguments)=>typeof(SettingsWindow).GetMethod(method,Hidden)!.Invoke(window,arguments);
        T ById<T>(string id) where T:FrameworkElement=>SettingsWindow.SettingTree(window).OfType<T>().First(part=>System.Windows.Automation.AutomationProperties.GetAutomationId(part)==id);
        async Task Settle(){await Task.Delay(500);window.UpdateLayout();}

        window.OpenCategory("SmartWarnings");await Settle();
        check("Warnings: a warning that is off stands nowhere",ById<ComboBox>("notice-place:disk").SelectedIndex==(app.Settings.SmartDiskWarnings?0:2));
        // The examples stay even when every warning stands nowhere.
        foreach(string kind in new[]{"disk","memory","hung"})ById<ComboBox>("notice-place:"+kind).SelectedIndex=2;
        await Settle();((ScrollViewer)typeof(SettingsWindow).GetField("settingsScroll",Hidden)!.GetValue(window)!).ScrollToTop();await Settle();Shot(window,Path.Combine(directory,"SmartWarnings-nowhere.png"));
        ById<ComboBox>("notice-place:disk").SelectedIndex=0;ById<ComboBox>("notice-place:memory").SelectedIndex=1;ById<ComboBox>("notice-place:hung").SelectedIndex=0;await Settle();
        check("Warnings: a place switches the warning on",Draft() is {SmartDiskWarnings:true,SmartRamWarnings:true,SmartHungWarnings:true}&&Draft().NoticePlaces.GetValueOrDefault("memory")=="Card");
        var dial=ById<ArcDial>(nameof(Settings.SmartDiskFreeGb));dial.Value=dial.Maximum;await Settle();
        check("Warnings: the scale opens larger values at its end",dial.Maximum==200&&Draft().SmartDiskFreeGb==100);
        dial.Value=10;await Settle();Shot(window,Path.Combine(directory,"SmartWarnings-on.png"));
        SettingsWindow.SettingTree(window).OfType<CheckBox>().First(box=>UI.Identity(box)=="Stay silent in quiet hours¦warnings").IsChecked=false;
        Call("CommitSettings");await Settle();
        var saved=app.Store.Load<Settings>("settings");saved.Normalize();
        check("Warnings: apply saves places and quiet hours",new[]{app.Settings,saved}.All(s=>s.SmartDiskWarnings&&!s.SmartWarningsFollowQuiet&&s.NoticePlaces.GetValueOrDefault("memory")=="Card"));
        Call("UndoSettings");Call("CommitSettings");await Settle();
        check("Warnings: undo after apply returns everything",app.Settings.SmartWarningsFollowQuiet&&app.Settings.NoticePlaces.Count==0);
    }

    // Page 19: squares, a widget made in three steps, a drag on the picture, notes, cancel, apply and undo.
    // The rows of a large widget: a plus adds, the arrows and a drop move, the cross removes, cancel returns.
    private static async Task WidgetRowsScenario(App app,SettingsWindow window,Action<string,bool> check)
    {
        Settings Draft()=>(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
        T ById<T>(string id) where T:FrameworkElement=>SettingsWindow.SettingTree(window).OfType<T>().First(part=>System.Windows.Automation.AutomationProperties.GetAutomationId(part)==id);
        void Click(string id)=>ById<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        async Task Settle(){await Task.Delay(300);window.UpdateLayout();}
        window.OpenCategory("WidgetBuilder");await Settle();
        string Blocks()=>string.Join(",",Draft().CustomIslandWidgets[0].Blocks);
        string before=Blocks();
        Click("widget-row-add:network");await Settle();
        check($"Widget rows: a plus adds a row, four at most ({Blocks()})",Blocks()=="cpu,ram,gpu,network"&&!ById<Button>("widget-row-add:disk").IsEnabled);
        var grip=ById<Button>("widget-row:network");
        grip.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(window),0,System.Windows.Input.Key.Up){RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent});
        await Settle();
        check($"Widget rows: the up arrow moves a row ({Blocks()})",Blocks()=="cpu,ram,network,gpu");
        // A drop as Windows delivers it: the dragged row's id lands on another row.
        var row=(Border)LogicalTreeHelper.GetParent(LogicalTreeHelper.GetParent(ById<Button>("widget-row:cpu")));
        var drop=(DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs),BindingFlags.Instance|BindingFlags.NonPublic,null,
            [new DataObject("MayBi.WidgetRow","gpu"),DragDropKeyStates.None,DragDropEffects.Move,row,new Point()],null)!;
        drop.RoutedEvent=DragDrop.DropEvent;row.RaiseEvent(drop);await Settle();
        check($"Widget rows: a dropped row takes the place it was dropped on ({Blocks()})",Blocks()=="gpu,cpu,ram,network");
        Click("widget-row-remove:gpu");await Settle();
        check($"Widget rows: the cross removes a row ({Blocks()})",Blocks()=="cpu,ram,network"&&string.Join(",",app.Settings.CustomIslandWidgets[0].Blocks)==before);
        typeof(SettingsWindow).GetMethod("DiscardSettingsDraft",Hidden)!.Invoke(window,null);await Settle();
        check($"Widget rows: cancel returns them ({Blocks()})",Blocks()==before);
    }

    // Every grey setting's small line leads to its switch, and the back arrow returns.
    private static async Task NeedLinksScenario(SettingsWindow window,Action<string,bool> check)
    {
        T Field<T>(string name)=>(T)typeof(SettingsWindow).GetField(name,Hidden)!.GetValue(window)!;
        async Task Settle(){await Task.Delay(350);window.UpdateLayout();}
        Button[] Links()=>SettingsWindow.SettingTree(window).OfType<Button>().Where(part=>System.Windows.Automation.AutomationProperties.GetAutomationId(part).StartsWith("need:",StringComparison.Ordinal)&&part.Visibility==Visibility.Visible).ToArray();
        int followed=0;
        foreach(string page in new[]{"Audio","Sounds","Notifications","FrameGlow","Effects","Wallpapers","CaptureTools","DesktopTools","Cursors","OrganizationTools","IslandPet"})
        {
            window.OpenCategory(page);await Settle();
            foreach(string id in Links().Select(System.Windows.Automation.AutomationProperties.GetAutomationId).Distinct().ToArray())
            {
                window.OpenCategory(page);await Settle();
                Links().First(part=>System.Windows.Automation.AutomationProperties.GetAutomationId(part)==id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Settle();followed++;
                var target=Field<SettingsSearchItem>("lastJump");
                bool there=target.Control.Length==0||SettingsWindow.SettingTree(window).OfType<Control>().Any(part=>UI.Identity(part)==target.Control&&part.IsVisible);
                check($"Need line on {page} leads to {target.Category} / {target.Control}",there&&Field<string>("current")==target.Category);
                if(target.Category==page)continue;
                Field<Button>("backArrow").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Settle();
                check($"The back arrow returns to {page}",Field<string>("current")==page);
            }
        }
        check($"Need lines followed: {followed}",followed>0);
        window.OpenCategory("Home");await Settle();
    }

    private static async Task WidgetsScenario(App app,SettingsWindow window,string directory,Action<string,bool> check)
    {
        Settings Draft()=>(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
        void Call(string method,params object[] arguments)=>typeof(SettingsWindow).GetMethod(method,Hidden)!.Invoke(window,arguments);
        static string Id(DependencyObject part)=>System.Windows.Automation.AutomationProperties.GetAutomationId(part);
        T ById<T>(string id) where T:FrameworkElement=>SettingsWindow.SettingTree(window).OfType<T>().First(part=>Id(part)==id);
        bool Shown(string id)=>Diagnostics.Descendants(window).OfType<Border>().Any(part=>Id(part)==id&&part.IsVisible);
        void Click(string id)=>ById<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var scroll=(ScrollViewer)typeof(SettingsWindow).GetField("settingsScroll",Hidden)!.GetValue(window)!;
        async Task Settle(){await Task.Delay(400);window.UpdateLayout();}
        void Save(string name)=>Shot(window,Path.Combine(directory,"WidgetBuilder-"+name+".png"));

        window.OpenCategory("WidgetBuilder");await Settle();
        int before=app.Settings.CustomIslandWidgets.Count;
        Draft().MiniWidgetLook="Tile";Draft().MiniWidgetValuesBelow=true;Draft().MayFinderMonitoringDirection="Horizontal";Draft().StartMenuCorner="BottomLeft";
        foreach(string id in new[]{"cpu","ram","gpu","network","disk"})if(!Shown("widget-desk-mini:"+id))Click("desktop-monitor:"+id);
        await Settle();
        check("Widgets: chosen squares stand on the picture",new[]{"cpu","ram","gpu","network","disk"}.All(id=>Shown("widget-desk-mini:"+id)));
        Click("desktop-widget-starter:system");await Settle();
        check("Widgets: a ready widget opens on the look step and joins the draft only",Draft().CustomIslandWidgets.Count==before+1&&app.Settings.CustomIslandWidgets.Count==before&&Shown("widget-desk-widget:"+Draft().CustomIslandWidgets[^1].Id));
        var made=Draft().CustomIslandWidgets[^1];made.Position=new(){Monitor=made.Position.Monitor,X=.72,Y=.2};
        Click("widget-look:Glass");await Settle();
        check("Widgets: the look step changes the background",made.Background=="Glass");
        Save("squares");
        scroll.ScrollToVerticalOffset(ById<Button>("widget-look:Glass").TransformToAncestor(scroll).Transform(new Point()).Y+scroll.VerticalOffset-220);await Settle();Save("look");
        Click("widget-step:Next: where to put it");await Settle();Save("place");
        Click("widget-step:Back");Click("widget-step:Back");await Settle();
        Click("widget-builder-add-block:clock");await Settle();
        check("Widgets: a block joins the widget",made.Blocks.Contains("clock"));Save("blocks");
        var mark=Diagnostics.Descendants(window).OfType<Border>().First(part=>Id(part)=="widget-desk-widget:"+made.Id);
        double x=made.Position.X;
        mark.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(window),0,System.Windows.Input.Key.Left){RoutedEvent=System.Windows.Input.Keyboard.KeyDownEvent});
        await Settle();
        check("Widgets: arrow keys move it on the picture",made.Position.X<x);
        Click("widget-builder-create");Click("desktop-widget-starter:clock-glass");await Settle();
        Draft().CustomIslandWidgets[^1].Position=new(){X=.04,Y=.25};
        var notes=SettingsWindow.SettingTree(window).OfType<CheckBox>().First(part=>UI.Identity(part)=="Show floating notes");
        notes.IsChecked=true;Click("note-look:Sheet");await Settle();
        check("Widgets: the notes switch opens the choice of a look",Draft().FloatingNoteEnabled&&Draft().NoteLook=="Sheet");
        scroll.ScrollToVerticalOffset(0);await Settle();Save("desk");
        scroll.ScrollToVerticalOffset(ById<Button>("note-look:Sheet").TransformToAncestor(scroll).Transform(new Point()).Y+scroll.VerticalOffset-220);await Settle();Save("notes");
        notes.IsChecked=false;
        Call("CommitSettings");await Settle();
        var saved=app.Store.Load<Settings>("settings");saved.Normalize();
        check("Widgets: apply saves widgets, squares and the note look",new[]{app.Settings,saved}.All(s=>s.CustomIslandWidgets.Count==before+2&&s.CustomIslandWidgets[before].Background=="Glass"&&s.MayFinderEdgeCpuEnabled&&s.MiniWidgetLook=="Tile"&&s.NoteLook=="Sheet"));
        Call("UndoSettings");Call("CommitSettings");await Settle();
        check("Widgets: undo after apply returns everything",app.Settings.CustomIslandWidgets.Count==before&&app.Settings.NoteLook!="Sheet");
        Click("desktop-widget-starter:day");await Settle();Call("DiscardSettingsDraft");await Settle();
        check("Widgets: cancel forgets a new widget",Draft().CustomIslandWidgets.Count==before);
    }

    // Page 23: a ready set, a set of the user's own, the preview, discard, apply and undo.
    private static async Task CaptureScenario(App app,SettingsWindow window,string directory,Action<string,bool> check)
    {
        var scroll=(ScrollViewer)typeof(SettingsWindow).GetField("settingsScroll",Hidden)!.GetValue(window)!;
        Settings Draft()=>(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
        void Call(string method)=>typeof(SettingsWindow).GetMethod(method,Hidden)!.Invoke(window,null);
        Button Set(string id)=>SettingsWindow.SettingTree(window).OfType<Button>().First(part=>System.Windows.Automation.AutomationProperties.GetAutomationId(part)==id);
        T Named<T>(string name) where T:FrameworkElement=>SettingsWindow.SettingTree(window).OfType<T>().First(part=>UI.Identity(part)==name);
        void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        async Task Settle(){await Task.Delay(700);window.UpdateLayout();}
        void Save(string name)=>Shot(window,Path.Combine(directory,"CaptureTools-"+name+".png"));

        window.OpenCategory("CaptureTools");await Settle();
        string before=app.Settings.CapturePreset;int fps=app.Settings.CaptureRecordingFps;
        Click(Set("capture-set:Call"));await Settle();
        check("Capture: a ready set fills the rows below",Draft() is {CapturePreset:"Call",CaptureSourceKind:"Area",CaptureRecordingFps:30,CaptureQuality:60,CaptureRecordingMicrophone:true}&&
            Named<ComboBox>("Recording source").SelectedIndex==2&&Named<CheckBox>("Record microphone").IsChecked==true&&app.Settings.CapturePreset==before);
        Save("call");
        for(int i=1;i<=3;i++){scroll.ScrollToVerticalOffset(scroll.ViewportHeight*.85*i);await Settle();Save("call-s"+i);}
        scroll.ScrollToVerticalOffset(0);
        Named<ComboBox>("Recording source").SelectedIndex=1;await Settle();Save("window");
        Named<ComboBox>("Recording frame rate").SelectedIndex=2;
        check("Capture: the chosen set remembers a change",CapturePresets.Selected(Draft()) is {Fps:60,Source:"Window"});
        Call("DiscardSettingsDraft");await Settle();
        check("Capture: cancel returns the set",Draft().CapturePreset==before&&Draft().CaptureRecordingFps==fps&&Draft().CapturePresets.Count==app.Settings.CapturePresets.Count);

        Click(Set("capture-set:Game"));await Settle();
        Click(Set("capture-set-add"));await Settle();
        string own=Draft().CapturePreset;
        check("Capture: an own set starts from the chosen one",!CapturePresets.IsBuiltIn(own)&&CapturePresets.Selected(Draft()) is {Fps:60,Height:1080});
        Save("own");
        Call("CommitSettings");await Settle();
        var saved=app.Store.Load<Settings>("settings");saved.Normalize();
        check("Capture: apply saves the own set",new[]{app.Settings,saved}.All(s=>s.CapturePreset==own&&s.CapturePresets.Any(preset=>preset.Id==own)));
        Call("UndoSettings");Call("CommitSettings");await Settle();
        check("Capture: undo after apply returns the old recording",app.Settings.CapturePreset==before&&app.Settings.CaptureRecordingFps==fps&&app.Settings.CapturePresets.All(preset=>preset.Id!=own));
        foreach(var more in SettingsWindow.SettingTree(window).OfType<Expander>().Where(part=>UI.Identity(part)=="Rare recording settings"))more.IsExpanded=true;
        await Settle();scroll.ScrollToVerticalOffset(scroll.ScrollableHeight);await Settle();Save("rare");
    }

    // Page 24: both tabs, the preview, discard, apply and undo. Sharing itself needs a live network and stays off here.
    private static async Task ToolsScenario(App app,SettingsWindow window,string directory,Action<string,bool> check)
    {
        var scroll=(ScrollViewer)typeof(SettingsWindow).GetField("settingsScroll",Hidden)!.GetValue(window)!;
        Settings Draft()=>(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
        void Call(string method)=>typeof(SettingsWindow).GetMethod(method,Hidden)!.Invoke(window,null);
        T Named<T>(string name) where T:FrameworkElement=>SettingsWindow.SettingTree(window).OfType<T>().First(part=>UI.Identity(part)==name);
        T ById<T>(string id) where T:FrameworkElement=>SettingsWindow.SettingTree(window).OfType<T>().First(part=>System.Windows.Automation.AutomationProperties.GetAutomationId(part)==id);
        void Tab(int index)=>Diagnostics.Descendants(window).OfType<SettingsTabStrip>().First(strip=>strip.IsVisible).Open(index+1);
        async Task Settle(){await Task.Delay(700);window.UpdateLayout();}
        void Save(string name)=>Shot(window,Path.Combine(directory,"DesktopTools-"+name+".png"));

        window.OpenCategory("DesktopTools");await Settle();
        Tab(0);await Settle();
        bool on=app.Settings.MusicDuckingEnabled;int level=app.Settings.MusicDuckingPercent,minutes=app.Settings.PhoneTransferExpiryMinutes;
        Named<CheckBox>("Enable microphone ducking").IsChecked=true;
        ById<Slider>("tools-duck-level").Value=20;ById<Slider>("tools-duck-time").Value=400;await Settle();
        check("Tools: the sliders change the draft alone",Draft() is {MusicDuckingEnabled:true,MusicDuckingPercent:20,MusicDuckingTransitionMs:400}&&app.Settings.MusicDuckingEnabled==on&&app.Settings.MusicDuckingPercent==level);
        check("Tools: the preview shows the chosen level",Diagnostics.Descendants(window).OfType<TextBlock>().Count(part=>part.IsVisible&&part.Text=="20%")==2);
        Save("ducking");
        Tab(1);await Settle();
        check("Tools: the second tab holds the file for the phone",Named<Button>("Choose a file for the phone").IsVisible&&!Named<CheckBox>("Enable microphone ducking").IsVisible);
        var times=Named<ComboBox>("Receiver link lifetime");times.SelectedIndex=times.Items.Count-1;await Settle();
        check("Tools: the link can live for an hour",Draft().PhoneTransferExpiryMinutes==60);
        Save("phone");
        Call("DiscardSettingsDraft");await Settle();
        check("Tools: cancel returns both tabs",Draft().MusicDuckingEnabled==on&&Draft().MusicDuckingPercent==level&&Draft().PhoneTransferExpiryMinutes==minutes);

        Tab(0);await Settle();
        Named<CheckBox>("Enable microphone ducking").IsChecked=!on;ById<Slider>("tools-duck-level").Value=40;
        Call("CommitSettings");await Settle();
        var saved=app.Store.Load<Settings>("settings");saved.Normalize();
        check("Tools: apply saves the ducking",new[]{app.Settings,saved}.All(s=>s.MusicDuckingEnabled!=on&&s.MusicDuckingPercent==40));
        Call("UndoSettings");Call("CommitSettings");await Settle();
        check("Tools: undo after apply returns the ducking",app.Settings.MusicDuckingEnabled==on&&app.Settings.MusicDuckingPercent==level);
        foreach(var more in SettingsWindow.SettingTree(window).OfType<Expander>().Where(part=>UI.Identity(part)=="Rare note settings"))more.IsExpanded=true;
        await Settle();scroll.ScrollToVerticalOffset(scroll.ScrollableHeight);await Settle();Save("rare");
    }

    // Page 13: the page with the light on, a program the light hides in, discard, apply and undo.
    private static async Task FrameGlowScenario(App app,SettingsWindow window,string directory,Action<string,bool> check)
    {
        var scroll=(ScrollViewer)typeof(SettingsWindow).GetField("settingsScroll",Hidden)!.GetValue(window)!;
        Settings Draft()=>(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
        void Call(string method)=>typeof(SettingsWindow).GetMethod(method,Hidden)!.Invoke(window,null);
        T Named<T>(string name) where T:FrameworkElement=>SettingsWindow.SettingTree(window).OfType<T>().First(part=>UI.Identity(part)==name);
        T ById<T>(string id) where T:FrameworkElement=>SettingsWindow.SettingTree(window).OfType<T>().First(part=>System.Windows.Automation.AutomationProperties.GetAutomationId(part)==id);
        async Task Settle(){await Task.Delay(700);window.UpdateLayout();}
        void Save(string name)=>Shot(window,Path.Combine(directory,"FrameGlow-"+name+".png"));

        window.OpenCategory("FrameGlow");await Settle();
        bool on=app.Settings.FrameGlowEnabled;int brightness=app.Settings.FrameGlowBrightness;var programs=app.Settings.FrameGlowExcludedApps.ToArray();
        Draft().FrameGlowExcludedApps.Add("obs64.exe");Call("Save");
        window.OpenCategory("Motion");window.OpenCategory("FrameGlow");await Settle();
        Named<CheckBox>("Light up the top edge").IsChecked=true;await Settle();
        check("Frame glow: the switch changes the draft alone",Draft().FrameGlowEnabled&&app.Settings.FrameGlowEnabled==on);
        check("Frame glow: a program added to the draft does not reach the settings",app.Settings.FrameGlowExcludedApps.SequenceEqual(programs));
        Save("on");
        for(int step=1;step<=6&&scroll.VerticalOffset<scroll.ScrollableHeight-16;step++)
        {
            scroll.ScrollToVerticalOffset(Math.Min(scroll.VerticalOffset+scroll.ViewportHeight*.85,scroll.ScrollableHeight));await Settle();Save("on-s"+step);
        }
        Call("DiscardSettingsDraft");await Settle();
        check("Frame glow: cancel returns the switch and the programs",Draft().FrameGlowEnabled==on&&Draft().FrameGlowExcludedApps.SequenceEqual(programs));

        ById<Slider>("frame-glow-brightness").Value=60;Draft().FrameGlowExcludedApps.Add("obs64.exe");Call("Save");
        Call("CommitSettings");await Settle();
        var saved=app.Store.Load<Settings>("settings");saved.Normalize();
        check("Frame glow: apply saves the brightness and the programs",new[]{app.Settings,saved}.All(s=>s.FrameGlowBrightness==60&&s.FrameGlowExcludedApps.Contains("obs64.exe")));
        Call("UndoSettings");Call("CommitSettings");await Settle();
        check("Frame glow: undo after apply returns both",app.Settings.FrameGlowBrightness==brightness&&app.Settings.FrameGlowExcludedApps.SequenceEqual(programs));
    }

    // Page 25: the downloads, the size of the history, discard, apply, undo and the clear button that asks first.
    private static async Task HistoryScenario(App app,SettingsWindow window,string directory,Action<string,bool> check)
    {
        var scroll=(ScrollViewer)typeof(SettingsWindow).GetField("settingsScroll",Hidden)!.GetValue(window)!;
        Settings Draft()=>(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
        void Call(string method)=>typeof(SettingsWindow).GetMethod(method,Hidden)!.Invoke(window,null);
        T Named<T>(string name) where T:FrameworkElement=>SettingsWindow.SettingTree(window).OfType<T>().First(part=>UI.Identity(part)==name);
        T ById<T>(string id) where T:FrameworkElement=>SettingsWindow.SettingTree(window).OfType<T>().First(part=>System.Windows.Automation.AutomationProperties.GetAutomationId(part)==id);
        void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        async Task Settle(){await Task.Delay(700);window.UpdateLayout();}
        void Save(string name)=>Shot(window,Path.Combine(directory,"OrganizationTools-"+name+".png"));

        window.OpenCategory("OrganizationTools");await Settle();
        check("History: no downloads says so",ById<StackPanel>("history-downloads").Children is [TextBlock]);
        const long mb=1024*1024;
        app.Tools.RecentDownloads.Add("Steam","Stardew Valley",(long)(1.8*1024*mb),"",DateTimeOffset.Now.AddDays(-2));
        app.Tools.RecentDownloads.Add("Phone","holiday.jpg",(long)(4.2*mb),"C:\\MayBi-Fixtures\\holiday.jpg",DateTimeOffset.Now.AddDays(-1));
        app.Tools.RecentDownloads.Add("Browser","Contract.pdf",(long)(2.4*mb),"C:\\MayBi-Fixtures\\Contract.pdf",DateTimeOffset.Now);
        await Settle();
        check("History: finished downloads appear by themselves",ById<StackPanel>("history-downloads").Children.Count==3);
        ById<StackPanel>("history-downloads").BringIntoView();await Settle();Save("downloads");
        check("History: the bar counts the list of downloads",ById<Grid>("history-space").ColumnDefinitions.Count>=1);

        bool actions=app.Settings.LocalActivityHistory,notices=app.Settings.PersistNotificationHistory;int days=app.Settings.LocalActivityRetentionDays;
        Named<CheckBox>("Keep local activity history").IsChecked=true;Named<CheckBox>("Save notification history on this PC").IsChecked=true;
        Named<ComboBox>("Activity history retention").SelectedIndex=Named<ComboBox>("Activity history retention").Items.Count-1;await Settle();
        check("History: the choices change the draft alone",Draft() is {LocalActivityHistory:true,PersistNotificationHistory:true,LocalActivityRetentionDays:0}&&app.Settings.LocalActivityHistory==actions&&app.Settings.LocalActivityRetentionDays==days);
        check("History: the preview keeps the widgets of the draft",Draft().Widgets.Count(widget=>widget.Enabled)==app.Settings.Widgets.Count(widget=>widget.Enabled));
        scroll.ScrollToVerticalOffset(scroll.ScrollableHeight);await Settle();Save("choices");
        Call("DiscardSettingsDraft");await Settle();
        check("History: cancel returns the choices",Draft().LocalActivityHistory==actions&&Draft().PersistNotificationHistory==notices&&Draft().LocalActivityRetentionDays==days);
        Named<CheckBox>("Keep local activity history").IsChecked=!actions;Named<ComboBox>("Notification history retention").SelectedIndex=1;
        Call("CommitSettings");await Settle();
        var saved=app.Store.Load<Settings>("settings");saved.Normalize();
        check("History: apply saves the choices",new[]{app.Settings,saved}.All(s=>s.LocalActivityHistory!=actions&&s.NotificationHistoryRetentionDays==30));
        Call("UndoSettings");Call("CommitSettings");await Settle();
        check("History: undo after apply returns them",app.Settings.LocalActivityHistory==actions&&app.Settings.NotificationHistoryRetentionDays!=30);

        Click(ById<Button>("history-clear"));await Settle();
        check("History: clearing asks first",app.Tools.RecentDownloads.Items.Count==3);
        scroll.ScrollToVerticalOffset(0);await Settle();Save("ask");
        Click(ById<Button>("history-clear"));await Settle();
        check("History: the second press clears it",app.Tools.RecentDownloads.Items.Count==0&&ById<StackPanel>("history-downloads").Children is [TextBlock]);
        foreach(var more in SettingsWindow.SettingTree(window).OfType<Expander>().Where(part=>UI.Identity(part)=="Rare history settings"))more.IsExpanded=true;
        await Settle();scroll.ScrollToVerticalOffset(scroll.ScrollableHeight);await Settle();Save("rare");
    }

    // WM_GETMINMAXINFO: allow a window larger than the screen, so every shot has the size of the mockups.
    private static IntPtr AnySize(IntPtr hwnd,int message,IntPtr wparam,IntPtr lparam,ref bool handled)
    {
        if(message!=0x0024)return IntPtr.Zero;
        System.Runtime.InteropServices.Marshal.WriteInt32(lparam,32,8000);System.Runtime.InteropServices.Marshal.WriteInt32(lparam,36,8000);
        return IntPtr.Zero;
    }

    private static JsonObject Snapshot(Settings settings)=>(JsonObject)JsonSerializer.SerializeToNode(settings)!;
    private static string[] Changed(JsonObject before,JsonObject after)=>after.Where(p=>!JsonNode.DeepEquals(before[p.Key],p.Value)).Select(p=>p.Key).ToArray();
    // Page tabs are buttons whose automation id carries one of these beginnings.
    private static Button[] Tabs(Window window)=>Diagnostics.Descendants(window).OfType<Button>().Where(b=>
    {
        string id=System.Windows.Automation.AutomationProperties.GetAutomationId(b)??"";
        return b.IsVisible&&new[]{"maydock-tab-","section-tab:","window-tab-","ai-tab:","pet-tab:","cursor-tab:","music-tab:","notice-tab:","capsule-tab:","application-tab:"}.Any(start=>id.StartsWith(start,StringComparison.Ordinal));
    }).ToArray();

    private static object? Value(FrameworkElement control)=>control switch{Slider s=>Math.Round(s.Value,2),ToggleButton c=>c.IsChecked,ComboBox b=>b.SelectedIndex,_=>null};

    private static bool Change(FrameworkElement control)
    {
        switch(control)
        {
            case Slider s:
                double step=s.TickFrequency>0?s.TickFrequency:(s.Maximum-s.Minimum)/10;
                double middle=s.Minimum+Math.Round((s.Maximum-s.Minimum)*.8/step)*step;
                if(Math.Abs(middle-s.Value)<step)middle=s.Minimum+Math.Round((s.Maximum-s.Minimum)*.2/step)*step;
                double old=s.Value;s.Value=Math.Clamp(middle,s.Minimum,s.Maximum);return s.Value!=old;
            case RadioButton{IsChecked:true}:return false;
            case ToggleButton c:c.IsChecked=c.IsChecked!=true;return true;
            case ComboBox b when b.Items.Count>1:b.SelectedIndex=(b.SelectedIndex+1)%b.Items.Count;return true;
            default:return false;
        }
    }

    // What a real pointer would land on: empty when the control itself (its thumb for a slider) takes the click.
    private static string HitProblem(Window window,FrameworkElement control)
    {
        var target=control;
        if(control is Slider slider&&slider.Template?.FindName("PART_Track",slider) is Track{Thumb:{} thumb})target=thumb;
        if(target.ActualWidth<1||target.ActualHeight<1)return $"zero-size {target.ActualWidth:0}x{target.ActualHeight:0}";
        var root=(FrameworkElement)window.Content;
        var point=target.TransformToAncestor(root).Transform(new Point(target.ActualWidth/2,target.ActualHeight/2));
        if(point.X<0||point.Y<0||point.X>root.ActualWidth||point.Y>root.ActualHeight)return $"offscreen {point.X:0},{point.Y:0}";
        var node=root.InputHitTest(point) as DependencyObject;
        for(var at=node;at!=null;at=at is Visual?VisualTreeHelper.GetParent(at):LogicalTreeHelper.GetParent(at))
            if(ReferenceEquals(at,control))return "";
        return "blocked by "+(node==null?"nothing":node.GetType().Name+" "+((node as FrameworkElement)?.Name??""));
    }

    private static RenderTargetBitmap Render(Window window)
    {
        var root=(FrameworkElement)window.Content;
        var bitmap=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
        bitmap.Render(root);return bitmap;
    }

    // Pixels outside the form, header and footer: whatever is left is the live preview.
    private static int[] Preview(Window window)
    {
        var bitmap=Render(window);
        var pixels=new int[bitmap.PixelWidth*bitmap.PixelHeight];
        bitmap.CopyPixels(pixels,bitmap.PixelWidth*4,0);
        var form=Diagnostics.Descendants(window).OfType<ScrollViewer>().FirstOrDefault(v=>UI.Identity(v)=="Settings form viewport");
        var masked=form==null?Rect.Empty:form.TransformToAncestor((Visual)window.Content).TransformBounds(new Rect(form.RenderSize));
        for(int y=0;y<bitmap.PixelHeight;y++)
            for(int x=0;x<bitmap.PixelWidth;x++)
                if(y<64||y>bitmap.PixelHeight-70||masked.Contains(x,y))pixels[y*bitmap.PixelWidth+x]=0;
        return pixels;
    }

    private static int Difference(int[] a,int[] b)=>a.Length!=b.Length?int.MaxValue:a.Where((pixel,i)=>pixel!=b[i]).Count();

    // Every row badge at four times its size, with the setting it stands for.
    private static void IconSheet(string directory)
    {
        var wrap=new WrapPanel{Width=1200,Background=SettingsTheme.Void};
        foreach(string identity in SettingsRowIcons.All.Keys.Concat(SettingsRowPictures.ByRow.Keys))
        {
            var name=UI.Text(Localization.Text(identity),9,SettingsTheme.Quiet);name.TextWrapping=TextWrapping.Wrap;name.TextAlignment=TextAlignment.Center;name.Height=36;
            var badge=SettingsRowIcons.Badge(identity)!;badge.HorizontalAlignment=HorizontalAlignment.Center;badge.Margin=new(0,8,0,4);
            wrap.Children.Add(new StackPanel{Width=80,Children={badge,name}});
            var alone=SettingsRowIcons.Badge(identity)!;alone.Measure(new Size(28,28));alone.Arrange(new Rect(0,0,28,28));alone.UpdateLayout();
            StartVisualDiagnostics.Save(alone,Path.Combine(directory,"icon-"+string.Concat(identity.Split(Path.GetInvalidFileNameChars()))+".png"),4);
        }
        wrap.Measure(new Size(1200,double.PositiveInfinity));wrap.Arrange(new Rect(wrap.DesiredSize));wrap.UpdateLayout();
        StartVisualDiagnostics.Save(wrap,Path.Combine(directory,"icons.png"),2);
    }

    internal static void Shot(Window window,string path)
    {
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(Render(window)));
        using var stream=File.Create(path);encoder.Save(stream);
    }
}
