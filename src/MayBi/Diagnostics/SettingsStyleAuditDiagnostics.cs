using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

internal static class SettingsStyleAuditDiagnostics
{
    private static readonly DependencyProperty WorkspaceBody = (DependencyProperty)typeof(SettingsWindow)
        .GetField("WorkspaceBodyProperty",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null)!;
    private static readonly FieldInfo PreviewBody=typeof(SettingsWindow).GetField("appearancePreviewBody",BindingFlags.Instance|BindingFlags.NonPublic)!;
    private static readonly HashSet<string> OldAccents = new(StringComparer.Ordinal)
    {
        "#FFC7FF91", "#FF8FAD71", "#FF1C2716", "#FF28302A", "#FF36402D"
    };

    private sealed class CategoryCoverage
    {
        internal HashSet<DependencyObject> Inspected { get; } = [];
        internal List<string> Inventory { get; } = [];
        internal List<string> Issues { get; } = [];
        internal List<string> Previews { get; } = [];
        internal int Controls, Tiles, IllustratedTiles, Nested, Menus, UnavailableMenus, Images, Glyphs;
    }

    internal static async Task Run(SettingsWindow window, string directory, Action<string, bool> check)
    {
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var page = (Panel)typeof(SettingsWindow).GetField("page", hidden)!.GetValue(window)!;
        if(Environment.GetCommandLineArgs().Contains("--settings-style-audit-narrow"))
        {
            typeof(SettingsWindow).GetField("fittingBounds",hidden)!.SetValue(window,true);
            window.Width=660;
            window.Height=700;
            await Settle(window);
        }
        var lines = new List<string>
        {
            "Category\tTiles\tTile art\tSubsections\tControls\tOpened menus\tUnavailable menus\tImages\tGlyphs\tIssues"
        };
        var previewLines=new List<string>{"Category\tSection\tScene after opening\tPreview controls in editor"};
        foreach (var category in SettingsWindow.AuditCategories)
        {
            window.OpenCategory(category.Id);
            await Settle(window);
            var coverage = new CategoryCoverage();
            var tiles = Visible<Expander>(page)
                .Where(tile => UI.Identity(tile).StartsWith("section:", StringComparison.Ordinal))
                .ToArray();
            foreach (var tile in tiles)
            {
                coverage.Tiles++;
                bool artwork = tile.Header is FrameworkElement header &&
                    Diagnostics.Descendants(header).Any(IsIllustration);
                if (artwork) coverage.IllustratedTiles++;
                else coverage.Issues.Add(UI.Identity(tile) + " has no rendered illustration or glyph");
                await InspectSection(window, tile, coverage, nested: false);
            }
            await InspectControls(window, page, coverage);
            if (category.Id == "Home")
            {
                var homeTiles = Visible<Button>(page)
                    .Where(tile => UI.Identity(tile).StartsWith("home-section:", StringComparison.Ordinal)).ToArray();
                coverage.Tiles += homeTiles.Length;
                foreach (var tile in homeTiles)
                {
                    if (Diagnostics.Descendants(tile).Any(IsIllustration)) coverage.IllustratedTiles++;
                    else coverage.Issues.Add(UI.Identity(tile) + " has no rendered illustration or glyph");
                }
            }
            string title = Localization.Text(category.Title);
            check($"{title}: every reachable tile and menu renders ({coverage.Tiles} tiles, {coverage.Nested} subsections, " +
                $"{coverage.Controls} controls, {coverage.Menus} menus): {string.Join("; ",coverage.Issues)}",
                coverage.Controls > 0 && coverage.Issues.Count == 0);
            lines.Add(string.Join("\t", title, coverage.Tiles, coverage.IllustratedTiles, coverage.Nested, coverage.Controls,
                coverage.Menus, coverage.UnavailableMenus, coverage.Images, coverage.Glyphs, string.Join("; ", coverage.Issues)));
            File.WriteAllLines(Path.Combine(directory,"settings-catalogue-coverage.tsv"),lines);
            previewLines.AddRange(coverage.Previews.Select(row=>category.Id+"\t"+row));
            File.WriteAllLines(Path.Combine(directory,"settings-preview-coverage.tsv"),previewLines);
            File.WriteAllLines(Path.Combine(directory,"settings-controls-"+category.Id+".txt"),coverage.Inventory);
            StartVisualDiagnostics.Save(window,Path.Combine(directory,"settings-audit-"+category.Id+".png"),1);
        }
        await SettingsEditorLayoutDiagnostics.Run(window,directory,check);
        await CheckWeatherPreview(window,directory,check);
        await CheckDockEditors(window,directory,check);
    }

