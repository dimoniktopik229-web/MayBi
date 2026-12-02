using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Renders every Settings category of an isolated profile so layout reviews compare real pages.
internal static class SettingsGalleryDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        island.Hide();app.Settings.SettingsMaterial="Solid";app.Settings.ReduceMotion=true;app.ChangeSettings();
        if(Environment.GetCommandLineArgs().Contains("--settings-accessibility-check")){app.Settings.AccessibilityTextScale=1.5;app.Settings.AccessibilityHighContrast=true;Accessibility.Configure(app.Settings);}
        var window=new SettingsWindow(app){Width=1000,Height=750};window.Show();await Task.Delay(300);
        var quickSetup=Diagnostics.Descendants(window).OfType<Button>().Single(b=>UI.Identity(b)=="Run quick setup");
        static double Luminance(Brush brush)
        {
            if(brush is not SolidColorBrush solid)return 0;
            static double Linear(byte value){double v=value/255d;return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);}
            return .2126*Linear(solid.Color.R)+.7152*Linear(solid.Color.G)+.0722*Linear(solid.Color.B);
        }
        double ink=Luminance(quickSetup.Foreground),fill=Luminance(quickSetup.Background);
        check("Home quick setup retains readable primary action text",(Math.Max(ink,fill)+.05)/(Math.Min(ink,fill)+.05)>=4.5);
        var searchField=Diagnostics.Descendants(window).OfType<TextBox>().Single(field=>UI.Identity(field)=="Search settings");
        searchField.Text="wallpaper";await Task.Delay(50);
        // ApplyMaterial themes the whole Settings window after the search host was built.
        // Assert the final border paint; the source brush alone cannot catch recoloring.
        MayFinderAppearance.Apply(window);window.UpdateLayout();
        var searchResults=Diagnostics.Descendants(window).OfType<Border>().Single(border=>UI.Identity(border)=="Settings search results");
        check("Settings search overlay stays opaque after whole-window theming",searchResults.IsVisible && searchResults.Background is SolidColorBrush floating&&floating.Color.A==255);
        Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"settings-search-opaque.png"));searchField.Clear();
        var navigate=typeof(SettingsWindow).GetMethod("Navigate",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var categories=(System.Collections.IEnumerable)typeof(SettingsWindow).GetField("SettingsCategories",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null)!;
        // Freeze monitor containment so tall full-page captures are not clipped to the screen.
        var fitting=typeof(SettingsWindow).GetField("fittingBounds",BindingFlags.Instance|BindingFlags.NonPublic)!;fitting.SetValue(window,true);window.MaxHeight=double.PositiveInfinity;
        try
        {
            if(Environment.GetCommandLineArgs().Contains("--settings-interactive-check"))
            {
                window.OpenCategory("StartMenu");await Task.Delay(200);File.WriteAllText(Path.Combine(directory,"interactive-ready.txt"),"Isolated synthetic Settings window ready.");
                for(int i=0;i<600&&window.IsVisible;i++)await Task.Delay(1000);return;
            }
            foreach(var category in categories)
            {
                string id=(string)category.GetType().GetProperty("Id")!.GetValue(category)!;
                navigate.Invoke(window,new object[]{id});await Task.Delay(120);window.UpdateLayout();
                var tabs=(ScrollViewer)typeof(SettingsWindow).GetField("tabsViewport",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(window)!;
                var active=((System.Collections.Generic.Dictionary<string,Button>)typeof(SettingsWindow).GetField("navigationButtons",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(window)!)[id];var tabBounds=active.TransformToAncestor(tabs).TransformBounds(new Rect(active.RenderSize));
                check($"Active tab {id} is visible after navigation",tabBounds.Left>=-.5&&tabBounds.Right<=tabs.ViewportWidth+.5&&tabBounds.Top>=-.5&&tabBounds.Bottom<=tabs.ViewportHeight+.5);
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
                check($"Settings gallery {id}: all registered categories remain available",((System.Collections.Generic.Dictionary<string,Button>)typeof(SettingsWindow).GetField("navigationButtons",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(window)!).Values.Count(b=>b.Visibility==Visibility.Visible)==SettingsWindow.AuditCategories.Length);
                typeof(SettingsWindow).GetMethod("SetShowAllSettings",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(window,new object[]{true});await Task.Delay(30);window.UpdateLayout();
                var page=(FrameworkElement)typeof(SettingsWindow).GetField("page",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(window)!;
                Save(page,page.ActualWidth,page.ActualHeight,Path.Combine(directory,"settings-form-"+id+".png"),true);
                var form=Diagnostics.Descendants(window).OfType<ScrollViewer>().Single(v=>UI.Identity(v)=="Settings form viewport");var origin=page.TransformToAncestor(form).Transform(new Point());
                check($"Settings gallery {id}: page {origin.X:0}+{page.ActualWidth:0}+{page.Margin.Right:0} within viewport {form.ViewportWidth:0} of {form.ActualWidth:0}",origin.X+page.ActualWidth<=form.ViewportWidth+.5);
            }
            // The sidebar remains left of the page at each supported window size.
            foreach(var size in new[]{(960d,720d),(1400d,900d),(760d,700d),(760d,420d)})
            {
                window.Width=size.Item1;window.Height=size.Item2;await Task.Delay(120);navigate.Invoke(window,new object[]{"Appearance"});await Task.Delay(80);window.UpdateLayout();
                Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,$"settings-narrow-{size.Item1:0}.png"));
                var narrowPage=(FrameworkElement)typeof(SettingsWindow).GetField("page",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(window)!;
                var chooser=Diagnostics.Descendants(window).OfType<ScrollViewer>().Single(c=>UI.Identity(c)=="Settings category viewport");
                check($"Narrow {size.Item1:0}: sidebar visible and page laid out (page {narrowPage.ActualWidth:0}, window {window.ActualWidth:0})",chooser.IsVisible && chooser.HorizontalScrollBarVisibility==ScrollBarVisibility.Disabled && chooser.VerticalScrollBarVisibility==ScrollBarVisibility.Auto && chooser.TransformToAncestor(window).Transform(new Point()).X<narrowPage.TransformToAncestor(window).Transform(new Point()).X && narrowPage.ActualWidth>0);
            }
            typeof(SettingsWindow).GetMethod("SetShowAllSettings",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(window,new object[]{false});window.Width=1000;window.Height=750;await Task.Delay(80);
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var settingsPage=(Panel)typeof(SettingsWindow).GetField("page",flags)!.GetValue(window)!;
            string[] Sections()=>settingsPage.Children.OfType<Border>().Select(b=>b.Tag as string).Where(t=>t!=null).ToArray()!;
            Button Nav(string id)=>((System.Collections.Generic.Dictionary<string,Button>)typeof(SettingsWindow).GetField("navigationButtons",flags)!.GetValue(window)!)[id];
            navigate.Invoke(window,new object[]{"StartMenu"});window.UpdateLayout();
            check("Essentials: Start monitoring appears before launcher settings",Sections().SequenceEqual(new[]{"Start monitoring","MayBi Start"}));
            navigate.Invoke(window,new object[]{"Appearance"});window.UpdateLayout();
            check("Essentials: Look & colors shows theme, pet appearance, shape and colors",Sections().SequenceEqual(new[]{"Theme","Pet appearance","Shape","Color & material"}));
            check("Essentials: detailed pages stay in sidebar navigation",Nav("Motion").Visibility==Visibility.Visible && Nav("Controls").Visibility==Visibility.Visible && Nav("Appearance").Visibility==Visibility.Visible);
            check("Essentials: a disclosure card offers every setting",Diagnostics.Descendants(settingsPage).OfType<Button>().Any(b=>AutomationProperties.GetAutomationId(b)=="Show all settings"));
            navigate.Invoke(window,new object[]{"Content"});window.UpdateLayout();
            check("Essentials: clipboard capture stays reachable from widgets",Sections().Contains("Clipboard history"));
            var open=typeof(SettingsWindow).GetMethod("OpenSettingsSearchResult",flags)!;
            open.Invoke(window,new object[]{new SettingsSearchItem("Quiet hours","Notifications","Quiet hours and snooze","illustrated-control:quiet","quiet")});
            await window.Dispatcher.InvokeAsync(window.UpdateLayout,System.Windows.Threading.DispatcherPriority.Loaded);
            check("Essentials: search opens a detailed section directly",Diagnostics.Descendants(settingsPage)
                .OfType<Expander>().Any(expander=>UI.Identity(expander)=="section:Quiet hours and snooze"&&expander.IsExpanded&&expander.IsVisible));
            navigate.Invoke(window,new object[]{"Appearance"});window.UpdateLayout();
            check("Essentials: leaving a search result restores theme, pet appearance, shape and colors",Sections().SequenceEqual(new[]{"Theme","Pet appearance","Shape","Color & material"}));
            typeof(SettingsWindow).GetMethod("SetShowAllSettings",flags)!.Invoke(window,new object[]{true});window.UpdateLayout();
            check("Show all: every Look & colors section returns",Sections().Contains("Typography") && Sections().Contains("Surface") && Nav("Motion").Visibility==Visibility.Visible && app.Settings.SettingsShowAll);
            typeof(SettingsWindow).GetMethod("SetShowAllSettings",flags)!.Invoke(window,new object[]{false});window.UpdateLayout();
            check("Show essentials only restores theme, pet appearance, shape and colors",Sections().SequenceEqual(new[]{"Theme","Pet appearance","Shape","Color & material"}) && !app.Settings.SettingsShowAll);
            var commit=typeof(SettingsWindow).GetMethod("CommitSettings",flags)!;
            string file=Path.Combine(app.Store.DirectoryPath,"settings.json");
            var json=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!;json["DiagnosticUnknownField"]="retained";File.WriteAllText(file,json.ToJsonString());
            string oldColor=app.Settings.Background;app.Settings.Background="#182028";
            typeof(SettingsWindow).GetMethod("Save",flags)!.Invoke(window,null);await Task.Delay(350);
            check("Settings debounce persists values and preserves unknown fields",app.Store.Load<Settings>("settings").Background=="#182028"&&System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!["DiagnosticUnknownField"]?.ToString()=="retained");
            typeof(SettingsWindow).GetMethod("UndoSettings",flags)!.Invoke(window,null);
            check("Settings limited Undo persists original appearance",app.Store.Load<Settings>("settings").Background==oldColor);
            using(var locked=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.None))
            {app.Settings.Background="#25221E";commit.Invoke(window,null);check("Write failure shows Retry save",!app.SettingsSaveSucceeded&&Diagnostics.Descendants(window).OfType<Button>().Any(b=>UI.Identity(b)=="Retry save"&&b.IsVisible));}
            commit.Invoke(window,null);check("Retry save persists after write failure",app.SettingsSaveSucceeded&&app.Store.Load<Settings>("settings").Background=="#25221E");
            foreach(string id in new[]{"Motion","Controls","Clipboard","System"}){navigate.Invoke(window,new object[]{id});window.UpdateLayout();check("Explicit detailed category has content without changing global detail: "+id,settingsPage.Children.Count>0&&!app.Settings.SettingsShowAll);}
            window.Width=760;window.Height=300;navigate.Invoke(window,new object[]{"StartMenu"});await Task.Delay(100);Save(window,window.ActualWidth,window.ActualHeight,Path.Combine(directory,"settings-minimum-760x300.png"));
            var minimumForm=Diagnostics.Descendants(window).OfType<ScrollViewer>().Single(v=>UI.Identity(v)=="Settings form viewport");
            check("Minimum window retains a usable form with large text and save actions",minimumForm.ActualHeight>=64);
            navigate.Invoke(window,new object[]{"Home"});await Task.Delay(50);Nav("Home").Focus();
            Nav("Home").RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(window),0,System.Windows.Input.Key.Down){RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent});await Task.Delay(50);
            check("Arrow key selects the next category",Diagnostics.CurrentSettingsCategory(window)=="Application");

        }
        finally{fitting.SetValue(window,false);window.Close();}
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
