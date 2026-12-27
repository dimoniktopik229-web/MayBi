using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

internal static class CornerStartDiagnostics
{
    internal static async Task Run(App app,Action<string,bool> check)
    {
        app.Settings.StartMenuEnabled=true;app.Settings.ReduceMotion=false;app.Settings.AnimationMs=420;Motion.Configure(app.Settings);
        app.Settings.Shortcuts=new(){new(){Name="Synthetic pinned app",Target="https://example.com/never-open"}};
        var cues=new System.Collections.Generic.List<PetCue>();void Observe(PetCue cue)=>cues.Add(cue);app.PetReaction+=Observe;
        var menu=new CornerStartWindow(app,true);
        menu.SetRecentFixture(new[]{new StartRecentItem("Synthetic recent file","C:/synthetic/recent.txt","Downloaded",DateTime.Today)});
        menu.SetPhoneFixture(new(true,"Synthetic phone",IntPtr.Zero,Rect.Empty,""));
        try
        {
            const string cardHeader="\"body\":[{\"columns\":[{\"selectAction\":{\"url\":\"ms-phone:remoting?packagename=yourphone.phonescreen&deviceid=synthetic\"},\"items\":[{\"type\":\"Image\",\"url\":\"data:image/png;base64,synthetic\"}]}]}]";
            var card=PhoneLinkCard.Parse("{\"speak\":\"Synthetic phone - Установлено подключение к компьютеру\","+cardHeader+"}");
            check("Phone connected without a mirror window",card is {Connected:true,Source:var source} && source==IntPtr.Zero);
            check("Phone card preserves device name and screen action",card?.Name=="Synthetic phone" && card.MirrorUri?.StartsWith("ms-phone:remoting?")==true && card.PictureData!=null);
            check("Phone card disconnect hides paired device",PhoneLinkCard.Parse("{\"speak\":\"Synthetic phone - Не подключен\","+cardHeader+"}")?.Connected==false);
            check("Phone card reconnect restores device",PhoneLinkCard.Parse("{\"speak\":\"Synthetic phone - Connected to your PC\","+cardHeader+"}")?.Connected==true);
            check("Unknown phone card does not imply connection",PhoneLinkCard.Parse("{\"speak\":\"Synthetic phone\"}")==null);
            await CheckPhonePresence(check);
            string[] expectedEntries={"Synthetic pinned app","Workspaces","MayBi tools","Notes","Timer","Calendar","Clipboard","File shelf","Settings"};
            var registered=(System.Collections.Generic.List<(string Name,string Icon,Action Open,bool User,Shortcut? Saved)>)typeof(CornerStartWindow).GetField("actions",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(menu)!;
            var before=Native.GetForegroundWindow();menu.Show();await Task.Delay(100);
            check("Corner Start initial show does not steal focus",!menu.IsActive);
            check("Closed Start does not retain hidden menu controls or tool rows",!menu.ContentBuilt&&menu.ContentSectionCount==0&&menu.VisibleEntryCount==0&&registered.Count==0);
            foreach(string corner in CornerStartLayout.Corners)
            {
                app.Settings.StartMenuCorner=corner;menu.ApplySettings();await Task.Delay(400);menu.UpdateLayout();
                check("Corner Start collapsed drop accepts clicks "+corner,menu.DropReceivesInput(new Point(CornerStartLayout.Left(corner)?25:menu.Width-25,CornerStartLayout.Top(corner)?25:menu.Height-25)));
                check("Corner Start closed desktop passes through "+corner,!menu.Contour.FillContains(new Point(menu.Width/2,menu.Height/2)));
                menu.Hover(true);await Task.Delay(210);menu.Hover(false);
                menu.Open(false);await Task.Delay(600);menu.UpdateLayout();
                check("Corner Start creates its four sections exactly once "+corner,menu.ContentBuilt&&menu.ContentSectionCount==4);
                check("Corner Start opens "+corner,menu.IsOpen && menu.RevealProgress>.99 && menu.VisibleEntryCount==expectedEntries.Length&&registered.Select(entry=>entry.Name).ToHashSet().SetEquals(expectedEntries));
                check("Corner Start apps and tools have separate groups "+corner,menu.VisibleGroupCount==2);
                check("Corner Start companion is beside menu "+corner,menu.PhoneVisible);
                menu.ApplySettings();await Task.Delay(40);check("Corner Start settings refresh preserves open menu "+corner,menu.IsOpen && menu.RevealProgress>.99 && menu.PhoneVisible);
                check("Corner Start search fits "+corner,menu.SearchBox.ActualWidth>80 && menu.SearchBox.ActualHeight>=20);
                var pin=Diagnostics.Descendants(menu).OfType<Button>().Single(button=>UI.Identity(button)=="Pin Start");
                pin.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));check("Start pin changes state without closing "+corner,menu.StartPinned&&menu.IsOpen);
                pin.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));check("Start pin can be released "+corner,!menu.StartPinned&&menu.IsOpen);
                check("Start background is available through its own context command "+corner,
                    menu.BackgroundMenu?.Items.OfType<MenuItem>().Any(item=>UI.Identity(item)=="Customize Start background"&&item.Icon!=null)==true);
                check("Start background fades continuously behind the greeting and search "+corner,
                    menu.BackgroundVisual is {IsVisible:true,OpacityMask:not null,Height:200}&&menu.BackgroundVisual.Margin.Left==51&&menu.BackgroundVisual.Margin.Top==0);
                check("Home shows pinned apps above recent items "+corner,new[]{"Recent","Pinned apps"}.All(key=>Diagnostics.Descendants(menu).OfType<TextBlock>().Any(t=>t.Text==Localization.Text(key))));
                Diagnostics.Descendants(menu).OfType<Button>().Last(button=>UI.Identity(button)==Localization.Text("All")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));menu.UpdateLayout();
                foreach(string added in new[]{"Workspaces","MayBi tools"}){check("Corner Start exposes the approved entry "+added+" "+corner,Diagnostics.Descendants(menu).OfType<TextBlock>().Any(text=>text.Text==Localization.Text(added)&&text.IsVisible));menu.SearchBox.Text=Localization.Text(added);check("Corner Start finds the approved entry "+added+" "+corner,menu.VisibleEntryCount==1);menu.SearchBox.Clear();}
                Diagnostics.Descendants(menu).OfType<Button>().Single(button=>UI.Identity(button)=="Start home").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));menu.UpdateLayout();
                menu.SearchBox.Text="Synthetic pinned app";check("Corner Start filters user shortcut "+corner,menu.VisibleEntryCount==1);
                menu.SearchBox.Text=Localization.Text("Notes");check("Corner Start searches translated tools "+corner,menu.VisibleEntryCount==1);
                menu.SearchBox.Text="no-matching-synthetic-entry";check("Corner Start empty result "+corner,menu.VisibleEntryCount==0);
                menu.Collapse();await Task.Delay(430);check("Corner Start collapses "+corner,!menu.IsOpen && menu.RevealProgress<.01);
            }
            menu.Open(false);await Task.Delay(600);menu.MoveCompanion(1);check("Start companion stays Phone only when navigating forward",menu.PhoneOnlyCompanion && menu.SelectedCompanion==CompanionPage.Phone && menu.PhoneVisible);menu.MoveCompanion(-1);check("Start companion stays Phone only when navigating back",menu.PhoneOnlyCompanion && menu.SelectedCompanion==CompanionPage.Phone && menu.PhoneVisible);
            for(int swipe=0;swipe<16;swipe++){menu.MoveCompanion(swipe%2==0?1:-1);await Task.Delay(35);}await Task.Delay(300);check("Interrupted panel swipes settle without losing the phone",menu.PhoneVisible);
            var openWatch=System.Diagnostics.Stopwatch.StartNew();menu.Collapse();menu.Open(false);openWatch.Stop();check("Start opening does not synchronously scan files",openWatch.ElapsedMilliseconds<250);
            menu.SetPhoneFixture(PhoneLinkState.Offline);await Task.Delay(280);check("Disconnected phone panel disappears",!menu.PhoneVisible);
            menu.OpenNotificationsPanel();await Task.Delay(280);check("Notifications remain available in MayFinder without a phone",app.MayFinder?.NotificationWindow is StartCompanionPanel {IsVisible:true,NotificationsOnly:true} && !menu.PhoneVisible && menu.SelectedCompanion==CompanionPage.Phone);app.MayFinder?.HidePanel();
            menu.SetPhoneFixture(new(true,"Synthetic phone",IntPtr.Zero,Rect.Empty,""));menu.MoveCompanion(1);menu.Collapse();await Task.Delay(420);
            menu.Open(false);await Task.Delay(600);var initialMood=menu.MoodText;menu.ShareThought();
            check("Corner Start face shares a thought without closing",menu.MoodText!=initialMood && menu.IsOpen);
            app.Settings.StartMenuPlayful=false;var quietMood=menu.MoodText;menu.ShareThought();
            check("Corner Start surprises can be disabled",menu.MoodText==quietMood);app.Settings.StartMenuPlayful=true;menu.Collapse();await Task.Delay(430);
            menu.Open(false);await Task.Delay(70);menu.Collapse();await Task.Delay(70);menu.Open(false);await Task.Delay(600);
            check("Corner Start interrupted morph finishes open",menu.IsOpen && menu.RevealProgress>.99);
            app.Settings.StartMenuEnabled=false;menu.ApplySettings();await Task.Delay(420);check("Corner Start disabling hides its window",!menu.IsVisible && !menu.IsOpen);
            app.Settings.StartMenuEnabled=true;menu.ApplySettings();await Task.Delay(80);check("Corner Start re-enabling restores drop",menu.IsVisible && !menu.IsOpen);
            app.Settings.ReduceMotion=true;Motion.Configure(app.Settings);menu.Open(false);
            check("Corner Start respects reduced motion",menu.IsOpen && menu.RevealProgress==1);menu.Collapse();check("Corner Start reduced-motion close is immediate",menu.RevealProgress==0);
            var newRecent=new StartRecentItem("Synthetic recently refreshed","C:/synthetic/new-recent.txt","Downloaded",DateTime.Today);
            menu.SetRecentFixture(new[]{newRecent});menu.Open(false);menu.UpdateLayout();
            var recentText=Diagnostics.Descendants(menu).OfType<TextBlock>().FirstOrDefault(t=>t.Text==newRecent.Name);
            check("Recent updates received while closed appear on the next open",recentText!=null);
            menu.SetRecentFixture(new[]{newRecent with{}});menu.UpdateLayout();
            check("Unchanged recent scan retains the existing controls",recentText!=null&&Diagnostics.Descendants(menu).OfType<TextBlock>().Any(t=>ReferenceEquals(t,recentText)));
            menu.Collapse();
            app.Store.Save("settings",app.Settings);check("Corner Start settings save",app.Store.Load<Settings>("settings").StartMenuCorner=="TopLeft");
            menu.SetSearchFixture(new[]{new InstalledApp("Installed synthetic browser","C:/synthetic-app.lnk")});menu.Open(false);menu.SearchBox.Text="Installed synthetic";await Task.Delay(260);
            check("Corner Start finds installed app fixtures",menu.SearchExtraCount==1);
            menu.SearchBox.Text="2 ч 15 мин + 40 мин";menu.UpdateLayout();
            check("Start exposes the duration result, then its explicit timer action",
                Diagnostics.Descendants(menu).OfType<TextBlock>().Any(text=>UI.Identity(text)=="Calculation result"&&text.Text=="2:55:00")
                &&Diagnostics.Descendants(menu).OfType<Button>().Any(button=>UI.Identity(button)=="Start a timer from result"&&button.IsEnabled)
                &&menu.FirstSearchNavigationButton is Button copy&&UI.Identity(copy)=="Copy calculation result");
            bool previousEverything=app.Settings.StartSearchEverything;app.Settings.StartSearchEverything=true;
            try
            {
                const string query="synthetic-file-query";
                menu.SearchBox.Text=query;menu.SetFileSearchFixture(query,new[]{"C:/synthetic/search-result.txt"});
                check("Corner Start shows file results for their current search",menu.SearchExtraCount==1);
                var formats=Diagnostics.Descendants(menu).OfType<Button>().Select(button=>button.ContextMenu).FirstOrDefault(context=>context!=null);
                check("Corner Start file result previews both terminal and file link before copying",
                    formats!=null&&formats.Items.OfType<MenuItem>().Take(2).Select(UI.Identity)
                        .SequenceEqual(new[]{"Copy path for PowerShell","Copy file link"}));
                check("Corner Start exposes a file-copy action while a missing fixture cannot launch it",
                    formats?.Items.OfType<MenuItem>().Any(item=>UI.Identity(item)=="Copy file to folder…"&&!item.IsEnabled)==true);
                menu.ApplySettings();
                check("Unchanged search settings keep the displayed file results",menu.SearchExtraCount==1);
                menu.SearchBox.Text="different-synthetic-query";
                check("Corner Start immediately removes file results when typing",menu.SearchExtraCount==0);
                menu.SearchBox.Text=query;
                check("Corner Start does not reuse old results while revisiting a query",menu.SearchExtraCount==0);
                menu.SetFileSearchFixture(query,new[]{"C:/synthetic/second-result.txt"});
                app.Settings.StartSearchEverything=false;menu.ApplySettings();
                check("Disabling Everything removes current file results",menu.SearchExtraCount==0);
                app.Settings.StartSearchEverything=true;menu.ApplySettings();
                check("Re-enabling Everything never restores invalidated file results",menu.SearchExtraCount==0);
                menu.SetFileSearchFixture(query,Array.Empty<string>(),"Everything search unavailable.");
                check("Search keyboard navigation starts at the first visible result including Everything setup",menu.FirstSearchNavigationButton is Button first&&UI.Identity(first)=="Connect Everything");
                string present=Path.Combine(app.Store.DirectoryPath,"start-batch-present.txt");
                string missing=Path.Combine(app.Store.DirectoryPath,"start-batch-missing.txt");
                File.WriteAllText(present,"Synthetic search result.");
                try
                {
                    menu.SearchBox.Text="synthetic batch files";
                    menu.SetFileSearchFixture(menu.SearchBox.Text,new[]{present.Replace('\\','/'),missing});
                    foreach(string path in new[]{present,missing})
                    {
                        var select=Diagnostics.Descendants(menu).OfType<CheckBox>().Single(box=>AutomationProperties.GetName(box)==Localization.Format("Select {0}",Path.GetFileName(path)));
                        select.IsChecked=true;select.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                    }
                    var add=Diagnostics.Descendants(menu).OfType<Button>().Single(button=>UI.Identity(button)=="Add selected files to shelf");
                    add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    check("Batch sends one canonical file to the shelf and retains one unavailable item in its result",app.Productivity.Shelf.Any(item=>item.Path==present)
                        &&Diagnostics.Descendants(menu).OfType<TextBlock>().Any(text=>text.Text==Localization.Format("Added: {0} · already on shelf: {1} · unavailable: {2} · shelf full: {3}",1,0,1,0)));
                }
                finally{app.Productivity.RemoveFile(present);File.Delete(present);}
            }
            finally{app.Settings.StartSearchEverything=previousEverything;}
            menu.Collapse();
            check("Opening Start publishes a real menu reaction event",cues.Contains(PetCue.Menu));check("Completed search publishes a search reaction event",cues.Contains(PetCue.Search));
            var run=typeof(CornerStartWindow).GetMethod("Run",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
            int launches=cues.Count(c=>c==PetCue.AppLaunch),successes=0;run.Invoke(menu,new object[]{(Action)(()=>successes++)});await Task.Delay(70);check("Successful destination publishes one launch feedback",successes==1&&cues.Count(c=>c==PetCue.AppLaunch)==launches+1);
            launches=cues.Count(c=>c==PetCue.AppLaunch);run.Invoke(menu,new object[]{(Action)(()=>throw new InvalidOperationException("Synthetic launch failure"))});await Task.Delay(70);check("Failed destination never publishes successful launch feedback",cues.Count(c=>c==PetCue.AppLaunch)==launches);
            if(Environment.GetCommandLineArgs().Contains("--start-key-worker"))StartKeyboardDiagnostics.RunWorker(menu,check);
            if(Environment.GetCommandLineArgs().Contains("--start-key-live"))await StartKeyboardDiagnostics.Run(menu,check);
            if(Environment.GetCommandLineArgs().Contains("--everything-live"))
            {
                using var searchToken=new System.Threading.CancellationTokenSource();
                var result=await EverythingSearch.Find(app.Store.DirectoryPath,"MayBi",searchToken.Token);
                check("Live Everything search responds without blocking Start",result.Status.Length==0&&result.Paths.Length<=8);
                using var cancelled=new System.Threading.CancellationTokenSource();cancelled.Cancel();bool cancellationObserved=false;
                try{await EverythingSearch.Find(app.Store.DirectoryPath,"synthetic-cancelled",cancelled.Token);}catch(OperationCanceledException){cancellationObserved=true;}
                check("Everything cancellation leaves Start usable",cancellationObserved);
            }
            if(Environment.GetCommandLineArgs().Contains("--phone-link-live"))
            {
                var phoneState=await Task.Run(PhoneLinkPresence.Read);check("Live phone connected",phoneState.Connected);
                if(phoneState.Connected)
                {
                    menu.SetPhoneFixture(phoneState);menu.Open(false);if(menu.SelectedCompanion!=CompanionPage.Phone)menu.MoveCompanion(1);await Task.Delay(300);
                    check("Live phone panel visible",menu.PhoneVisible);check("Live phone shows a device picture or a sharp illustration",menu.PhonePictureVisible);
                    if(Environment.GetCommandLineArgs().Contains("--phone-mirror-click-live"))
                    {
                        menu.DiagnosticClickPhonePicture();bool mirrorOpened=false;
                        for(int attempt=0;attempt<30&&!mirrorOpened;attempt++)
                        {
                            await Task.Delay(200);
                            foreach(var process in System.Diagnostics.Process.GetProcessesByName("YourPhoneAppProxyHost"))using(process)
                                if(process.MainWindowHandle!=IntPtr.Zero&&process.MainWindowHandle==Native.GetForegroundWindow())mirrorOpened=true;
                        }
                        check("Live phone picture click opens mirror",mirrorOpened);
                        check("Phone remains connected independently of mirror",PhoneLinkCard.Read()?.Connected==true);
                    }
                    menu.Collapse();
                }
            }
            var settings=new SettingsWindow(app){ShowActivated=false};
            try
            {
                settings.Show();settings.OpenCategory("StartMenu");await Task.Delay(100);settings.UpdateLayout();
                var startTile=Diagnostics.Descendants(settings).OfType<Expander>()
                    .SingleOrDefault(tile=>UI.Identity(tile)=="section:Start position");
                if(startTile!=null)startTile.IsExpanded=true;
                await settings.Dispatcher.InvokeAsync(settings.UpdateLayout,System.Windows.Threading.DispatcherPriority.Loaded);
                check("Corner Start corner picker visible in its opened settings tile",
                    startTile is {IsExpanded:true}&&Diagnostics.Descendants(settings).OfType<System.Windows.Controls.Primitives.UniformGrid>()
                        .Any(c=>UI.Identity(c)=="MayBi Start corner"&&c.IsVisible));
                settings.OpenCategory("Launch");await Task.Delay(80);settings.UpdateLayout();
                check("Corner Start preferences are separate from shortcuts",!Diagnostics.Descendants(settings).OfType<System.Windows.Controls.Primitives.UniformGrid>().Any(c=>UI.Identity(c)=="MayBi Start corner"));
                var handle=new System.Windows.Interop.WindowInteropHelper(settings).Handle;
                bool accessible=await Task.Run(()=>{for(int attempt=0;attempt<8;attempt++){var root=System.Windows.Automation.AutomationElement.FromHandle(handle);if(root.Current.Name.Length==0)return false;}return true;}).WaitAsync(TimeSpan.FromSeconds(8));
                check("Settings accessibility root survives repeated native requests",accessible);
            }finally{settings.Close();}
            int powerExecutions=0;using var power=new StartPowerTimer(_=>powerExecutions++,ex=>throw ex);
            var powerDialog=new StartPowerWindow(power,StartPowerAction.Restart){ShowActivated=false};
            try
            {
                powerDialog.Show();await Task.Delay(100);
                var delay=Diagnostics.Descendants(powerDialog).OfType<TextBox>().Single(t=>UI.Identity(t)=="Delay amount");delay.Text="60";
                var schedule=Diagnostics.Descendants(powerDialog).OfType<Button>().Single(b=>UI.Identity(b)=="Schedule action");schedule.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                check("Power dialog schedules selected action without executing it",power.Action==StartPowerAction.Restart&&power.Due!=null&&powerExecutions==0);
                Diagnostics.Descendants(powerDialog).OfType<Button>().Single(b=>UI.Identity(b)=="Cancel timer").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));power.Tick(DateTimeOffset.UtcNow.AddHours(2));
                check("Power dialog cancellation prevents execution",power.Due==null&&powerExecutions==0);
                Diagnostics.Descendants(powerDialog).OfType<Button>().Single(c=>UI.Identity(c)=="Seconds").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));delay.Text="5";schedule.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));check("Power dialog schedules seconds",power.DurationSeconds==5&&powerExecutions==0);power.Cancel();Diagnostics.Descendants(powerDialog).OfType<Button>().Single(c=>UI.Identity(c)=="Hours").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));delay.Text="1";schedule.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));check("Power dialog schedules hours",power.DurationSeconds==3600&&powerExecutions==0);power.Cancel();
                delay.Text="bad";schedule.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));check("Power dialog rejects invalid timer input",power.Due==null);
            }
            finally{powerDialog.Close();}
        }
        finally{app.PetReaction-=Observe;menu.DisposeMenu();}
    }

    private static async Task CheckPhonePresence(Action<string,bool> check)
    {
        var first=new TaskCompletionSource<PhoneLinkState>();var second=new TaskCompletionSource<PhoneLinkState>();
        int reads=0;using var presence=new PhoneLinkPresence(()=>++reads==1?first.Task:second.Task);
        var oldState=new PhoneLinkState(true,"Old synthetic device",IntPtr.Zero,Rect.Empty,"");
        var newState=new PhoneLinkState(true,"New synthetic device",IntPtr.Zero,Rect.Empty,"");
        var published=new System.Collections.Generic.List<PhoneLinkState>();presence.Changed+=()=>published.Add(presence.State);
        presence.Configure(true);presence.Configure(false);first.SetResult(oldState);await Task.Delay(50);
        check("Disabled Phone Link ignores an in-flight connection result",reads==1&&presence.State==PhoneLinkState.Offline&&!published.Contains(oldState));
        presence.Configure(true);second.SetResult(newState);
        for(int attempt=0;attempt<20&&presence.State!=newState;attempt++)await Task.Delay(25);
        check("Re-enabled Phone Link publishes a fresh connection result",reads==2&&presence.State==newState&&!published.Contains(oldState));
        presence.Configure(false);await presence.Refresh();
        check("Disabled Phone Link stops probing and clears the connection",reads==2&&presence.State==PhoneLinkState.Offline);
        int warmReads=0;using var warm=new PhoneLinkPresence(()=>{warmReads++;return Task.FromResult(newState);});
        warm.Configure(true);
        check("Closed Start keeps a warm phone hint at the background cadence",warmReads==1&&warm.State==newState&&warm.ProbeInterval==TimeSpan.FromSeconds(30));
        warm.SetInteractive(true);warm.SetInteractive(true);
        check("Opening Start immediately refreshes Phone Link and retains its interactive cadence",warmReads==2&&warm.ProbeInterval==TimeSpan.FromSeconds(4));
        warm.SetInteractive(false);warm.SetInteractive(false);
        check("Closing Start retains the last state without another native probe",warmReads==2&&warm.ProbeInterval==TimeSpan.FromSeconds(30)&&warm.State==newState);
    }
}
