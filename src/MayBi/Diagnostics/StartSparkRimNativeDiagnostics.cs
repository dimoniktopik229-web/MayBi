using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace MayBi;

internal static class StartSparkRimNativeDiagnostics
{
    internal static async Task Run(App app, OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--isolated-diagnostics"))
            throw new InvalidOperationException("Spark test requires an isolated profile.");
        island.Hide();
        app.Settings.StartMenuEnabled=app.Settings.StartMenuPlayful=true;
        app.Settings.StartMenuIconStyle=CornerStartIcon.SparkStyle;
        app.Settings.ReduceMotion=false;Motion.Configure(app.Settings);
        StartSparkRimStory.Verify(Path.Combine(directory,"rim-geometry.txt"));
        var introduction=SparkRimSequence.At(new StartSparkRimBounds(21,8),.65,false,false);
        check("The pixel enters on screen before Spark leaves the seat", introduction.PixelReveal>.85 && introduction.Pose.Pix.Y>2.4);
        SparkRimSequence.Verify(Path.Combine(directory,"rim-long-sequence.txt"));
        check("The base and expanded chase pass sampled pose and continuity checks",true);

        using var fixture = new IsolatedStartFixture(app);
        foreach(string corner in CornerStartLayout.Corners)
        {
            app.Settings.StartMenuCorner=corner;fixture.Menu.ApplySettings();
            bool right=!CornerStartLayout.Left(corner), top=CornerStartLayout.Top(corner);
            double entry=SparkRimSequence.Entry(top),duration=SparkRimSequence.Duration(top);
            IntPtr original=Native.GetForegroundWindow();
            var window=fixture.Menu.DiagnosticRimFrame(.53/duration);
            var afterShow=Native.GetForegroundWindow();
            await window.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            var hwnd=new WindowInteropHelper(window).Handle;
            bool got=Native.GetWindowRect(hwnd,out var rect);
            Rect work=fixture.Menu.ExpeditionWorkArea;
            check("Opening pose starts on the selected ledge: "+corner,
                got&&(top?Math.Abs(rect.Top-work.Top)<=1:Math.Abs(rect.Bottom-work.Bottom)<=1)&&
                (right?Math.Abs(rect.Right-work.Right)<=1:Math.Abs(rect.Left-work.Left)<=1));
            fixture.Menu.DiagnosticRimFrame((entry+.6)/duration);
            await window.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            got=Native.GetWindowRect(hwnd,out rect);
            check("Rim chase appears along the selected monitor bottom after departure: "+corner,
                got&&Math.Abs(rect.Bottom-work.Bottom)<=1&&
                 (right?Math.Abs(rect.Right-work.Right)<=1:Math.Abs(rect.Left-work.Left)<=1)&&
                 rect.Top>=work.Top-1&&Math.Abs(rect.Right-work.Right)<=1&&Math.Abs(rect.Left-work.Left)<=1);
            check("Rim chase is click-through and does not take foreground: "+corner,
              (Native.GetWindowLong(hwnd,-20)&0x08000020)==0x08000020&&afterShow!=hwnd&&Native.GetForegroundWindow()!=hwnd&&!window.EverActivated&&!window.IsHitTestVisible);
            if(original!=afterShow)File.AppendAllText(Path.Combine(directory,"focus-events.txt"),$"{corner}: foreground changed between external windows while the rim window never activated.{Environment.NewLine}");
            if(corner=="TopLeft"||corner=="BottomRight")
            {
                var frames=new HashSet<string>();
                bool airbornePixelVisible=true;
                fixture.Menu.DiagnosticExpeditionInput(.01);
                int phase=0;
                foreach(double seconds in new[]{.65,1.19,top?3.30:2.42,entry+2.11,entry+7.48,entry+13.72,entry+19.93,entry+26.05,duration-1.15})
                {
                    window=fixture.Menu.DiagnosticRimFrame(seconds/duration);
                    await window.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
                    await Task.Delay(30);
                    var surface=(FrameworkElement)window.Content;
                    double scale=Math.Min(2,4800/Math.Max(1,surface.ActualWidth));
                    var bitmap=new RenderTargetBitmap((int)Math.Ceiling(surface.ActualWidth*scale),(int)Math.Ceiling(surface.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);
                    bitmap.Render(surface);
                    // An emissive-only material can have RGB but zero alpha in a
                    // layered window. Require a visibly opaque airborne pixel.
                    if(phase==0||phase==2||phase==3||phase==4||phase==5||phase==6)
                    {
                        var bounds=StartSparkRimBounds.Fit(surface.ActualWidth,surface.ActualHeight,false,34);
                        var sample=SparkRimSequence.At(bounds,seconds,right,top).Pose;
                        int px=(int)Math.Round(sample.Pix.X/bounds.W*bitmap.PixelWidth);
                        int py=(int)Math.Round((1-sample.Pix.Y/bounds.H)*bitmap.PixelHeight);
                        byte[] color=new byte[4];
                        bitmap.CopyPixels(new Int32Rect(px,py,1,1),color,4,0);
                        airbornePixelVisible&=color[3]>=200&&color[2]>125&&color[2]>color[0]+40;
                    }
                    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
                    using var save=new MemoryStream();png.Save(save);
                    byte[] bytes=save.ToArray();
                    frames.Add(Convert.ToHexString(SHA256.HashData(bytes)));
                    File.WriteAllBytes(Path.Combine(directory,$"rim-{corner}-{++phase:00}.png"),bytes);
                }
                check("Nine distinct rendered poses: "+corner,frames.Count==9);
                check("Airborne pixel has visible alpha on transparent desktop: "+corner,airbornePixelVisible);
            }
            fixture.Menu.DiagnosticExpeditionInput(.01);
            var cleanDuration=SparkRimSequence.Duration(top,SparkLanding.Clean);
            var clean=fixture.Menu.DiagnosticRimFrame((SparkRimSequence.Entry(top,SparkLanding.Clean)+.15)/cleanDuration,SparkLanding.Clean);
            await clean.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            check("Clean variant uses its own duration and bottom strip: "+corner,
                clean.Duration==cleanDuration && clean.IsVisible && clean.Height<=272.5);
            fixture.Menu.DiagnosticExpeditionInput(.01);
            check("Input stops the rim chase immediately: "+corner,!fixture.Menu.ExpeditionActive&&!window.IsVisible);
        }
        var active=fixture.Menu.DiagnosticRimFrame(.42);
        app.Settings.ReduceMotion=true;Motion.Configure(app.Settings);fixture.Menu.ApplySettings();
        check("Reduced motion stops the rim chase",!fixture.Menu.ExpeditionActive&&!active.IsVisible);
        foreach(var mode in new[]{SparkLanding.Clean,SparkLanding.Tumble})
        foreach(bool mirrored in new[]{false,true})
        {
            double switchTime=SparkRimSequence.Entry(true,mode);
            var lane=StartSparkRimBounds.Fit(210,1440,false,34);
            var strip=StartSparkRimBounds.Fit(2560,272,false,34);
            var before=SparkRimSequence.At(lane,switchTime-1e-4,mirrored,true,mode).Pose;
            var after=SparkRimSequence.At(strip,switchTime,mirrored,true,mode).Pose;
            double Offset(double x,StartSparkRimBounds b)=>mirrored?b.W-x:x;
            check("Changing the native viewport preserves the actor and pixel positions: "+mode+"/"+mirrored,
                Math.Abs(Offset(before.X,lane)-Offset(after.X,strip))<.001 &&
                Math.Abs(Offset(before.Pix.X,lane)-Offset(after.Pix.X,strip))<.001 &&
                Math.Abs(before.Pix.Y-after.Pix.Y)<.001 &&
                Math.Abs(before.Jump-after.Jump)<.001);
        }
        var small=StartSparkRimWindow.Strip(new Rect(-2560,40,2560,1390),1.5,false);
        var wide=StartSparkRimWindow.Strip(new Rect(-2560,40,2560,1390),1.5,true);
        check("Negative monitor coordinates and 150% scale remain lower-anchored",small.Bottom==1430&&small.Left==-2560&&wide.Right==0&&wide.Width==2560&&wide.Height==408);
    }

    private sealed class IsolatedStartFixture : IDisposable
    {
        internal CornerStartWindow Menu {get;}
        internal IsolatedStartFixture(App app){Menu=new(app,true);Menu.Show();}
        public void Dispose()=>Menu.DisposeMenu();
    }
}
