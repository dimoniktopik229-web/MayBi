using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal sealed class FakeAppCatalog:IAppCatalog
{
    private readonly InstalledApp[] apps;
    internal FakeAppCatalog(params InstalledApp[] apps){this.apps=apps;}
    public Task<IReadOnlyList<InstalledApp>> DiscoverAsync(CancellationToken token)
    {token.ThrowIfCancellationRequested();return Task.FromResult(WindowsAppCatalog.Normalize(apps));}
}
// Counts the reads and lets a test decide when each of them ends.
internal sealed class CountingAppCatalog:IAppCatalog
{
    internal readonly List<TaskCompletionSource<IReadOnlyList<InstalledApp>>> Reads=[];
    public Task<IReadOnlyList<InstalledApp>> DiscoverAsync(CancellationToken token)
    {
        lock(Reads){var read=new TaskCompletionSource<IReadOnlyList<InstalledApp>>(TaskCreationOptions.RunContinuationsAsynchronously);Reads.Add(read);return read.Task;}
    }
    internal bool Reached(int count)=>SpinWait.SpinUntil(()=>{lock(Reads)return Reads.Count>=count;},5000);
}
internal static class LauncherTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Check(bool value){if(!value)throw new Exception("Launcher assertion failed.");}
        test("Local shortcut icons resolve an isolated native shortcut and cache a frozen bitmap",()=>
        {
            string directory=Path.Combine(Path.GetTempPath(),"MayBi-icon-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
            string path=Path.Combine(directory,"Explorer.lnk");
            try
            {
                ShellWorker.Run(()=>
                {
                    object? shell=null,link=null;
                    try
                    {
                        shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!);link=((dynamic)shell!).CreateShortcut(path);
                        ((dynamic)link).TargetPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
                        ((dynamic)link).Save();return true;
                    }
                    finally{ShellWorker.Release(link);ShellWorker.Release(shell);}
                }).GetAwaiter().GetResult();
                var shortcut=new Shortcut{Name="Isolated Explorer",Target=path};var first=AppIconCache.GetAsync(shortcut);var second=AppIconCache.GetAsync(shortcut);
                var icon=first.GetAwaiter().GetResult();Check(ReferenceEquals(first,second) && icon!=null && icon.IsFrozen && icon.PixelWidth>0 && icon.PixelHeight>0);
                Check(File.Exists(path));
            }
            finally{Directory.Delete(directory,true);}
        });
        test("Icon lookup rejects web and network paths and leaves missing local shortcuts absent",()=>
        {
            string missing=Path.Combine(Path.GetTempPath(),"MayBi-missing-"+Guid.NewGuid().ToString("N")+".lnk");
            foreach(string path in new[]{"https://example.com/index.html","file://server/share/app.exe",@"\\server\share\app.lnk",Path.ChangeExtension(missing,".url"),missing})
                Check(AppIconCache.GetAsync(new Shortcut{Name="Rejected",Target=path}).GetAwaiter().GetResult()==null);
            Check(!File.Exists(missing));
        });
        test("The library, Start and the picker share one read and get the known list at once",()=>
        {
            long now=0;var source=new CountingAppCatalog();var catalog=new SharedAppCatalog(source,()=>Interlocked.Read(ref now));
            InstalledApp[] first=[new("Mail","C:\\Apps\\Mail.exe")],second=[new("Mail","C:\\Apps\\Mail.exe"),new("Notes","C:\\Apps\\Notes.exe")];
            Check(catalog.Known==null);
            using var gone=new CancellationTokenSource();
            var start=catalog.FreshAsync(gone.Token);var library=catalog.DiscoverAsync(default);var picker=catalog.FreshAsync(default);
            Check(source.Reached(1));gone.Cancel();bool cancelled=false;
            try{start.GetAwaiter().GetResult();}catch(OperationCanceledException){cancelled=true;}
            source.Reads[0].SetResult(first);
            Check(cancelled&&library.GetAwaiter().GetResult().Count==1&&picker.GetAwaiter().GetResult().Count==1&&source.Reads.Count==1);
            Check(SpinWait.SpinUntil(()=>catalog.Known!=null&&catalog.FreshAsync(default).IsCompletedSuccessfully,5000)&&source.Reads.Count==1);
            // Half an hour later the old list is still there while the new read runs.
            Interlocked.Exchange(ref now,30*60*1000);
            var later=catalog.FreshAsync(default);
            Check(source.Reached(2)&&!later.IsCompleted&&catalog.Known!.Count==1);
            // A change that comes while an older read runs is read once more afterwards.
            Interlocked.Add(ref now,SharedAppCatalog.JoinMs);var changed=catalog.DiscoverAsync(default);
            Check(source.Reads.Count==2);source.Reads[1].SetResult(first);
            Check(later.GetAwaiter().GetResult().Count==1&&source.Reached(3));source.Reads[2].SetResult(second);
            Check(changed.GetAwaiter().GetResult().Count==2&&SpinWait.SpinUntil(()=>catalog.Known!.Count==2,5000));
            // A failed read keeps the last good list.
            Interlocked.Add(ref now,SharedAppCatalog.FreshMs);var broken=catalog.FreshAsync(default);
            Check(source.Reached(4));source.Reads[3].SetException(new IOException("busy"));bool failed=false;
            try{broken.GetAwaiter().GetResult();}catch(IOException){failed=true;}
            Check(failed&&catalog.Known!.Count==2);
        });
        test("A search with programs switched off never asks for the list of programs",()=>
        {
            var source=new CountingAppCatalog();var catalog=new SharedAppCatalog(source);var settings=new Settings{StartSearchApps=false};var shown=new List<int>();
            var before=StartSearchSources.Of(settings);
            Task Load()=>StartAppSearch.Load(catalog,()=>settings.StartSearchApps,apps=>shown.Add(apps.Count),default);
            Check(Load().Wait(5000));Thread.Sleep(50);
            Check(source.Reads.Count==0&&shown.Count==0&&catalog.Known==null);
            // Switched on during the search: the search notices it and asks without new typing.
            settings.StartSearchApps=true;Check(before!=StartSearchSources.Of(settings));
            var on=Load();Check(source.Reached(1));source.Reads[0].SetResult([new("Mail","C:\\Apps\\Mail.exe")]);
            Check(on.Wait(5000)&&shown.SequenceEqual([1]));
            settings.StartSearchApps=false;Check(Load().Wait(5000)&&shown.Count==1&&source.Reads.Count==1);
            var files=StartSearchSources.Of(settings);settings.StartSearchEverything=!settings.StartSearchEverything;Check(files!=StartSearchSources.Of(settings));
        });
        test("A disk that does not answer holds back only its own icons",()=>
        {
            Check(ShellWorker.IconLane(@"d:\Apps\a.exe")==ShellWorker.IconLane(@"D:\b.lnk")&&ShellWorker.IconLane(@"C:\a.exe")!=ShellWorker.IconLane(@"D:\a.exe"));
            Check(ShellWorker.IconLane("shell:AppsFolder\\Vendor.Mail_abc!App")=="icons"&&ShellWorker.IconLane("")=="icons");
            using var answer=new ManualResetEventSlim();
            var slow=ShellWorker.Run("test slow disk",()=>answer.Wait(20000));
            var waiting=ShellWorker.Run("test slow disk",()=>1);
            Check(ShellWorker.Run(ShellWorker.IconLane(@"C:\a.exe"),()=>2).Wait(5000)&&ShellWorker.Run(()=>3).Wait(5000)&&!slow.IsCompleted&&!waiting.IsCompleted);
            answer.Set();Check(slow.GetAwaiter().GetResult()&&waiting.GetAwaiter().GetResult()==1);
            Check(!DockPinPolicy.IsFolder(new Shortcut{Name="Program",Target=@"C:\Windows\explorer.exe"})&&DockPinPolicy.IsFolder(new Shortcut{Name="Windows",Target=Environment.GetFolderPath(Environment.SpecialFolder.Windows)}));
        });
        test("Installed catalog deduplicates identities and excludes invalid apps without launches",()=>
        {
            IAppCatalog catalog=new FakeAppCatalog(new("Mail","shell:AppsFolder\\Vendor.Mail_abc!App","Vendor.Mail_abc!App"),new("Duplicate","ignored","vendor.mail_ABC!App"),new("Bad","ignored","bad! invalid"),new("Local",@"C:\Apps\Local.lnk"),new("Website",@"C:\Apps\Website.url"),new("Relative","local.lnk"));
            var apps=catalog.DiscoverAsync(CancellationToken.None).GetAwaiter().GetResult();Check(apps.Count==3 && apps.Count(a=>a.AppId!=null)==1 && apps.Any(a=>a.Name=="Website"));
            Check(AppPicker.Search(apps,"  MAIL ").Length==1 && AppPicker.Search(apps,"missing").Length==0);
        });
        test("Installed launch uses a validated single structured explorer argument",()=>
        {
            var info=ShortcutService.InstalledAppStartInfo("Vendor.App_abc!App");Check(!info.UseShellExecute && info.ArgumentList.Count==1 && info.ArgumentList[0]=="shell:AppsFolder\\Vendor.App_abc!App" && info.Arguments=="");
            foreach(var bad in new[]{"", "!", "Vendor!", "!App", "Vendor!!App", "Vendor!App extra", "Vendor!App\"", "Vendor!App;extra"}){bool rejected=false;try{ShortcutService.InstalledAppStartInfo(bad);}catch(ArgumentException){rejected=true;}Check(rejected);}
        });
        test("Installed app identity persists and old Name Target shortcuts remain compatible",()=>
        {
            var old=JsonSerializer.Deserialize<Shortcut>("{\"Name\":\"Browser\",\"Target\":\"https://example.com\"}")!;Check(old.AppId==null && old.Name=="Browser" && old.Target=="https://example.com");
            var shortcut=new InstalledApp("Mail","shell:AppsFolder\\Vendor.Mail_abc!App","Vendor.Mail_abc!App").ToShortcut();var read=JsonSerializer.Deserialize<Shortcut>(JsonSerializer.Serialize(shortcut))!;Check(read.AppId==shortcut.AppId && read.Target==shortcut.Target);
        });
        test("Category and launch label modes remain independent",()=>
        {
            var settings=new Settings{CategoryStyle="Icons",LaunchStyle="Text"};Check(!LauncherPresentation.ShowLabel(settings.CategoryStyle) && LauncherPresentation.ShowIcon(settings.CategoryStyle) && LauncherPresentation.ShowLabel(settings.LaunchStyle) && !LauncherPresentation.ShowIcon(settings.LaunchStyle));
            Check(LauncherPresentation.ShowLabel("IconsLabels") && LauncherPresentation.ShowIcon("IconsLabels"));
        });
        test("Panel navigation preserves supported styles through normalization and layout transfer",()=>
        {
            var property=typeof(Settings).GetProperty("PanelNavigationStyle");Check(property!=null);
            foreach(string mode in new[]{"Dots","Bars","Icons","IconsLabels"})
            {
                var settings=JsonSerializer.Deserialize<Settings>("{\"PanelNavigationStyle\":\""+mode+"\",\"CategoryStyle\":\"Icons\",\"LaunchStyle\":\"Text\"}")!;
                settings.Normalize();Check((string?)property!.GetValue(settings)==mode && settings.CategoryStyle=="Dots" && settings.LaunchStyle=="Text");
                var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;restored.Normalize();Check((string?)property.GetValue(restored)==mode);
                var target=new Settings();CustomizationProfile.Import(CustomizationProfile.Export(settings),target);Check((string?)property.GetValue(target)==mode);
            }
            var invalid=JsonSerializer.Deserialize<Settings>("{\"PanelNavigationStyle\":\"invalid\"}")!;invalid.Normalize();Check((string?)property!.GetValue(invalid)=="Dots");
            var legacy=JsonSerializer.Deserialize<Settings>("{\"CategoryStyle\":\"IconsLabels\"}")!;legacy.Normalize();Check((string?)property.GetValue(legacy)=="Dots");
        });
        test("Panel navigation Apply invalidates content and Appearance reset preserves launch mode",()=>
        {
            var property=typeof(Settings).GetProperty("PanelNavigationStyle");Check(property!=null);
            var settings=new Settings{LaunchStyle="Text"};var before=OverlaySettingsState.Capture(settings);property!.SetValue(settings,"IconsLabels");var after=OverlaySettingsState.Capture(settings);
            Check(before.Content!=after.Content && before.Geometry==after.Geometry && before.Reflow==after.Reflow && before.Hotkeys==after.Hotkeys);
            var reset=PreferenceReset.ResetCandidate(settings,"Appearance");Check((string?)property.GetValue(reset)=="Icons" && reset.LaunchStyle=="Text" && (string?)property.GetValue(settings)=="IconsLabels");
        });
        test("Panel navigation old preference backup preserves a newer navigation choice",()=>
        {
            string directory=Path.Combine(Path.GetTempPath(),"MayBi-navigation-backup-"+Guid.NewGuid().ToString("N"));
            try
            {
                var store=new Store(directory);var settings=new Settings{PanelNavigationStyle="IconsLabels",Width=333};
                var old=System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(new Settings{Width=290}))!;old.AsObject().Remove("PanelNavigationStyle");
                File.WriteAllText(Path.Combine(directory,"preference-backup.json"),old.ToJsonString());var restored=PreferenceReset.RestoreCandidate(store,settings);
                Check(restored.PanelNavigationStyle=="IconsLabels" && restored.Width==290 && settings.Width==333);
            }
            finally{if(Directory.Exists(directory))Directory.Delete(directory,true);}
        });
        test("Panel navigation render styles retain full labels and accessible selection",()=>
        {
            foreach(string style in new[]{"Dots","Bars","Icons","IconsLabels"})
            {
                var button=new Button();PanelNavigationPresentation.Apply(button,"calendar","Long calendar panel",style,true,UI.Brush("#34373E"));
                Check(button.ToolTip?.ToString()=="Long calendar panel" && System.Windows.Automation.AutomationProperties.GetName(button)=="Long calendar panel" && System.Windows.Automation.AutomationProperties.GetItemStatus(button)==Localization.Text("Selected"));
                if(style is "Dots" or "Bars")Check(button.Content is System.Windows.Shapes.Rectangle shape && shape.Width>shape.Height);
                else
                {
                    Check(button.Content is StackPanel);var row=(StackPanel)button.Content;Check(row.Children.Count==(style=="IconsLabels"?2:1));
                    if(style=="IconsLabels")Check(row.Children[1] is TextBlock label && label.Text=="Long calendar panel" && label.TextTrimming==TextTrimming.None && label.TextWrapping==TextWrapping.NoWrap && double.IsPositiveInfinity(label.MaxWidth));
                }
                PanelNavigationPresentation.Apply(button,"calendar","Long calendar panel",style,false,UI.Brush("#34373E"));
                Check(System.Windows.Automation.AutomationProperties.GetItemStatus(button)=="" && button.Focusable);
            }
        });
        test("Semantic compact Timer and Focus headings toggle at size eleven without margins",()=>
        {
            var panel=new StackPanel();var timer=UI.Heading("Timer",11,UI.Muted);var focus=UI.Heading("Focus",11,UI.Muted);panel.Children.Add(timer);panel.Children.Add(focus);
            LauncherPresentation.ApplyHeadingTypography(panel,true);Check(timer.FontWeight==FontWeights.SemiBold && focus.FontWeight==FontWeights.SemiBold);
            LauncherPresentation.ApplyHeadingTypography(panel,false);Check(timer.FontWeight==FontWeights.Normal && focus.FontWeight==FontWeights.Normal);
        });
        test("Semantic monitor heading ignores altered section margin",()=>
        {
            var monitor=new StackPanel();var memory=UI.Label("MEMORY");memory.Margin=new(0,15,0,7);monitor.Children.Add(memory);
            LauncherPresentation.ApplyHeadingTypography(monitor,true);Check(memory.FontWeight==FontWeights.SemiBold);
            LauncherPresentation.ApplyHeadingTypography(monitor,false);Check(memory.FontWeight==FontWeights.Normal);
        });
        test("Classic card factory marks headings inside nested logical content",()=>
        {
            var card=UI.Card("Now playing",UI.Text("Track",20));var heading=(TextBlock)((StackPanel)card.Child).Children[0];
            LauncherPresentation.ApplyHeadingTypography(card,true);Check(UI.IsHeading(heading) && heading.FontWeight==FontWeights.SemiBold);
            LauncherPresentation.ApplyHeadingTypography(card,false);Check(heading.FontWeight==FontWeights.Normal);
        });
        test("Calendar heading in button content is styled before a window is shown",()=>
        {
            var heading=UI.Heading("October 2026",17);var button=new Button{Content=UI.Row(heading)};
            LauncherPresentation.ApplyHeadingTypography(button,true);Check(heading.FontWeight==FontWeights.SemiBold);
            LauncherPresentation.ApplyHeadingTypography(button,false);Check(heading.FontWeight==FontWeights.Normal);
        });
        test("Rebuilt tool and asynchronous monitor headings accept current settings",()=>
        {
            var panel=new StackPanel();panel.Children.Add(UI.Heading("Notes",19));LauncherPresentation.ApplyHeadingTypography(panel,true);
            panel.Children.Clear();var replacement=UI.Label("NETWORK");replacement.Margin=new(0,15,0,7);panel.Children.Add(replacement);
            LauncherPresentation.ApplyHeadingTypography(panel,true);Check(replacement.FontWeight==FontWeights.SemiBold);
            LauncherPresentation.ApplyHeadingTypography(panel,false);Check(replacement.FontWeight==FontWeights.Normal);
        });
        test("Typography leaves clocks countdowns artists media and content text unclassified",()=>
        {
            var panel=new StackPanel();var texts=new[]{UI.Text("12:00",32),UI.Text("25:00",29),UI.Text("Track",20),UI.Text("Artist",18),UI.Text("Event title",16),UI.Text("Body",11)};texts[5].Margin=new(0,0,0,10);
            foreach(var text in texts)panel.Children.Add(text);LauncherPresentation.ApplyHeadingTypography(panel,true);Check(texts.All(t=>t.FontWeight==FontWeights.Normal && !UI.IsHeading(t)));
            LauncherPresentation.ApplyHeadingTypography(panel,false);Check(texts.All(t=>t.FontWeight==FontWeights.Normal));
        });
        test("Current and outgoing media titles remain independent of opposite heading settings",()=>
        {
            foreach(bool mediaBold in new[]{false,true})
            {
                var panel=new StackPanel();var heading=UI.Heading("Now playing",11);panel.Children.Add(heading);
                foreach(int size in new[]{20,15})
                {
                    var title=UI.Text("New track",size);var outgoing=UI.Text("Previous track",size);var artist=UI.Text("Artist",18);var oldArtist=UI.Text("Previous artist",18);
                    panel.Children.Add(title);panel.Children.Add(outgoing);panel.Children.Add(artist);panel.Children.Add(oldArtist);
                    LauncherPresentation.ApplyMediaTypography(title,outgoing,mediaBold);LauncherPresentation.ApplyMediaTypography(artist,oldArtist,false);
                    LauncherPresentation.ApplyHeadingTypography(panel,!mediaBold);
                    Check(title.FontWeight==(mediaBold?FontWeights.SemiBold:FontWeights.Normal) && outgoing.FontWeight==title.FontWeight && artist.FontWeight==FontWeights.Normal && oldArtist.FontWeight==FontWeights.Normal);
                }
                Check(heading.FontWeight==(mediaBold?FontWeights.Normal:FontWeights.SemiBold));
            }
        });
        test("Fake installed app discovery honors cancellation",()=>
        {using var token=new CancellationTokenSource();token.Cancel();bool cancelled=false;try{new FakeAppCatalog().DiscoverAsync(token.Token);}catch(OperationCanceledException){cancelled=true;}Check(cancelled);});
    }
}
