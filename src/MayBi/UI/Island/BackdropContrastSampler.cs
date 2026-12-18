using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace MayBi;

// Auto samples seven isolated desktop pixels beside the painted island, only
// after explicit state changes. No bitmap, window content or image is retained.
internal static class BackdropContrastSampler
{
    [DllImport("user32.dll")]private static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")]private static extern int ReleaseDC(IntPtr window,IntPtr context);
    [DllImport("gdi32.dll")]private static extern uint GetPixel(IntPtr context,int x,int y);
    internal static double? Sample(Rect island,Rect display)
    {
        if(island.IsEmpty||display.IsEmpty)return null;
        var dc=GetDC(IntPtr.Zero);if(dc==IntPtr.Zero)return null;
        try
        {
            var values=new List<double>();
            var points=new List<Point>();
            double sampleY=island.Bottom+7<display.Bottom?island.Bottom+7:island.Top-7;
            foreach(double fraction in new[]{.1,.3,.5,.7,.9})points.Add(new(island.Left+island.Width*fraction,sampleY));
            points.Add(new(island.Left-7,island.Top+island.Height/2));points.Add(new(island.Right+7,island.Top+island.Height/2));
            foreach(var point in points)
            {
                if(!display.Contains(point)||island.Contains(point))continue;
                uint pixel=GetPixel(dc,(int)Math.Round(point.X),(int)Math.Round(point.Y));if(pixel==uint.MaxValue)continue;
                double Channel(uint channel){double v=channel/255d;return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);}
                values.Add(.2126*Channel(pixel&255)+.7152*Channel((pixel>>8)&255)+.0722*Channel((pixel>>16)&255));
            }
            // Prefer the bright end of mixed backgrounds for light island ink.
            values.Sort();return values.Count<3?null:values[(int)Math.Floor((values.Count-1)*.75)];
        }
        finally{ReleaseDC(IntPtr.Zero,dc);}
    }
}

public sealed partial class OverlayWindow
{
    private readonly DispatcherTimer modeContrastDelay=new(DispatcherPriority.Background);
    private double? modeBackdropLuminance;
    private long modeContrastNextAt;
    private IntPtr modeContrastForeground;
    private bool modeContrastRevealed;
    private bool ModeContrastSamplingAllowed=>!app.DiagnosticMode&&!DiagnosticRun&&!app.GameForegroundPaused&&app.Settings.AdaptiveContrast=="Auto"&&!IslandPalette.CustomColors(app.Settings)&&!app.Settings.EcoMode&&!Motion.SimplifyEffects&&!Accessibility.HighContrast;
    private void InitializeModeContrast()
    {
        modeContrastDelay.Tick+=ModeContrastSample;
        app.SettingsChanged+=ModeContrastSettingsChanged;
    }
    private void CleanupModeContrast(){modeContrastDelay.Stop();modeContrastDelay.Tick-=ModeContrastSample;app.SettingsChanged-=ModeContrastSettingsChanged;}
    private void ModeContrastSettingsChanged()
    {if(!ModeContrastSamplingAllowed){modeContrastDelay.Stop();modeBackdropLuminance=null;}else QueueModeContrastSample();}
    private void ObserveModeContrastEnvironment(VisibilitySnapshot snapshot)
    {
        if(modeContrastForeground==snapshot.RuleWindow&&modeContrastRevealed==snapshot.FullscreenRevealed)return;
        modeContrastForeground=snapshot.RuleWindow;modeContrastRevealed=snapshot.FullscreenRevealed;QueueModeContrastSample();
    }
    private void QueueModeContrastSample()
    {
        if(!ModeContrastSamplingAllowed||!IsVisible||displayRecoveryDisposed)return;
        // This is a one-shot coalescing delay, stopped at the beginning of Tick.
        // Foreground location noise never arms it; there is no periodic capture.
        modeContrastDelay.Stop();modeContrastDelay.Interval=TimeSpan.FromMilliseconds(Math.Max(180,modeContrastNextAt-Environment.TickCount64));modeContrastDelay.Start();
    }
    private int modeContrastGeneration;
    private void ModeContrastSample(object? sender,EventArgs args)
    {
        modeContrastDelay.Stop();
        if(!ModeContrastSamplingAllowed||!IsVisible||displayRecoveryDisposed||surface.Contour.IsEmpty())return;
        Rect island,display;
        try
        {
            var logical=surface.TransformToAncestor(this).TransformBounds(surface.Contour.Bounds);
            var topLeft=PointToScreen(logical.TopLeft);var bottomRight=PointToScreen(logical.BottomRight);var screen=Native.ChooseScreen(app.Settings);
            island=new Rect(topLeft,bottomRight);display=new Rect(screen.Bounds.X,screen.Bounds.Y,screen.Bounds.Width,screen.Bounds.Height);
        }
        catch(InvalidOperationException){ApplyModeContrast(null);return;}
        modeContrastNextAt=Environment.TickCount64+700;
        // Reading desktop pixels makes Windows copy the composed screen back for every pixel.
        // That can take tens of milliseconds, so it runs off the UI thread and never stalls
        // the open animation or the hover. A newer request makes an older answer obsolete.
        int generation=++modeContrastGeneration;
        Task.Run(()=>BackdropContrastSampler.Sample(island,display)).ContinueWith(sample=>
        {
            double? next=sample.Status==TaskStatus.RanToCompletion?sample.Result:null;
            Dispatcher.BeginInvoke(DispatcherPriority.Background,()=>
            {
                if(generation!=modeContrastGeneration||displayRecoveryDisposed||!ModeContrastSamplingAllowed||!IsVisible)return;
                ApplyModeContrast(next.HasValue?Math.Round(next.Value*10)/10:null);
            });
        },TaskScheduler.Default);
    }
    private void ApplyModeContrast(double? next)
    {
        if(next==modeBackdropLuminance)return;modeBackdropLuminance=next;surface.Fill=IslandMaterialFill;RefreshVolumeFeedbackPalette();
    }
}
