using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace MayBi;
// Isolated, synthetic settings and real island snapshots for the appearance port.
internal static class AppearancePortDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        app.Settings.ReduceMotion=true;app.Settings.SettingsShowAll=true;app.Settings.HideFullscreen=app.Settings.HideMaximized=app.Settings.AlwaysTucked=false;
        app.Settings.SettingsMaterial="Native Acrylic";app.Settings.Width=400;app.Settings.PanelWidth=526;app.Settings.PetLiveReactions=false;
        var window=new SettingsWindow(app){Width=1000,Height=750,ShowActivated=false};window.Show();
        try
        {
            CheckContours();
            foreach(string style in AppearanceTheme.Choices)
            {
                app.Settings.MayFinderStyle=style;app.Settings.CollapsedSameColor=null;app.ChangeSettings();window.OpenCategory("Appearance");await Task.Delay(220);window.UpdateLayout();
                Diagnostics.Descendants(window).OfType<Expander>().Single(section=>UI.Identity(section)=="section:Theme").IsExpanded=true;
                await Settle();
                var choice=Diagnostics.Descendants(window).OfType<ComboBox>().Single(c=>UI.Identity(c)=="illustrated-control:style");
                check("Appearance theme has all four choices "+style,choice.Items.Count==4 && choice.SelectedIndex==Array.IndexOf(AppearanceTheme.Choices,style));
                check("Legacy island material remains opt-in "+style,app.Settings.CollapsedSameColor==null);
                CheckPreviewContrast(style);Save(window,"settings-theme-"+style.ToLowerInvariant());
                var openingIsland=Diagnostics.Descendants(window).OfType<Grid>().Single(node=>UI.Identity(node)=="appearance-theme-island");
                check("Appearance opens immediately with a readable island "+style,openingIsland.ActualWidth>=330&&openingIsland.ActualHeight>=100);
            }
            await CheckLiveTheme();
            await CheckSettingsWindowDraft();
            app.Settings.MayFinderStyle="Glass";app.Settings.CollapsedSameColor=false;app.Settings.Background="#182028";app.Settings.CollapsedBackground="#E3D2AF";app.Settings.CollapsedOpacity=.55;app.ChangeSettings();
            window.OpenCategory("Appearance");await Task.Delay(200);
            Diagnostics.Descendants(window).OfType<Expander>().Single(section=>UI.Identity(section)=="section:Color & material").IsExpanded=true;
            window.UpdateLayout();
            var collapsed=Diagnostics.Descendants(window).OfType<Button>().Single(row=>UI.Identity(row)=="appearance-row:collapsedOpacity");
            collapsed.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(80);
            CheckPreviewContrast("separate colors");Save(window,"settings-separate-colors");
            check("Closed island colors keep the authored island height",Diagnostics.Descendants(window).OfType<IslandSettingDemo>()
                .SelectMany(Diagnostics.Descendants).OfType<IslandSurface>().Any(surface=>surface.ActualHeight>=app.Settings.Height*.85));
            check("Independent collapsed opacity control is visible",Diagnostics.Descendants(window).OfType<Slider>().Any(c=>UI.Identity(c)=="illustrated-control:collapsedOpacity"&&c.IsVisible));
            window.Hide();island.Show();island.Collapse();await Task.Delay(180);Save(island,"island-custom-closed");
            island.Reveal();await Task.Delay(180);Save(island,"island-custom-expanded");
            check("Appearance fixture never connects voice or shares a screen",!app.Assistant.VoiceConnected && !app.Assistant.Desktop.Sharing);
        }
        finally{window.Close();}
        async Task Settle()
        {
            await Task.Delay(80);
            window.UpdateLayout();
        }
        T Find<T>(string id) where T:FrameworkElement =>
            Diagnostics.Descendants(window).OfType<T>().Single(element=>UI.Identity(element)==id);
        bool KeyPress(FrameworkElement element,Key key)
        {
            var args=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(element)!,Environment.TickCount,key)
            {
                RoutedEvent=Keyboard.PreviewKeyDownEvent
            };
            element.RaiseEvent(args);
            return args.Handled;
        }
        async Task CheckLiveTheme()
        {
            string committedStyle=app.Settings.MayFinderStyle,committedPalette=app.Settings.GlassPalette;
            double committedOpacity=app.Settings.GlassOpacity,committedStrength=app.Settings.GlassTintStrength;
            window.Width=1100;
            await Settle();
            var choice=Find<ComboBox>("illustrated-control:style");
            choice.SelectedIndex=0;
            await Settle();
            var scene=Find<Border>("appearance-theme-wallpaper");
            var desktop=(Panel)scene.Child;
            var islandFrame=Find<Grid>("appearance-theme-island");
            var material=Diagnostics.Descendants(islandFrame).OfType<IslandSurface>().Single();
            var viewport=Find<ScrollViewer>("preview-content-viewport");
            var light=Find<Button>("appearance-theme-light-sample");
            var dark=Find<Button>("appearance-theme-dark-sample");
            Rect Bounds(FrameworkElement element,Visual owner)=>element.TransformToAncestor(owner).TransformBounds(new Rect(element.RenderSize));
            bool InViewport(FrameworkElement element)=>Bounds(element,viewport).Bottom<=viewport.ActualHeight+.5;
            check("The theme preview uses native playback controls on a large island over artwork",
                desktop.Background is ImageBrush && islandFrame.ActualWidth>=330 && islandFrame.ActualHeight>=100 &&
                Diagnostics.Descendants(islandFrame).OfType<Button>().Count()==3 && InViewport(light) && InViewport(dark));
            var density=Find<Slider>("illustrated-control:glassOpacity");
            density.Value=20;
            await Settle();
            var thin=((SolidColorBrush)material.Fill).Color;
            Save(window,"theme-preview-glass-20-light-1100");
            density.Value=100;
            await Settle();
            var dense=((SolidColorBrush)material.Fill).Color;
            check("The density editor changes the glass opacity in the current scene",thin.A<dense.A && dense.A==255);
            Find<ComboBox>("illustrated-control:palette").SelectedIndex=2;
            await Settle();
            var warm=((SolidColorBrush)material.Fill).Color;
            check("The Warm preset paints the real glass surface",warm.R>warm.B && warm!=dense);
            var tint=Find<ColorPicker>("illustrated-control:tint");
            var swatch=Diagnostics.Descendants(tint).OfType<Button>().Single(button=>Equals(button.ToolTip,"#8195B8"));
            swatch.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var strength=Find<Slider>("illustrated-control:tintStrength");
            strength.Value=0;
            await Settle();
            var neutral=((SolidColorBrush)material.Fill).Color;
            strength.Value=100;
            await Settle();
            var custom=((SolidColorBrush)material.Fill).Color;
            check("Picking a custom color and changing its intensity repaints the current material",custom.B>custom.R && custom!=neutral);
            dark.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Settle();
            check("Comparing dark wallpaper keeps the drafted material and selected button",
                ReferenceEquals(scene,Find<Border>("appearance-theme-wallpaper")) && Equals(custom,((SolidColorBrush)material.Fill).Color) &&
                AutomationProperties.GetItemStatus(dark)==Localization.Text("Selected for live preview"));
            Save(window,"theme-preview-glass-custom-dark-1100");
            choice.SelectedIndex=3;
            await Settle();
            light.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Settle();
            check("The Windows theme preview shows the light Windows material",ReferenceEquals(material.Fill,SurfaceMaterial.Light));
            Save(window,"theme-preview-windows-light-1100");
            dark.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Settle();
            check("The Windows theme preview also shows the dark Windows material",ReferenceEquals(material.Fill,SurfaceMaterial.Dark));
            Save(window,"theme-preview-windows-dark-1100");
            var stored=app.Store.Load<Settings>("settings");
            check("Theme, density, tint and intensity remain in the draft before Apply",
                app.Settings.MayFinderStyle==committedStyle && stored.MayFinderStyle==committedStyle &&
                stored.GlassOpacity==committedOpacity && stored.GlassPalette==committedPalette && stored.GlassTintStrength==committedStrength);
            var grip=Find<Thumb>("settings-preview-resize");
            bool shortKey=KeyPress(grip,Key.Home);
            await Settle();
            Size shortScene=scene.RenderSize,shortIsland=islandFrame.RenderSize;
            bool tallKey=KeyPress(grip,Key.End);
            await Settle();
            check("The keyboard splitter extends the wallpaper without scaling the sample island",
                shortKey && tallKey && scene.ActualHeight>shortScene.Height+50 &&
                Math.Abs(islandFrame.ActualWidth-shortIsland.Width)<20 && Math.Abs(islandFrame.ActualHeight-shortIsland.Height)<1);
            Save(window,"theme-preview-tall-1100");

            window.Width=660;
            await Settle();
            check("The 660 DIP window keeps the theme island and both comparison buttons in the preview",
                window.ActualWidth<=661 && scene.ActualWidth<=viewport.ActualWidth &&
                Bounds(islandFrame,scene).Right<=scene.ActualWidth && InViewport(light) && InViewport(dark));
            Save(window,"theme-preview-narrow-660");
            double initialTextScale=app.Settings.AccessibilityTextScale;
            try
            {
                Accessibility.Configure(new Settings{AccessibilityTextScale=1.5});
                window.OpenCategory("Appearance");
                await Settle();
                var narrowScene=Find<Border>("appearance-theme-wallpaper");
                var narrowFrame=Find<Grid>("appearance-theme-island");
                var title=Diagnostics.Descendants(narrowFrame).OfType<TextBlock>().Single(text=>text.Text==Localization.Text("Quiet road"));
                var progress=Diagnostics.Descendants(narrowFrame).OfType<ProgressBar>().Single();
                var time=Diagnostics.Descendants(narrowFrame).OfType<TextBlock>().Single(text=>text.Text=="1:18");
                var scaledViewport=Find<ScrollViewer>("preview-content-viewport");
                var scaledLight=Find<Button>("appearance-theme-light-sample");
                var scaledDark=Find<Button>("appearance-theme-dark-sample");
                check("The theme preview preserves 150 percent text at 660 DIP",
                    title.FontSize>=30 && title.ActualHeight>=title.FontSize && Bounds(narrowFrame,narrowScene).Right<=narrowScene.ActualWidth);
                check("The playback timeline and both comparison buttons fit the 150 percent layout",
                    progress.ActualHeight>=3 && time.ActualHeight>=time.FontSize &&
                    Bounds(progress,narrowFrame).Bottom<narrowFrame.ActualHeight &&
                    Bounds(progress,scaledViewport).Bottom<=scaledViewport.ActualHeight+.5 &&
                    Bounds(scaledLight,scaledViewport).Bottom<=scaledViewport.ActualHeight+.5 &&
                    Bounds(scaledDark,scaledViewport).Bottom<=scaledViewport.ActualHeight+.5);
                File.WriteAllText(Path.Combine(directory,"theme-preview-layout-150.txt"),
                    "Viewport="+scaledViewport.RenderSize+Environment.NewLine+"Island="+narrowFrame.RenderSize+Environment.NewLine+
                    "Timeline="+Bounds(progress,scaledViewport)+Environment.NewLine+"Light="+Bounds(scaledLight,scaledViewport)+Environment.NewLine+
                    "Dark="+Bounds(scaledDark,scaledViewport));
                Save(window,"theme-preview-narrow-660-text150");
            }
            finally
            {
                Accessibility.Configure(new Settings{AccessibilityTextScale=initialTextScale});
                Find<Button>("Discard changes").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                window.Width=1100;
            }
        }
        async Task CheckSettingsWindowDraft()
        {
            string committed=app.Settings.SettingsMaterial;
            var link=SettingsWindow.AuditSearchIndex().Single(item=>item.Control=="appearance-row:material");
            check("Settings material search belongs to its own application category",link.Category=="SettingsWindowAppearance");
            window.OpenSettingsSearchResult(new("Settings material","Appearance","Settings material","appearance-row:material",""));
            await Settle();
            var choice=Find<ComboBox>("illustrated-control:material");
            check("Legacy material links open the dedicated category",Diagnostics.Descendants(window).Any(element=>UI.Identity(element)=="settingswindowappearance-live-preview"));
            choice.SelectedIndex=Array.IndexOf(SettingsBackdrop.Choices,committed=="Native Mica"?"Native Acrylic":"Native Mica");
            await Settle();
            check("The settings preview has real controls at readable size",Diagnostics.Descendants(window).OfType<TextBox>().Any(input=>UI.Identity(input)=="settings-material-preview-input"&&input.FontSize>=12));
            check("Material choice remains in the draft",app.Settings.SettingsMaterial==committed&&app.Store.Load<Settings>("settings").SettingsMaterial==committed);
            Find<Button>("settings-material-native-preview").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Settle();
            var native=window.OwnedWindows.OfType<Window>().Single(w=>UI.Identity(w)=="settings-material-native-window");
            check("Native material comparison uses an independent ordinary window",native.IsVisible&&!native.AllowsTransparency&&native.WindowStyle==WindowStyle.None);
            check("Native comparison reports its applied backdrop or supported fallback",Array.IndexOf(SettingsBackdrop.Choices,AutomationProperties.GetItemStatus(native))>=0);
            var materialStatus=Diagnostics.Descendants(native).OfType<TextBlock>().Single(text=>UI.Identity(text)=="settings-material-native-status");
            check("Native comparison keeps the complete wrapping status visible at its default size",
                materialStatus.TextWrapping==TextWrapping.Wrap&&
                materialStatus.TransformToAncestor(native).TransformBounds(new Rect(materialStatus.RenderSize)).Bottom<=native.ActualHeight);
            Save(native,"settings-material-native-window");
            native.Close();
            Find<Button>("Discard changes").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Settle();
            check("Discard restores the material editor",Find<ComboBox>("illustrated-control:material").SelectedIndex==Array.IndexOf(SettingsBackdrop.Choices,committed));
            Find<ComboBox>("illustrated-control:material").SelectedIndex=0;
            Find<Button>("Apply changes").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Settle();
            check("Apply persists the settings-window material independently",app.Settings.SettingsMaterial=="Solid"&&app.Store.Load<Settings>("settings").SettingsMaterial=="Solid");
            Find<ComboBox>("illustrated-control:material").SelectedIndex=Array.IndexOf(SettingsBackdrop.Choices,committed);
            Find<Button>("Apply changes").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Settle();
            window.OpenCategory("Appearance");
            await Settle();
            window.OpenCategory("Layout");
            await Settle();
            var zoom=Find<Button>("GeometryPreviewZoom");
            var sampleIsland=Find<Button>("GeometryPreviewIsland");
            check("Layout opens with a readable close-up and keeps the desktop overview action",
                zoom.IsVisible&&AutomationProperties.GetName(zoom)==Localization.Text("Show desktop around the island")&&
                sampleIsland.TransformToAncestor(window).TransformBounds(new Rect(sampleIsland.RenderSize)).Height>=28);
            check("The desktop overview action wraps its complete caption",zoom.Content is TextBlock zoomCaption&&
                zoomCaption.TextWrapping==TextWrapping.Wrap&&zoomCaption.ActualHeight>=zoomCaption.DesiredSize.Height-.5);
            Save(window,"layout-readable-entry");
            zoom.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Settle();
            check("Layout still offers the complete synthetic desktop",AutomationProperties.GetName(zoom)==Localization.Text("Enlarge the island"));
            Save(window,"layout-desktop-overview");
            window.OpenCategory("Appearance");
            await Settle();
        }
        void CheckContours()
        {
            window.OpenCategory("Appearance");
            var production=(Border)Diagnostics.Descendants(window).OfType<Expander>().Single(section=>UI.Identity(section)=="section:Theme").Parent;
            // Fresh instance of the actual production card type, so removing a
            // live element cannot carry stale render visibility into the probe.
            var outline=(Border)Activator.CreateInstance(production.GetType(),nonPublic:true)!;
            outline.Child=null;outline.Background=null;outline.BorderBrush=Brushes.White;outline.Width=96;outline.Height=56;
            outline.CornerRadius=new(15);outline.BorderThickness=new(1);outline.Margin=new(0);outline.Padding=new(0);
            var scene=new Grid{Width=96,Height=56,Children={outline}};
            foreach(double scale in new[]{1d,1.25,1.5,2})
            {
                VisualTreeHelper.SetRootDpi(scene,new DpiScale(scale,scale));
                scene.Measure(new Size(96,56));scene.Arrange(new Rect(0,0,96,56));scene.UpdateLayout();
                var contour=new RenderTargetBitmap((int)Math.Ceiling(96*scale),(int)Math.Ceiling(56*scale),96*scale,96*scale,PixelFormats.Pbgra32);
                contour.Render(scene);
                var native=new Border{Width=96,Height=56,CornerRadius=new(15),BorderThickness=new(1),BorderBrush=Brushes.White};
                VisualTreeHelper.SetRootDpi(native,new DpiScale(scale,scale));
                native.Measure(new Size(96,56));native.Arrange(new Rect(0,0,96,56));native.UpdateLayout();
                var reference=new RenderTargetBitmap(contour.PixelWidth,contour.PixelHeight,96*scale,96*scale,PixelFormats.Pbgra32);
                reference.Render(native);
                var contourPixels=new byte[contour.PixelWidth*contour.PixelHeight*4];contour.CopyPixels(contourPixels,contour.PixelWidth*4,0);
                var referencePixels=new byte[contourPixels.Length];reference.CopyPixels(referencePixels,reference.PixelWidth*4,0);
                double error=0,nativeError=0;int points=0;
                for(int y=0;y<(int)(16*scale);y++)for(int x=0;x<(int)(16*scale);x++)
                {
                    double coverage=0;
                    for(int sy=0;sy<32;sy++)for(int sx=0;sx<32;sx++)
                    {
                        double px=(x+(sx+.5)/32)/scale,py=(y+(sy+.5)/32)/scale;
                        double dx=Math.Min(0,px-15),dy=Math.Min(0,py-15),distance=dx*dx+dy*dy;
                        if(distance<=225&&(px<1||py<1||distance>=196))coverage++;
                    }
                    double difference=contourPixels[(y*contour.PixelWidth+x)*4+3]/255d-coverage/1024;
                    double nativeDifference=referencePixels[(y*contour.PixelWidth+x)*4+3]/255d-coverage/1024;
                    error+=difference*difference;points++;
                    nativeError+=nativeDifference*nativeDifference;
                }
                File.AppendAllText(Path.Combine(directory,"contour-coverage.txt"),scale+" actual="+Math.Sqrt(error/points)+" native="+Math.Sqrt(nativeError/points)+Environment.NewLine);
                // Compare against the same WPF runtime's original Border, so
                // this measures the improvement rather than an arbitrary AA budget.
                check("Appearance card improves rounded contour coverage at "+scale.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture),
                    Math.Sqrt(error/points)<.65*Math.Sqrt(nativeError/points));
                check("Appearance card keeps straight outline opaque at "+scale.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture),
                    contourPixels[((int)(48*scale))*4+3]==255);
                var contourEncoder=new PngBitmapEncoder();contourEncoder.Frames.Add(BitmapFrame.Create(contour));
                using(var file=File.Create(Path.Combine(directory,"card-edge-"+(int)(scale*100)+".png")))contourEncoder.Save(file);
                var thumbnail=SettingsIllustrations.Rounded(new Border{Background=Brushes.White},9);
                thumbnail.Width=53;thumbnail.Height=53;
                thumbnail.Measure(new Size(53,53));thumbnail.Arrange(new Rect(0,0,53,53));thumbnail.UpdateLayout();
                var bitmap=new RenderTargetBitmap((int)Math.Ceiling(53*scale),(int)Math.Ceiling(53*scale),96*scale,96*scale,PixelFormats.Pbgra32);
                bitmap.Render(thumbnail);
                var pixels=new byte[bitmap.PixelWidth*bitmap.PixelHeight*4];bitmap.CopyPixels(pixels,bitmap.PixelWidth*4,0);
                int partial=0;
                for(int y=0;y<(int)(9*scale);y++)for(int x=0;x<(int)(9*scale);x++)
                    if(pixels[(y*bitmap.PixelWidth+x)*4+3] is >0 and <255)partial++;
                check("Rounded artwork has fractional corner coverage at "+scale.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture),partial>=5);
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var stream=File.Create(Path.Combine(directory,"rounded-art-"+(int)(scale*100)+".png"));encoder.Save(stream);
            }
        }
        void CheckPreviewContrast(string label)
        {
            var pane=Diagnostics.Descendants(window).OfType<Border>().Single(node=>UI.Identity(node)=="appearance-live-preview");
            check("Appearance has a visible contextual preview "+label,pane.IsVisible&&pane.ActualWidth>250&&
                Diagnostics.Descendants(pane).OfType<TextBlock>().Any(text=>UI.Identity(text)=="appearance-preview-title"&&text.Text.Length>0));
            var labels=Diagnostics.Descendants(pane).OfType<TextBlock>()
                .Where(text=>text.IsVisible&&text.Text.Length>0&&text.Background is SolidColorBrush&&text.Foreground is SolidColorBrush)
                .ToArray();
            check("Appearance preview text with explicit backing stays readable "+label,labels.All(text=>
                ThemeInk.Contrast(((SolidColorBrush)text.Foreground).Color,((SolidColorBrush)text.Background).Color)>=4.5));
        }
        void Save(FrameworkElement element,string name)
        {
            element.UpdateLayout();var bitmap=new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth),(int)Math.Ceiling(element.ActualHeight),96,96,PixelFormats.Pbgra32);bitmap.Render(element);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(Path.Combine(directory,name+".png"));encoder.Save(stream);
        }
    }
}
