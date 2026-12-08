using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class CompactEdgePinsDiagnostics
{
    internal static void Run(string directory,Action<string,bool> check)
    {
        var settings=new Settings();
        string[] ids=["cpu","ram","gpu","disk:C:","disk-activity"];
        string[] styles=["Standard","GlassFill","GlassIcon"];
        double[] samples=[76,43,0,62,100];
        var comparison=new StackPanel{Background=UI.Brush("#202429"),Margin=new(0)};
        foreach(bool light in new[]{false,true})
        {
            settings.MayFinderStyle=light?"Light":"Dark";
            foreach(string style in styles)
            {
                var row=new StackPanel{Orientation=Orientation.Horizontal,Background=UI.Brush(light?"#D9E3E9":"#202429"),Margin=new(0),Height=56};
                row.Children.Add(new TextBlock{Text=style,Width=106,Margin=new(8,0,0,0),VerticalAlignment=VerticalAlignment.Center,Foreground=light?Brushes.Black:Brushes.White});
                for(int i=0;i<ids.Length;i++)
                {
                    var visual=MonitoringWidgetAppearance.Edit(settings,ids[i]);
                    visual.Style=style;
                    visual.FillColor="#78AEB5";
                    var pin=(Button)MayFinderEdgeMonitoring.PinPreview(settings,ids[i],ids[i],samples[i],0,0);
                    pin.Margin=new(0,0,8,0);
                    pin.VerticalAlignment=VerticalAlignment.Center;
                    var surface=(Border)pin.Content;
                    var fill=((Grid)surface.Child).Children.OfType<Border>()
                        .Single(item=>AutomationProperties.GetAutomationId(item)=="MonitoringFill:"+ids[i]);
                    var expected=MayFinderEdgePolicy.FillHeight(samples[i],Accessibility.HighContrast);
                    check($"{settings.MayFinderStyle} {style} {ids[i]} preserves the 36 DIP pin",pin.Width==36&&pin.Height==36);
                    if(style=="GlassFill")
                    {
                        check($"{settings.MayFinderStyle} {ids[i]} shows proportional local color",fill is {Visibility:Visibility.Visible}&&Math.Abs(fill.Height-expected)<.01&&fill.Background is LinearGradientBrush);
                    }
                    if(style=="GlassIcon")check($"{settings.MayFinderStyle} {ids[i]} glass icon has no meter",fill is {Visibility:Visibility.Collapsed});
                    row.Children.Add(pin);
                }
                comparison.Children.Add(row);
            }
        }
        var viewport=new Border{Width=368,Padding=new(8),Background=UI.Brush("#202429"),Child=comparison};
        viewport.Measure(new Size(368,double.PositiveInfinity));
        viewport.Arrange(new Rect(viewport.DesiredSize));
        viewport.UpdateLayout();
        foreach(var row in comparison.Children.OfType<StackPanel>())
        {
            var drive=row.Children.OfType<Button>().ElementAt(3);
            var glyph=Diagnostics.Descendants(drive).OfType<System.Windows.Shapes.Path>().Single();
            var letter=Diagnostics.Descendants(drive).OfType<TextBlock>().Single(item=>item.Text=="C");
            var glyphBounds=new Rect(glyph.TranslatePoint(new Point(),drive),glyph.RenderSize);
            var letterBounds=new Rect(letter.TranslatePoint(new Point(),drive),letter.RenderSize);
            check("Drive letter stays inside its pin without overlapping the glyph",
                new Rect(drive.RenderSize).Contains(letterBounds)&&!letterBounds.IntersectsWith(glyphBounds));
        }
        var bitmap=new RenderTargetBitmap(736,(int)Math.Ceiling(viewport.ActualHeight*2),192,192,PixelFormats.Pbgra32);
        bitmap.Render(viewport);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream=File.Create(Path.Combine(directory,"compact-edge-pins.png"));
        encoder.Save(stream);
        var preference=MonitoringWidgetAppearance.Edit(settings,"ram");
        preference.Style="invalid";
        preference.FillColor="invalid";
        settings.Normalize();
        check("Edge pin normalization restores original style and removes an invalid custom color",preference.Style=="Standard"&&preference.FillColor=="");
    }
}
