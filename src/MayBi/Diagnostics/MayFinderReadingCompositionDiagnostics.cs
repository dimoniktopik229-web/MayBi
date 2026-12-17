using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Screen copies are limited to a verified opaque process-owned checkerboard.
// Both pickers and all endpoint names are synthetic; no audio APIs are invoked.
internal static class MayFinderReadingCompositionDiagnostics
{
    private sealed class Checkerboard:FrameworkElement
    {
        internal bool Warm;
        internal bool Light;
        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(UI.Brush(Light?"#D7E1E4":Warm?"#8B4B25":"#285B70"),null,new Rect(RenderSize));
            var alternate=UI.Brush(Light?"#F7FAFB":Warm?"#E5B67E":"#95C1C3");
            for(int y=0;y<ActualHeight;y+=12)for(int x=0;x<ActualWidth;x+=12)
                if((x/12+y/12)%2==0)dc.DrawRectangle(alternate,null,new Rect(x,y,Math.Min(12,ActualWidth-x),Math.Min(12,ActualHeight-y)));
        }
    }
    private sealed record Endpoint(string Name){public override string ToString()=>Name;}
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!MayFinderCompositionDiagnostics.CanRunVisibleFixture(Environment.GetCommandLineArgs()))throw new InvalidOperationException("Native reading fixture requires --isolated-diagnostics and --allow-visible-composition-fixture.");
        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];double scale=Native.Scale(screen);var area=screen.WorkingArea;
        int fw=Math.Min(1000,area.Width-64),fh=Math.Min(760,area.Height-64);
        if(fw<650||fh<600)throw new InvalidOperationException("The synthetic native reading fixture does not fit this monitor.");
        var checker=new Checkerboard();
        var fixture=new StableWindow{Title="MayBi synthetic dropdown checkerboard",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Left=(area.Left+32)/scale,Top=(area.Top+32)/scale,Width=fw/scale,Height=fh/scale,ShowInTaskbar=false,ShowActivated=false,Topmost=true,Background=Brushes.Teal,Content=checker};
        var evidence=new List<object>();
        async Task Settle(){await Task.Delay(160);DwmFlush();}
        System.Drawing.Rectangle Bounds(IntPtr handle)
        {if(!Native.GetWindowRect(handle,out var r))throw new InvalidOperationException("Missing synthetic HWND.");return new(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top);}
        IntPtr FixtureHandle()=>new WindowInteropHelper(fixture).Handle;
        void Covered(System.Drawing.Rectangle rect)
        {
            if(!fixture.IsVisible||!Bounds(FixtureHandle()).Contains(rect)||!screen.Bounds.Contains(rect))throw new InvalidOperationException("Capture is not fully covered by the synthetic checkerboard.");
            bool reached=false,foreign=false;uint own=(uint)Environment.ProcessId;
            EnumWindows((window,_)=>
            {
                if(window==FixtureHandle()){reached=true;return false;}
                if(!Native.IsWindowVisible(window)||!Native.GetWindowRect(window,out var r)||!new System.Drawing.Rectangle(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top).IntersectsWith(rect))return true;
                DwmGetWindowAttribute(window,14,out int cloaked,4);if(cloaked!=0)return true;
                GetWindowThreadProcessId(window,out uint process);if(process!=own){foreign=true;return false;}return true;
            },IntPtr.Zero);
            if(!reached||foreign)throw new InvalidOperationException("A foreign window overlaps the synthetic fixture; capture refused.");
        }
        System.Drawing.Bitmap Capture(string name)
        {
            var rect=Bounds(FixtureHandle());Covered(rect);DwmFlush();var image=new System.Drawing.Bitmap(rect.Width,rect.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try{using(var graphics=System.Drawing.Graphics.FromImage(image))graphics.CopyFromScreen(rect.Location,System.Drawing.Point.Empty,rect.Size);Covered(rect);image.Save(Path.Combine(directory,name+".png"));return image;}
            catch{image.Dispose();throw;}
        }
        try
        {
            app.MayFinder?.HidePanel();app.StartMenu?.Hide();app.ActiveSettingsWindow?.Hide();island.Hide();
            app.Settings.MayFinderStyle="Glass";app.Settings.ReduceMotion=true;app.ChangeSettings();island.Hide();fixture.Show();await Settle();
            foreach(bool microphone in new[]{true,false})
            {
                string name=microphone?"input":"output";checker.Warm=false;checker.InvalidateVisual();
                var picker=MayFinderDevicePicker.Create(microphone?"Input device":"Output device");
                picker.ItemsSource=Enumerable.Range(1,16).Select(index=>new Endpoint($"Synthetic {name} endpoint {index:00} · long studio microphone and multichannel headphones name")).ToArray();picker.SelectedIndex=0;
                var underlay=UI.Text("SYNTHETIC UNDERLYING TEXT\nVOLUME 73% — INPUT / OUTPUT",24,Brushes.White);underlay.Margin=new(0,10,0,8);
                var content=new StackPanel{Margin=new(14)};content.Children.Add(UI.Text(microphone?"Synthetic input picker":"Synthetic output picker",13));content.Children.Add(picker);content.Children.Add(underlay);content.Children.Add(new Slider{Minimum=0,Maximum=100,Value=73,Height=24});
                var parent=new StableWindow{Title="MayBi synthetic "+name+" dropdown parent",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Left=(area.Left+80)/scale,Top=(area.Top+80)/scale,Width=314,Height=265,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,Topmost=true,Content=MayFinderAppearance.Card(content,22)};
                MayFinderGlass.Attach(parent,22);MayFinderAppearance.Apply(content);MayFinderAppearance.Preserve(underlay);
                try
                {
                    parent.Show();await Settle();picker.IsDropDownOpen=true;await Settle();
                    var popup=MayFinderDevicePicker.PopupSurface(picker)??throw new InvalidOperationException("The native synthetic popup did not open.");
                    var handle=MayFinderDevicePicker.PopupHandle(picker);var rect=Bounds(handle);var fixtureRect=Bounds(FixtureHandle());var parentRect=Bounds(new WindowInteropHelper(parent).Handle);
                    if(!fixtureRect.Contains(rect))throw new InvalidOperationException("Popup extends beyond the opaque synthetic fixture.");
                    check(name+" native dropdown fits the monitor and matches its picker width",screen.WorkingArea.Contains(rect)&&Math.Abs(rect.Width-picker.ActualWidth*scale)<=2);
                    var policy=SettingsBackdrop.ReadConditions();bool expected=policy.Transparency&&!policy.HighContrast&&!policy.EnergySaver&&!policy.Remote&&OperatingSystem.IsWindowsVersionAtLeast(10,0,22000);
                    check(name+" native dropdown material follows the actual transparency policy",MayFinderDevicePicker.MaterialActive(picker)==expected);
                    if(expected)check(name+" dropdown keeps separate layered text and non-layered backdrop HWNDs",MayFinderDevicePicker.BackdropHandle(picker)!=IntPtr.Zero&&(Native.GetWindowLong(handle,-20)&0x80000)!=0&&(Native.GetWindowLong(MayFinderDevicePicker.BackdropHandle(picker),-20)&0x80000)==0);
                    MayFinderDevicePicker.SetMaterialForDiagnostics(picker,false);await Settle();using var without=Capture(name+"-popup-native-off");
                    MayFinderDevicePicker.SetMaterialForDiagnostics(picker,true);await Settle();using var cold=Capture(name+"-popup-glass");
                    var dpi=VisualTreeHelper.GetDpi(popup);var raster=new RenderTargetBitmap(rect.Width,rect.Height,dpi.PixelsPerInchX,dpi.PixelsPerInchY,PixelFormats.Pbgra32);raster.Render(popup);
                    var pixels=new byte[rect.Width*rect.Height*4];raster.CopyPixels(pixels,rect.Width*4,0);
                    double edgeOff=0,edgeOn=0;int pairs=0,ink=0,inkMatches=0;int ox=rect.Left-fixtureRect.Left,oy=rect.Top-fixtureRect.Top;
                    for(int y=10;y<rect.Height-10;y++)for(int x=10;x<rect.Width-16;x++)
                    {
                        int p=(y*rect.Width+x)*4;
                        if(pixels[p+3]>250&&pixels[p]>245&&pixels[p+1]>245&&pixels[p+2]>245){ink++;var c=cold.GetPixel(ox+x,oy+y);if(c.R>205&&c.G>205&&c.B>205)inkMatches++;}
                        if(rect.Top+y<parentRect.Bottom+8||pixels[p+3]>240||pixels[p+4*4+3]>240)continue;
                        var a=without.GetPixel(ox+x,oy+y);var b=without.GetPixel(ox+x+4,oy+y);var c0=cold.GetPixel(ox+x,oy+y);var c1=cold.GetPixel(ox+x+4,oy+y);
                        edgeOff+=Difference(a,b);edgeOn+=Difference(c0,c1);pairs++;
                    }
                    double contrast=edgeOn/Math.Max(1,edgeOff);
                    if(expected)check(name+" native dropdown visibly smooths checkerboard beyond its layered parent",pairs>100&&edgeOff>50&&contrast<.85);
                    check(name+" native dropdown keeps endpoint text sharp",ink>10&&inkMatches>=ink*.85);
                    underlay.Foreground=Brushes.Transparent;await Settle();using var hidden=Capture(name+"-popup-parent-text-hidden");
                    int parentDelta=0;for(int y=8;y<rect.Height-8&&rect.Top+y<parentRect.Bottom-8;y++)for(int x=8;x<rect.Width-8;x++)parentDelta=Math.Max(parentDelta,Difference(cold.GetPixel(ox+x,oy+y),hidden.GetPixel(ox+x,oy+y)));
                    check(name+" popup suppresses high-contrast parent text below readable contrast",parentDelta<=24);
                    checker.Warm=true;checker.InvalidateVisual();await Settle();using var warm=Capture(name+"-popup-warm");
                    double response=0;int samples=0;for(int y=10;y<rect.Height-10;y+=3)for(int x=10;x<rect.Width-10;x+=3)if(rect.Top+y>parentRect.Bottom+8){response+=Difference(cold.GetPixel(ox+x,oy+y),warm.GetPixel(ox+x,oy+y));samples++;}
                    double meanResponse=response/Math.Max(1,samples);if(expected)check(name+" native dropdown still responds to the real synthetic backdrop",samples>50&&meanResponse>.5);
                    var oldBackdrop=MayFinderDevicePicker.BackdropHandle(picker);string material=MayFinderDevicePicker.MaterialStatus(picker);picker.IsDropDownOpen=false;await Settle();
                    check(name+" closing dropdown destroys its material host",MayFinderDevicePicker.BackdropHandle(picker)==IntPtr.Zero&&(oldBackdrop==IntPtr.Zero||!IsWindow(oldBackdrop)));
                    evidence.Add(new{Name=name,Material=material,Native=expected,RealDpi=dpi.DpiScaleX,Popup=rect,Parent=parentRect,BlurPairs=pairs,UnblurredEdge=edgeOff,BlurredEdge=edgeOn,ContrastRatio=contrast,SharpInkSamples=ink,SharpInkMatches=inkMatches,ParentTextMaxDelta=parentDelta,BackdropResponse=meanResponse});
                }
                finally{picker.IsDropDownOpen=false;parent.Close();}
            }
            var finder=app.MayFinder??throw new InvalidOperationException("Missing synthetic MayFinder shell.");
            finder.Widgets.SetNetworkFixture(new[]{new MayFinderAdapter("native-internet","Ethernet · synthetic",1,6,5,true,true,true,1048576,344000)},
                new[]{new MayFinderNetworkApp("Synthetic application with a long title",201,3,1048576,344000),new MayFinderNetworkApp("Synthetic unavailable TCP counters",202,2,null,null,true)});
            foreach(bool light in new[]{false,true})
            {
                checker.Light=light;checker.Warm=false;checker.InvalidateVisual();finder.HidePanel();await Settle();
                string name="internet-native-"+(light?"light":"dark");using var baseline=Capture(name+"-baseline");
                finder.ShowPanel("widget-network");var window=finder.FlyoutWindow;window.UpdateLayout();await Settle();
                var frame=Bounds(new WindowInteropHelper(window).Handle);var fixtureFrame=Bounds(FixtureHandle());
                if(frame.Width+64>fixtureFrame.Width||frame.Height+64>fixtureFrame.Height)throw new InvalidOperationException("Synthetic Internet panel does not fit the checkerboard.");
                Native.SetWindowPos(new WindowInteropHelper(window).Handle,new IntPtr(-1),fixtureFrame.Left+32,fixtureFrame.Top+32,0,0,0x11);MayFinderGlass.Shape(window);await Settle();
                frame=Bounds(new WindowInteropHelper(window).Handle);if(!fixtureFrame.Contains(frame))throw new InvalidOperationException("Synthetic Internet panel left the checkerboard.");
                using var visible=Capture(name);
                double Contrast(TextBlock label)
                {
                    var top=label.PointToScreen(new Point());var right=label.PointToScreen(new Point(label.ActualWidth,0));
                    int y=Math.Max(0,(int)Math.Floor(top.Y-fixtureFrame.Top)-3);double minimum=double.PositiveInfinity;
                    static double Channel(byte value){double s=value/255d;return s<=.04045?s/12.92:Math.Pow((s+.055)/1.055,2.4);}
                    for(int x=(int)Math.Ceiling(top.X-fixtureFrame.Left);x<Math.Min(visible.Width,(int)Math.Floor(right.X-fixtureFrame.Left));x+=3)
                    {
                        var color=visible.GetPixel(x,y);double luminance=.2126*Channel(color.R)+.7152*Channel(color.G)+.0722*Channel(color.B);minimum=Math.Min(minimum,1.05/(luminance+.05));
                    }
                    return double.IsFinite(minimum)?minimum:0;
                }
                var title=Diagnostics.Descendants(window).OfType<TextBlock>().Single(text=>text.IsVisible&&text.Text==Localization.Text("Internet"));
                var adapter=Diagnostics.Descendants(window).OfType<TextBlock>().Single(text=>text.IsVisible&&text.Text==Localization.Format("{0} · this session","Ethernet · synthetic"));
                double titleContrast=Contrast(title),adapterContrast=Contrast(adapter);
                check(name+" title and adapter remain readable over the actual native backdrop",titleContrast>=4.5&&adapterContrast>=4.5);
                evidence.Add(new{Name=name,Material=MayFinderGlass.Status(window),Native=MayFinderGlass.BackdropActive(window),RealDpi=VisualTreeHelper.GetDpi(window).DpiScaleX,TitleBackgroundContrast=titleContrast,AdapterBackgroundContrast=adapterContrast,Panel=frame});
            }
            finder.HidePanel();
        }
        finally{fixture.Close();File.WriteAllText(Path.Combine(directory,"dropdown-native-material-proof.json"),JsonSerializer.Serialize(evidence,new JsonSerializerOptions{WriteIndented=true}));}
    }
    private static int Difference(System.Drawing.Color a,System.Drawing.Color b)=>Math.Max(Math.Abs(a.R-b.R),Math.Max(Math.Abs(a.G-b.G),Math.Abs(a.B-b.B)));
    private delegate bool WindowEnum(IntPtr window,IntPtr data);
    [DllImport("user32.dll")]private static extern bool EnumWindows(WindowEnum callback,IntPtr data);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    [DllImport("user32.dll")]private static extern bool IsWindow(IntPtr window);
    [DllImport("dwmapi.dll")]private static extern int DwmFlush();
    [DllImport("dwmapi.dll")]private static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out int value,int size);
}