    private static async Task InspectSection(SettingsWindow window, Expander disclosure, CategoryCoverage result, bool nested)
    {
        if (!result.Inspected.Add(disclosure)) return;
        if (nested) result.Nested++;
        string name = UI.Identity(disclosure);
        result.Inventory.Add("Section: "+name);
        bool wasExpanded = disclosure.IsExpanded;
        disclosure.IsExpanded = true;
        await Settle(window);
        FrameworkElement? content = disclosure.Content as FrameworkElement ??
            disclosure.GetValue(WorkspaceBody) as FrameworkElement;
        if (content?.IsVisible != true)
            result.Issues.Add(name+" did not open its editor");
        else
        {
            if(!nested)
                result.Previews.Add($"{name}\t{PreviewKind(window)}\t{Visible<Button>(content).Count(HasPreviewAction)}");
            var sections = Visible<Expander>(content).ToArray();
            await InspectControls(window,content,result);
            foreach (var section in sections)
                await InspectSection(window, section, result, nested: true);
        }
        if (!wasExpanded) disclosure.IsExpanded = false;
        await Settle(window);
    }

    private static string PreviewKind(SettingsWindow window)=>((Border)PreviewBody.GetValue(window)!).Child switch
    {
        null=>"none",
        TextBlock or SettingEffectPreview.Sample {HasVisualEffect:false}=>"text",
        FrameworkElement element=>element.GetType().Name,
        _=>"other"
    };

    private static bool HasPreviewAction(Button button)
    {
        string identity=UI.Identity(button);
        return identity.StartsWith("preview:",StringComparison.Ordinal)||identity.StartsWith("inline-preview:",StringComparison.Ordinal)||
            identity.StartsWith("general-preview:",StringComparison.Ordinal)||identity.StartsWith("illustrated-preview:",StringComparison.Ordinal)||
            identity.StartsWith("appearance-preview:",StringComparison.Ordinal);
    }

