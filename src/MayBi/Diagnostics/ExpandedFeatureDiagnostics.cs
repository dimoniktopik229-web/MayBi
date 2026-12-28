using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class ExpandedFeatureDiagnostics
{
    internal static async Task Run(App app, OverlayWindow island, string directory, Action<string, bool> check)
    {
        if (!app.DiagnosticMode || !Environment.GetCommandLineArgs().Contains("--isolated-diagnostics")) throw new InvalidOperationException("Expanded features require isolated diagnostics.");
        var settings = app.Settings; settings.CompactLayout = true; settings.PanelAutoHeight = true; settings.HideMaximized = settings.HideFullscreen = settings.AlwaysTucked = false; settings.ReduceMotion = true;
        settings.QuickAccessTiles = QuickAccessCatalog.Defaults(); foreach (var widget in settings.Widgets) widget.Enabled = widget.Id is "media" or QuickAccessCatalog.PageId;
        app.ChangeSettings(); island.Reveal(false); island.SelectPage(QuickAccessCatalog.PageId, false); await Settle();
        QuickAccessInlineHost Host() => island.InlineQuickAccess ?? throw new InvalidOperationException("Missing quick-access host");
        async Task Settle() { await Task.Delay(170); island.UpdateLayout(); }
        var finder = app.MayFinder ?? throw new InvalidOperationException("Missing finder"); int revealCount = finder.PanelRevealCount;
        foreach (var entry in MayBiTools.Entries)
        {
            Host().Reset(); Host().Open("tools"); await Settle();
            var link = Diagnostics.Descendants(Host()).OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "inline-tool-link:" + entry.Id);
            link.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Settle();
            var page = Diagnostics.Descendants(Host()).OfType<FrameworkElement>().Single(e => AutomationProperties.GetAutomationId(e) == "quick-access-tool-page:" + entry.Id);
            bool unavailable = Diagnostics.Descendants(page).OfType<TextBlock>().Any(t => t.Text == Localization.Text("Tool unavailable."));
            check(entry.Id + " opens a real distinct page within the island", Host().CurrentRoute == entry.Id && Window.GetWindow(page) == island && finder.PanelRevealCount == revealCount && !unavailable);
            Save(entry.Id);
        }
        Host().Reset(); Host().Open("tools-widget-builder"); await Settle();
        T Find<T>(string identity) where T : DependencyObject => Diagnostics.Descendants(Host()).OfType<T>().First(e => UI.Identity(e) == identity);
        Find<TextBox>("Widget name").Text = "Synthetic monitoring card";
        Find<ComboBox>("Widget header icon").SelectedIndex=1;Find<ComboBox>("Widget click action").SelectedIndex=1;
        Find<CheckBox>("Show metric fill").IsChecked=true;Find<CheckBox>("Animate metric fill").IsChecked=false;
        Find<Button>("Create widget").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Settle();
        var card = settings.CustomIslandWidgets.Single(c => c.Name == "Synthetic monitoring card"); var window = app.Tools.CustomWidgetsService!.Windows.Single(w => w.CardId == card.Id);
        check("Widget builder creates a real owned floating widget and saves its typed blocks", window.IsVisible && card.Blocks.SequenceEqual(new[] { "clock", "cpu", "ram" }) && app.Store.Load<Settings>("settings").CustomIslandWidgets.Any(c => c.Id == card.Id));
        check("New widget displays a selected icon, action and cached fill bars",card.HeaderIcon=="screen"&&card.ClickAction=="quick-access"&&card.MetricFill&&!card.AnimateFill&&Diagnostics.Descendants(window).OfType<ProgressBar>().Count()==2);
        check("Custom widget draws the actual shared synthetic monitoring readings", Diagnostics.Descendants(window).OfType<TextBlock>().Any(t => t.Text == "23%"));
        var widgetHwnd=new WindowInteropHelper(window).Handle;
        bool hadInitialBounds=Native.GetWindowRect(widgetHwnd,out var initialBounds);
        card.Position=new(){Monitor=card.Position.Monitor,X=.1,Y=card.Position.Y};
        app.ChangeSettings();
        await Settle();
        check("Changing only the stored widget position also moves the existing floating HWND",
            hadInitialBounds&&new WindowInteropHelper(window).Handle==widgetHwnd&&
            Native.GetWindowRect(widgetHwnd,out var updatedBounds)&&updatedBounds.Left<initialBounds.Left-10);
        card.Presentation="Ring";card.ShowLabels=false;card.Tint="Violet";app.ChangeSettings();await Settle();
        check("Custom widget renders actual vector rings with numeric readings and independent labels",Diagnostics.Descendants(window).OfType<WidgetVectorMeter>().Count()==2&&!Diagnostics.Descendants(window).OfType<ProgressBar>().Any()&&Diagnostics.Descendants(window).OfType<TextBlock>().Any(t=>t.Text=="23%"));
        StartVisualDiagnostics.Save(window,Path.Combine(directory,"custom-widget-rings.png"));
        card.ShowWhen="Library";app.ChangeSettings();await Settle();bool outsideHidden=!window.IsVisible;app.SetDesktopLibraryVisible(true);await Settle();bool insideShown=window.IsVisible;app.SetDesktopLibraryVisible(false);await Settle();
        check("Library-only custom widget shows only while the library lease is held",outsideHidden&&insideShown&&!window.IsVisible);
        card.ShowWhen="Always";card.Presentation="Fill";card.ShowLabels=true;app.ChangeSettings();await Settle();
        Find<CheckBox>("Show widget").IsChecked = false; Find<CheckBox>("Show widget").RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent)); await Settle();
        check("Hiding a custom widget releases its window without deleting the definition", app.Tools.CustomWidgetsService.Windows.Count == 0 && settings.CustomIslandWidgets.Single().Enabled == false);
        card.Width = 245; app.ChangeSettings(); await Settle();
        Find<Button>("Edit widget").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Settle();
        check("Widget editor retains a valid previously saved custom width", Find<ComboBox>("Widget width").SelectedItem is int selectedWidth && selectedWidth == 245);
        Find<Button>("widget-up:cpu").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Settle();
        var orderedControls = Diagnostics.Descendants(Host()).OfType<CheckBox>().Where(c=>c.IsChecked==true && new[]{"Clock","CPU","Memory"}.Contains(UI.Identity(c))).Select(UI.Identity).ToArray();
        check("Reordering a block updates the actual visible selected rows and disables impossible upward moves", orderedControls.SequenceEqual(new[]{"CPU","Clock","Memory"}) && !Find<Button>("widget-up:cpu").IsEnabled);
        Find<TextBox>("Widget name").Text = "Synthetic edited monitoring card";
        Find<Button>("Save widget").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Settle();
        var edited = settings.CustomIslandWidgets.Single();
        check("Editing a hidden widget preserves visibility, custom width and selected order", !edited.Enabled && edited.Width == 245 && edited.Blocks.SequenceEqual(new[]{"cpu","clock","ram"}) && edited.Name=="Synthetic edited monitoring card" && app.Tools.CustomWidgetsService.Windows.Count==0);
        check("Edited hidden widget remains hidden in persisted preferences", app.Store.Load<Settings>("settings").CustomIslandWidgets.Single().Enabled==false);
        Save("tools-widget-builder-edited");
        Find<Button>("Delete widget").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Settle();
        check("Removing a custom widget clears only the selected definition", settings.CustomIslandWidgets.Count == 0 && app.Tools.CustomWidgetsService.Windows.Count == 0);
        Host().Reset();
        var notes=app.Tools.DesktopNotes;var temporary=notes.Create();notes.Update(temporary,"Temporary synthetic note");
        notes.SetExpiry(temporary,TimeSpan.FromMinutes(1),false);notes.ProcessExpiries(DateTimeOffset.UtcNow.AddMinutes(2));await Settle();
        check("Temporary note hides after its deadline without losing text",temporary.ExpiredHidden&&notes.Document.Items.Contains(temporary)&&temporary.Text=="Temporary synthetic note");
        notes.SetExpiry(temporary,TimeSpan.FromMinutes(1),true);notes.ProcessExpiries(DateTimeOffset.UtcNow.AddMinutes(2));await Settle();
        check("Temporary note deletes only when explicitly configured to delete",!notes.Document.Items.Contains(temporary));
        settings.SettingsShowAll=true; app.ChangeSettings();
        var preferences=new SettingsWindow(app){ShowActivated=false};preferences.Show();await Task.Delay(180);
        try
        {
            preferences.OpenCategory("ModeFeatures");await Task.Delay(180);
            var selector=Diagnostics.Descendants(preferences).OfType<ComboBox>().Single(c=>UI.Identity(c)=="Choose a feature");
            check("Profile settings contain only their profile and local-rule editors",selector.Items.Count==2 && Diagnostics.Descendants(preferences).OfType<ComboBox>().Any(c=>UI.Identity(c)=="Choose a profile to edit"));
            bool ProfileLabelsUnique()
            {
                var editor=Diagnostics.Descendants(preferences).OfType<FrameworkElement>().Single(e=>UI.Identity(e)=="settings-tool-page:tools-profiles");
                return new[]{"Choose a profile to edit","Ambient motion","Performance"}.All(key=>Diagnostics.Descendants(editor).OfType<TextBlock>().Count(t=>t.Text==Localization.Text(key))==1);
            }
            check("Profile settings reuse authored labels rather than duplicating them",ProfileLabelsUnique());
            selector.SelectedIndex=1;await Task.Delay(150);
            check("Local rules remain directly selectable inside profile settings",Diagnostics.Descendants(preferences).OfType<FrameworkElement>().Any(c=>UI.Identity(c)=="settings-tool-page:tools-rules"));
            selector.SelectedIndex=0;await Task.Delay(120);
            check("Returning to profiles rebuilds compact rows without duplicate labels",ProfileLabelsUnique());
            preferences.OpenCategory("Appearance");
            var colors=Diagnostics.Descendants(preferences).OfType<Expander>().Single(e=>UI.Identity(e)=="section:Color & material");
            colors.IsExpanded=true;preferences.UpdateLayout();await Task.Delay(140);
            check("Adaptive contrast exposes its real choice and manual density directly in Appearance",
                Diagnostics.Descendants(colors).OfType<ComboBox>().Any(c=>UI.Identity(c)=="illustrated-control:contrast"&&c.Items.Count==4)&&
                Diagnostics.Descendants(colors).OfType<Slider>().Any(c=>UI.Identity(c)=="illustrated-control:manualOpacity"));
            preferences.OpenCategory("IslandPet");
            var pets=Diagnostics.Descendants(preferences).OfType<Expander>().Single(e=>UI.Identity(e)=="section:Pet appearance");
            pets.IsExpanded=true;preferences.UpdateLayout();await Task.Delay(140);
            check("Pet appearance keeps one character chooser and all four editor controls",
                Diagnostics.Descendants(pets).OfType<ComboBox>().Count(c=>UI.Identity(c)=="illustrated-control:character")==1&&
                new[]{"petColor","hat","mood","petReduced"}.All(id=>Diagnostics.Descendants(pets).OfType<Button>().Any(b=>UI.Identity(b)=="appearance-row:"+id)));
            foreach(var (category,label,route) in new[]{("Content","Context suggestions","tools-context"),("Visibility","Cinema mode","tools-video"),("Audio","Audio profiles","tools-audio-profiles")})
            {
                preferences.OpenCategory(category);await Task.Delay(120);
                var disclosure=Diagnostics.Descendants(preferences).OfType<Expander>().Single(e=>UI.Identity(e)==label);
                check(label+" remains collapsed and does not create its tool until requested",!disclosure.IsExpanded && disclosure.Content==null);
                disclosure.IsExpanded=true;await Task.Delay(140);
                check(label+" opens its working page in the correct Settings category",Diagnostics.Descendants(disclosure).OfType<FrameworkElement>().Any(c=>UI.Identity(c)=="settings-tool-page:"+route));
                disclosure.IsExpanded=false;await Task.Delay(80);
                check(label+" releases the page on collapse",disclosure.Content==null);
            }
            preferences.OpenCategory("Content");await Task.Delay(180);
            var iconChoice=Diagnostics.Descendants(preferences).OfType<ComboBox>().Single(c=>UI.Identity(c)=="Choose function");
            iconChoice.SelectedIndex=Array.FindIndex(QuickAccessCatalog.Entries.ToArray(),x=>x.Id=="tools-record");
            await Task.Delay(80);
            var imageButton=Diagnostics.Descendants(preferences).OfType<Button>().First(b=>UI.Identity(b)=="Image");
            imageButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(100);
            check("Function icon editor applies an actual saved symbol to recording tiles and capsules",settings.FunctionIcons.TryGetValue("tools-record",out string? iconId)&&iconId=="image"&&FunctionIconCatalog.Activity(settings,"record","screen")=="image");
            Diagnostics.Descendants(preferences).OfType<Button>().First(b=>UI.Identity(b)=="Restore default icon").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(100);
            check("Function icon reset restores the original recording glyph",!settings.FunctionIcons.ContainsKey("tools-record"));
            preferences.OpenCategory("WidgetBuilder");await Task.Delay(180);
            check("Widget builder is embedded in its Settings category",Diagnostics.Descendants(preferences).OfType<Button>().Any(t=>UI.Identity(t)=="widget-builder-create"));
            preferences.OpenCategory("OrganizationTools");await Task.Delay(180);
            check("Local history privacy controls are in their own Settings category",Diagnostics.Descendants(preferences).OfType<CheckBox>().Any(c=>UI.Identity(c)=="Save notification history on this PC")&&Diagnostics.Descendants(preferences).OfType<CheckBox>().Any(c=>UI.Identity(c)=="Keep local app usage totals"));
        }
        finally{preferences.Close();}
        var clips=app.Productivity;settings.ClipboardHistory=true;foreach(var widget in settings.Widgets.Where(w=>w.Id=="clips"))widget.Enabled=true;
        app.ChangeSettings();clips.SetClipboardEnabled(true);clips.ClearClips();clips.IngestText("Synthetic document");clips.IngestText("#abcdef");
        var categorized=clips.Clips.Single(c=>c.Text=="Synthetic document");clips.SetClipCategory(categorized.Id,"Project");
        island.ShowTools("clips",false);await Settle();
        var clipSearch=Diagnostics.Descendants(island).OfType<TextBox>().Single(t=>UI.Identity(t)=="Search clipboard");
        clipSearch.Text="Project";await Settle();
        check("Clipboard category search displays only matching synthetic history",Diagnostics.Descendants(island).OfType<Button>().Count(b=>b.IsVisible&&AutomationProperties.GetAutomationId(b).StartsWith("clipboard-view:",StringComparison.Ordinal))==1);
        clipSearch.Text="";await Settle();
        var clipFilter=Diagnostics.Descendants(island).OfType<ComboBox>().Single(c=>UI.Identity(c)=="Clipboard filter");
        clipFilter.SelectedIndex=5;await Settle();
        check("Clipboard type filter keeps only matching color tiles",Diagnostics.Descendants(island).OfType<Button>().Count(b=>b.IsVisible&&AutomationProperties.GetAutomationId(b)=="clipboard-view:Color")==1&&Diagnostics.Descendants(island).OfType<Button>().Count(b=>b.IsVisible&&AutomationProperties.GetAutomationId(b).StartsWith("clipboard-view:",StringComparison.Ordinal))==1);
        clipFilter.SelectedIndex=0;await Settle();Save("smart-clipboard-filtered");
        void Save(string id)
        {
            island.UpdateLayout(); int w = (int)Math.Ceiling(island.ActualWidth), h = (int)Math.Ceiling(island.ActualHeight); var full = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); full.Render(island);
            int width = Math.Min(w, (int)Math.Ceiling(island.PaintedWidth)), height = Math.Min(h, (int)Math.Ceiling(island.PaintedHeight));
            var crop = new CroppedBitmap(full, new Int32Rect(Math.Max(0, (w-width)/2), 0, width, height)); var encoder=new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(crop)); using var file=File.Create(Path.Combine(directory,id+".png")); encoder.Save(file);
        }
    }
}
