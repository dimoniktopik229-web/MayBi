using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Captures only a verified opaque checkerboard owned by this isolated process.
// Raster DPI cases below are simulated; native screen evidence uses the real DPI.
internal static class IslandMaterialDiagnostics
{
    private sealed class Checkerboard:FrameworkElement
    {
        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(UI.Brush("#285B70"),null,new Rect(RenderSize));
            for(int y=0;y<ActualHeight;y+=12)for(int x=0;x<ActualWidth;x+=12)
                if((x/12+y/12)%2==0)dc.DrawRectangle(UI.Brush("#95C1C3"),null,new Rect(x,y,Math.Min(12,ActualWidth-x),Math.Min(12,ActualHeight-y)));
        }
    }
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!MayFinderCompositionDiagnostics.CanRunVisibleFixture(Environment.GetCommandLineArgs()))throw new InvalidOperationException("Island native fixture requires --isolated-diagnostics and --allow-visible-composition-fixture.");
        var screen=Native.ChooseScreen(app.Settings);var area=screen.Bounds;double scale=Native.Scale(screen);
        var fixture=new StableWindow{Title="MayBi synthetic island material checkerboard",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowActivated=false,ShowInTaskbar=false,Topmost=true,Left=area.Left/scale,Top=area.Top/scale,Width=area.Width/scale,Height=area.Height/scale,Content=new Checkerboard(),Background=Brushes.Teal};
        var evidence=new List<object>();
        async Task Settle(){await Task.Delay(140);DwmFlush();}
        System.Drawing.Rectangle WindowRect(Window window)
        {
            if(!Native.GetWindowRect(new WindowInteropHelper(window).Handle,out var r))throw new InvalidOperationException("Missing diagnostic HWND.");
            return new(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top);
        }
        void Covered(System.Drawing.Rectangle rect)
        {
            if(!fixture.IsVisible||!WindowRect(fixture).Contains(rect))throw new InvalidOperationException("Synthetic checkerboard does not fully cover capture.");
            bool reached=false,foreign=false;uint own=(uint)Environment.ProcessId;
            EnumWindows((window,_)=>
            {
                if(window==new WindowInteropHelper(fixture).Handle){reached=true;return false;}
                if(!Native.IsWindowVisible(window)||!Native.GetWindowRect(window,out var r))return true;
                if(!new System.Drawing.Rectangle(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top).IntersectsWith(rect))return true;
                DwmGetWindowAttribute(window,14,out int cloaked,4);if(cloaked!=0)return true;
                GetWindowThreadProcessId(window,out uint pid);if(pid!=own){foreign=true;return false;}return true;
            },IntPtr.Zero);
            if(!reached||foreign)throw new InvalidOperationException("Foreign window overlaps synthetic checkerboard; capture refused.");
        }
        System.Drawing.Bitmap Capture(System.Drawing.Rectangle rect,string name)
        {
            Covered(rect);DwmFlush();var image=new System.Drawing.Bitmap(rect.Width,rect.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try{using(var graphics=System.Drawing.Graphics.FromImage(image))graphics.CopyFromScreen(rect.Location,System.Drawing.Point.Empty,rect.Size);Covered(rect);image.Save(Path.Combine(directory,name+".png"));return image;}
            catch{image.Dispose();throw;}
        }
        try
        {
            app.MayFinder?.HidePanel();app.StartMenu?.Hide();app.ActiveSettingsWindow?.Hide();island.Hide();fixture.Show();await Settle();
            app.Settings.ReduceMotion=true;app.Settings.HideFullscreen=app.Settings.HideMaximized=app.Settings.AlwaysTucked=false;app.Settings.DockEdge="Top";app.Settings.Top=12;
            app.Settings.Width=400;app.Settings.Height=44;app.Settings.GlassStyle=true;app.Settings.MayFinderStyle="Glass";app.Settings.CollapsedSameColor=null;app.ChangeSettings();island.Collapse();island.Show();await Settle();
            var coldConditions=SettingsBackdrop.ReadConditions();bool coldNative=coldConditions.Transparency&&!coldConditions.HighContrast&&!coldConditions.EnergySaver&&!coldConditions.Remote&&OperatingSystem.IsWindowsVersionAtLeast(10,0,22000);
            if(coldNative)check("Cold island show exposes its actual native backdrop HWND",Native.IsWindowVisible(island.IslandMaterialHandle));
            var surface=Diagnostics.Descendants(island).OfType<IslandSurface>().Single();
            foreach(bool notch in new[]{true,false})
            {
                app.Settings.Preset=notch?"Mac":"iPhone";app.ChangeSettings();island.Collapse();await Settle();
                var original=surface.Contour;var nativeBounds=WindowRect(island);var dpi=VisualTreeHelper.GetDpi(island);
                int idleUpdates=island.IslandMaterialUpdates,idleSyncs=island.IslandMaterialSynchronizations;for(int poll=0;poll<5;poll++)app.PublishUpdate(RuntimeChange.Clock);await Settle();
                check("Island native material adds no work during idle clock polling "+notch,island.IslandMaterialUpdates==idleUpdates&&island.IslandMaterialSynchronizations==idleSyncs);
                island.Hide();await Settle();using var baseline=Capture(nativeBounds,"island-"+(notch?"notch":"capsule")+"-baseline");
                island.Show();await Settle();using var after=Capture(nativeBounds,"island-"+(notch?"notch":"capsule"));
                check("Island material keeps original retained contour on visibility changes "+notch,ReferenceEquals(original,surface.Contour));
                var conditions=SettingsBackdrop.ReadConditions();bool native=conditions.Transparency&&!conditions.HighContrast&&!conditions.EnergySaver&&!conditions.Remote&&OperatingSystem.IsWindowsVersionAtLeast(10,0,22000);
                // Isolated diagnostics do not sample the actual desktop.
                // Auto contrast uses its defined fallback and returns a cached
                // adjusted lens rather than the literal base brush.
                var baseMaterial=Accessibility.HighContrast?SystemColors.WindowBrush:native?SurfaceMaterial.GlassLens:SurfaceMaterial.GlassIsland;
                var expectedMaterial=ModeContrastMaterial.Apply(app.Settings,baseMaterial);
                bool matchesSelectedMaterial=ReferenceEquals(surface.Fill,expectedMaterial);
                check("Island glass uses the policy-selected lens or readable tint "+notch,matchesSelectedMaterial);
                check("Island native material obeys current system policy "+notch,island.IslandMaterialActive==native);
                var foregroundHandle=new WindowInteropHelper(island).Handle;
                check("Island retains its original layered foreground "+notch,(Native.GetWindowLong(foregroundHandle,-20)&0x80000)!=0);
                if(native)
                {
                    check("Island backdrop is separate and non-layered "+notch,island.IslandMaterialHandle!=IntPtr.Zero&&(Native.GetWindowLong(island.IslandMaterialHandle,-20)&0x80000)==0);
                    check("Island backdrop HWND is actually visible after hide and show "+notch,Native.IsWindowVisible(island.IslandMaterialHandle));
                    for(int cycle=0;cycle<3;cycle++)
                    {island.Hide();await Settle();check("Repeated island hide removes backdrop "+notch+"/"+cycle,!Native.IsWindowVisible(island.IslandMaterialHandle));island.Show();await Settle();check("Repeated island show restores actual native HWND "+notch+"/"+cycle,Native.IsWindowVisible(island.IslandMaterialHandle));}
                }
                double Ratio(System.Drawing.Bitmap image)
                {
                    var b=island.VisibleBounds;int y=(int)((b.Bottom-8)*dpi.DpiScaleY);var samples=new List<double>();
                    for(int x=(int)((b.Left+64)*dpi.DpiScaleX);x<(int)((b.Right-74)*dpi.DpiScaleX);x++){var c=image.GetPixel(x,y);samples.Add((c.R+c.G+c.B)/3d);}
                    double mean=samples.Average();return Math.Sqrt(samples.Average(value=>(value-mean)*(value-mean)));
                }
                double contrast=Ratio(after)/Math.Max(1,Ratio(baseline));
                if(native)check("Island native compositor blurs the synthetic checkerboard "+notch,contrast<.7);
                var region=CreateRectRgn(0,0,0,0);int foregroundRegion=GetWindowRgn(foregroundHandle,region);MayFinderGlass.DeleteObject(region);
                check("Island material adds no foreground HWND region "+notch,foregroundRegion<=0);
                var originalExpected=IslandGeometry.Create(surface.SurfaceWidth,surface.SurfaceHeight,surface.Radius,surface.Notch,Math.Max(0,(surface.ActualWidth-surface.SurfaceWidth)/2));
                check("Island source geometry matches original generator "+notch,Geometry.Combine(originalExpected,surface.Contour,GeometryCombineMode.Xor,null).GetArea()<.001);
                foreach(double simulatedDpi in new[]{1d,1.25,1.5,2d})
                {
                    var image=new RenderTargetBitmap((int)Math.Ceiling(surface.ActualWidth*simulatedDpi),(int)Math.Ceiling(surface.ActualHeight*simulatedDpi),96*simulatedDpi,96*simulatedDpi,PixelFormats.Pbgra32);image.Render(surface);
                    var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using var file=File.Create(Path.Combine(directory,$"island-alpha-{notch}-{simulatedDpi*100:0}.png"));encoder.Save(file);
                }
                Native.GetWindowRect(island.IslandMaterialHandle,out var materialRect);
                evidence.Add(new{Notch=notch,Native=island.IslandMaterialActive,UsesNativeLens=ReferenceEquals(surface.Fill,SurfaceMaterial.GlassLens),AdaptiveContrast=app.Settings.AdaptiveContrast,MatchesSelectedMaterial=matchesSelectedMaterial,Fill=surface.Fill.ToString(),BackdropHwndVisible=Native.IsWindowVisible(island.IslandMaterialHandle),BackdropRect=new[]{materialRect.Left,materialRect.Top,materialRect.Right,materialRect.Bottom},ForegroundRect=new[]{nativeBounds.Left,nativeBounds.Top,nativeBounds.Right,nativeBounds.Bottom},BackdropStyle=Native.GetWindowLong(island.IslandMaterialHandle,-20),Status=island.IslandMaterialStatus,RealDpi=dpi.DpiScaleX,SimulatedRasterDpi=new[]{1,1.25,1.5,2},ContrastRatio=contrast,Contour=surface.Contour.Bounds.ToString(),ForegroundRegion=foregroundRegion});
                app.Settings.MayFinderStyle="Dark";app.ChangeSettings();await Settle();check("Opaque style disables island native backdrop "+notch,!island.IslandMaterialActive);
                app.Settings.MayFinderStyle="Glass";app.ChangeSettings();await Settle();island.ToggleTuck();await Settle();
                var visible=island.VisibleContour;check("Island tuck clips backdrop to original translated contour "+notch,!native||Geometry.Combine(visible,island.IslandMaterialContour,GeometryCombineMode.Xor,null).GetArea()<.01);island.ToggleTuck();
                island.Reveal(false);await Settle();
                check("Expanded island keeps the exact visible contour under native material "+notch,!native||Geometry.Combine(island.VisibleContour,island.IslandMaterialContour,GeometryCombineMode.Xor,null).GetArea()<.01);
                island.Collapse();await Settle();
            }
            island.Hide();check("Hidden island immediately hides its backdrop",!island.IslandMaterialActive);
        }
        finally
        {
            island.Hide();fixture.Close();File.WriteAllText(Path.Combine(directory,"island-native-material-proof.json"),JsonSerializer.Serialize(evidence,new JsonSerializerOptions{WriteIndented=true}));
        }
    }
    private delegate bool WindowEnum(IntPtr window,IntPtr data);
    [DllImport("user32.dll")]private static extern bool EnumWindows(WindowEnum callback,IntPtr data);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    [DllImport("user32.dll")]private static extern int GetWindowRgn(IntPtr window,IntPtr region);
    [DllImport("gdi32.dll")]private static extern IntPtr CreateRectRgn(int left,int top,int right,int bottom);
    [DllImport("dwmapi.dll")]private static extern int DwmFlush();
    [DllImport("dwmapi.dll")]private static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out int value,int size);
}
