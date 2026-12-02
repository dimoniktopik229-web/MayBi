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
using DrawingBitmap=System.Drawing.Bitmap;
using DrawingRect=System.Drawing.Rectangle;
using Forms=System.Windows.Forms;

namespace MayBi;

// An opt-in native compositor fixture. CopyFromScreen is deliberately limited to
// a known opaque synthetic checkerboard owned by this isolated process. No
// desktop capture, user windows, OS actions or live phone data are involved.
internal static class MayFinderCompositionDiagnostics
{
    private sealed class Checkerboard:FrameworkElement
    {
        internal bool Warm {get;set;}
        internal bool EdgeProbe {get;set;}
        protected override void OnRender(DrawingContext dc)
        {
            if(EdgeProbe){dc.DrawRectangle(Brushes.Black,null,new Rect(RenderSize));return;}
            var a=UI.Brush(Warm?"#8B4B25":"#285B70");var b=UI.Brush(Warm?"#E5B67E":"#95C1C3");
            dc.DrawRectangle(a,null,new Rect(RenderSize));
            const int cell=12;
            for(int y=0;y<ActualHeight;y+=cell)for(int x=0;x<ActualWidth;x+=cell)
                if((x/cell+y/cell)%2==0)dc.DrawRectangle(b,null,new Rect(x,y,Math.Min(cell,ActualWidth-x),Math.Min(cell,ActualHeight-y)));
        }
    }
    private sealed record SceneResult(string Name,MayFinderGlass.ShapeSnapshot Region,string Material,double DpiScale,int OutsideSamples,int OutsideMaxDelta,double InteriorContrastRatio,bool InsideChanged);
    internal static IntPtr HitPoint(int x,int y)=>new((long)(((uint)(ushort)y<<16)|(ushort)x));
    internal static bool CanRunVisibleFixture(string[] args)=>args.Contains("--isolated-diagnostics")&&args.Contains("--allow-visible-composition-fixture");
    internal static bool RefuseUnauthorizedEntry(string[] args)
    {
        if(!(args.Contains("--mayfinder-composition-only")||args.Contains("--mayfinder-reading-native-only")||args.Contains("--capsule-glass-recovery-only"))||CanRunVisibleFixture(args))return false;
        const string message="REFUSED: Visible compositor fixture requires --isolated-diagnostics and --allow-visible-composition-fixture. No diagnostic windows were created.";
        int at=Array.IndexOf(args,"--diagnostics");
        if(at>=0&&at+1<args.Length){Directory.CreateDirectory(args[at+1]);File.WriteAllText(Path.Combine(args[at+1],"integration-report.txt"),message);}
        Environment.ExitCode=2;return true;
    }
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!CanRunVisibleFixture(Environment.GetCommandLineArgs()))throw new InvalidOperationException("Visible compositor diagnostics require an isolated synthetic profile and --allow-visible-composition-fixture.");
        var finder=app.MayFinder??throw new InvalidOperationException("Missing MayFinder shell.");
        var results=new List<SceneResult>();
        var screen=Forms.Screen.PrimaryScreen??Forms.Screen.AllScreens[0];double scale=Native.Scale(screen);var area=screen.WorkingArea;
        int fixtureWidth=Math.Min(1100,area.Width-64),fixtureHeight=Math.Min(900,area.Height-64);
        if(fixtureWidth<700||fixtureHeight<620)throw new InvalidOperationException("No screen area large enough for the fully synthetic compositor fixture; capture refused.");
        check("Normal MayFinder constructor creates no synthetic desktop fixture",!System.Windows.Application.Current.Windows.OfType<Window>().Any(w=>w.Title=="MayBi synthetic compositor checkerboard"));
        var checkerboard=new Checkerboard();
        var fixture=new Window{Title="MayBi synthetic compositor checkerboard",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Width=fixtureWidth/scale,Height=fixtureHeight/scale,Left=(area.Left+32)/scale,Top=(area.Top+32)/scale,ShowInTaskbar=false,ShowActivated=false,Topmost=true,Background=Brushes.Teal,Content=checkerboard};
        var phone=new StartCompanionPanel(app,_=>throw new InvalidOperationException("Synthetic phone actions are forbidden."),()=>{},()=>{},true);
        phone.UsePhoneOnly();phone.SetPhone(new(true,"Синтетический телефон",IntPtr.Zero,Rect.Empty,"fixture"));
        var notices=new StartCompanionPanel(app,_=>throw new InvalidOperationException("Synthetic phone actions are forbidden."),()=>{},()=>{},true);notices.UseNotificationsOnly();
        CornerStartWindow? start=null;
        void HideSurfaces(){finder.HidePanel();finder.TrafficWindow.Hide();finder.ToolsWindow.Hide();app.StartMenu?.Hide();phone.Hide();notices.Hide();start?.Hide();island.Hide();app.ActiveSettingsWindow?.Hide();if(fixture.IsVisible)Native.SetWindowPos(new WindowInteropHelper(fixture).Handle,new IntPtr(-1),0,0,0,0,0x13);}
        async Task Settle(int milliseconds=120){await Task.Delay(milliseconds);DwmFlush();}
        IntPtr FixtureHandle()=>new WindowInteropHelper(fixture).Handle;
        DrawingRect FixtureBounds()
        {
            if(!fixture.IsVisible||!Native.GetWindowRect(FixtureHandle(),out var r))throw new InvalidOperationException("Synthetic fixture is not visible.");
            var rect=new DrawingRect(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top);
            if(!screen.Bounds.Contains(rect))throw new InvalidOperationException("Synthetic fixture extends beyond the physical monitor; capture refused.");
            return rect;
        }
        void AssertSyntheticCoverage(DrawingRect capture)
        {
            var fixtureRect=FixtureBounds();if(!fixtureRect.Contains(capture))throw new InvalidOperationException("Capture is not fully covered by the synthetic fixture.");
            bool reachedFixture=false;string? conflict=null;uint own=(uint)Environment.ProcessId;
            EnumWindows((window,_)=>
            {
                if(window==FixtureHandle()){reachedFixture=true;return false;}
                if(!IsWindowVisible(window)||!Native.GetWindowRect(window,out var r))return true;
                var rect=new DrawingRect(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top);if(!rect.IntersectsWith(capture))return true;
                int cloaked=0;DwmGetWindowAttribute(window,14,out cloaked,4);if(cloaked!=0)return true;
                GetWindowThreadProcessId(window,out var process);if(process!=own){conflict="A foreign visible window overlaps the synthetic fixture; capture refused.";return false;}
                return true;
            },IntPtr.Zero);
            if(conflict!=null||!reachedFixture)throw new InvalidOperationException(conflict??"Synthetic fixture Z-order could not be verified; capture refused.");
        }
        DrawingBitmap Capture(string name)
        {
            var rect=FixtureBounds();AssertSyntheticCoverage(rect);DwmFlush();
            var bitmap=new DrawingBitmap(rect.Width,rect.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                using(var graphics=System.Drawing.Graphics.FromImage(bitmap))graphics.CopyFromScreen(rect.Left,rect.Top,0,0,rect.Size,System.Drawing.CopyPixelOperation.SourceCopy);
                // Recheck coverage before saving. A foreign notification/window that
                // appeared during the copy invalidates the entire capture.
                AssertSyntheticCoverage(rect);bitmap.Save(Path.Combine(directory,name+".png"),System.Drawing.Imaging.ImageFormat.Png);return bitmap;
            }
            catch{bitmap.Dispose();throw;}
        }
        void MoveInside(Window window,int x=44,int y=40)
        {
            var fixtureRect=FixtureBounds();var hwnd=new WindowInteropHelper(window).EnsureHandle();window.UpdateLayout();
            if(!Native.GetWindowRect(hwnd,out var r))throw new InvalidOperationException("No native surface bounds.");
            int w=r.Right-r.Left,h=r.Bottom-r.Top;
            if(w+2*x>fixtureRect.Width||h+2*y>fixtureRect.Height)throw new InvalidOperationException("Surface cannot fit inside the synthetic fixture: "+window.Title);
            Native.SetWindowPos(hwnd,new IntPtr(-1),fixtureRect.Left+x,fixtureRect.Top+y,w,h,0x10);MayFinderGlass.Shape(window);
        }
        void Assess(Window window,string name,DrawingBitmap baseline,DrawingBitmap after)
        {
            var hwnd=new WindowInteropHelper(window).Handle;Native.GetWindowRect(hwnd,out var r);var fixtureRect=FixtureBounds();var rect=new DrawingRect(r.Left-fixtureRect.Left,r.Top-fixtureRect.Top,r.Right-r.Left,r.Bottom-r.Top);
            if(!new DrawingRect(0,0,after.Width,after.Height).Contains(rect))throw new InvalidOperationException("Surface moved outside the synthetic capture.");
            var region=CreateRectRgn(0,0,0,0);int outside=0,maxDelta=0;bool changed=false;
            static int Difference(System.Drawing.Color a,System.Drawing.Color b)=>Math.Max(Math.Abs(a.R-b.R),Math.Max(Math.Abs(a.G-b.G),Math.Abs(a.B-b.B)));
            try
            {
                if(GetWindowRgn(hwnd,region)<=0)throw new InvalidOperationException("Native surface region is missing.");
                var points=new List<System.Drawing.Point>{new(0,0),new(rect.Width-1,0),new(0,rect.Height-1),new(rect.Width-1,rect.Height-1)};
                for(int y=0;y<7;y++)for(int x=0;x<9;x++)points.Add(new((rect.Width-1)*x/8,(rect.Height-1)*y/6));
                foreach(var point in points)
                {
                    int delta=Difference(baseline.GetPixel(rect.X+point.X,rect.Y+point.Y),after.GetPixel(rect.X+point.X,rect.Y+point.Y));
                    if(!MayFinderGlass.PtInRegion(region,point.X,point.Y)){outside++;maxDelta=Math.Max(maxDelta,delta);}else changed|=delta>12;
                }
            }
            finally{MayFinderGlass.DeleteObject(region);}
            // A backdrop-only screenshot is insufficient: verify that opaque
            // WPF caption/icon pixels survive the final native composition.
            window.UpdateLayout();var dpi=VisualTreeHelper.GetDpi(window);var raster=new System.Windows.Media.Imaging.RenderTargetBitmap(rect.Width,rect.Height,dpi.PixelsPerInchX,dpi.PixelsPerInchY,PixelFormats.Pbgra32);raster.Render(window);
            var pixels=new byte[rect.Width*rect.Height*4];raster.CopyPixels(pixels,rect.Width*4,0);var ink=(MayFinderAppearance.Ink as SolidColorBrush)?.Color??Colors.White;int inkSamples=0,inkMatches=0;
            if((name is "glass-capsule" or "glass-control")&&MayFinderGlass.Contour(window) is {} exactContour)
            {
                // Dense exterior proof on the real checkerboard also exposes
                // backdrop-only bleed, which a white-on-black alpha probe cannot.
                var maskDrawing=new DrawingVisual();using(var dc=maskDrawing.RenderOpen())dc.DrawGeometry(Brushes.White,new Pen(Brushes.White,2/dpi.DpiScaleX),exactContour);
                var mask=new System.Windows.Media.Imaging.RenderTargetBitmap(rect.Width,rect.Height,dpi.PixelsPerInchX,dpi.PixelsPerInchY,PixelFormats.Pbgra32);mask.Render(maskDrawing);var maskPixels=new byte[pixels.Length];mask.CopyPixels(maskPixels,rect.Width*4,0);
                static (byte[] Pixels,int Stride) ReadFrame(DrawingBitmap image)
                {
                    var data=image.LockBits(new DrawingRect(0,0,image.Width,image.Height),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    try{if(data.Stride<=0)throw new InvalidOperationException("Unexpected synthetic capture stride.");var frame=new byte[data.Stride*image.Height];Marshal.Copy(data.Scan0,frame,0,frame.Length);return(frame,data.Stride);}
                    finally{image.UnlockBits(data);}
                }
                var original=ReadFrame(baseline);var composed=ReadFrame(after);int samples=0,exteriorDelta=0;
                for(int y=0;y<rect.Height;y++)for(int x=0;x<rect.Width;x++)
                {
                    int p=(y*rect.Width+x)*4;if(pixels[p+3]!=0||maskPixels[p+3]!=0)continue;
                    samples++;int a=(rect.Top+y)*original.Stride+(rect.Left+x)*4,b=(rect.Top+y)*composed.Stride+(rect.Left+x)*4;
                    for(int c=0;c<3;c++)exteriorDelta=Math.Max(exteriorDelta,Math.Abs(original.Pixels[a+c]-composed.Pixels[b+c]));
                }
                File.AppendAllText(Path.Combine(directory,"dense-exterior-proof.txt"),name+": "+samples+" pixels more than one physical pixel outside the ideal contour; max checkerboard delta "+exteriorDelta+Environment.NewLine);
                check(name+": dense checkerboard exterior shows no native blur halo in the widened HWND band",samples>100&&exteriorDelta<=8);
            }
            for(int y=1;y<rect.Height-1;y+=2)for(int x=1;x<rect.Width-1;x+=2)
            {
                int p=(y*rect.Width+x)*4;
                if(pixels[p+3]<250||Math.Abs(pixels[p]-ink.B)>8||Math.Abs(pixels[p+1]-ink.G)>8||Math.Abs(pixels[p+2]-ink.R)>8)continue;
                inkSamples++;var actual=after.GetPixel(rect.Left+x,rect.Top+y);if(Math.Max(Math.Abs(actual.R-ink.R),Math.Max(Math.Abs(actual.G-ink.G),Math.Abs(actual.B-ink.B)))<40)inkMatches++;
            }
            bool moving=name.StartsWith("start-open-",StringComparison.Ordinal)||name.StartsWith("start-close-",StringComparison.Ordinal);
            bool settled=!moving||name is "start-open-300" or "start-open-440" or "start-close-300";
            if(settled&&!name.Contains("-resize-",StringComparison.Ordinal))check(name+": authored WPF text and icons remain visible above the native material",inkSamples>0&&inkMatches>=inkSamples*.7);
            File.AppendAllText(Path.Combine(directory,"foreground-ink-proof.txt"),name+": "+inkMatches+" / "+inkSamples+" opaque ink pixels survived native composition."+Environment.NewLine);
            // Bottom padding contains material alone, allowing the real compositor
            // blur to be distinguished from a merely accepted native API request.
            double Contrast(DrawingBitmap bitmap)
            {
                var samples=new List<double>();int y=rect.Bottom-Math.Max(6,(int)(9*scale));
                for(int x=rect.Left+(int)(36*scale);x<rect.Right-(int)(36*scale);x++){var c=bitmap.GetPixel(x,y);samples.Add((c.R+c.G+c.B)/3d);}
                if(samples.Count<2)return 0;double mean=samples.Average();return Math.Sqrt(samples.Average(v=>(v-mean)*(v-mean)));
            }
            double originalContrast=Contrast(baseline),ratio=originalContrast>1?Contrast(after)/originalContrast:0;
            var shape=MayFinderGlass.Inspect(window);string material=MayFinderGlass.Status(window);
            results.Add(new(name,shape,material,VisualTreeHelper.GetDpi(window).DpiScaleX,outside,maxDelta,ratio,changed));
            File.WriteAllText(Path.Combine(directory,"composition-results.json"),JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));
            check(name+": physical native region stays within actual HWND bounds",shape.Valid);
            var backdrop=MayFinderGlass.BackdropHandle(window);
            check(name+(material.StartsWith("Native blur",StringComparison.Ordinal)?": backdrop HWND is actually non-layered":": solid material requires no native backdrop"),material.StartsWith("Native blur",StringComparison.Ordinal)?backdrop!=IntPtr.Zero&&(Native.GetWindowLong(backdrop,-20)&0x80000)==0:backdrop==IntPtr.Zero||!Native.IsWindowVisible(backdrop));
            check(name+": WPF foreground keeps its per-pixel alpha surface",(Native.GetWindowLong(hwnd,-20)&0x80000)!=0);
            check(name+": pixels outside the native contour match the synthetic baseline",outside>0&&maxDelta<=8);
            check(name+": visible material changes pixels inside the native contour",changed);
            if(name.StartsWith("glass-")&&material.StartsWith("Native blur")&&name.Contains("capsule"))check(name+": real compositor reduces checkerboard contrast",ratio<.7);
        }
        async Task Scene(Window window,string name,Action show)
        {
            HideSurfaces();await Settle();using var baseline=Capture(name+"-baseline");show();window.Show();MoveInside(window);await Settle();using var after=Capture(name);Assess(window,name,baseline,after);window.Hide();
        }
        async Task VerifyTimerMaterial()
        {
            var evidence=new List<object>();
            int executions=0;var target=new Rect(FixtureBounds().Left+96*scale,FixtureBounds().Top+96*scale,PowerDropPlacement.Width*scale,PowerDropPlacement.Height*scale);
            using var drop=new PowerCountdownDrop(fixture,()=>{},()=>{});
            double Contrast(DrawingBitmap bitmap)
            {
                var fixtureRect=FixtureBounds();var samples=new List<double>();
                int y=(int)(target.Top-fixtureRect.Top+31*scale);
                for(int x=(int)(target.Left-fixtureRect.Left+30*scale);x<(int)(target.Right-fixtureRect.Left-30*scale);x++)
                {var c=bitmap.GetPixel(x,y);samples.Add((c.R+c.G+c.B)/3d);}
                double mean=samples.Average();return Math.Sqrt(samples.Average(v=>(v-mean)*(v-mean)));
            }
            foreach(string style in new[]{"Glass","Light","Dark"})
            foreach(var appearance in Enum.GetValues<TimerAppearance>())
            {
                app.Settings.MayFinderStyle=style;app.Settings.ReduceMotion=true;app.ChangeSettings();Motion.Configure(app.Settings);HideSurfaces();drop.Dismiss(true);await Settle();
                string name="timer-"+style.ToLowerInvariant()+"-"+appearance.ToString().ToLowerInvariant();using var baseline=Capture(name+"-baseline");
                using var timer=new StartPowerTimer(_=>executions++,ex=>throw ex,_=>0,()=>appearance.ToString(),()=>0);
                timer.ScheduleDuration(StartPowerAction.Restart,TimeSpan.FromMinutes(5),DateTimeOffset.UtcNow,false);drop.Update(timer,timer.Due!.Value.AddMinutes(-5));drop.Place(target,false);await Settle(160);
                using var after=Capture(name);var hwnd=new WindowInteropHelper(drop).Handle;Native.GetWindowRect(hwnd,out var r);var fixtureRect=FixtureBounds();int width=r.Right-r.Left,height=r.Bottom-r.Top;
                var dpi=VisualTreeHelper.GetDpi(drop);var raster=new System.Windows.Media.Imaging.RenderTargetBitmap(width,height,dpi.PixelsPerInchX,dpi.PixelsPerInchY,PixelFormats.Pbgra32);raster.Render(drop);var pixels=new byte[width*height*4];raster.CopyPixels(pixels,width*4,0);
                var ink=(SolidColorBrush)MayFinderAppearance.Ink;int outside=0,maxDelta=0,inkSamples=0,inkMatches=0;
                for(int y=1;y<height-1;y++)for(int x=1;x<width-1;x++)
                {
                    int p=(y*width+x)*4;var actual=after.GetPixel(r.Left-fixtureRect.Left+x,r.Top-fixtureRect.Top+y);
                    if(pixels[p+3]>250&&Math.Abs(pixels[p]-ink.Color.B)<8&&Math.Abs(pixels[p+1]-ink.Color.G)<8&&Math.Abs(pixels[p+2]-ink.Color.R)<8)
                    {inkSamples++;if(Math.Max(Math.Abs(actual.R-ink.Color.R),Math.Max(Math.Abs(actual.G-ink.Color.G),Math.Abs(actual.B-ink.Color.B)))<40)inkMatches++;}
                    bool clear=true;
                    for(int yy=y-1;clear&&yy<=y+1;yy++)for(int xx=x-1;xx<=x+1;xx++)if(pixels[(yy*width+xx)*4+3]>0){clear=false;break;}
                    if(!clear)continue;outside++;var original=baseline.GetPixel(r.Left-fixtureRect.Left+x,r.Top-fixtureRect.Top+y);
                    maxDelta=Math.Max(maxDelta,Math.Max(Math.Abs(actual.R-original.R),Math.Max(Math.Abs(actual.G-original.G),Math.Abs(actual.B-original.B))));
                }
                var conditions=SettingsBackdrop.ReadConditions();bool native=style=="Glass"&&!conditions.HighContrast&&conditions.Transparency&&!conditions.EnergySaver&&!conditions.Remote&&OperatingSystem.IsWindowsVersionAtLeast(10,0,22000);
                double originalContrast=Contrast(baseline),contrastRatio=originalContrast>1?Contrast(after)/originalContrast:0;
                check(name+": timer native blur follows the selected theme and system policy",drop.MaterialActive==native);
                check(name+": animated timer glass paints no rectangular backdrop or exterior halo",outside>500&&maxDelta<=8);
                check(name+": timer digits survive native composition",inkSamples>0&&inkMatches>=inkSamples*.7);
                check(name+": foreground retains per-pixel transparency",(Native.GetWindowLong(hwnd,-20)&0x80000)!=0);
                if(native)
                {
                    check(name+": timer backdrop uses a separate non-layered host",drop.MaterialHandle!=IntPtr.Zero&&(Native.GetWindowLong(drop.MaterialHandle,-20)&0x80000)==0);
                    check(name+": native timer lens reduces real checkerboard contrast",contrastRatio<.7);
                }
                evidence.Add(new{Name=name,Material=drop.MaterialStatus,OutsideSamples=outside,ExteriorMaxDelta=maxDelta,InkSamples=inkSamples,InkMatches=inkMatches,ContrastRatio=contrastRatio,DpiScale=dpi.DpiScaleX});
                drop.Dismiss(true);
            }
            app.Settings.MayFinderStyle="Glass";app.Settings.ReduceMotion=false;app.ChangeSettings();Motion.Configure(app.Settings);HideSurfaces();
            foreach(var appearance in Enum.GetValues<TimerAppearance>())
            {
                using var timer=new StartPowerTimer(_=>executions++,ex=>throw ex,_=>0,()=>appearance.ToString(),()=>0);timer.ScheduleDuration(StartPowerAction.Restart,TimeSpan.FromMinutes(5),DateTimeOffset.UtcNow,false);
                drop.Update(timer,timer.Due!.Value.AddMinutes(-5));drop.Place(target,false);int previous=0;
                foreach(int elapsed in new[]{0,80,180,380,760}){if(elapsed>previous)await Settle(elapsed-previous);previous=elapsed;using var image=Capture("timer-open-"+appearance+"-"+elapsed.ToString("D3"));}
                drop.Dismiss();previous=0;
                foreach(int elapsed in new[]{0,90,200,390}){if(elapsed>previous)await Settle(elapsed-previous);previous=elapsed;using var image=Capture("timer-close-"+appearance+"-"+elapsed.ToString("D3"));}
            }
            check("Native countdown glass diagnostics never execute a power action",executions==0);
            app.Settings.ReduceMotion=true;Motion.Configure(app.Settings);
            File.WriteAllText(Path.Combine(directory,"timer-composition-proof.json"),JsonSerializer.Serialize(evidence,new JsonSerializerOptions{WriteIndented=true}));
        }
        async Task VerifyPowerTails()
        {
            app.Settings.MayFinderStyle="Glass";app.Settings.ReduceMotion=true;app.ChangeSettings();Motion.Configure(app.Settings);
            foreach(bool above in new[]{false,true})foreach(bool left in new[]{true,false})
            {
                using var timer=new StartPowerTimer(_=>throw new InvalidOperationException("Synthetic tail preview must never execute a power action."),ex=>throw ex);
                var view=new StartPowerView(timer,StartPowerAction.Shutdown,()=>{},new StartPowerCapabilities(true,true,true,true));
                var anchor=new Point(left?48:312,above?350:50);var box=new Rect(30,above?40:60,300,300);
                var power=new StartPowerFlyout(view,anchor,box,above);
                var host=new StableWindow{Title="Synthetic power menu tail",Width=360,Height=400,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,Topmost=true,Content=power};
                MayFinderGlass.Attach(host,22,()=>power.Clip??Geometry.Empty);
                try
                {
                    string name="power-tail-"+(above?"above":"below")+"-"+(left?"left":"right");
                    await Scene(host,name,power.Open);
                    check(name+": real power menu keeps one continuous body and tail outline",power.Clip?.GetOutlinedPathGeometry().Figures.Count==1);
                    check(name+": tail remains anchored after its above/below flip",Math.Abs((above?power.Clip!.Bounds.Bottom:power.Clip!.Bounds.Top)-anchor.Y)<.01);
                }
                finally{host.Close();power.Dispose();}
            }
        }
        async Task VerifyNativeEdges()
        {
            HideSurfaces();app.Settings.MayFinderStyle="Glass";app.ChangeSettings();checkerboard.EdgeProbe=true;checkerboard.InvalidateVisual();await Settle();
            var evidence=new List<object>();
            try
            {
                foreach(string shape in new[]{"rounded","curved"})
                {
                    Geometry contour=shape=="rounded"?new RectangleGeometry(new Rect(0,0,180,120),22,22):Geometry.Parse("M4,42 C4,7 45,0 71,8 C102,17 128,2 155,20 C180,39 175,68 150,91 C120,120 65,115 29,94 C8,82 0,63 4,42 Z");
                    var skin=new System.Windows.Shapes.Path{Data=contour,Fill=Brushes.White};
                    var probe=new StableWindow{Title="Synthetic native edge coverage",Width=180,Height=120,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,Topmost=true,Content=skin};
                    MayFinderGlass.Attach(probe,22,shape=="curved"?()=>contour:null);
                    try
                    {
                        probe.Show();MoveInside(probe);await Settle();var hwnd=new WindowInteropHelper(probe).Handle;Native.GetWindowRect(hwnd,out var r);int width=r.Right-r.Left,height=r.Bottom-r.Top;var dpi=VisualTreeHelper.GetDpi(probe);
                        var raster=new System.Windows.Media.Imaging.RenderTargetBitmap(width,height,dpi.PixelsPerInchX,dpi.PixelsPerInchY,PixelFormats.Pbgra32);raster.Render(probe);var pixels=new byte[width*height*4];raster.CopyPixels(pixels,width*4,0);
                        var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(raster));using(var file=File.Create(Path.Combine(directory,"edge-"+shape+"-retained-alpha.png")))encoder.Save(file);
                        void SetProbeRegion(bool protect)
                        {
                            foreach(var window in new[]{hwnd,MayFinderGlass.BackdropHandle(probe)})
                            {
                                if(window==IntPtr.Zero)continue;
                                var region=shape=="rounded"?MayFinderGlass.RoundedRegion(width,height,22,dpi.DpiScaleX,protect):MayFinderGlass.GeometryRegion(contour,dpi.DpiScaleX,protect);
                                if(SetWindowRgn(window,region,true)==0){MayFinderGlass.DeleteObject(region);throw new InvalidOperationException("Native edge probe region failed.");}
                            }
                        }
                        using var soft=Capture("edge-"+shape+"-safety");DrawingBitmap legacy;
                        try{SetProbeRegion(false);await Settle();legacy=Capture("edge-"+shape+"-legacy");}
                        finally{SetProbeRegion(true);}
                        using(legacy)
                        {
                            var fixtureRect=FixtureBounds();int left=r.Left-fixtureRect.Left,top=r.Top-fixtureRect.Top,partial=0,preserved=0,outside=0,halo=0,softError=0,legacyError=0,legacyLost=0,hitSamples=0,transparentHits=0;
                            int Value(DrawingBitmap bitmap,int x,int y){var c=bitmap.GetPixel(left+x,top+y);return (c.R+c.G+c.B)/3;}
                            var inputRegion=CreateRectRgn(0,0,0,0);GetWindowRgn(hwnd,inputRegion);
                            try
                            {
                            for(int y=0;y<height;y++)for(int x=0;x<width;x++)
                            {
                                int alpha=pixels[(y*width+x)*4+3],actual=Value(soft,x,y),old=Value(legacy,x,y);
                                if(alpha is >0 and <255)
                                {
                                    partial++;if(actual is >0 and <255)preserved++;softError+=Math.Abs(alpha-actual);legacyError+=Math.Abs(alpha-old);if(old==0&&alpha>0)legacyLost++;
                                }
                                bool clear=alpha==0;
                                for(int yy=Math.Max(0,y-1);clear&&yy<=Math.Min(height-1,y+1);yy++)for(int xx=Math.Max(0,x-1);xx<=Math.Min(width-1,x+1);xx++)if(pixels[(yy*width+xx)*4+3]>0){clear=false;break;}
                                if(clear)
                                {
                                    outside++;halo=Math.Max(halo,actual);
                                    if(hitSamples<24&&MayFinderGlass.PtInRegion(inputRegion,x,y)&&!contour.FillContains(new Point(x/dpi.DpiScaleX,y/dpi.DpiScaleY)))
                                    {
                                        hitSamples++;
                                        if(SendMessage(hwnd,0x84,IntPtr.Zero,HitPoint(r.Left+x,r.Top+y))==new IntPtr(-1))transparentHits++;
                                    }
                                }
                            }
                            evidence.Add(new{Shape=shape,DpiScale=dpi.DpiScaleX,FractionalAlphaPixels=partial,NativeFractionalPixels=preserved,SafetyAbsoluteAlphaError=softError,LegacyAbsoluteAlphaError=legacyError,LegacyLostCoveragePixels=legacyLost,ExteriorSamples=outside,ExteriorMaxBrightness=halo,OutsideHitSamples=hitSamples,TransparentHitSamples=transparentHits});
                            check(shape+": native curved edge retains fractional coverage",partial>24&&preserved>=partial*.8);
                            check(shape+": safety region improves native edge alpha error against the old binary contour",legacyLost>0&&softError<legacyError);
                            check(shape+": widened region adds no exterior fill or halo",outside>100&&halo<=8);
                            check(shape+": exact contour passes exterior input through the safety region",hitSamples>0&&transparentHits==hitSamples);
                            check(shape+": native edge probe exercises the separate compositor material",MayFinderGlass.BackdropActive(probe));
                            }
                            finally{MayFinderGlass.DeleteObject(inputRegion);}
                        }
                    }
                    finally{probe.Close();}
                }
            }
            finally{checkerboard.EdgeProbe=false;checkerboard.InvalidateVisual();File.WriteAllText(Path.Combine(directory,"edge-alpha-proof.json"),JsonSerializer.Serialize(evidence,new JsonSerializerOptions{WriteIndented=true}));await Settle();}
        }
        try
        {
            HideSurfaces();fixture.Show();await Settle();var bounds=FixtureBounds();
            app.Settings.StartMenuPhonePanel=false;app.Settings.StartMenuEnabled=true;app.Settings.StartMenuCorner="TopLeft";app.Settings.HideFullscreen=false;app.Settings.HideMaximized=false;app.Settings.ReduceMotion=true;
            app.Notifications.Clear();app.Notifications.ClearHistory();
            app.Notifications.Post(new Settings{NotificationDelivery="Notch",QuietHours=false},new("test","Синтетическое уведомление","Только тестовые данные для проверки стекла",null,"MayBi"),false,_=>{},DateTimeOffset.UtcNow);
            SurfaceMaterialTests.RunAppChecks(app,check);
            await VerifyTimerMaterial();
            await VerifyPowerTails();
            if(Environment.GetCommandLineArgs().Contains("--composition-timer-probe-only"))return;
            await VerifyNativeEdges();
            foreach(string style in new[]{"Glass","Dark","Light"})
            {
                app.Settings.MayFinderStyle=style;app.ChangeSettings();HideSurfaces();await Settle();
                await Scene(finder.ToolsWindow,style.ToLowerInvariant()+"-capsule",()=>{});
                if(Environment.GetCommandLineArgs().Contains("--composition-host-probe-only"))return;
                await Scene(finder.FlyoutWindow,style.ToLowerInvariant()+"-control",()=>finder.ShowPanel("control"));
                await Scene(finder.FlyoutWindow,style.ToLowerInvariant()+"-tray",()=>finder.ShowPanel("tray"));
                await Scene(phone,style.ToLowerInvariant()+"-phone",()=>phone.Place(bounds.Left+44,bounds.Top+40,scale,Math.Min(536,(bounds.Height-80)/scale),1));
                await Scene(notices,style.ToLowerInvariant()+"-notices",()=>notices.Place(bounds.Left+44,bounds.Top+40,scale,Math.Min(536,(bounds.Height-80)/scale),1));
                start=new CornerStartWindow(app,true);start.SetRecentFixture(new[]{new StartRecentItem("Синтетический документ","C:\\Synthetic\\Document.txt","Recently opened",DateTime.Today)});
                HideSurfaces();start.Show();start.DiagnosticCompositionFrame(new Rect(bounds.Left+44,bounds.Top+40,bounds.Width-88,bounds.Height-80),scale);start.Collapse();await Settle();start.Hide();using var baseline=Capture(style.ToLowerInvariant()+"-start-baseline");
                start.Show();start.Open(false);await Settle();using(var after=Capture(style.ToLowerInvariant()+"-start"))Assess(start,style.ToLowerInvariant()+"-start",baseline,after);
                using(var fakeTimer=new StartPowerTimer(_=>throw new InvalidOperationException("Diagnostic power execution is forbidden."),_=>{}))
                {
                    start.DiagnosticShowPower(fakeTimer);await Settle();using(var powerImage=Capture(style.ToLowerInvariant()+"-power"))Assess(start,style.ToLowerInvariant()+"-power",baseline,powerImage);
                    bool shouldBlur=style=="Glass"&&!Accessibility.HighContrast&&(RenderCapability.Tier>>16)>0;
                    check(style+" inline power blurs only launcher content while its timer stays sharp",start.PowerContentBlurActive==shouldBlur&&start.PowerForegroundSharp);
                    start.HidePower(true);check(style+" inline power close restores launcher effects",!start.PowerContentBlurActive&&start.PowerForegroundSharp);
                }
                start.DisposeMenu();start=null;
            }
            // Change one live surface through every theme without another Show,
            // so an owned content HWND cannot silently disappear with its owner.
            HideSurfaces();app.Settings.MayFinderStyle="Glass";
            var themeCard=MayFinderAppearance.Card(UI.Text("Синтетическая смена темы",14,MayFinderAppearance.Ink),22);themeCard.Padding=new Thickness(20);
            var themeProbe=new StableWindow{Title="Synthetic live theme transitions",Width=280,Height=100,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,Topmost=true,Content=themeCard};MayFinderGlass.Attach(themeProbe,22);
            try
            {
                await Settle();using var themeBaseline=Capture("live-theme-baseline");themeProbe.Show();MoveInside(themeProbe);
                foreach(string theme in new[]{"Glass","Light","Dark","Glass"})
                {
                    app.Settings.MayFinderStyle=theme;themeCard.Background=MayFinderAppearance.Surface;MayFinderAppearance.Apply(themeCard);MayFinderGlass.Apply(themeProbe);await Settle();
                    bool foregroundVisible=Native.IsWindowVisible(new WindowInteropHelper(themeProbe).Handle);
                    check("Live "+theme+" transition preserves foreground visibility without another Show",foregroundVisible&&themeProbe.IsVisible);
                    check("Live "+theme+" transition enables material only in Glass",MayFinderGlass.BackdropActive(themeProbe)==(theme=="Glass"));
                    using var themeImage=Capture("live-theme-"+theme.ToLowerInvariant());Assess(themeProbe,"live-theme-"+theme.ToLowerInvariant(),themeBaseline,themeImage);
                }
            }
            finally{themeProbe.Close();}
            // A low-contrast result alone could be an opaque fill. Keep the exact
            // same pattern and change only the fixture's mean colors, then require
            // the real native material to follow both palettes.
            app.Settings.MayFinderStyle="Glass";app.ChangeSettings();HideSurfaces();await Settle();
            using(var coldBaseline=Capture("glass-mean-cold-baseline"))
            {
                finder.ToolsWindow.Show();MoveInside(finder.ToolsWindow);await Settle();using var cold=Capture("glass-mean-cold");Assess(finder.ToolsWindow,"glass-mean-cold-capsule",coldBaseline,cold);
                finder.ToolsWindow.Hide();checkerboard.Warm=true;checkerboard.InvalidateVisual();await Settle();using var warmBaseline=Capture("glass-mean-warm-baseline");finder.ToolsWindow.Show();MoveInside(finder.ToolsWindow);await Settle();using var warm=Capture("glass-mean-warm");Assess(finder.ToolsWindow,"glass-mean-warm-capsule",warmBaseline,warm);
                Native.GetWindowRect(new WindowInteropHelper(finder.ToolsWindow).Handle,out var capsuleRect);var fixtureRect=FixtureBounds();
                double Mean(DrawingBitmap bitmap,int channel)
                {
                    double sum=0;int count=0;
                    for(int y=capsuleRect.Bottom-fixtureRect.Top-10;y<capsuleRect.Bottom-fixtureRect.Top-5;y++)
                    for(int x=capsuleRect.Left-fixtureRect.Left+36;x<capsuleRect.Right-fixtureRect.Left-36;x++){var pixel=bitmap.GetPixel(x,y);sum+=channel==0?pixel.R:channel==1?pixel.G:pixel.B;count++;}
                    return sum/Math.Max(1,count);
                }
                var delta=new[]{Mean(warm,0)-Mean(cold,0),Mean(warm,1)-Mean(cold,1),Mean(warm,2)-Mean(cold,2)};
                check("Real glass material follows a changed synthetic backdrop mean instead of an opaque flat fill",delta[0]>25&&delta[2]<-15);
                File.WriteAllText(Path.Combine(directory,"backdrop-mean-proof.json"),JsonSerializer.Serialize(new{WarmMinusColdRGB=delta,Cold="glass-mean-cold.png",Warm="glass-mean-warm.png"},new JsonSerializerOptions{WriteIndented=true}));
                finder.ToolsWindow.Hide();checkerboard.Warm=false;checkerboard.InvalidateVisual();await Settle();
            }
            // Physical resize uses real HWND dimensions at the current monitor DPI.
            app.Settings.MayFinderStyle="Glass";app.ChangeSettings();HideSurfaces();await Settle();
            var resize=new StableWindow{Title="Synthetic native resize",Width=220,Height=140,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,Topmost=true,Content=MayFinderAppearance.Card(new Grid(),22)};MayFinderGlass.Attach(resize,22);
            try
            {
                foreach(var size in new[]{new Size(220,140),new Size(420,280),new Size(280,190)})
                {
                    resize.Width=size.Width;resize.Height=size.Height;await Scene(resize,"glass-resize-"+size.Width,()=>{});
                }
            }
            finally{resize.Close();}
            start=new CornerStartWindow(app,true);start.SetRecentFixture(Array.Empty<StartRecentItem>());app.Settings.ReduceMotion=false;Motion.Configure(app.Settings);HideSurfaces();start.Show();start.DiagnosticCompositionFrame(new Rect(bounds.Left+44,bounds.Top+40,bounds.Width-88,bounds.Height-80),scale);start.Collapse();await Settle();start.Hide();using(var baseline=Capture("start-motion-baseline"))
            {
                start.Show();start.Open(false);int previous=0;
                foreach(int elapsed in new[]{0,80,160,300,440}){if(elapsed>previous)await Task.Delay(elapsed-previous);previous=elapsed;DwmFlush();using var frame=Capture("start-open-"+elapsed.ToString("D3"));Assess(start,"start-open-"+elapsed,baseline,frame);}
                start.Collapse();previous=0;
                foreach(int elapsed in new[]{0,80,160,300}){if(elapsed>previous)await Task.Delay(elapsed-previous);previous=elapsed;DwmFlush();using var frame=Capture("start-close-"+elapsed.ToString("D3"));Assess(start,"start-close-"+elapsed,baseline,frame);}
            }
            start.DisposeMenu();start=null;
            app.Settings.ReduceMotion=true;Motion.Configure(app.Settings);start=new CornerStartWindow(app,true);HideSurfaces();start.Show();start.DiagnosticCompositionFrame(new Rect(bounds.Left+44,bounds.Top+40,bounds.Width-88,bounds.Height-80),scale);start.Open(false);check("Start reduced-motion reveal completes immediately",start.RevealProgress==1);using(var reduced=Capture("start-reduced-motion")){}start.Collapse();check("Start reduced-motion close completes immediately",start.RevealProgress==0);start.DisposeMenu();start=null;
            await VerifyIslandMaterial(app,island,directory,check);
            File.WriteAllText(Path.Combine(directory,"composition-results.json"),JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));
            File.WriteAllText(Path.Combine(directory,"composition-notes.txt"),"Actual DWM-presented screen pixels copied only from the fully opaque synthetic checkerboard fixture. Foreign-window overlap is checked before and after every copy; captures are refused if coverage is uncertain. No user content, live phone screen, audio, OS power or device actions. Native rounded regions are additionally tested at 100/150/200% physical-size inputs by SurfaceMaterialTests; these are simulated region DPI checks. Screen captures use the actual current monitor DPI ("+scale+"). Physical monitor DPI changes were not performed. Start animation frame labels are requested elapsed delays; capture/validation overhead means they are qualitative frames, not frame-time measurements.");
        }
        finally{try{HideSurfaces();start?.DisposeMenu();phone.Close();notices.Close();}finally{fixture.Close();}}
    }
    internal static Task VerifyNativeIslandMaterial(App app,OverlayWindow island,string directory,Action<string,bool> check)=>IslandMaterialDiagnostics.Run(app,island,directory,check);
    internal static async Task VerifyIslandMaterial(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Island material proof requires an isolated profile.");
        var evidence=new List<object>();bool wasVisible=island.IsVisible;
        var s=app.Settings;string originalContrast=s.AdaptiveContrast,originalStyle=s.MayFinderStyle;bool originalDecoration=s.GlassStyle;bool? originalCustomColors=s.CollapsedSameColor;
        try
        {
            foreach(string contrast in new[]{"Off","Auto"})
            foreach(bool decoration in new[]{true,false})
            {
                s.GlassStyle=decoration;s.MayFinderStyle="Glass";s.AdaptiveContrast=contrast;s.CollapsedSameColor=null;app.ChangeSettings();island.Collapse();island.UpdateLayout();
                var surface=Diagnostics.Descendants(island).OfType<IslandSurface>().Single();
                byte[] Read(System.Windows.Media.Imaging.RenderTargetBitmap image)
                {
                    int px=(int)(surface.Contour.Bounds.Left+surface.Contour.Bounds.Width/2),py=(int)(surface.Contour.Bounds.Top+surface.Contour.Bounds.Height/2);var pixel=new byte[4];image.CopyPixels(new Int32Rect(px,py,1,1),pixel,4,0);return pixel;
                }
                System.Windows.Media.Imaging.RenderTargetBitmap Render()
                {
                    var image=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(surface.ActualWidth),(int)Math.Ceiling(surface.ActualHeight),96,96,PixelFormats.Pbgra32);image.Render(surface);return image;
                }
                bool beforeVisible=surface.IsVisible;var before=Read(Render());var contour=surface.Contour;
                island.Show();await Task.Delay(40);island.UpdateLayout();
                bool nativeLens=island.IslandMaterialActive;
                var originalMaterial=Accessibility.HighContrast?SystemColors.WindowBrush:nativeLens?SurfaceMaterial.GlassLens:SurfaceMaterial.GlassIsland;
                // Diagnostics disable ambient desktop sampling, so Auto uses its
                // bounded fallback luminance. Verify both the raw lens and the
                // user's default adaptive material without confusing their alpha.
                var expectedMaterial=GlassTransparency.Apply(ModeContrastMaterial.Apply(s,originalMaterial),s,.35);
                var beforePolling=surface.Fill;bool selectedMatches=ReferenceEquals(beforePolling,expectedMaterial);
                for(int poll=0;poll<5;poll++)app.PublishUpdate(RuntimeChange.Clock);
                surface.UpdateLayout();var visible=Render();var pixel=Read(visible);
                var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(visible));using(var file=File.Create(Path.Combine(directory,"island-fill-glass-"+contrast.ToLowerInvariant()+"-"+decoration.ToString().ToLowerInvariant()+".png")))encoder.Save(file);
                bool adjusted=contrast=="Auto"&&!s.EcoMode&&!Motion.SimplifyEffects&&!Accessibility.HighContrast;
                bool alphaMatches=!nativeLens||Accessibility.HighContrast?pixel[3]>150:adjusted?pixel[3]>=Math.Round(255*ModeContrastMaterial.AutoMinimum(null)):pixel[3]>0&&pixel[3]<150;
                bool preservedBrush=ReferenceEquals(surface.Fill,beforePolling);
                evidence.Add(new{GlassStyle=decoration,AdaptiveContrast=contrast,NativeLens=nativeLens,SelectedMaterialMatches=selectedMatches,PreservedBrush=preservedBrush,BeforeVisible=beforeVisible,BeforeBgra=before,AfterVisible=surface.IsVisible,AfterBgra=pixel,Bounds=surface.Contour.Bounds.ToString(),Size=surface.RenderSize.ToString(),SharedMaterial=surface.SharedMaterial,Fill=surface.Fill.ToString()});
                string tag=" with AdaptiveContrast="+contrast+", GlassStyle="+decoration;
                check("Original island uses the policy-selected glass fill"+tag,selectedMatches&&alphaMatches);
                check("Usual clock polling preserves the selected island material"+tag,preservedBrush&&ReferenceEquals(surface.Fill,expectedMaterial)&&alphaMatches);
                check("Island material proof preserves the original contour"+tag,ReferenceEquals(contour,surface.Contour));
                island.Hide();
            }
        }
        finally{s.AdaptiveContrast=originalContrast;s.MayFinderStyle=originalStyle;s.GlassStyle=originalDecoration;s.CollapsedSameColor=originalCustomColors;app.ChangeSettings();if(wasVisible)island.Show();else island.Hide();File.WriteAllText(Path.Combine(directory,"island-fill-proof.json"),JsonSerializer.Serialize(evidence,new JsonSerializerOptions{WriteIndented=true}));}
    }
    private delegate bool WindowEnum(IntPtr window,IntPtr data);
    [DllImport("user32.dll")]private static extern bool EnumWindows(WindowEnum callback,IntPtr data);
    [DllImport("user32.dll")]private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    [DllImport("user32.dll")]private static extern int GetWindowRgn(IntPtr window,IntPtr region);
    [DllImport("user32.dll")]private static extern int SetWindowRgn(IntPtr window,IntPtr region,bool redraw);
    [DllImport("user32.dll")]private static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wp,IntPtr lp);
    [DllImport("gdi32.dll")]private static extern IntPtr CreateRectRgn(int left,int top,int right,int bottom);
    [DllImport("dwmapi.dll")]private static extern int DwmFlush();
    [DllImport("dwmapi.dll")]private static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out int value,int size);
}
