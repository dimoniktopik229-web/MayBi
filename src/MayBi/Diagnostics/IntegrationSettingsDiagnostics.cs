using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MayBi;

internal static class IntegrationSettingsDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        island.Hide();app.Media.DiagnosticFixture=false;app.Media.SelectNone();app.Settings.SettingsMaterial="Solid";app.Settings.ReduceMotion=true;app.Settings.SettingsShowAll=true;app.ChangeSettings();
        var window=new SettingsWindow(app);window.Show();await Task.Delay(150);
        var fitting=typeof(SettingsWindow).GetField("fittingBounds",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var navigate=typeof(SettingsWindow).GetMethod("Navigate",BindingFlags.Instance|BindingFlags.NonPublic)!;
        // Only this isolated fixture freezes real-monitor containment while it simulates DIP viewports.
        fitting.SetValue(window,true);window.MinHeight=1;window.MinWidth=1;
        try
        {
            var closedPreview=(Border)typeof(SettingsWindow).GetField("preview",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(window)!;
            check("Integration idle Closed/Music preview omits brand fallback and waveform",!Diagnostics.Descendants(closedPreview).OfType<TextBlock>().Any(t=>t.Text=="MayBi") && !Diagnostics.Descendants(closedPreview).OfType<ActivityVisual>().Any());
            bool narrowOnly=Environment.GetCommandLineArgs().Contains("--settings-narrow-matrix");
            foreach(var pixels in new[]{(960,696),(1024,600),(1280,720),(1366,768),(1920,1080)})foreach(double dpi in new[]{1d,1.25,1.5,2})
            {
                if(narrowOnly&&(dpi!=2||pixels.Item1>1024))continue;
                double width=pixels.Item1/dpi,height=pixels.Item2/dpi-48;
                string tag=$"{pixels.Item1}x{pixels.Item2}-{dpi*100:0}pct";
                window.Width=width;window.Height=height;await Task.Delay(40);window.UpdateLayout();
                var form=Diagnostics.Descendants(window).OfType<ScrollViewer>().Single(v=>UI.Identity(v)=="Settings form viewport");
                var preview=Diagnostics.Descendants(window).OfType<Expander>().Single(e=>UI.Identity(e)=="Settings live preview");
                var chooser=Diagnostics.Descendants(window).OfType<ScrollViewer>().Single(e=>UI.Identity(e)=="Settings category viewport");
                check($"Matrix {tag} viewport {window.ActualWidth:0.##}x{window.ActualHeight:0.##} DIP incl 48 DIP taskbar; form {form.ActualHeight:0.##}",Math.Abs(window.ActualWidth-width)<1 && Math.Abs(window.ActualHeight-height)<1 && form.ActualHeight>=64);
                check($"Matrix {tag} category chooser and preview collapse (chooser {chooser.IsVisible}, preview {preview.IsExpanded})",chooser.IsVisible && chooser.ViewportWidth>0);
                foreach(string category in SettingsWindow.AuditCategories.Select(item=>item.Id))
                foreach(string? group in category is "Application" or "Notifications" or "Performance" or "Appearance" or "Ambience" or "Motion" or "Layout"
                    ?SettingsWindow.AuditSections(category):new string?[]{null})
                {
                    navigate.Invoke(window,new object[]{category});
                    if(group==null)ExpandDisclosures(form);
                    else ExpandSection(group);
                    string subject=group==null?category:category+" / "+group;
                    var presenter=Diagnostics.Descendants(form).OfType<ScrollContentPresenter>().First();
                    var controls=VisibleControls(form).ToArray();
                    string overflow=string.Join("; ",controls.Where(e=>{var r=e.TransformToAncestor(presenter).TransformBounds(new Rect(e.RenderSize));return r.Left<-.5 || r.Right>presenter.ActualWidth+.5;}).Select(e=>e.GetType().Name+":"+UI.Identity(e)).Distinct());
                    check($"Matrix {tag} {subject} horizontal controls fit ({overflow})",overflow.Length==0);
                    var unreachable=new List<string>();
                    var occurrences=new Dictionary<(Type,string),int>();
                    foreach(var initial in controls.Where(control=>UI.Identity(control).Length>0))
                    {
                        var type=initial.GetType();
                        string identity=UI.Identity(initial);
                        var key=(type,identity);
                        int occurrence=occurrences.GetValueOrDefault(key);
                        occurrences[key]=occurrence+1;
                        FrameworkElement? Current(FrameworkElement? previous)
                        {
                            if(previous is {IsVisible:true,ActualWidth:>0}&&presenter.IsAncestorOf(previous))return previous;
                            return VisibleControls(presenter).Where(item=>item.GetType()==type&&UI.Identity(item)==identity)
                                .Skip(occurrence).FirstOrDefault();
                        }

                        // Losing Widget name focus regenerates the block rows. Resolve the same
                        // type, automation ID and occurrence in the current tree before measuring.
                        var control=Current(initial);
                        if(control==null){unreachable.Add(identity+" (missing)");continue;}
                        bool focused=!control.Focusable||!control.IsEnabled||control.Focus();
                        window.UpdateLayout();
                        var current=Current(control);
                        if(current==null){unreachable.Add(identity+" (removed on focus)");continue;}
                        if(current!=control)
                        {
                            focused=!current.Focusable||!current.IsEnabled||current.Focus();
                            window.UpdateLayout();
                        }
                        current.BringIntoView();
                        window.UpdateLayout();
                        if(!presenter.IsAncestorOf(current)){unreachable.Add(identity+" (removed during scroll)");continue;}
                        var bounds=current.TransformToAncestor(presenter).TransformBounds(new Rect(current.RenderSize));
                        if(!focused||bounds.Bottom<=0||bounds.Top>=presenter.ActualHeight||presenter.ActualHeight<Math.Min(current.ActualHeight,24))
                            unreachable.Add(identity+(!focused?" (focus)":" (outside viewport)"));
                    }
                    string missing=unreachable.Count==0?"":$" ({string.Join("; ",unreachable)})";
                    check($"Matrix {tag} {subject} named controls scroll into view{missing}",controls.Length>0&&unreachable.Count==0);
                    form.ScrollToBottom();window.UpdateLayout();check($"Matrix {tag} {subject} scroll reaches end",Math.Abs(form.VerticalOffset-form.ScrollableHeight)<1);
                }
                navigate.Invoke(window,new object[]{"Appearance"});form.ScrollToTop();window.UpdateLayout();
                var bitmap=new RenderTargetBitmap((int)Math.Ceiling(width*dpi),(int)Math.Ceiling(height*dpi),96*dpi,96*dpi,PixelFormats.Pbgra32);bitmap.Render(window);
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using(var file=File.Create(Path.Combine(directory,"settings-simulated-"+tag+".png")))encoder.Save(file);
                if(width==512 && height==252)
                {
                    ExpandSection("Settings material");
                    var material=Diagnostics.Descendants(form).OfType<ComboBox>().Single(c=>UI.Identity(c)=="illustrated-control:material");material.Focus();material.BringIntoView();window.UpdateLayout();
                    bitmap=new RenderTargetBitmap((int)Math.Ceiling(width*dpi),(int)Math.Ceiling(height*dpi),96*dpi,96*dpi,PixelFormats.Pbgra32);bitmap.Render(window);encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using(var file=File.Create(Path.Combine(directory,"settings-small-material-control-simulated.png")))encoder.Save(file);
                }
            }
            window.Width=1100;window.Height=780;navigate.Invoke(window,new object[]{"Application"});window.UpdateLayout();
            ExpandSection("Reset preferences");
            check("Integration preference reset category chooser present",Diagnostics.Descendants(window).OfType<ComboBox>().Any(c=>UI.Identity(c)=="general-control:scope"));
            await CheckHome();
            await CheckPanelPreviews();
            await CheckStartFinderPreviews();
            await CheckSettingEffects();
            await CheckInspectorPlacement();
            await CheckDraftIsolation();
            File.WriteAllText(Path.Combine(directory,"matrix-method.txt"),(narrowOnly?"2":"20")+" synthetic logical viewports: pixels / DPI, then subtract 48 DIP taskbar. RenderTargetBitmap at target DPI. Real-monitor containment frozen through existing private fittingBounds only inside fixture. No physical DPI, hotplug, native backdrop or modal reset keyboard claim.\n");
        }
        finally{fitting.SetValue(window,false);window.Close();}

        async Task CheckHome()
        {
            var categories=new[]{"Appearance","Layout","Visibility","Content","Audio","Notifications","AI","Application"};
            window.OpenCategory("Home");
            await Settle();
            var grid=Find<System.Windows.Controls.Primitives.UniformGrid>("Common tasks");
            var images=Diagnostics.Descendants(grid).OfType<Image>().ToArray();
            check("Home shows eight illustrated task tiles in two columns",
                grid.Columns==2&&grid.Children.Count==8&&images.Length==8&&
                images.All(image=>image.Stretch==Stretch.Uniform&&image.Source is BitmapImage{PixelWidth:>0})&&
                images.Select(image=>((BitmapImage)image.Source).UriSource).Distinct().Count()==8);
            var status=Find<Expander>("section:Your setup");
            check("Feature status is collapsed on entry and retains its five tasks",
                !status.IsExpanded&&status.Content is StackPanel{Children.Count:5});
            status.IsExpanded=true;
            await Settle();
            check("Expanded feature status exposes all existing actions",
                Diagnostics.Descendants(status).OfType<Button>().Count(button=>button.IsVisible)==5);
            foreach(string category in categories)
            {
                window.OpenCategory("Home");
                await Settle();
                Click(Find<Button>("home-task:"+category));
                await Settle();
                check("Home navigates to "+category,Diagnostics.CurrentSettingsCategory(window)==category);
            }
        }

        async Task CheckSettingEffects()
        {
            window.OpenCategory("System");
            ExpandSection("Clock");
            var clock=Find<CheckBox>("Show seconds in Status");
            var timeFormat=Find<CheckBox>("24-hour clock");
            bool withSeconds=clock.IsChecked==true,format24=timeFormat.IsChecked==true;
            timeFormat.IsChecked=true;
            await OpenPreview("Show seconds in Status");
            clock.IsChecked=false;
            await Settle();
            check("Per-setting clock example shows 24-hour time without seconds",PreviewText().Contains("14:35"));
            clock.IsChecked=true;
            await Settle();
            check("Per-setting clock example shows seconds immediately",PreviewText().Contains("14:35:08")&&!PreviewText().Contains("14:35"));
            timeFormat.IsChecked=false;
            await Settle();
            check("Editing another setting without keyboard focus selects its own preview",
                OpenPreviews() is [var active]&&System.Windows.Automation.AutomationProperties.GetHelpText(active)==Localization.Text("24-hour clock")&&
                PreviewText().Contains(Localization.Text("Off")));
            clock.IsChecked=withSeconds;
            timeFormat.IsChecked=format24;
            window.OpenCategory("Layout");
            ExpandSection("Closed island");
            Click(Find<Button>("layout-row:width"));
            await Settle();
            var width=Find<Slider>("layout-control:width");
            double priorWidth=width.Value;
            IslandSurface? RenderedIsland()=>OpenPreviews().SelectMany(Diagnostics.Descendants).OfType<IslandSurface>().SingleOrDefault();
            var layoutRail=Find<Border>("layout-live-preview");
            IslandSurface? GeometryIsland()=>Diagnostics.Descendants(layoutRail).OfType<IslandSurface>().SingleOrDefault();
            var originalIsland=GeometryIsland();
            double before=originalIsland?.SurfaceWidth??0;
            width.Value=priorWidth==width.Minimum?width.Maximum:width.Minimum;
            await Settle();
            check("Closed island width changes the retained shape immediately without applying settings",originalIsland!=null&&
                ReferenceEquals(originalIsland,GeometryIsland())&&originalIsland.SurfaceWidth!=before&&app.Settings.Width==priorWidth);
            width.Value=priorWidth;
            window.OpenCategory("Motion");
            ExpandSection("Motion");
            Click(Find<Button>("motion-row:duration"));
            await Settle();
            var motionRail=Find<Border>("motion-live-preview");
            check("Motion includes an on-demand transition sample",motionRail.IsVisible&&Diagnostics.Descendants(motionRail).OfType<Button>().Any(item=>UI.Identity(item)=="GeometryPreviewReplay"));
            window.OpenCategory("Appearance");
            ExpandSection("Color & material");
            Click(Find<Button>("appearance-row:accent"));
            await Settle();
            var rail=Find<Border>("appearance-live-preview");
            check("Appearance provides a dedicated color editing preview with a desktop photo",
                rail.IsVisible&&Diagnostics.Descendants(rail).OfType<Canvas>().Any(canvas=>canvas.Background is ImageBrush));
            window.OpenCategory("Audio");
            ExpandSection("Closed media display");
            await Settle();
            var mediaChoices=Find<System.Windows.Controls.Primitives.UniformGrid>("Closed media content");
            string storedMode=app.Settings.ClosedMediaContent;
            Click(Find<Button>("Waveform",mediaChoices));
            await Settle();
            var mediaSurface=RenderedIsland();
            check("The Waveform choice shows the synthetic playback signal in the inline island",VisibleWaveform());
            Click(Find<Button>("Live lyrics",mediaChoices));
            await Settle();
            check("Live lyrics shows a visible song line in the same inline island",
                VisibleSampleText("Sample lyric line")&&ReferenceEquals(mediaSurface,RenderedIsland()));
            Click(Find<Button>("Song title",mediaChoices));
            await Settle();
            check("Song title shows a visible title in the same inline island",
                VisibleSampleText("Quiet road")&&ReferenceEquals(mediaSurface,RenderedIsland()));
            Click(Find<Button>("None",mediaChoices));
            await Settle();
            check("None hides playback content in the same inline island while the live preference stays unchanged",
                !VisibleWaveform()&&!VisibleSampleText("Quiet road")&&!VisibleSampleText("Sample lyric line")&&
                mediaSurface!=null&&ReferenceEquals(mediaSurface,RenderedIsland())&&app.Settings.ClosedMediaContent==storedMode);
            Click(Find<Button>(storedMode switch{"Lyrics"=>"Live lyrics","Title"=>"Song title",_=>storedMode},mediaChoices));
            bool VisibleSampleText(string caption)=>OpenPreviews().SelectMany(Diagnostics.Descendants).OfType<TextBlock>()
                .Any(item=>item.IsVisible&&item.Text==Localization.Text(caption));
            bool VisibleWaveform()=>OpenPreviews().SelectMany(Diagnostics.Descendants).OfType<ActivityVisual>().Any(item=>item.IsVisible);
        }

        async Task CheckPanelPreviews()
        {
            window.OpenCategory("MayStage");
            window.UpdateLayout();
            check("MayStage has distinct collapsed placement, thumbnail and group tiles",
                new[]{"Stage placement and visibility","Stage thumbnails","Stage groups"}
                    .All(section=>Find<Expander>("section:"+section) is {IsExpanded:false,IsVisible:true}));
            var stageScene=Find<Border>("maystage-preview-scene");
            check("MayStage allocates no example before opening a group",stageScene.Child==null);
            ExpandSection("Stage placement and visibility");
            ExpandSection("Stage thumbnails");
            var stageOption=Find<ComboBox>("MayStage side");
            await OpenDesktopPreview("MayStageEdge");
            double FirstCardX()=>Diagnostics.Descendants(stageScene).OfType<FrameworkElement>()
                .Where(element=>UI.Identity(element).StartsWith("MayStageSampleWindow:",StringComparison.Ordinal))
                .Select(element=>element.TranslatePoint(new Point(),stageScene).X).DefaultIfEmpty(double.NaN).Min();
            double original=FirstCardX();
            int before=stageOption.SelectedIndex;
            stageOption.SelectedIndex=before==0?1:0;
            await Settle();
            double moved=FirstCardX();
            check("MayStage side selection moves the shared card in the right preview",OpenPreviews().Length==0&&stageScene.Child!=null&&double.IsFinite(original)&&double.IsFinite(moved)&&original!=moved);
            stageOption.SelectedIndex=before;
            var firstSample=stageScene.Child;
            await OpenDesktopPreview("MayStageLivePreviews");
            check("Opening a second MayStage row releases the first example",stageScene.Child!=null&&firstSample is FrameworkElement {Parent:null});
            var live=Find<CheckBox>("Enable live stage previews");
            bool initial=live.IsChecked==true;
            bool saved=app.Store.Load<Settings>("settings").MayStageLivePreviews;
            live.IsChecked=!initial;
            await Settle();
            check("MayStage toggle updates its example without changing the live or stored preference",
                app.Settings.MayStageLivePreviews==initial&&app.Store.Load<Settings>("settings").MayStageLivePreviews==saved&&
                DesktopPreviewText("maystage").Any(text=>text.Split(" · ").Contains(Localization.Text(initial?"Off":"On"))));
            live.IsChecked=initial;
        }

        async Task CheckStartFinderPreviews()
        {
            window.OpenCategory("MayFinder");
            ExpandSection("Left capsule");
            await OpenDesktopPreview("MayFinderLeftSlot");
            var finderChoice=Find<ComboBox>("Left capsule content");
            object? originalSource=finderChoice.SelectedValue;
            string originalLiveSource=app.Settings.MayFinderLeftSlot;
            finderChoice.SelectedValue="Timer";
            await Settle();
            check("MayFinder left capsule renders a draft timer without changing the live preference",
                app.Settings.MayFinderLeftSlot==originalLiveSource&&DesktopPreviewText("mayfinder").Contains("04:59"));
            finderChoice.SelectedValue=originalSource;
            window.OpenCategory("StartMenu");
            ExpandSection("MayBi Start");
            ExpandDisclosures(Find<ScrollViewer>("Settings form viewport"));
            await OpenDesktopPreview("StartSearchEngine");
            var engine=Find<ComboBox>("Start search engine");
            object originalEngine=engine.SelectedItem;
            string originalLiveEngine=app.Settings.StartSearchEngine;
            engine.SelectedItem="Yandex";
            await Settle();
            check("MayBi Start shows the draft engine URL without changing the live engine",
                app.Settings.StartSearchEngine==originalLiveEngine&&DesktopPreviewText("startmenu").Any(text=>text.Contains("https://yandex.ru/search/?text=Plan",StringComparison.Ordinal)));
            engine.SelectedItem=originalEngine;
        }

        async Task CheckInspectorPlacement()
        {
            window.Width=1320;
            window.OpenCategory("MayStage");
            ExpandSection("Stage placement and visibility");
            Click(Find<Button>("preview:MayStageEdge"));
            await Settle();

            var form=Find<ScrollViewer>("Settings form viewport");
            var inspector=Find<Border>("maystage-live-preview");
            var scene=Find<Border>("maystage-preview-scene",inspector);
            var original=scene.Child;
            check("Wide MayStage preview occupies a separate column with one WPF scene",
                inspector.IsVisible&&original!=null&&OpenPreviews().Length==0&&Bounds(form).Right<=Bounds(inspector).Left+1);

            window.Width=650;
            await Settle();
            check("Tight layouts retain the same scene above settings without overlap",
                inspector.IsVisible&&ReferenceEquals(scene.Child,original)&&Bounds(inspector).Bottom<=Bounds(form).Top+1);
            Find<Expander>("section:Stage placement and visibility").IsExpanded=false;
            await Settle();
            check("Collapsing the source section releases its preview",scene.Child==null);

            Rect Bounds(FrameworkElement item)=>item.TransformToAncestor(window).TransformBounds(new Rect(item.RenderSize));
        }

        async Task OpenDesktopPreview(string key)
        {
            Click(Find<Button>("preview:"+key));
            await Settle();
        }

        IEnumerable<string> DesktopPreviewText(string prefix)=>
            Diagnostics.Descendants(Find<Border>(prefix+"-preview-scene")).OfType<TextBlock>().Select(item=>item.Text);

        async Task CheckDraftIsolation()
        {
            window.Width=1100;
            var apply=Find<Button>("Apply changes");
            var discard=Find<Button>("Discard changes");
            if(discard.IsEnabled)Click(discard);
            await Settle();
            check("A clean settings window disables Apply and Discard",!apply.IsEnabled&&!discard.IsEnabled);

            bool originalSeconds=app.Settings.ClockSeconds;
            bool originalDate=app.Settings.ShowDate;
            window.OpenCategory("System");
            ExpandSection("Clock");
            Find<CheckBox>("Show seconds in Status").IsChecked=!originalSeconds;
            window.OpenCategory("Home");
            await Task.Delay(300);
            check("Draft stays unapplied in memory and on disk after navigating and waiting",
                apply.IsEnabled&&discard.IsEnabled&&app.Settings.ClockSeconds==originalSeconds&&
                app.Store.Load<Settings>("settings").ClockSeconds==originalSeconds);

            window.OpenCategory("System");
            ExpandSection("Clock");
            check("Returning to the original section shows the staged value",Find<CheckBox>("Show seconds in Status").IsChecked==!originalSeconds);
            app.Settings.ShowDate=!originalDate;
            app.ChangeSettings();
            check("An unrelated live save does not persist the pending draft",
                app.Store.Load<Settings>("settings") is { } external&&external.ShowDate==!originalDate&&external.ClockSeconds==originalSeconds);

            Click(apply);
            await Settle();
            var applied=app.Store.Load<Settings>("settings");
            check("Apply publishes the draft in memory and on disk while preserving the unrelated live change",
                app.Settings.ClockSeconds==!originalSeconds&&applied.ClockSeconds==!originalSeconds&&
                app.Settings.ShowDate==!originalDate&&applied.ShowDate==!originalDate&&!apply.IsEnabled&&!discard.IsEnabled);

            ExpandSection("Clock");
            Find<CheckBox>("Show seconds in Status").IsChecked=originalSeconds;
            Click(discard);
            await Settle();
            ExpandSection("Clock");
            check("Discard restores the applied value in the form and preserves memory and disk",
                Find<CheckBox>("Show seconds in Status").IsChecked==!originalSeconds&&
                app.Settings.ClockSeconds==!originalSeconds&&app.Store.Load<Settings>("settings").ClockSeconds==!originalSeconds&&
                !apply.IsEnabled&&!discard.IsEnabled);

            var reopened=new SettingsWindow(app){ShowActivated=false};
            try
            {
                reopened.Show();
                reopened.OpenCategory("System");
                ExpandSection("Clock",reopened);
                var seconds=Find<CheckBox>("Show seconds in Status",reopened);
                check("A new Settings window shows the applied value",seconds.IsChecked==!originalSeconds);
                seconds.IsChecked=originalSeconds;
            }
            finally{reopened.Close();}
            check("Closing Settings with a draft leaves the last applied value on disk and in memory",
                app.Settings.ClockSeconds==!originalSeconds&&app.Store.Load<Settings>("settings").ClockSeconds==!originalSeconds);

            app.Settings.ClockSeconds=originalSeconds;
            app.Settings.ShowDate=originalDate;
            app.ChangeSettings();
        }

        T Find<T>(string identity,DependencyObject? root=null) where T:FrameworkElement
            =>Diagnostics.Descendants(root??window).OfType<T>().SingleOrDefault(control=>UI.Identity(control)==identity)
                ??throw new InvalidOperationException($"Could not find {typeof(T).Name} '{identity}' in Settings.");

        static IEnumerable<FrameworkElement> VisibleControls(DependencyObject root)
            =>Diagnostics.Descendants(root).OfType<FrameworkElement>().Where(control=>control.IsVisible&&control.ActualWidth>0&&
                control is Button or Slider or TextBox or ComboBox or CheckBox or ColorField);

        void ExpandSection(string section,SettingsWindow? target=null)
        {
            target??=window;
            target.UpdateLayout();
            var region=Diagnostics.LogicalDescendants(target).OfType<Border>().SingleOrDefault(item=>Equals(item.Tag,section));
            if(region?.Child is Expander disclosure)Diagnostics.ExpandSettingsAncestors(disclosure);
            else if(region!=null)Diagnostics.ExpandSettingsAncestors(region);
            else throw new InvalidOperationException($"Could not find Settings section '{section}'.");
            target.UpdateLayout();
        }

        void ExpandDisclosures(ScrollViewer form)
        {
            window.UpdateLayout();
            var visited=new HashSet<Expander>();
            while(true)
            {
                var closed=Diagnostics.LogicalDescendants((DependencyObject)form.Content).OfType<Expander>()
                    .Where(expander=>expander.IsVisible&&!expander.IsExpanded&&visited.Add(expander)).ToArray();
                if(closed.Length==0)return;
                foreach(var disclosure in closed)disclosure.IsExpanded=true;
                window.UpdateLayout();
            }
        }

        async Task OpenPreview(string key)
        {
            var disclosure=Find<Button>("inline-preview:"+key);
            if(System.Windows.Automation.AutomationProperties.GetItemStatus(disclosure)!=Localization.Text("Expanded"))Click(disclosure);
            await Settle();
        }

        Border[] OpenPreviews()=>Diagnostics.Descendants(window).OfType<Border>()
            .Where(item=>UI.Identity(item)=="Sample only"&&item.IsVisible&&item.Child!=null).ToArray();
        string[] PreviewText()=>OpenPreviews().SelectMany(Diagnostics.Descendants).OfType<TextBlock>().Select(text=>text.Text).ToArray();
        Task Settle()=>window.Dispatcher.InvokeAsync(window.UpdateLayout,DispatcherPriority.ContextIdle).Task;
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
}
