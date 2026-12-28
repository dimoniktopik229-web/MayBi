using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using DrawingBitmap=System.Drawing.Bitmap;
using DrawingRect=System.Drawing.Rectangle;

namespace MayBi;

// Two synthetic monitor zones on one physical display. Real HWND movement,
// panel reconciliation and DWM pixels are covered; OS monitor discovery,
// physical cross-monitor DPI transitions and disconnects are not claimed.
internal static class MayStageMonitorNativeDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!MayFinderCompositionDiagnostics.CanRunVisibleFixture(Environment.GetCommandLineArgs()))
            throw new InvalidOperationException("Native Stage monitor checks require --isolated-diagnostics and --allow-visible-composition-fixture.");
        Directory.CreateDirectory(directory);
        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];
        double scale=Native.Scale(screen);var work=screen.WorkingArea;
        var capture=new DrawingRect(work.Left+12,work.Top+12,work.Width-24,work.Height-24);
        if(capture.Width/scale<760||capture.Height/scale<420)
            throw new InvalidOperationException("The owned synthetic monitor fixture needs a 760 × 420 DIP work area.");
        double zoneWidth=Math.Floor((capture.Width-36)/2d);
        var left=new DockDisplaySnapshot("synthetic-native-left",new(capture.Left+12,capture.Top+64,zoneWidth,capture.Height-76),new(capture.Left+12,capture.Top+64,zoneWidth,capture.Height-76),scale,true);
        var right=new DockDisplaySnapshot("synthetic-native-right",new(left.Bounds.Right+12,left.Bounds.Top,zoneWidth,left.Bounds.Height),new(left.Bounds.Right+12,left.Bounds.Top,zoneWidth,left.Bounds.Height),scale,false);
        var displays=new[]{left,right};
        var s=app.Settings;var original=MayDockDisplayProfilePolicy.Capture(s,"native-stage-backup","Backup");
        bool independent=s.MayDockIndependentDisplays,reduce=s.ReduceMotion,autoSize=s.MayStageAutoSize,group=s.MayStageGroupByApp;
        var profiles=s.MayDockDisplayProfiles;
        var visibility=VisibilityCoordinator.For(app);var previousVisibility=visibility.Current;
        var owned=new HashSet<IntPtr>();var evidence=new List<object>();
        var board=new Grid{Background=UI.Brush("#15242E")};board.ColumnDefinitions.Add(new());board.ColumnDefinitions.Add(new());
        for(int i=0;i<2;i++)
        {
            var label=new StackPanel{Margin=new(20,14,20,0),VerticalAlignment=VerticalAlignment.Top};
            label.Children.Add(UI.Text(i==0?"Синтетический экран A":"Синтетический экран B",18,Brushes.White));
            label.Children.Add(UI.Text("Один физический дисплей · только тестовые окна",11,UI.Brush("#C7DDE5")));
            var zone=new Border{Background=UI.Brush(i==0?"#193642":"#283548"),Margin=new(5),Child=label};
            Grid.SetColumn(zone,i);board.Children.Add(zone);
        }
        var matte=new Window{Title="MayBi synthetic monitor backdrop",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            Left=capture.Left/scale,Top=capture.Top/scale,Width=capture.Width/scale,Height=capture.Height/scale,
            ShowActivated=false,ShowInTaskbar=false,Topmost=true,Background=UI.Brush("#15242E"),Content=board};
        var body=new StackPanel{Margin=new(16)};
        body.Children.Add(UI.Text("Тестовое окно MayStage",18,Brushes.White));
        body.Children.Add(UI.Text("Без личных данных",12,Brushes.White));
        var source=new Window{Title="Synthetic moving Stage source",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            Width=260,Height=170,ShowActivated=false,ShowInTaskbar=false,Topmost=true,Background=UI.Brush("#388DAB"),Content=body};
        MayDockCoordinator? manager=null;
        try
        {
            s.MayDockIndependentDisplays=true;s.MayDockDisplayProfiles=[];s.MayDockEnabled=false;s.MayStageEnabled=true;
            s.MayStageVisibility="Always";s.MayStageEdge="Right";s.MayStagePreviewSize=170;s.MayStageMaxCards=5;
            s.MayStageShowWindowTitle=true;s.MayStageLivePreviews=true;s.MayStageHideActive=false;
            s.MayStageGroupByApp=false;s.MayStageAutoSize=false;s.MayStageAppPreferences=[];s.ReduceMotion=true;
            app.ChangeSettings();visibility.DiagnosticPublish(VisibilitySnapshot.Empty);
            matte.Show();owned.Add(new WindowInteropHelper(matte).Handle);
            if(!Native.SetWindowPos(new WindowInteropHelper(matte).Handle,new(-1),capture.X,capture.Y,capture.Width,capture.Height,0x10))
                throw new InvalidOperationException("Could not place the opaque synthetic monitor backdrop.");
            source.Show();var sourceHandle=new WindowInteropHelper(source).Handle;owned.Add(sourceHandle);
            manager=new MayDockCoordinator(app,fixture:true,fixtureDisplays:displays);
            var a=manager.Sessions.Single(session=>session.Target.Id==left.Id).Stage!;
            var b=manager.Sessions.Single(session=>session.Target.Id==right.Id).Stage!;
            var aHandle=new WindowInteropHelper(a).EnsureHandle();var bHandle=new WindowInteropHelper(b).EnsureHandle();
            owned.Add(aHandle);owned.Add(bHandle);
            check("Synthetic native monitor zones are disjoint and remain inside one physical display",
                !left.Bounds.IntersectsWith(right.Bounds)&&screen.Bounds.Contains(capture)&&
                new Rect(capture.X,capture.Y,capture.Width,capture.Height).Contains(left.Bounds)&&
                new Rect(capture.X,capture.Y,capture.Width,capture.Height).Contains(right.Bounds));
            check("Synthetic monitor sessions own two distinct real non-layered Stage HWNDs",
                manager.Sessions.Count==2&&aHandle!=IntPtr.Zero&&bHandle!=IntPtr.Zero&&aHandle!=bHandle&&!a.AllowsTransparency&&!b.AllowsTransparency);

            await MoveAndVerify(left,"01-left",Color.FromRgb(56,141,171));
            // No inventory refresh: changing a real source must update DWM's
            // relationship, establishing live paint rather than a stored image.
            source.Background=UI.Brush("#B87A38");await Settle();
            using(var live=Capture("02-left-live-change"))
                check("A stationary synthetic Stage thumbnail follows a real source color change without recataloging",
                    PreviewMatches(a,sourceHandle,live,Color.FromRgb(184,122,56)));
            await MoveAndVerify(right,"03-moved-right",Color.FromRgb(154,73,147));
            await MoveAndVerify(left,"04-returned-left",Color.FromRgb(56,141,171));
            manager.SetFixture([]);await Settle();
            check("Removing the owned source releases both synthetic monitor inventories and DWM relationships",
                a.WindowCount==0&&b.WindowCount==0&&a.VisibleCardCount==0&&b.VisibleCardCount==0&&a.NativeThumbnailCount==0&&b.NativeThumbnailCount==0);

            async Task MoveAndVerify(DockDisplaySnapshot target,string name,Color color)
            {
                source.Background=new SolidColorBrush(color);
                int width=(int)Math.Min(360,target.Bounds.Width*.45),height=(int)Math.Min(230,target.Bounds.Height*.36);
                if(!Native.SetWindowPos(sourceHandle,new(-1),(int)target.Bounds.Left+24,(int)target.Bounds.Top+76,width,height,0x10))
                    throw new InvalidOperationException("Could not move the owned synthetic source HWND.");
                await Settle();var bounds=Bounds(source);
                // Geometry is read back from Windows. The fixture's Monitor
                // metadata is derived from that actual rectangle each time.
                var actual=new Rect(bounds.X,bounds.Y,bounds.Width,bounds.Height);
                var classified=displays.OrderByDescending(display=>IntersectionArea(actual,display.Bounds)).First();
                var entry=new DockWindow(sourceHandle,(uint)Environment.ProcessId,@"C:\Fixture\NativeStageSource.exe","Synthetic Stage source",source.Title,
                    classified.Id,false,SourceWidth:bounds.Width,SourceHeight:bounds.Height);
                manager.SetFixture([entry]);await Settle();
                var destination=target.Id==left.Id?a:b;var origin=target.Id==left.Id?b:a;
                check(name+": actual source HWND rectangle routes into the expected synthetic monitor",
                    classified.Id==target.Id&&target.Bounds.Contains(actual)&&manager.Windows.Single().Monitor==target.Id);
                check(name+": the real coordinator leaves exactly one Stage card at the destination and none at the origin",
                    destination.IsVisible&&destination.WindowCount==1&&destination.VisibleCardCount==1&&destination.DiagnosticCardRoot(sourceHandle)!=null&&
                    origin.WindowCount==0&&origin.VisibleCardCount==0&&origin.DiagnosticCardRoot(sourceHandle)==null&&
                    manager.Sessions.Count(session=>session.Stage?.DiagnosticCardRoot(sourceHandle)!=null)==1);
                check(name+": only the destination keeps one native DWM thumbnail",
                    destination.NativeThumbnailCount==1&&origin.NativeThumbnailCount==0);
                using var frame=Capture(name);
                bool paints=PreviewMatches(destination,sourceHandle,frame,color);
                check(name+": native screenshot contains the real synthetic source pixels inside its destination Stage",paints);
                evidence.Add(new{Name=name,Source=sourceHandle.ToInt64(),Bounds=bounds,Expected=target.Id,Classified=classified.Id,
                    LeftCards=a.WindowCount,RightCards=b.WindowCount,LeftThumbnails=a.NativeThumbnailCount,RightThumbnails=b.NativeThumbnailCount,
                    LeftStage=aHandle.ToInt64(),RightStage=bHandle.ToInt64(),NativePixelsMatch=paints});
            }
        }
        finally
        {
            manager?.Dispose();source.Close();matte.Close();
            MayDockDisplayProfilePolicy.Copy(original,s);s.MayDockIndependentDisplays=independent;s.MayDockDisplayProfiles=profiles;
            s.ReduceMotion=reduce;s.MayStageAutoSize=autoSize;s.MayStageGroupByApp=group;
            app.ChangeSettings();visibility.DiagnosticPublish(previousVisibility);
            File.WriteAllText(Path.Combine(directory,"stage-monitor-native-proof.json"),JsonSerializer.Serialize(new{
                Scope="Real HWNDs and DWM on two synthetic zones within one physical display; no physical multi-monitor acceptance claimed.",
                HostScreens=System.Windows.Forms.Screen.AllScreens.Select(item=>new{item.DeviceName,item.Bounds,item.Primary}),
                SyntheticScreens=displays,Routes=evidence},new JsonSerializerOptions{WriteIndented=true}));
        }

        async Task Settle(){await Task.Delay(240);matte.UpdateLayout();source.UpdateLayout();DwmFlush();await Task.Delay(80);}
        DrawingRect Bounds(Window window)
        {
            if(!Native.GetWindowRect(new WindowInteropHelper(window).Handle,out var bounds))throw new InvalidOperationException("Missing owned synthetic HWND bounds.");
            return DrawingRect.FromLTRB(bounds.Left,bounds.Top,bounds.Right,bounds.Bottom);
        }
        void Covered()
        {
            if(!matte.IsVisible||matte.AllowsTransparency||matte.Opacity!=1||Bounds(matte)!=capture||!screen.Bounds.Contains(capture))
                throw new InvalidOperationException("The opaque owned backdrop does not cover the complete native capture.");
            bool reached=false,conflict=false;var matteHandle=new WindowInteropHelper(matte).Handle;
            EnumWindows((window,_)=>
            {
                if(window==matteHandle){reached=true;return false;}
                if(!Native.IsWindowVisible(window)||!Native.GetWindowRect(window,out var bounds)||
                    !DrawingRect.FromLTRB(bounds.Left,bounds.Top,bounds.Right,bounds.Bottom).IntersectsWith(capture))return true;
                DwmGetWindowAttribute(window,14,out int cloaked,4);if(cloaked!=0)return true;
                GetWindowThreadProcessId(window,out uint process);
                if(process!=(uint)Environment.ProcessId||!owned.Contains(window)){conflict=true;return false;}
                return true;
            },IntPtr.Zero);
            if(!reached||conflict)throw new InvalidOperationException("An unowned window overlaps the synthetic monitor backdrop; native capture refused.");
        }
        DrawingBitmap Capture(string name)
        {
            Covered();DwmFlush();var image=new DrawingBitmap(capture.Width,capture.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                using(var graphics=System.Drawing.Graphics.FromImage(image))graphics.CopyFromScreen(capture.Location,System.Drawing.Point.Empty,capture.Size);
                Covered();image.Save(Path.Combine(directory,"stage-monitors-"+name+".png"),ImageFormat.Png);return image;
            }
            catch{image.Dispose();throw;}
        }
        bool PreviewMatches(MayStageWindow stage,IntPtr sourceHandle,DrawingBitmap image,Color expected)
        {
            if(stage.DiagnosticThumbnailPoint(sourceHandle) is not Point point)return false;
            var pixel=new Native.Point{X=(int)Math.Round(point.X),Y=(int)Math.Round(point.Y)};
            if(!capture.Contains(pixel.X,pixel.Y)||WindowFromPoint(pixel)!=new WindowInteropHelper(stage).Handle)return false;
            var actual=image.GetPixel(pixel.X-capture.Left,pixel.Y-capture.Top);
            return Math.Abs(actual.R-expected.R)+Math.Abs(actual.G-expected.G)+Math.Abs(actual.B-expected.B)<65;
        }
    }
    private static double IntersectionArea(Rect window,Rect display)
    {var overlap=Rect.Intersect(window,display);return overlap.IsEmpty?0:overlap.Width*overlap.Height;}
    private delegate bool WindowEnum(IntPtr window,IntPtr data);
    [DllImport("user32.dll")]private static extern bool EnumWindows(WindowEnum callback,IntPtr data);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    [DllImport("user32.dll")]private static extern IntPtr WindowFromPoint(Native.Point point);
    [DllImport("dwmapi.dll")]private static extern int DwmFlush();
    [DllImport("dwmapi.dll")]private static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out int value,int size);
}