    private static async Task CheckWeatherPreview(SettingsWindow window,string directory,Action<string,bool> check)
    {
        window.OpenCategory("Weather");await Settle(window);
        Visible<Expander>(window).Single(item=>UI.Identity(item)=="section:Weather").IsExpanded=true;await Settle(window);
        const BindingFlags hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        var draft=(Settings)typeof(SettingsWindow).GetProperty("Draft",hidden)!.GetValue(window)!;
        var app=(App)typeof(SettingsWindow).GetField("app",hidden)!.GetValue(window)!;
        string original=draft.WeatherUnits,live=app.Settings.WeatherUnits;
        var preview=(Border)PreviewBody.GetValue(window)!;
        bool Shows(string unit)=>Diagnostics.Descendants(preview).OfType<TextBlock>().Any(text=>text.Text.Contains(unit,StringComparison.Ordinal));
        try
        {
            foreach(var (units,suffix) in new[]{("Celsius","°C"),("Fahrenheit","°F")})
            {
                var button=Visible<Button>(window).Single(item=>AutomationProperties.GetAutomationId(item)=="WeatherUnits:"+units);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Settle(window);
                check("Weather draft preview shows "+units+" without applying live settings",
                    draft.WeatherUnits==units&&app.Settings.WeatherUnits==live&&Shows(suffix)&&
                    Diagnostics.Descendants(preview).OfType<FrameworkElement>().Any(item=>AutomationProperties.GetAutomationId(item)=="settings-weather-preview"));
                StartVisualDiagnostics.Save(window,Path.Combine(directory,"settings-weather-"+units+".png"));
            }
        }
        finally
        {
            var button=Visible<Button>(window).Single(item=>AutomationProperties.GetAutomationId(item)=="WeatherUnits:"+original);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Settle(window);
        }
    }
    private static async Task CheckDockEditors(SettingsWindow window,string directory,Action<string,bool> check)
    {
        window.OpenCategory("MayDock");await Settle(window);
        var utilities=Visible<Expander>(window).Single(item=>UI.Identity(item)=="section:Utility icons");
        utilities.IsExpanded=true;await Settle(window);
        var utility=Visible<CheckBox>(window).Single(item=>UI.Identity(item)=="Recycle bin");
        var eye=Visible<Button>(window).Single(item=>UI.Identity(item)=="preview:utility:recycle");
        bool? original=utility.IsChecked;
        eye.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Settle(window);
        var preview=(Border)PreviewBody.GetValue(window)!;
        var viewport=(ScrollViewer)typeof(SettingsWindow).GetField("appearanceRailScroll",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(window)!;
        bool DockPreview()
        {
            var rail=Diagnostics.Descendants(preview).OfType<Canvas>()
                .FirstOrDefault(canvas=>AutomationProperties.GetAutomationId(canvas)=="MayDockSettingsRail");
            if(rail==null||rail.ActualWidth<=0||rail.ActualHeight<=0)return false;
            var bounds=rail.TransformToAncestor(viewport).TransformBounds(new Rect(rail.RenderSize));
            return bounds.Top>=0&&bounds.Bottom<=viewport.ViewportHeight+4;
        }
        check("Dock utility editor exposes a real dock preview without changing its toggle",DockPreview()&&utility.IsChecked==original);
        StartVisualDiagnostics.Save(window,Path.Combine(directory,"settings-dock-utility.png"));
        var pinned=Visible<Expander>(window).Single(item=>UI.Identity(item)=="section:Pinned items");
        pinned.IsExpanded=true;await Settle(window);
        var add=Visible<Button>(window).Single(item=>UI.Identity(item)=="Add installed app");
        check("Dock pinned items has its own editor, semantic action and native preview",add.Content is Panel&&DockPreview());
        StartVisualDiagnostics.Save(window,Path.Combine(directory,"settings-dock-pinned.png"));
        window.OpenCategory("Performance");await Settle(window);
        var rendering=Visible<Expander>(window).Single(item=>UI.Identity(item)=="section:Advanced rendering");
        rendering.IsExpanded=true;await Settle(window);
        check("Advanced rendering opens its comparison preview",Diagnostics.Descendants((Border)PreviewBody.GetValue(window)!)
            .OfType<FrameworkElement>().Any(element=>AutomationProperties.GetAutomationId(element)=="illustrated-scene:render"));
    }

    private static async Task InspectControls(SettingsWindow window, DependencyObject root, CategoryCoverage result)
    {
        foreach (var item in Diagnostics.Descendants(root).OfType<FrameworkElement>().Where(element=>element.IsVisible).ToArray())
        {
            if (!IsSettingControl(item) && !IsIllustration(item)) continue;
            if (!result.Inspected.Add(item)) continue;
            if (item is Image or Border {Background:ImageBrush}) result.Images++;
            if (item is System.Windows.Shapes.Path) result.Glyphs++;
            if (!IsSettingControl(item)) continue;
            string name = UI.Identity(item);
            result.Inventory.Add($"{item.GetType().Name}\t{name}");
            result.Controls++;
            if (item is CheckBox && OldColor(item.TryFindResource("CheckedFill")) ||
                item is Slider && OldColor(item.TryFindResource("Accent")))
            {
                result.Issues.Add(name+" uses the old Settings accent");
            }
            if (item is ComboBox combo)
                await InspectMenu(window,combo,name,result);
            if (item.ContextMenu is {Items.Count:>0} context && item.IsEnabled)
            {
                context.PlacementTarget=item;
                context.IsOpen=true;
                await Settle(window);
                if(context.IsOpen && context.ActualWidth>0 && context.ActualHeight>0) result.Menus++;
                else result.Issues.Add(name+" opened an empty context menu");
                context.IsOpen=false;
                await Settle(window);
            }
        }
    }

    private static async Task InspectMenu(SettingsWindow window,ComboBox combo,string name,CategoryCoverage result)
    {
        if (!combo.IsEnabled || combo.Items.Count == 0)
        {
            result.UnavailableMenus++;
            return;
        }
        combo.ApplyTemplate();
        if (combo.Template.FindName("PART_Popup",combo) is not Popup popup)
        {
            result.Issues.Add(name+" has no dropdown popup");
            return;
        }
        int selected = combo.SelectedIndex;
        combo.IsDropDownOpen = true;
        await Settle(window);
        if (!popup.IsOpen || popup.Child is not FrameworkElement {ActualWidth:>0,ActualHeight:>0})
            result.Issues.Add(name+" opened an empty popup");
        else result.Menus++;
        combo.IsDropDownOpen = false;
        await Settle(window);
        if (popup.IsOpen || combo.SelectedIndex != selected)
            result.Issues.Add(name+" changed selection or stayed open on close");
    }

    private static bool IsSettingControl(FrameworkElement element) => element is ComboBox ||
        element is Button or CheckBox or Slider or TextBox or PasswordBox or ListBox or RadioButton
        && UI.Identity(element).Length>0;

    private static IEnumerable<T> Visible<T>(DependencyObject root) where T:FrameworkElement =>
        Diagnostics.Descendants(root).OfType<T>().Where(element=>element.IsVisible&&element.ActualWidth>0);

    private static bool IsIllustration(DependencyObject item) => item is Image {Source:ImageSource} or
        Border {Background:ImageBrush {ImageSource:ImageSource}} or System.Windows.Shapes.Path {Data:Geometry}
        || item is FrameworkElement {ActualWidth:>0,ActualHeight:>0} element &&
            element.GetType().Name is "Miniature" or "SettingIllustration";

    private static bool OldColor(object? brush) => brush is SolidColorBrush solid && OldAccents.Contains(solid.Color.ToString());
    private static async Task Settle(Window window) =>
        await window.Dispatcher.InvokeAsync(window.UpdateLayout,DispatcherPriority.ApplicationIdle);
}
