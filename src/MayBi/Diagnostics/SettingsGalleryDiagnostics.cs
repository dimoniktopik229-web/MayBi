using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Renders every Settings category of an isolated profile so layout reviews compare real pages.
internal static class SettingsGalleryDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(Environment.GetCommandLineArgs().Contains("--settings-preview-routing-only"))await CheckCompactPet(app,island,directory,check);
        island.Hide();app.Settings.SettingsMaterial="Solid";
        app.Settings.MayFinderStyle=Environment.GetCommandLineArgs().Contains("--settings-light-theme-check")?"Light":"Dark";
        bool catalogueAudit=Environment.GetCommandLineArgs().Contains("--settings-style-audit-only");
        bool desktopWidgetAudit=Environment.GetCommandLineArgs().Contains("--desktop-widgets-settings-only");
        if(Environment.GetCommandLineArgs().Contains("--settings-focus-only")||desktopWidgetAudit||Environment.GetCommandLineArgs().Contains("--windows-integration-settings-only"))
        {
            app.Settings.UiLanguage="ru";
            Localization.Configure(app.Settings);
        }
        if(catalogueAudit)
        {
            app.Settings.SettingsShowAll=true;
            app.Settings.CustomIslandWidgets=[new CustomWidgetDefinition{Name="Пример виджета",Enabled=false}];
        }
        app.Settings.ReduceMotion=true;app.ChangeSettings();
        if(Environment.GetCommandLineArgs().Contains("--settings-accessibility-check")){app.Settings.AccessibilityTextScale=1.5;app.Settings.AccessibilityHighContrast=true;Accessibility.Configure(app.Settings);}
        if(Environment.GetCommandLineArgs().Contains("--settings-illustrated-editors-only"))
        {
            await CheckIllustratedEditors(app,directory,check);
            return;
        }
        using var wallpaperFixture=catalogueAudit?WallpaperDiagnostics.CreateSettingsPreviewFixture(app,directory):null;
        var window=new SettingsWindow(app){Width=1000,Height=750,ShowActivated=false};
        if(wallpaperFixture!=null)window.UseWallpaperDiagnostics(wallpaperFixture);
        window.Show();await Task.Delay(300);
        if(Environment.GetCommandLineArgs().Any(flag=>flag is "--settings-focus-only" or "--settings-navigation-check"))
        {
            try
            {
                foreach(var id in SettingsWindow.SidebarDestinations())
                {
                    window.OpenCategory(id);
                    await Task.Delay(110);window.UpdateLayout();
                    check("Sidebar destination "+id,Diagnostics.CurrentSettingsCategory(window)==id);
                    if(id is "Home" or "Cursors" or "ActivityCapsules" or "MayDock" or "FrameGlow" or "Appearance" or "Colors" or "StartMenu" or "Wallpapers" or "SettingsWindowAppearance")
                        Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,id+".png"));
                    if(id=="Appearance")
                    {
                        // The lens rows open with their example in the preview rail.
                        var lens=Diagnostics.Descendants(window).OfType<Expander>().FirstOrDefault(e=>Diagnostics.Descendants(e).OfType<FrameworkElement>().Any(f=>AutomationProperties.GetAutomationId(f)=="appearance-row:lens"));
                        if(lens!=null){lens.IsExpanded=true;await Task.Delay(150);window.UpdateLayout();lens.BringIntoView();}
                        typeof(SettingsWindow).GetMethod("SelectAppearanceRow",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)?.Invoke(window,new object[]{"lens"});
                        await Task.Delay(1500);window.UpdateLayout();
                        Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"Appearance-lens.png"));
                    }
                    if(id!="MayDock")continue;
                    if(Diagnostics.Descendants(window).OfType<ArcDial>().FirstOrDefault() is {} dial)
                    {
                        dial.BringIntoView();await Task.Delay(150);window.UpdateLayout();
                        Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"dock-dials.png"));
                    }
                    for(int i=0;i<4;i++)
                    {
                        var tab=Diagnostics.Descendants(window).OfType<Button>().SingleOrDefault(b=>AutomationProperties.GetAutomationId(b)=="maydock-tab-"+i);
                        tab?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(90);window.UpdateLayout();
                        check("Dock tab "+i,tab is {IsVisible:true} && AutomationProperties.GetItemStatus(tab)==Localization.Text("Selected"));
                        Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"dock-"+i+".png"));
                    }
                }
            }
            finally{window.Close();}
            return;
        }
        if(desktopWidgetAudit)
        {
            try{await CheckDesktopWidgets(window,app,directory,check);}
            finally{window.Close();}
            return;
        }
        if(catalogueAudit)
        {
            try { await SettingsStyleAuditDiagnostics.Run(window,directory,check); }
            finally { window.Close(); }
            return;
        }
        var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var navigation=Diagnostics.Descendants(window).OfType<StackPanel>().Single(panel=>UI.Identity(panel)=="Settings navigation");
        check("Settings navigation has the catalogue before Home",
            navigation.Children.OfType<Button>().Select(button=>UI.Identity(button))
                .SequenceEqual(new[]{"All sections","Start here"}));
        var buttons=(System.Collections.Generic.Dictionary<string,Button>)typeof(SettingsWindow).GetField("navigationButtons",flags)!.GetValue(window)!;
        Button Nav(string id)=>buttons[id];
        var catalogueButton=navigation.Children.OfType<Button>().First();
        var catalogue=(ScrollViewer)typeof(SettingsWindow).GetField("catalogueViewport",flags)!.GetValue(window)!;
        var catalogueColumns=((Grid)catalogue.Content).Children.OfType<StackPanel>().ToArray();
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var groupTitles=catalogueColumns.Select(column=>column.Children.OfType<Border>()
            .Select(header=>((TextBlock)header.Child).Text).ToArray()).ToArray();
        check("Desktop and Start share a column, Application and Assistant share a column",
            groupTitles.Length==3 && groupTitles[0].SequenceEqual(new[]{"Desktop","Start and launch"}.Select(group=>Localization.Text(group).ToUpperInvariant()))
            && groupTitles[1].SequenceEqual(new[]{"Application","Assistant"}.Select(group=>Localization.Text(group).ToUpperInvariant()))
            && groupTitles[2].SequenceEqual(new[]{Localization.Text("Island and widgets").ToUpperInvariant()}));
        check("Settings catalogue registers every category exactly once",
            buttons.Keys.Order().SequenceEqual(SettingsWindow.AuditCategories.Select(category=>category.Id).Order()));
        check("The catalogue starts closed",!catalogue.IsVisible);
        Click(catalogueButton);window.UpdateLayout();
        check("All sections opens the catalogue below the toolbar",catalogue.IsVisible
            && catalogue.TransformToAncestor(window).Transform(new Point()).Y>navigation.TransformToAncestor(window).Transform(new Point()).Y+navigation.ActualHeight);
        Click(Nav("StartMenu"));window.UpdateLayout();
        check("A catalogue item navigates to the real Settings page and closes the catalogue",
            Diagnostics.CurrentSettingsCategory(window)=="StartMenu" && !catalogue.IsVisible);
        Click(Nav("Home"));window.UpdateLayout();
        var quickSetup=Diagnostics.Descendants(window).OfType<Button>().Single(b=>UI.Identity(b)=="Run quick setup");
        static double Luminance(Brush brush)
        {
            if(brush is not SolidColorBrush solid)return 0;
            static double Linear(byte value){double v=value/255d;return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);}
            return .2126*Linear(solid.Color.R)+.7152*Linear(solid.Color.G)+.0722*Linear(solid.Color.B);
        }
        double ink=Luminance(quickSetup.Foreground),fill=Luminance(quickSetup.Background);
        check("Home quick setup retains readable action text",(Math.Max(ink,fill)+.05)/(Math.Min(ink,fill)+.05)>=4.5);
        check("Home quick setup uses an outlined button",quickSetup.BorderThickness.Left>=1&&quickSetup.BorderBrush!=null);
        var showAll=Diagnostics.Descendants(window).OfType<CheckBox>().Single(box=>UI.Identity(box)=="Show all settings");
        var savedShowAll=showAll.IsChecked;
        showAll.IsChecked=true;
        window.UpdateLayout();
        var track=showAll.Template.FindName("Track",showAll) as Border;
        check("Settings detail switch paints its checked state in the Settings palette",
            track?.Background is SolidColorBrush active&&SettingsTheme.NeutralAccent is SolidColorBrush expected&&active.Color==expected.Color);
        showAll.IsChecked=savedShowAll;
        var searchField=Diagnostics.Descendants(window).OfType<TextBox>().Single(field=>UI.Identity(field)=="Search settings");
        Click(catalogueButton);
        searchField.Text=Localization.Text("Wallpapers");await Task.Delay(50);
        // ApplyMaterial themes the whole Settings window after the search host was built.
        // Assert the final border paint; the source brush alone cannot catch recoloring.
        MayFinderAppearance.Apply(window);window.UpdateLayout();
        var searchResults=Diagnostics.Descendants(window).OfType<Border>().Single(border=>UI.Identity(border)=="Settings search results");
        check("Settings search overlay stays opaque after whole-window theming",searchResults.IsVisible && searchResults.Background is SolidColorBrush floating&&floating.Color.A==255);
        check("The localized search replaces the catalogue and opens the matching category first",
            !catalogue.IsVisible && Diagnostics.Descendants(searchResults).OfType<Button>().First().Content is StackPanel labels
            && labels.Children.OfType<TextBlock>().First().Text==Localization.Text("Wallpapers"));
        Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"settings-search-opaque.png"));
        Click(Diagnostics.Descendants(searchResults).OfType<Button>().First());window.UpdateLayout();
        check("A localized category search result routes through native Settings",Diagnostics.CurrentSettingsCategory(window)=="Wallpapers"&&!searchResults.IsVisible);
        var navigate=typeof(SettingsWindow).GetMethod("Navigate",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var categories=(System.Collections.IEnumerable)typeof(SettingsWindow).GetField("SettingsCategories",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null)!;
        // Freeze monitor containment so tall full-page captures are not clipped to the screen.
        var fitting=typeof(SettingsWindow).GetField("fittingBounds",BindingFlags.Instance|BindingFlags.NonPublic)!;fitting.SetValue(window,true);window.MaxHeight=double.PositiveInfinity;
        try
        {
            await CheckWindowsIntegration(window,app,directory,check);
            if(Environment.GetCommandLineArgs().Contains("--windows-integration-settings-only"))return;
            await CheckContextualRail(app,window,directory,check);
            if(Environment.GetCommandLineArgs().Contains("--settings-preview-routing-only"))return;
            await CheckHomeAndCatalogue(app,window,directory,check);
            await CheckWorkspace(app,window,directory,check);
            if(Environment.GetCommandLineArgs().Contains("--settings-interactive-check"))
            {
                window.OpenCategory("StartMenu");await Task.Delay(200);File.WriteAllText(Path.Combine(directory,"interactive-ready.txt"),"Isolated synthetic Settings window ready.");
                for(int i=0;i<600&&window.IsVisible;i++)await Task.Delay(1000);return;
            }
            foreach(var category in categories)
            {
                string id=(string)category.GetType().GetProperty("Id")!.GetValue(category)!;
                navigate.Invoke(window,new object[]{id});await Task.Delay(120);window.UpdateLayout();
                check($"Catalogue selection follows the active page {id}",
                    AutomationProperties.GetItemStatus(Nav(id))==Localization.Text("Current section"));
                Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"settings-page-"+id+".png"));
                if(id is "Appearance" or "Audio")
                {
                    var modes=(System.Collections.Generic.Dictionary<string,Button>)typeof(SettingsWindow).GetField("previewModeButtons",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(window)!;
                    check("Settings preview mode captions fit their compact buttons in "+id,modes.Values.All(b=>b.Content is TextBlock caption && caption.TextWrapping==TextWrapping.Wrap && caption.TextTrimming==TextTrimming.None && caption.ActualWidth<=b.ActualWidth+.5 && caption.ActualHeight<=b.ActualHeight+.5));
                    string activeMode=(string)typeof(SettingsWindow).GetField("previewMode",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(window)!;
                    var selected=modes[activeMode];
                    double selectedInk=Luminance(((TextBlock)selected.Content).Foreground),selectedFill=Luminance(selected.Background);
                    check("Selected preview mode remains legible in "+id,(Math.Max(selectedInk,selectedFill)+.05)/(Math.Min(selectedInk,selectedFill)+.05)>=4.5);
                }
                typeof(SettingsWindow).GetMethod("SetShowAllSettings",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(window,new object[]{true});await Task.Delay(30);window.UpdateLayout();
                var page=(FrameworkElement)typeof(SettingsWindow).GetField("page",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(window)!;
                Save(page,page.ActualWidth,page.ActualHeight,Path.Combine(directory,"settings-form-"+id+".png"),true);
                var form=Diagnostics.Descendants(window).OfType<ScrollViewer>().Single(v=>UI.Identity(v)=="Settings form viewport");var origin=page.TransformToAncestor(form).Transform(new Point());
                check($"Settings gallery {id}: page {origin.X:0}+{page.ActualWidth:0}+{page.Margin.Right:0} within viewport {form.ViewportWidth:0} of {form.ActualWidth:0}",origin.X+page.ActualWidth<=form.ViewportWidth+.5);
            }
            foreach(var size in new[]{(960d,720d),(1440d,900d),(660d,700d),(660d,420d)})
            {
                window.Width=size.Item1;window.Height=size.Item2;await Task.Delay(120);navigate.Invoke(window,new object[]{"Appearance"});await Task.Delay(80);window.UpdateLayout();
                Click(catalogueButton);window.UpdateLayout();
                Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,$"settings-catalogue-{size.Item1:0}x{size.Item2:0}.png"));
                var narrowPage=(FrameworkElement)typeof(SettingsWindow).GetField("page",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(window)!;
                var bounds=catalogue.TransformToAncestor(window).TransformBounds(new Rect(catalogue.RenderSize));
                check($"Catalogue fits a {size.Item1:0}×{size.Item2:0} window",
                    Math.Abs(window.ActualWidth-size.Item1)<1 && catalogue.IsVisible
                    && bounds.Left>=0 && bounds.Right<=window.ActualWidth && bounds.Bottom<window.ActualHeight
                    && narrowPage.ActualWidth>0 && catalogueColumns.All(column=>column.ActualWidth>100));
                if(size.Item2==420)check("A short window scrolls the complete catalogue",catalogue.ScrollableHeight>0);
                Click(Nav("Home"));window.UpdateLayout();
                Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,$"settings-home-{size.Item1:0}x{size.Item2:0}.png"));
            }
            typeof(SettingsWindow).GetMethod("SetShowAllSettings",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(window,new object[]{false});window.Width=1000;window.Height=750;await Task.Delay(80);
            var settingsPage=(Panel)typeof(SettingsWindow).GetField("page",flags)!.GetValue(window)!;
            string[] Sections()=>SettingsWindow.SettingTree(settingsPage).OfType<Border>()
                .Where(b=>b.Tag is string id && b.Child is Expander expander && AutomationProperties.GetAutomationId(expander)=="section:"+id)
                .Select(b=>(string)b.Tag).ToArray();
            navigate.Invoke(window,new object[]{"StartMenu"});window.UpdateLayout();
            check("Start settings retain monitoring, launcher and search phrases",Sections().SequenceEqual(new[]{"Start monitoring","MayBi Start","Search phrases"}));
            navigate.Invoke(window,new object[]{"Appearance"});window.UpdateLayout();
            string[] appearanceEssentials={"Theme","Shape","Color & material","Appearance packs"};
            check("Essentials: appearance retains theme, shape, colors, packs and character",Sections().SequenceEqual(appearanceEssentials));
            check("Essentials: detailed pages stay in the catalogue",Nav("Motion").Visibility==Visibility.Visible && Nav("Controls").Visibility==Visibility.Visible && Nav("Appearance").Visibility==Visibility.Visible);
            check("Essentials: the toolbar offers every setting",Diagnostics.Descendants(window).OfType<CheckBox>().Any(b=>UI.Identity(b)=="Show all settings"&&b.IsVisible));
            navigate.Invoke(window,new object[]{"Content"});window.UpdateLayout();
            check("Essentials: clipboard capture stays reachable from widgets",Sections().Contains("Clipboard history"));
            var open=typeof(SettingsWindow).GetMethod("OpenSettingsSearchResult",flags)!;
            open.Invoke(window,new object[]{new SettingsSearchItem("Quiet hours","Notifications","Quiet hours and snooze","illustrated-control:quiet","quiet")});
            await window.Dispatcher.InvokeAsync(window.UpdateLayout,System.Windows.Threading.DispatcherPriority.Loaded);
            check("Essentials: search opens a detailed section directly",Diagnostics.Descendants(settingsPage)
                .OfType<Expander>().Any(expander=>UI.Identity(expander)=="section:Quiet hours and snooze"&&expander.IsExpanded&&expander.IsVisible));
            navigate.Invoke(window,new object[]{"Appearance"});window.UpdateLayout();
            check("Essentials: leaving a search result restores appearance groups",Sections().SequenceEqual(appearanceEssentials));
            var draft=(Settings)typeof(SettingsWindow).GetProperty("Draft",flags)!.GetValue(window)!;
            typeof(SettingsWindow).GetMethod("SetShowAllSettings",flags)!.Invoke(window,new object[]{true});window.UpdateLayout();
            check("Show all: every Look & colors section returns in the draft",Sections().Contains("Typography") && Sections().Contains("Surface") && Nav("Motion").Visibility==Visibility.Visible && draft.SettingsShowAll);
            typeof(SettingsWindow).GetMethod("SetShowAllSettings",flags)!.Invoke(window,new object[]{false});window.UpdateLayout();
            check("Show essentials only restores appearance groups in the draft",Sections().SequenceEqual(appearanceEssentials) && !draft.SettingsShowAll);
            var commit=typeof(SettingsWindow).GetMethod("CommitSettings",flags)!;
            string file=Path.Combine(app.Store.DirectoryPath,"settings.json");
            var json=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!;json["DiagnosticUnknownField"]="retained";File.WriteAllText(file,json.ToJsonString());
            string oldColor=app.Settings.Background;draft.Background="#182028";
            typeof(SettingsWindow).GetMethod("Save",flags)!.Invoke(window,null);await Task.Delay(350);
            check("Settings edits stay in the draft before Apply",app.Settings.Background==oldColor&&app.Store.Load<Settings>("settings").Background==oldColor);
            commit.Invoke(window,null);
            check("Apply persists values and preserves unknown fields",app.Store.Load<Settings>("settings").Background=="#182028"&&System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!["DiagnosticUnknownField"]?.ToString()=="retained");
            typeof(SettingsWindow).GetMethod("UndoSettings",flags)!.Invoke(window,null);
            check("Undo stages original appearance until Apply",draft.Background==oldColor&&app.Store.Load<Settings>("settings").Background=="#182028");
            commit.Invoke(window,null);
            check("Apply after Undo persists original appearance",app.Store.Load<Settings>("settings").Background==oldColor);
            draft.Background="#25221E";typeof(SettingsWindow).GetMethod("Save",flags)!.Invoke(window,null);
            using(var locked=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.None))
            {commit.Invoke(window,null);check("Write failure shows Retry save and retains the draft",!app.SettingsSaveSucceeded&&draft.Background=="#25221E"&&Diagnostics.Descendants(window).OfType<Button>().Any(b=>UI.Identity(b)=="Retry save"&&b.IsVisible));}
            commit.Invoke(window,null);check("Retry save persists after write failure",app.SettingsSaveSucceeded&&app.Store.Load<Settings>("settings").Background=="#25221E");
            foreach(string id in new[]{"Motion","Controls","Clipboard","System"}){navigate.Invoke(window,new object[]{id});window.UpdateLayout();check("Explicit detailed category has content without changing global detail: "+id,settingsPage.Children.Count>0&&!app.Settings.SettingsShowAll);}
            window.Width=760;window.Height=300;navigate.Invoke(window,new object[]{"StartMenu"});await Task.Delay(100);Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"settings-minimum-760x300.png"));
            var minimumForm=Diagnostics.Descendants(window).OfType<ScrollViewer>().Single(v=>UI.Identity(v)=="Settings form viewport");
            check("Minimum window retains a usable form with large text and save actions",minimumForm.ActualHeight>=64);
            navigate.Invoke(window,new object[]{"Home"});await Task.Delay(50);Nav("Home").Focus();
            var key=new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(window),0,System.Windows.Input.Key.Left){RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent};
            Nav("Home").RaiseEvent(key);await Task.Delay(50);
            check("Toolbar arrow navigation preserves the active category",key.Handled&&Diagnostics.CurrentSettingsCategory(window)=="Home");

        }
        finally{fitting.SetValue(window,false);window.Close();}
    }

    private static async Task CheckDesktopWidgets(SettingsWindow window,App app,string directory,Action<string,bool> check)
    {
        window.OpenCategory("WidgetBuilder");
        await Task.Delay(220);
        window.UpdateLayout();
        var toggles=Diagnostics.LogicalDescendants(window).OfType<CheckBox>().ToArray();
        var starters=toggles.Where(toggle=>UI.Identity(toggle).StartsWith("desktop-widget-starter:",StringComparison.Ordinal)).ToArray();
        check("Desktop Widgets opens five rendered starter choices",starters.Length==5&&starters.Any(toggle=>toggle.IsVisible));
        check("Desktop Widgets offers controls for CPU, memory, GPU, network and disk activity",
            new[]{"cpu","ram","gpu","network","disk-activity"}.All(id=>toggles.Any(toggle=>UI.Identity(toggle)=="desktop-monitor:"+id)));
        bool EditorVisible()=>Diagnostics.Descendants(window).OfType<Border>().Any(border=>UI.Identity(border)=="settings-editor"&&border.IsVisible);
        check("The desktop widget overview reserves the full width for its preview and presets",!EditorVisible());
        Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"desktop-widgets.png"));
        var system=starters.SingleOrDefault(toggle=>UI.Identity(toggle)=="desktop-widget-starter:system");
        if(system!=null)
        {
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var draft=(Settings)typeof(SettingsWindow).GetProperty("Draft",flags)!.GetValue(window)!;
            int before=app.Settings.CustomIslandWidgets.Count;
            system.IsChecked=true;
            system.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            window.UpdateLayout();
            check("Enabling a starter stages it for Apply",SettingsWindow.FindDesktopStarter(draft,"system")?.Enabled==true&&
                app.Settings.CustomIslandWidgets.Count==before);
            check("Selecting a starter opens its editor",EditorVisible());
            typeof(SettingsWindow).GetMethod("DiscardSettingsDraft",flags)!.Invoke(window,null);
        }
        window.Width=760;
        await Task.Delay(220);
        window.UpdateLayout();
        Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"desktop-widgets-narrow.png"));
    }

    private static async Task CheckWindowsIntegration(SettingsWindow window,App app,string directory,Action<string,bool> check)
    {
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        async Task Settle()
        {
            window.UpdateLayout();
            await window.Dispatcher.InvokeAsync(window.UpdateLayout,System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
        static string Id(DependencyObject node)=>AutomationProperties.GetAutomationId(node);
        var page=(Panel)typeof(SettingsWindow).GetField("page",flags)!.GetValue(window)!;
        var catalogue=(ScrollViewer)typeof(SettingsWindow).GetField("catalogueViewport",flags)!.GetValue(window)!;
        var navigation=(System.Collections.Generic.Dictionary<string,Button>)typeof(SettingsWindow).GetField("navigationButtons",flags)!.GetValue(window)!;
        if(!navigation.TryGetValue("WindowsIntegration",out var entry))
        {
            check("Windows integration is its own category directly below Application",false);
            return;
        }
        check("Windows integration is its own category directly below Application",entry.Parent==navigation["Application"].Parent&&
            entry.Parent is Panel group&&group.Children.IndexOf(entry)==group.Children.IndexOf(navigation["Application"])+1);
        var old=app.Settings.ExplorerReplacementEnabled;
        var draft=(Settings)typeof(SettingsWindow).GetProperty("Draft",flags)!.GetValue(window)!;
        window.OpenCategory("Application");await Settle();
        check("Application no longer creates the same Windows controls",!SettingsWindow.SettingTree(page)
            .Any(element=>Id(element)=="general-control:explorerReplacement"));
        window.OpenSettingsSearchResult(new("File Explorer","Application","Windows integration","general-control:explorerReplacement",""));
        await Settle();
        var rail=Diagnostics.Descendants(window).OfType<Border>().FirstOrDefault(border=>Id(border)=="windowsintegration-preview-scene");
        var editor=Diagnostics.Descendants(window).OfType<CheckBox>().FirstOrDefault(box=>Id(box)=="general-control:explorerReplacement");
        check("Legacy Application deep link opens the file manager editor and preview",Diagnostics.CurrentSettingsCategory(window)=="WindowsIntegration"&&
            editor?.IsVisible==true&&rail?.Child!=null);
        if(editor==null||rail==null)return;
        check("File manager provider selector stages the three supported handlers",
            SettingsWindow.SettingTree(page).OfType<ComboBox>().Any(choice=>Id(choice)=="file-manager-provider" &&
                choice.Items.OfType<ComboBoxItem>().Select(item=>item.Tag?.ToString()).SequenceEqual(new[]{"MayFiles","Files","Explorer"})));
        var controls=new[]{"explorerReplacement","explorerReplacementRestore","windowsTaskbars","windowsTaskbarModifiers","windowsTaskbarKey",
            "windowsTaskbarToggle","windowsTaskbarRestore","dockTaskbar","desktopContextMenu","winStart","volumeKeys",
            "mediaRegistration","mediaDefaults","mediaExpanded","mediaPinned","mediaAutoPlay"};
        var available=SettingsWindow.SettingTree(page).Select(Id).ToHashSet();
        check("All Windows options have one stable control route in the dedicated category",controls.All(id=>available.Contains("general-control:"+id)));
        check("All six Windows appearance entries have dedicated controls and search results",
            WindhawkCatalog.Entries.Length==6&&WindhawkCatalog.Entries.All(mod=>
                available.Contains("general-control:"+mod.ModId)&&SettingsWindow.AuditSearchIndex().Any(item=>
                    item.Category=="WindowsIntegration"&&item.Control=="general-control:"+mod.ModId)));
        check("Author references and working Windows appearance controls have distinct actions",
            new[]{"file-operation-styler"}.All(id=>
                SettingsWindow.SettingTree(page).OfType<Button>().Any(button=>Id(button)=="general-control:"+id))&&
            new[]{"invisible-borders","macos-minimize-animation","explorer-steam-games","modern-run-dialog-ui","windows-11-settings-styler"}.All(id=>
                SettingsWindow.SettingTree(page).OfType<CheckBox>().Any(box=>Id(box)=="general-control:"+id)));
        check("Native Windows Run exposes author choices and a separate live preview action",
            new[]{"native-run-dialog-layout","native-run-dialog-theme","native-run-dialog-width","native-run-dialog-preview"}
                .All(available.Contains)&&SettingsWindow.SettingTree(page).OfType<Button>()
                .Any(button=>Id(button)=="native-run-dialog-preview"&&!button.IsEnabled));
        check("Windows Explorer live recovery actions are disabled in the isolated fixture",
            SettingsWindow.SettingTree(page).OfType<Button>().Where(button=>Id(button) is "general-control:explorerReplacementRestore" or
                "general-control:windowsTaskbarToggle" or "general-control:windowsTaskbarRestore" or "general-control:mediaDefaults")
                .All(button=>!button.IsEnabled));
        string[] Texts()=>Diagnostics.Descendants(rail).OfType<TextBlock>().Select(label=>label.Text).ToArray();
        var before=Texts();
        editor.IsChecked=!old;
        await Settle();
        check("Explorer toggle stages integration while leaving the installed preference unchanged",draft.ExplorerReplacementEnabled!=old&&
            app.Settings.ExplorerReplacementEnabled==old);
        var explorerStatus=Diagnostics.Descendants(window).OfType<TextBlock>()
            .Single(text=>Id(text)=="general-explorer-replacement-status");
        check("Explorer explains that its registration is disabled in diagnostics",
            explorerStatus.Text==Localization.Text("File Explorer registration is disabled in diagnostics."));
        bool capture=Environment.GetCommandLineArgs().Contains("--windows-integration-settings-only");
        if(capture)
            foreach(var (width,height) in new[]{(900d,760d),(660d,700d)})
            {
                window.Width=width;window.Height=height;await Settle();
                check($"Windows integration keeps the provider preview beside the editor at {width:0} DIP",
                    rail.IsVisible&&editor.IsVisible&&rail.TransformToAncestor(window).TransformBounds(new Rect(rail.RenderSize)).Right
                        <=editor.TransformToAncestor(window).TransformBounds(new Rect(editor.RenderSize)).Left);
                var provider=SettingsWindow.SettingTree(page).OfType<ComboBox>().Single(item=>Id(item)=="file-manager-provider");
                check($"File manager selector fits the editor at {width:0} DIP",
                    provider.ActualWidth>0&&provider.IsVisible&&provider.TransformToAncestor(window)
                        .TransformBounds(new Rect(provider.RenderSize)).Right<=window.ActualWidth);
                Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,$"windows-integration-explorer-{width:0}.png"));
            }
        window.Width=1000;window.Height=750;
        typeof(SettingsWindow).GetMethod("DiscardSettingsDraft",flags)!.Invoke(window,null);
        await Settle();
        check("Cancel restores the saved Windows integration value and its comparison",draft.ExplorerReplacementEnabled==old&&
            app.Settings.ExplorerReplacementEnabled==old&&before.SequenceEqual(Texts()));
        check("File manager comparison exposes a real launch action for every provider",
            new[]{"MayFiles","Files","Explorer"}.All(provider=>SettingsWindow.SettingTree(rail).OfType<Button>()
                .Any(button=>Id(button)=="file-manager-live-preview:"+provider)));
        var desktopMenu=SettingsWindow.AuditSearchIndex().First(item=>item.Control=="general-control:desktopContextMenu");
        window.OpenSettingsSearchResult(desktopMenu);
        await Settle();
        var actualMenu=SettingsWindow.SettingTree(rail).OfType<Menu>()
            .SingleOrDefault(menu=>Id(menu)=="desktop-menu-inline-maybi");
        var windowsMenuCapture=SettingsWindow.SettingTree(rail).OfType<Image>()
            .SingleOrDefault(image=>Id(image)=="desktop-menu-capture-windows");
        var desktopViewport=Diagnostics.Descendants(window).OfType<ScrollViewer>()
            .Single(view=>Id(view)=="preview-content-viewport");
        check("Desktop preview shows the Windows capture and real MayBi menu side by side without opening a popup",
            windowsMenuCapture?.Source!=null&&windowsMenuCapture.IsVisible&&actualMenu?.IsVisible==true&&
            windowsMenuCapture.TranslatePoint(new Point(),rail).X<actualMenu.TranslatePoint(new Point(),rail).X&&
            actualMenu.Items.OfType<MenuItem>().Any(item=>Id(item)=="desktop-menu-view"&&item.HasItems)&&
            actualMenu.Items.OfType<MenuItem>().Any(item=>Id(item)=="desktop-menu-new"&&item.HasItems));
        check("Both desktop menus fit the default preview without scrolling",
            windowsMenuCapture!=null&&actualMenu!=null&&
            windowsMenuCapture.TranslatePoint(new Point(0,windowsMenuCapture.ActualHeight),desktopViewport).Y<=desktopViewport.ActualHeight&&
            actualMenu.TranslatePoint(new Point(0,actualMenu.ActualHeight),desktopViewport).Y<=desktopViewport.ActualHeight);
        if(capture)Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"windows-integration-desktop-menus.png"));
        if(actualMenu!=null)
        {
            var refresh=actualMenu.Items.OfType<MenuItem>().Single(item=>Id(item)=="desktop-menu-refresh");
            refresh.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await Settle();
            check("Desktop preview command is simulated without changing the saved desktop handler",
                actualMenu.IsVisible&&Texts().Any(text=>text.Contains(Localization.Text("Refresh desktop")))&&
                draft.DesktopContextMenuEnabled==app.Settings.DesktopContextMenuEnabled);
        }
        window.OpenSettingsSearchResult(new("Volume keys","Audio","Live feedback","Use MayBi for standard volume keys",""));
        await Settle();
        check("Legacy Audio deep link opens the volume replacement control",
            Diagnostics.CurrentSettingsCategory(window)=="WindowsIntegration"&&Diagnostics.Descendants(window).OfType<CheckBox>()
                .Any(box=>box.IsVisible&&Id(box)=="general-control:volumeKeys"));
        var volume=Diagnostics.Descendants(window).OfType<CheckBox>().Single(box=>Id(box)=="general-control:volumeKeys");
        bool installedVolume=app.Settings.ReplaceSystemVolumeKeys;
        var originalVolume=Texts();
        volume.IsChecked=!installedVolume;
        await Settle();
        check("The volume key comparison follows the staged preference",draft.ReplaceSystemVolumeKeys!=installedVolume&&
            app.Settings.ReplaceSystemVolumeKeys==installedVolume&&!originalVolume.SequenceEqual(Texts()));
        if(capture)Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"windows-integration-volume.png"));
        typeof(SettingsWindow).GetMethod("DiscardSettingsDraft",flags)!.Invoke(window,null);
        var originalTaskbars=SettingsWindow.AuditSearchIndex().First(item=>item.Control=="general-control:windowsTaskbars");
        window.OpenSettingsSearchResult(originalTaskbars);
        await Settle();
        check("The Windows taskbar comparison has a separate current-state preview lane",
            SettingsWindow.SettingTree(rail).Any(element=>Id(element)=="windows-taskbar-current-preview"));
        window.OpenSettingsSearchResult(new("Shortcut","MayDock","Original Windows taskbars","Windows taskbar shortcut key",""));
        await Settle();
        var shortcut=Diagnostics.Descendants(window).OfType<ComboBox>()
            .SingleOrDefault(box=>Id(box)=="general-control:windowsTaskbarKey");
        check("Legacy MayDock link opens the actual taskbar recovery shortcut control",
            Diagnostics.CurrentSettingsCategory(window)=="WindowsIntegration"&&shortcut?.IsVisible==true);
        if(shortcut!=null)
        {
            string oldKey=app.Settings.WindowsTaskbarHotkeyKey;
            int next=shortcut.SelectedIndex==0?1:0;
            var beforeShortcut=Texts();
            shortcut.SelectedIndex=next;await Settle();
            check("The taskbar recovery shortcut updates the comparison without registering a live key",
                draft.WindowsTaskbarHotkeyKey!=oldKey&&app.Settings.WindowsTaskbarHotkeyKey==oldKey&&!beforeShortcut.SequenceEqual(Texts()));
            if(capture)Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"windows-integration-taskbar.png"));
            typeof(SettingsWindow).GetMethod("DiscardSettingsDraft",flags)!.Invoke(window,null);
        }
        window.OpenSettingsSearchResult(new("Windows key","StartMenu","MayBi Start","StartMenuWinKey",""));
        await Settle();
        check("Legacy Start deep link opens the Windows key integration toggle",
            Diagnostics.CurrentSettingsCategory(window)=="WindowsIntegration"&&Diagnostics.Descendants(window).OfType<CheckBox>()
                .Any(box=>box.IsVisible&&Id(box)=="general-control:winStart"));
        if(capture)Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"windows-integration-start.png"));

        var animation=SettingsWindow.AuditSearchIndex().First(item=>
            item.Category=="WindowsIntegration"&&item.Control=="general-control:macos-minimize-animation");
        window.OpenSettingsSearchResult(animation);
        await Settle();
        check("Animation search opens the same genie renderer used by MayDock",
            SettingsWindow.SettingTree(window).OfType<DockGeniePreview>().Any(element=>Id(element)=="maydock-genie-preview"));
        if(capture)Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"windows-integration-genie.png"));
        var fileStyle=SettingsWindow.AuditSearchIndex().First(item=>item.Control=="general-control:file-operation-styler");
        bool savedFileStyle=app.Settings.MayFilesOperationStyleEnabled;
        window.OpenSettingsSearchResult(fileStyle);
        await Settle();
        var fileStyleToggle=Diagnostics.Descendants(window).OfType<CheckBox>().FirstOrDefault(box=>box.IsVisible&&Id(box)=="mayfiles-operation-style");
        if(fileStyleToggle!=null)fileStyleToggle.IsChecked=!savedFileStyle;
        await Settle();
        check("MayFiles progress style opens its own preview and stages without writing to the live profile",
            fileStyleToggle!=null&&draft.MayFilesOperationStyleEnabled!=savedFileStyle&&app.Settings.MayFilesOperationStyleEnabled==savedFileStyle&&
            SettingsWindow.SettingTree(window).Any(element=>Id(element)=="mayfiles-operation-progress-preview"));
        check("Author file-operation preview has a separate action and draft options",
            SettingsWindow.SettingTree(window).OfType<Button>().Any(button=>Id(button)==fileStyle.Control&&
                button.IsEnabled==FileOperationPreviewSession.IsAvailable)&&
            SettingsWindow.SettingTree(window).Any(element=>Id(element)=="file-operation-customization.preset"));
        if(capture)Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"windows-integration-mayfiles-progress.png"));
        typeof(SettingsWindow).GetMethod("DiscardSettingsDraft",flags)!.Invoke(window,null);
        var settingsStyle=SettingsWindow.AuditSearchIndex().First(item=>item.Control=="general-control:windows-11-settings-styler");
        window.OpenSettingsSearchResult(settingsStyle);
        await Settle();
        check("System Settings styling opens its author preview with a theme picker and a toggle that stays off in diagnostics",
            SettingsWindow.SettingTree(window).Any(element=>Id(element)=="windhawk-author-preview:windows-11-settings-styler")&&
            SettingsWindow.SettingTree(window).OfType<ComboBox>().Any(choice=>
                Id(choice)=="windows-settings-styler-author-theme"&&choice.Items.Count==9)&&
            SettingsWindow.SettingTree(window).OfType<ComboBox>().Any(choice=>
                Id(choice)=="windows-settings-styler-theme"&&choice.Items.Count==9)&&
            SettingsWindow.SettingTree(window).OfType<CheckBox>().Any(box=>
                Id(box)==settingsStyle.Control&&!box.IsEnabled));

        var steamStyle=SettingsWindow.AuditSearchIndex().First(item=>item.Control=="general-control:explorer-steam-games");
        window.OpenSettingsSearchResult(steamStyle);
        await Settle();
        var steamToggle=Diagnostics.Descendants(window).OfType<CheckBox>().FirstOrDefault(box=>box.IsVisible&&Id(box)==steamStyle.Control);
        if(steamToggle!=null)steamToggle.IsChecked=!app.Settings.SteamExplorerEnabled;
        await Settle();
        check("Steam navigation settings stage the user choice and show the matching preview",
            steamToggle!=null&&draft.SteamExplorerEnabled!=app.Settings.SteamExplorerEnabled&&
            SettingsWindow.SettingTree(window).Any(element=>Id(element)=="steam-explorer-layout"));
        typeof(SettingsWindow).GetMethod("DiscardSettingsDraft",flags)!.Invoke(window,null);

        var clearance=SettingsWindow.AuditSearchIndex().First(item=>item.Category=="MayDock"&&item.Section=="MayDock"&&
            item.Control=="Keep clear of Windows taskbar");
        window.OpenSettingsSearchResult(clearance);
        await Settle();
        check("Shared MayDock clearance routes to Windows integration",
            Diagnostics.CurrentSettingsCategory(window)=="WindowsIntegration"&&Diagnostics.Descendants(window).OfType<CheckBox>()
                .Any(box=>box.IsVisible&&Id(box)=="general-control:dockTaskbar"));
        bool sharedClearance=draft.MayDockRespectTaskbar;
        bool installedClearance=app.Settings.MayDockRespectTaskbar;
        draft.MayDockIndependentDisplays=true;
        var display=MayDockDisplayProfilePolicy.GetOrCreate(draft,"settings-integration-fixture","Synthetic display");
        display.MayDockRespectTaskbar=!sharedClearance;
        window.OpenMayDockProfile(display.MonitorId);
        window.OpenSettingsSearchResult(clearance);
        await Settle();
        var displayClearance=Diagnostics.Descendants(window).OfType<CheckBox>()
            .FirstOrDefault(box=>box.IsVisible&&UI.Identity(box)==clearance.Control);
        var dockScene=Diagnostics.Descendants(window).OfType<Border>().FirstOrDefault(border=>Id(border)=="maydock-preview-scene");
        check("Independent MayDock search opens the selected display's clearance toggle and preview",
            Diagnostics.CurrentSettingsCategory(window)=="MayDock"&&displayClearance?.IsChecked==!sharedClearance&&
            dockScene?.Child!=null&&dockScene.Child is FrameworkElement sample&&
            Diagnostics.Descendants(sample).OfType<TextBlock>().Any(label=>label.Text.Contains(Localization.Text(sharedClearance?"Off":"On"))));
        if(displayClearance!=null)displayClearance.IsChecked=sharedClearance;
        await Settle();
        check("Independent clearance updates the selected display without changing the shared or live preference",
            displayClearance!=null&&display.MayDockRespectTaskbar==sharedClearance&&draft.MayDockRespectTaskbar==sharedClearance&&
            app.Settings.MayDockRespectTaskbar==installedClearance);
        typeof(SettingsWindow).GetMethod("DiscardSettingsDraft",flags)!.Invoke(window,null);
    }

    private static async Task CheckCompactPet(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        var s=app.Settings;
        s.Preset="Mac";s.DockEdge="Top";s.Width=400;s.PetCharacter="Spark";
        s.HideMaximized=s.HideFullscreen=s.AlwaysTucked=s.SmartActivities=false;s.ReduceMotion=true;
        app.Assistant.Options.Enabled=false;
        app.Assistant.Options.IslandCharacter=true;
        island.Show();
        foreach(var (height,size) in new[]{(28d,26d),(41d,35d)})
        {
            s.Height=height;app.ChangeSettings();island.Collapse();await Task.Delay(130);island.UpdateLayout();
            var character=Diagnostics.Descendants(island).OfType<Button>().Single(button=>UI.Identity(button)=="AI character on island");
            var orb=Diagnostics.Descendants(character).OfType<AssistantOrb>().Single();
            var host=(FrameworkElement)VisualTreeHelper.GetParent(character);
            var hostPosition=character.TranslatePoint(new Point(),host);
            var profile=new IslandProfilePreview(s,true,assistantEnabled:false,islandCharacter:true)
                .Closed(s.Width,s.Height,s.PanelWidth,true,(w,h,slender)=>new ActivityVisual{Width=w,Height=h,Slender=slender});
            var sample=SettingsWindow.SettingTree(profile).OfType<Button>()
                .Single(button=>AutomationProperties.GetAutomationId(button)=="IslandProfileClosedCharacter");
            check($"Spark compact native size, profile parity and header clearance at {height:0} DIP (visible={character.IsVisible}, orb={orb.ActualWidth:0.0}×{orb.ActualHeight:0.0}, sample={sample.Height}, y={hostPosition.Y:0.0}, host={host.ActualHeight:0.0}, provider={app.Assistant.Options.Enabled})",
                character.IsVisible&&Math.Abs(orb.ActualWidth-size)<.1&&Math.Abs(orb.ActualHeight-size)<.1&&sample.Height==size&&
                hostPosition.Y>0&&hostPosition.Y+orb.ActualHeight<host.ActualHeight&&!app.Assistant.Options.Enabled);
            var rendered=new RenderTargetBitmap((int)Math.Ceiling(island.ActualWidth),(int)Math.Ceiling(island.ActualHeight),96,96,PixelFormats.Pbgra32);
            rendered.Render(island);
            int cropWidth=Math.Min(rendered.PixelWidth,(int)Math.Ceiling(island.PaintedWidth));
            var crop=new CroppedBitmap(rendered,new Int32Rect(Math.Max(0,(rendered.PixelWidth-cropWidth)/2),0,cropWidth,(int)Math.Ceiling(island.PaintedHeight)));
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(crop));
            using var stream=File.Create(Path.Combine(directory,$"compact-spark-host-{height:0}.png"));
            encoder.Save(stream);
        }
    }

    private static async Task CheckContextualRail(App app,SettingsWindow window,string directory,Action<string,bool> check)
    {
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var draft=(Settings)typeof(SettingsWindow).GetProperty("Draft",flags)!.GetValue(window)!;
        var page=(Panel)typeof(SettingsWindow).GetField("page",flags)!.GetValue(window)!;
        var rail=(Border)typeof(SettingsWindow).GetField("appearanceRail",flags)!.GetValue(window)!;
        var scene=(Border)typeof(SettingsWindow).GetField("appearancePreviewBody",flags)!.GetValue(window)!;
        var title=(TextBlock)typeof(SettingsWindow).GetField("appearancePreviewName",flags)!.GetValue(window)!;
        var inspected=typeof(SettingsWindow).GetField("inspectedSetting",flags)!;
        async Task Layout()
        {
            window.UpdateLayout();
            await window.Dispatcher.InvokeAsync(window.UpdateLayout,System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
        static string Id(DependencyObject element)=>AutomationProperties.GetAutomationId(element);
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        bool UsableScene()=>scene.Child!=null&&scene.Child is not SettingEffectPreview.Sample {HasVisualEffect:false}
            &&scene.Child is not IslandSettingDemo;
        string Describe()=>title.Text+" / "+scene.Child?.GetType().Name;
        var routes=new System.Collections.Generic.List<string>();
        window.OpenCategory("Home");await Layout();
        check("Settings landing page has no live rail",!rail.IsVisible);
        foreach(var category in SettingsWindow.AuditCategories.Where(item=>item.Id!="Home"))
        {
            try
            {
                window.OpenCategory(category.Id);await Layout();
                if(category.Id=="Wallpapers")
                {
                    routes.Add(category.Id+": dedicated wallpaper manager");
                    check("The wallpaper category does not show the shared preview rail",!rail.IsVisible);
                    continue;
                }
                if(category.Id=="StartMenuAppearance")
                {
                    routes.Add(category.Id+": dedicated Start preview");
                    check("Start appearance shows its own preview without a second settings rail",!rail.IsVisible&&
                        Diagnostics.Descendants(page).OfType<FrameworkElement>().Any(element=>Id(element)=="start-appearance-preview"&&element.IsVisible));
                    continue;
                }
                routes.Add(category.Id+": "+Describe());
                check("Contextual section overview is visible and representative: "+category.Id+" ("+Describe()+")",
                    rail.IsVisible&&UsableScene()&&SettingsWindow.SettingTree(page).OfType<Expander>()
                        .Where(tile=>Id(tile).StartsWith("section:",StringComparison.Ordinal)).All(tile=>!tile.IsExpanded));
            }
            catch(Exception error){check("Contextual section overview "+category.Id+": "+error.Message,false);}
        }
        File.WriteAllLines(Path.Combine(directory,"settings-contextual-scenes.txt"),routes);

        window.OpenCategory("Application");await Layout();
        var accessOverview=scene.Child;
        check("Application overview shows the draft specimen and a motion example",
            Id(accessOverview!)=="illustrated-scene:accessibility"&&
            Diagnostics.Descendants(accessOverview!).OfType<TextBlock>().Any(label=>Id(label)=="general-sample-draft-heading:accessibility")&&
            Diagnostics.Descendants(accessOverview!).OfType<Button>().Any(button=>Id(button)=="general-motion-play"));
        SettingsWindow.SettingTree(page).OfType<Expander>().Single(tile=>Id(tile)=="section:Local storage").IsExpanded=true;
        await Layout();
        check("Local storage opens its own file-location preview",
            !ReferenceEquals(scene.Child,accessOverview)&&Diagnostics.Descendants(scene.Child!).OfType<TextBlock>()
                .Any(label=>Id(label)=="general-scene-heading:folder"));

        window.OpenCategory("Audio");await Layout();
        string audioOverview=title.Text;
        var behavior=SettingsWindow.SettingTree(page).OfType<Expander>().FirstOrDefault(tile=>Id(tile)=="section:Windows sound");
        if(behavior!=null)behavior.IsExpanded=true;
        await Layout();
        check("Grouped Audio tile selects a distinct preview",behavior!=null&&UsableScene()&&title.Text!=audioOverview);

        window.OpenCategory("AI");await Layout();
        check("Switching categories leaves the previous inspected row behind",inspected.GetValue(window)==null);

        var nativeAmbient=AmbientValues(app.Settings);
        draft.AmbientColorSource="Accent color";
        window.OpenSettingsSearchResult(new("Direction","Ambience","Ambient geometry","ambience-row:direction",""));
        await Layout();
        var ambience=scene.Child as AmbiencePreviewScene;
        check("Direct ambience route opens only the geometry tile and its direction scene",
            ambience?.Selection=="direction"&&SettingsWindow.SettingTree(page).OfType<Expander>().Count(tile=>tile.IsExpanded)==1);
        var previewScroll=Diagnostics.Descendants(window).OfType<ScrollViewer>().Single(view=>Id(view)=="preview-content-viewport");
        bool PreviewModesInView()
        {
            var previewSwitches=Diagnostics.Descendants(ambience!).OfType<Button>().Where(button=>Id(button) is
                "AmbiencePreviewClose" or "AmbiencePreviewHover" or "AmbiencePreviewOpen").ToArray();
            return previewSwitches.Length==3&&previewSwitches.All(button=>button.TransformToAncestor(previewScroll)
                .TransformBounds(new Rect(button.RenderSize)).Bottom<=previewScroll.ViewportHeight+1);
        }
        check("Geometry opens on the compact island with all three preview modes in view",
            Diagnostics.Descendants(ambience!).Any(element=>Id(element)=="AmbiencePreviewNotch")&&PreviewModesInView());
        check("All six geometry editors are visible on the detailed route, including balance with a single-color draft",
            new[]{"strength","direction","balance","reach","softness","spread"}.All(key=>Diagnostics.Descendants(window)
                .OfType<Button>().Any(button=>Id(button)=="ambience-row:"+key&&button.IsVisible)));
        static (double Strength,string Direction,double Balance,double Height,double Softness,double Spread,string Source) AmbientValues(Settings settings)=>
            (settings.AmbientStrength,settings.AmbientDirection,settings.AmbientBalance,settings.AmbientHeight,settings.AmbientSoftness,settings.AmbientSpread,settings.AmbientColorSource);
        T Editor<T>(string id) where T:FrameworkElement=>Diagnostics.Descendants(window).OfType<T>().Single(element=>Id(element)==id);
        byte[] Pixels()
        {
            var surface=Diagnostics.Descendants(ambience!).OfType<IslandSurface>()
                .FirstOrDefault(item=>Accessibility.HighContrast||item.AmbientVisible);
            if(surface==null||surface.ActualWidth<1||surface.ActualHeight<1)return [];
            int width=(int)Math.Ceiling(surface.ActualWidth),height=(int)Math.Ceiling(surface.ActualHeight);
            var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            bitmap.Render(surface);
            var pixels=new byte[width*height*4];
            bitmap.CopyPixels(pixels,width*4,0);
            return pixels;
        }
        var direction=Editor<ComboBox>("illustrated-control:direction");
        foreach(var (key,first,last) in new[]{("strength",30d,90d),("direction",0d,2d),("balance",15d,85d),
            ("reach",30d,170d),("softness",10d,90d),("spread",28d,215d)})
        {
            Click(Editor<Button>("ambience-row:"+key));
            void Change(double value)
            {
                if(key=="direction")direction.SelectedIndex=(int)value;
                else Editor<Slider>("ambience-control:"+key).Value=value;
            }
            Change(first);await Layout();var before=Pixels();var earlierDraft=AmbientValues(draft);
            Change(last);await Layout();var after=Pixels();
            bool samePaint=before.SequenceEqual(after);
            bool expectedPaint=Accessibility.HighContrast?samePaint:!samePaint;
            check((Accessibility.HighContrast?"Ambience uses consistent system paint while staging the geometry draft: ":
                "Ambience geometry changes the painted surface, draft only: ")+key,
                ambience?.Selection==key&&before.Length>0&&after.Length>0&&expectedPaint&&
                earlierDraft!=AmbientValues(draft)&&nativeAmbient==AmbientValues(app.Settings));
        }
        check("Temporary two-color preview does not switch the draft's source",draft.AmbientColorSource=="Accent color" && draft.AmbientBalance==.85);
        if(!Accessibility.HighContrast)
        {
            var extremeSurface=Diagnostics.Descendants(ambience!).OfType<IslandSurface>().First(surface=>surface.AmbientVisible);
            var pixels=Pixels();
            int pixelWidth=(int)Math.Ceiling(extremeSurface.ActualWidth);
            int row=(int)(extremeSurface.ActualHeight*.53);
            Color ink=MayFinderAppearance.Light&&ThemeInk.Remap(Brushes.White,ThemeInk.Role.Ink) is SolidColorBrush lightInk
                ?lightInk.Color:Colors.White;
            double contrast=new[]{.12,.28,.50,.72,.86}.Min(position=>
            {
                int index=4*(row*pixelWidth+(int)(pixelWidth*position));
                return ThemeInk.Contrast(ink,Color.FromRgb(pixels[index+2],pixels[index+1],pixels[index]));
            });
            check($"Geometry sample keeps the active theme's ink readable at the tested lighting extreme (contrast {contrast:0.00}:1)",contrast>=4.5);
        }
        else
        {
            var highContrastSurface=Diagnostics.Descendants(ambience!).OfType<IslandSurface>().First();
            int paintWidth=(int)Math.Ceiling(highContrastSurface.ActualWidth);
            var pixels=Pixels();
            int index=4*(paintWidth*(int)(highContrastSurface.ActualHeight/2)+paintWidth/2);
            var activeMode=Editor<Button>("AmbiencePreviewClose");
            check("Geometry preview uses the system canvas and selected mode brushes in high contrast",
                Color.FromRgb(pixels[index+2],pixels[index+1],pixels[index])==SystemColors.WindowColor&&
                activeMode.Background is SolidColorBrush activeFill&&activeFill.Color==SystemColors.HighlightColor&&
                activeMode.Foreground is SolidColorBrush activeInk&&activeInk.Color==SystemColors.HighlightTextColor&&
                Editor<TextBlock>("AmbienceSceneStatus").Text==Localization.Text("High contrast is enabled."));
        }
        foreach(var width in new[]{1468d,900d,660d})
        {
            window.Width=width;window.Height=width==660?700:920;await Layout();
            var editor=Editor<Border>("settings-editor");
            Rect Relative(FrameworkElement element)=>element.TransformToAncestor(window).TransformBounds(new Rect(element.RenderSize));
            bool sibling=Relative(rail).Right<=Relative(editor).Left+1;
            bool modesVisible=PreviewModesInView();
            check($"Ambience geometry stays selected beside its preview at {width:0} DIP",
                ReferenceEquals(scene.Child,ambience)&&ambience?.Selection=="spread"&&sibling&&
                SettingsWindow.SettingTree(page).OfType<Expander>().Count(tile=>tile.IsExpanded)==1&&modesVisible);
            var geometryText=Diagnostics.Descendants(editor).OfType<TextBox>()
                .Where(input=>UI.Identity(input)=="Enter exact value").ToArray();
            check($"All five exact geometry values fit the editor at {width:0} DIP",
                geometryText.Length==5&&geometryText.All(input=>input.ActualWidth>=45&&Relative(input).Right<=Relative(editor).Right-6));
            if(Environment.GetCommandLineArgs().Contains("--settings-preview-routing-only")||Accessibility.HighContrast)
                Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,$"native-ambience-geometry-{width:0}.png"));
        }
        Click(Editor<Button>("AmbiencePreviewHover"));await Layout();
        Click(Editor<Button>("ambience-row:direction"));await Layout();
        check("A chosen geometry mode survives switching settings",ambience?.GeometryPhase=="hover"&&ambience.Selection=="direction");
        Click(Editor<Button>("AmbiencePreviewOpen"));await Layout();
        check("Expanded geometry mode uses the actual preview scene",ambience?.GeometryPhase=="open"&&
            Diagnostics.Descendants(ambience).OfType<IslandSurface>().Count(surface=>surface.AmbientVisible)==1);
        var scroll=Diagnostics.Descendants(window).OfType<ScrollViewer>().Single(view=>Id(view)=="settings-editor-viewport");
        var escape=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(window),0,Key.Escape)
            {RoutedEvent=Keyboard.PreviewKeyDownEvent};
        scroll.RaiseEvent(escape);await Layout();
        check("Escape returns from ambience geometry to its overview without switching category",
            escape.Handled&&ReferenceEquals(scene.Child,ambience)&&ambience?.Selection=="enabled");
        typeof(SettingsWindow).GetMethod("DiscardSettingsDraft",flags)!.Invoke(window,null);
        window.Width=1000;window.Height=750;
    }

    private static async Task CheckWorkspace(App app,SettingsWindow window,string directory,Action<string,bool> check)
    {
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var page=(Panel)typeof(SettingsWindow).GetField("page",flags)!.GetValue(window)!;
        var draft=(Settings)typeof(SettingsWindow).GetProperty("Draft",flags)!.GetValue(window)!;
        T Find<T>(DependencyObject root,string id) where T:FrameworkElement=>Diagnostics.Descendants(root).OfType<T>()
            .SingleOrDefault(element=>AutomationProperties.GetAutomationId(element)==id)
            ??throw new InvalidOperationException($"Missing Settings element {id} ({typeof(T).Name}).");
        Rect Bounds(FrameworkElement element)=>element.TransformToAncestor(window).TransformBounds(new Rect(element.RenderSize));
        bool Press(FrameworkElement element,Key key)
        {
            var input=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(window),0,key)
                {RoutedEvent=Keyboard.PreviewKeyDownEvent};
            element.RaiseEvent(input);
            return input.Handled;
        }
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var fillMode=app.Settings.ExplorerReplacementEnabled;
        foreach(var size in new[]{(1468d,1042d),(1000d,900d),(660d,700d)})
        {
            window.Width=size.Item1;window.Height=size.Item2;
            window.OpenCategory("Home");
            await Task.Delay(85);window.UpdateLayout();
            Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,$"native-settings-home-{size.Item1:0}x{size.Item2:0}.png"));
            window.OpenCategory("OrganizationTools");
            await Task.Delay(85);window.UpdateLayout();
            var stage=Find<Border>(window,"organizationtools-live-preview");
            var scene=Find<Border>(window,"organizationtools-preview-scene");
            var editor=Find<Border>(window,"settings-editor");
            var tiles=SettingsWindow.SettingTree(page).OfType<Expander>().Where(disclosure=>
                AutomationProperties.GetAutomationId(disclosure).StartsWith("section:",StringComparison.Ordinal)).ToArray();
            var left=Bounds(tiles[0]);var right=Bounds(tiles[1]);var sceneBounds=Bounds(stage);
            var tileGrid=(UniformGrid)((Border)tiles[0].Parent).Parent;
            bool columnsFit=tileGrid.ActualWidth>=450*Accessibility.TextScale;
            bool arranged=columnsFit?tileGrid.Columns==2&&left.Right<right.Left&&Math.Abs(left.Top-right.Top)<1:
                tileGrid.Columns==1&&left.Bottom<=right.Top&&Math.Abs(left.Left-right.Left)<1;
            check($"Workspace {size.Item1}: opens with a live sample, adaptive collapsed tiles and a right editor",
                stage.IsVisible&&scene.Child!=null&&editor.IsVisible&&tiles.All(tile=>!tile.IsExpanded)&&
                sceneBounds.Bottom<=left.Top+1&&arranged&&sceneBounds.Right<Bounds(editor).Left+1);
            Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,$"native-settings-tools-{size.Item1:0}x{size.Item2:0}.png"));
            tiles[0].IsExpanded=true;
            await Task.Delay(70);window.UpdateLayout();
            var scroll=Find<ScrollViewer>(window,"settings-editor-viewport");
            check($"Workspace {size.Item1}: tiles have a clear outer surface, an inner selection outline and a keyboard focus target",
                tiles.All(tile=>tile.Parent is Border {Background:SolidColorBrush {Color.A:0}} frame&&frame.BorderThickness==new Thickness(0))&&
                tiles[0].Header is Border {Background:null,BorderBrush:SolidColorBrush {Color.A:>0}} selectedTile&&selectedTile.BorderThickness.Left>0&&
                tiles[1].Header is Border {Background:null,BorderBrush:SolidColorBrush {Color.A:0}}&&
                AutomationProperties.GetItemStatus(tiles[0])==Localization.Text("Selected")&&
                Diagnostics.Descendants(tiles[0]).OfType<ToggleButton>().Any(header=>header.Focusable&&header.FocusVisualStyle!=null));
            check($"Workspace {size.Item1}: selecting a tile populates a separate editor without moving the grid",
                Bounds(tiles[0])==left && Bounds(tiles[1])==right && Bounds(stage)==sceneBounds&&
                Diagnostics.Descendants(scroll).OfType<Control>().Any(control=>control.IsVisible&&control.Focusable));
            Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,$"native-settings-tools-selected-{size.Item1:0}x{size.Item2:0}.png"));
            bool handled=Press(scroll,Key.Escape);
            await Task.Delay(45);window.UpdateLayout();
            bool close=Find<Button>(window,"settings-editor-close").IsVisible;
            check($"Workspace {size.Item1}: Escape closes the editor and restores the overview (handled={handled}, expanded={tiles[0].IsExpanded}, preview={scene.Child?.GetType().Name}, close visible={close})",
                handled&&!tiles[0].IsExpanded && scene.Child!=null && !close);
        }
        window.Width=1440;window.Height=900;window.OpenCategory("MayDock");
        await Task.Delay(90);window.UpdateLayout();
        var dockStage=Find<Border>(window,"maydock-live-preview");
        var grip=Find<Thumb>(window,"settings-preview-resize");
        Press(grip,Key.Home);await Task.Delay(65);window.UpdateLayout();
        double shortHeight=dockStage.ActualHeight;
        Rect? shortDesktop=Diagnostics.Descendants(dockStage).OfType<Canvas>()
            .FirstOrDefault(canvas=>AutomationProperties.GetAutomationId(canvas)=="MayDockSettingsSample") is {} shortSample
            ? Bounds(shortSample) : null;
        Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"native-settings-dock-preview-short.png"));
        Press(grip,Key.End);await Task.Delay(65);window.UpdateLayout();
        var longDesktop=Diagnostics.Descendants(dockStage).OfType<Canvas>()
            .FirstOrDefault(canvas=>AutomationProperties.GetAutomationId(canvas)=="MayDockSettingsSample");
        check($"Workspace keyboard splitter expands the desktop aperture at a stable scale (short {shortDesktop}, tall {(longDesktop==null?null:Bounds(longDesktop))})",
            dockStage.ActualHeight>shortHeight+50 && shortDesktop is {} previous
            && longDesktop!=null && Bounds(longDesktop).Height>previous.Height && Math.Abs(Bounds(longDesktop).Width-previous.Width)<1);
        Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"native-settings-dock-preview-tall.png"));
        Press(grip,Key.Home);for(int step=0;step<7;step++){window.UpdateLayout();Press(grip,Key.Down);}

        window.Width=660;window.Height=700;window.OpenCategory("Home");
        await Task.Delay(80);window.UpdateLayout();
        bool start=app.Settings.StartMenuEnabled;
        CheckBox Module(QuickSetupWindow dialog,string id)=>Find<CheckBox>(dialog,"quick-setup-module:"+id);
        void QuickSetup(Action<QuickSetupWindow> action)
        {
            Exception? failure=null;
            window.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,()=>
            {
                var dialog=Application.Current.Windows.OfType<QuickSetupWindow>().Single(wizard=>wizard.IsVisible);
                try{action(dialog);}
                catch(Exception error){failure=error;dialog.Close();}
            });
            Click(Diagnostics.Descendants(window).OfType<Button>().Single(button=>UI.Identity(button)=="Run quick setup"));
            if(failure!=null)throw new InvalidOperationException("Quick setup diagnostics",failure);
        }
        QuickSetup(dialog=>
        {
            dialog.UpdateLayout();
            check("Quick setup opens with all five desktop switches",new[]{"start","dock","finder","finder-right","stage"}.All(id=>Module(dialog,id).IsVisible));
            Save(dialog,dialog.ActualWidth,dialog.ActualHeight,Path.Combine(directory,"native-settings-quick-setup-660x700.png"));
            Module(dialog,"start").IsChecked=!start;
            dialog.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(dialog),0,Key.Escape)
                {RoutedEvent=Keyboard.PreviewKeyDownEvent});
        });
        check("Quick setup Escape does not modify an existing draft",draft.StartMenuEnabled==start&&app.Settings.StartMenuEnabled==start);
        QuickSetup(dialog=>
        {
            Module(dialog,"start").IsChecked=!start;
            Click(Find<Button>(dialog,"quick-setup-next"));
            dialog.UpdateLayout();
            check("Quick setup offers Windows choices in the same draft",Diagnostics.Descendants(dialog).OfType<CheckBox>()
                .Any(control=>UI.Identity(control)=="quick-setup-windows:winStart"));
            Click(Find<Button>(dialog,"quick-setup-next"));
        });
        check("Quick setup returns to Settings and stages without changing live Start",draft.StartMenuEnabled!=start&&app.Settings.StartMenuEnabled==start);
        typeof(SettingsWindow).GetMethod("DiscardSettingsDraft",flags)!.Invoke(window,null);
        check("Settings Cancel discards staged quick setup preferences",draft.StartMenuEnabled==start&&app.Settings.ExplorerReplacementEnabled==fillMode);
        QuickSetup(dialog=>
        {
            Click(Find<Button>(dialog,"quick-setup-scenarios"));
            dialog.UpdateLayout();
            check("The first scenario step offers the three illustrated presets",
                Diagnostics.Descendants(dialog).OfType<RadioButton>().Count()==3);
            Click(Find<Button>(dialog,"quick-setup-next"));
            dialog.UpdateLayout();
            check("The second scenario step offers individual island panels",
                Find<CheckBox>(dialog,"quick-setup-panel:timer").IsVisible);
            Click(Find<Button>(dialog,"quick-setup-next"));
            dialog.UpdateLayout();
            check("The final scenario step offers draft staging",
                Find<Button>(dialog,"quick-setup-next").Content.ToString()==Localization.Text("Add to draft"));
            dialog.Close();
        });
        window.Width=1000;window.Height=750;
    }
    private static async Task CheckIllustratedEditors(App app,string directory,Action<string,bool> check)
    {
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        app.Settings.SettingsShowAll=true;
        var window=new SettingsWindow(app){Width=1160,Height=850,ShowActivated=false};
        window.Show();
        try
        {
            await window.Dispatcher.InvokeAsync(window.UpdateLayout,System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            var draft=(Settings)typeof(SettingsWindow).GetProperty("Draft",flags)!.GetValue(window)!;
            draft.SelectPetCharacter("Spark");
            var page=(Panel)typeof(SettingsWindow).GetField("page",flags)!.GetValue(window)!;
            static T Find<T>(DependencyObject root,string id) where T:FrameworkElement=>Diagnostics.Descendants(root).OfType<T>()
                .Single(control=>UI.Identity(control)==id);
            static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            static bool HasArt(DependencyObject root)=>Diagnostics.Descendants(root).OfType<Image>()
                .Any(image=>image.Source is BitmapSource {PixelWidth:>0,PixelHeight:>0});

            window.OpenCategory("IslandPet");
            var tile=SettingsWindow.SettingTree(page).OfType<Expander>().Single(section=>UI.Identity(section)=="section:Pet appearance");
            tile.IsExpanded=true;
            await window.Dispatcher.InvokeAsync(window.UpdateLayout,System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            var editor=Find<Border>(window,"settings-editor");
            string[] petRows=["character","mood","sparkPointer","sparkIdle","petReduced","resetPet","petAnimations","petLive","petRare","petChance","petPause","timerLook"];
            check("The Spark editor has an illustration on each visible setting",
                petRows.All(id=>HasArt(Find<Button>(editor,"appearance-row:"+id))));
            var live=Find<CheckBox>(editor,"illustrated-control:petLive");
            check("The pet editor paints the switch with the neutral selection resource",
                live.TryFindResource("CheckedFill") is SolidColorBrush fill&&fill.Color==((SolidColorBrush)SettingsTheme.NeutralAccent).Color);
            bool oldReactions=app.Settings.PetLiveReactions;
            live.IsChecked=!oldReactions;
            check("The illustrated pet switch edits only the draft",draft.PetLiveReactions!=oldReactions&&app.Settings.PetLiveReactions==oldReactions);
            live.IsChecked=oldReactions;
            Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"pet-editor-wide.png"));

            window.Width=660;window.Height=700;
            await window.Dispatcher.InvokeAsync(window.UpdateLayout,System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            var viewport=Find<ScrollViewer>(editor,"settings-editor-viewport");
            check("The narrow pet editor can scroll through the illustrated controls",viewport.ScrollableHeight>0&&viewport.ExtentWidth<=viewport.ViewportWidth+.5);
            Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"pet-editor-narrow.png"));
            viewport.ScrollToBottom();window.UpdateLayout();
            Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"pet-editor-narrow-bottom.png"));

            // An isolated test profile cannot register an Explorer handler. Seed the draft
            // to exercise the supported path where an existing choice can still be turned off.
            draft.ExplorerReplacementEnabled=true;
            bool oldStartKey=app.Settings.StartMenuWinKey;
            void WindowsSetup(double ownerWidth,string file,bool accept)
            {
                window.Width=ownerWidth;window.OpenCategory("Home");window.UpdateLayout();
                Exception? failure=null;
                window.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,()=>
                {
                    var dialog=Application.Current.Windows.OfType<QuickSetupWindow>().Single(wizard=>wizard.IsVisible);
                    try
                    {
                        Click(Find<Button>(dialog,"quick-setup-next"));
                        dialog.UpdateLayout();
                        var switches=Diagnostics.Descendants(dialog).OfType<CheckBox>().Where(control=>control.IsVisible).ToArray();
                        check($"Windows integration at {ownerWidth:0} shows seven illustrated switches",switches.Length==7&&switches.All(HasArt));
                        Save(dialog,dialog.ActualWidth,dialog.ActualHeight,Path.Combine(directory,file));
                        Find<CheckBox>(dialog,"quick-setup-windows:winStart").IsChecked=!oldStartKey;
                        Find<CheckBox>(dialog,"quick-setup-windows:explorerReplacement").IsChecked=false;
                        Click(Find<Button>(dialog,accept?"quick-setup-next":"quick-setup-close"));
                    }
                    catch(Exception error){failure=error;dialog.Close();}
                });
                Click(Find<Button>(window,"Run quick setup"));
                if(failure!=null)throw new InvalidOperationException("Illustrated Quick Setup diagnostics",failure);
            }
            WindowsSetup(660,"quick-setup-windows-narrow.png",false);
            check("Closing illustrated Quick Setup preserves the draft",draft.StartMenuWinKey==oldStartKey&&draft.ExplorerReplacementEnabled);
            WindowsSetup(1160,"quick-setup-windows-wide.png",true);
            check("Adding illustrated Windows options updates only the draft",draft.StartMenuWinKey!=oldStartKey&&!draft.ExplorerReplacementEnabled&&app.Settings.StartMenuWinKey==oldStartKey);
        }
        finally{window.Close();}
    }

    private static async Task CheckHomeAndCatalogue(App app,SettingsWindow window,string directory,Action<string,bool> check)
    {
        var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var buttons=(System.Collections.Generic.Dictionary<string,Button>)typeof(SettingsWindow).GetField("navigationButtons",flags)!.GetValue(window)!;
        var page=(Panel)typeof(SettingsWindow).GetField("page",flags)!.GetValue(window)!;
        var catalogue=(ScrollViewer)typeof(SettingsWindow).GetField("catalogueViewport",flags)!.GetValue(window)!;
        var toggle=(Button)typeof(SettingsWindow).GetField("catalogueButton",flags)!.GetValue(window)!;
        var draft=(Settings)typeof(SettingsWindow).GetProperty("Draft",flags)!.GetValue(window)!;
        void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Invoke(string name)=>typeof(SettingsWindow).GetMethod(name,flags)!.Invoke(window,null);
        void Key(FrameworkElement target,System.Windows.Input.Key key)=>target.RaiseEvent(new System.Windows.Input.KeyEventArgs(
            System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(window),0,key){RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent});
        string oldColor=app.Settings.Background;
        draft.Background="#182028";Invoke("Save");
        Click(toggle);Click(buttons["Notifications"]);Click(buttons["Home"]);
        check("Catalogue navigation preserves unapplied edits",draft.Background=="#182028"&&app.Settings.Background==oldColor);
        Invoke("DiscardSettingsDraft");
        draft=(Settings)typeof(SettingsWindow).GetProperty("Draft",flags)!.GetValue(window)!;
        check("Cancel restores the original draft after category navigation",draft.Background==oldColor&&app.Settings.Background==oldColor);
        foreach(var size in new[]{(1440d,900d),(800d,700d),(660d,700d),(660d,420d)})
        {
            window.Width=size.Item1;window.Height=size.Item2;window.OpenCategory("Home");await Task.Delay(100);window.UpdateLayout();
            var tiles=page.Children.OfType<System.Windows.Controls.Primitives.UniformGrid>().Single();
            var card=page.Children.OfType<Border>().Single(b=>b.Tag as string=="Your setup");
            var disclosure=(Expander)card.Child;
            var header=(FrameworkElement)disclosure.Header;
            var bounds=header.TransformToAncestor(card).TransformBounds(new Rect(header.RenderSize));
            check($"Home {size.Item1:0}×{size.Item2:0}: quick setup and feature status span the catalogue",
                Math.Abs(card.ActualWidth-page.ActualWidth)<1&&Math.Abs(((FrameworkElement)page.Children[0]).ActualWidth-page.ActualWidth)<1);
            check($"Home {size.Item1:0}×{size.Item2:0}: feature illustration and text are centered",
                Math.Abs(bounds.Left+bounds.Width/2-card.ActualWidth/2)<1&&bounds.Left>=0&&bounds.Right<=card.ActualWidth);
            check($"Home {size.Item1:0}×{size.Item2:0}: responsive task columns remain usable",
                tiles.Columns==(tiles.ActualWidth<540*Accessibility.TextScale?1:2)&&tiles.Children.OfType<Button>().All(b=>b.ActualWidth>150));
            Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,$"settings-home-top-{size.Item1:0}x{size.Item2:0}.png"));
            var scroll=Diagnostics.Descendants(window).OfType<ScrollViewer>().Single(v=>UI.Identity(v)=="Settings form viewport");
            scroll.ScrollToBottom();await Task.Delay(50);window.UpdateLayout();
            Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,$"settings-home-status-{size.Item1:0}x{size.Item2:0}.png"));
            disclosure.IsExpanded=true;window.UpdateLayout();
            check($"Home {size.Item1:0}×{size.Item2:0}: expanded status exposes five real actions",
                Diagnostics.Descendants(disclosure).OfType<Button>().Count(b=>AutomationProperties.GetAutomationId(b).StartsWith("home-status:",StringComparison.Ordinal))==5);
            disclosure.IsExpanded=false;
            Click(toggle);window.UpdateLayout();
            var catalogueBounds=catalogue.TransformToAncestor(window).TransformBounds(new Rect(catalogue.RenderSize));
            check($"Catalogue {size.Item1:0}×{size.Item2:0}: panel stays inside the window",
                catalogue.IsVisible&&catalogueBounds.Left>=0&&catalogueBounds.Right<=window.ActualWidth&&catalogueBounds.Bottom<window.ActualHeight);
            Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,$"settings-catalogue-{size.Item1:0}x{size.Item2:0}.png"));
            if(size.Item2==420)check("A short catalogue scrolls all categories",catalogue.ScrollableHeight>0);
            Key(window,System.Windows.Input.Key.Escape);
            check("Escape closes the catalogue",!catalogue.IsVisible);
        }
        window.Width=1000;window.Height=750;window.OpenCategory("Home");
    }
    private static void Save(Visual visual,double width,double height,string path,bool brush=false)
    {
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(width),(int)Math.Ceiling(Math.Min(height,8000)),96,96,PixelFormats.Pbgra32);
        if(brush)
        {
            var drawing=new DrawingVisual();using(var context=drawing.RenderOpen()){context.DrawRectangle(UI.Brush("#111214"),null,new Rect(0,0,width,height));context.DrawRectangle(new VisualBrush(visual){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top},null,new Rect(0,0,width,height));}
            bitmap.Render(drawing);
        }
        else bitmap.Render(visual);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var file=File.Create(path);encoder.Save(file);
    }
}
