using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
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
                window.UpdateLayout();
                var choice=Diagnostics.Descendants(window).OfType<ComboBox>().Single(c=>UI.Identity(c)=="illustrated-control:style");
                check("Appearance theme has all four choices "+style,choice.Items.Count==4 && choice.SelectedIndex==Array.IndexOf(AppearanceTheme.Choices,style));
                check("Legacy island material remains opt-in "+style,app.Settings.CollapsedSameColor==null);
                CheckPreviewContrast(style);Save(window,"settings-theme-"+style.ToLowerInvariant());
            }
            app.Settings.MayFinderStyle="Glass";app.Settings.CollapsedSameColor=false;app.Settings.Background="#182028";app.Settings.CollapsedBackground="#E3D2AF";app.Settings.CollapsedOpacity=.55;app.ChangeSettings();
            window.OpenCategory("Appearance");await Task.Delay(200);
            Diagnostics.Descendants(window).OfType<Expander>().Single(section=>UI.Identity(section)=="section:Color & material").IsExpanded=true;
            window.UpdateLayout();
            var collapsed=Diagnostics.Descendants(window).OfType<Button>().Single(row=>UI.Identity(row)=="appearance-row:collapsedOpacity");
            collapsed.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(80);
            CheckPreviewContrast("separate colors");Save(window,"settings-separate-colors");
            check("Independent collapsed opacity control is visible",Diagnostics.Descendants(window).OfType<Slider>().Any(c=>UI.Identity(c)=="illustrated-control:collapsedOpacity"&&c.IsVisible));
            window.Hide();island.Show();island.Collapse();await Task.Delay(180);Save(island,"island-custom-closed");
            island.Reveal();await Task.Delay(180);Save(island,"island-custom-expanded");
            check("Appearance fixture never connects voice or shares a screen",!app.Assistant.VoiceConnected && !app.Assistant.Desktop.Sharing);
        }
        finally{window.Close();}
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
