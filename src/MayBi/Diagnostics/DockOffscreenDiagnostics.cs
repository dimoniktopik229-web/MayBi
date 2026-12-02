using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class DockOffscreenDiagnostics
{
    internal static void Run(App app,string directory)
    {
        Directory.CreateDirectory(directory);var s=app.Settings;var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];
        s.MayDockEnabled=s.MayStageEnabled=true;s.MayDockVisibility=s.MayStageVisibility="Always";s.MayDockShowRunning=true;s.MayDockIconSize=48;s.MayDockEdge="Bottom";s.MayStagePreviewSize=200;s.MayStageEdge="Right";
        s.MayStageGroups=[];s.MayStagePrivateApps=[];s.MayStageGroupByApp=false;s.MayStageCompactStack=false;
        s.MayDockPins=[new(){Name="Explorer",Target="explorer.exe"},new(){Name="Downloads",Target="%USERPROFILE%\\Downloads"},new(){Name="Windows settings",Target="ms-settings:"}];
        using var manager=new MayDockCoordinator(app,true,true);
        var windows=new[]{
            new DockWindow(new(101),1,@"C:\Fixture\Writer.exe","Writer","Synthetic document",screen.DeviceName,false,SourceWidth:1920,SourceHeight:1080),
            new DockWindow(new(102),1,@"C:\Fixture\Writer.exe","Writer","Synthetic second document",screen.DeviceName,true,SourceWidth:600,SourceHeight:1100),
            new DockWindow(new(103),2,@"C:\Fixture\Browser.exe","Browser","Synthetic page",screen.DeviceName,false,SourceWidth:3440,SourceHeight:1440),
            new DockWindow(new(104),3,@"C:\Fixture\Editor.exe","Editor","Synthetic editing session",screen.DeviceName,false,SourceWidth:800,SourceHeight:800)};
        manager.SetFixture(windows);
        var dock=manager.Dock!;var stage=manager.Stage!;
        var report=new List<string>();void Check(string name,bool result)=>report.Add((result?"PASS  ":"FAIL  ")+name);
        Check("Dock and stage are not shown and have no native window handles",!dock.IsVisible&&!stage.IsVisible&&new WindowInteropHelper(dock).Handle==IntPtr.Zero&&new WindowInteropHelper(stage).Handle==IntPtr.Zero);
        Check("Dock groups two synthetic windows into one running icon",dock.TileCount==6);
        Check("Stage presents all four synthetic windows",stage.WindowCount==4&&stage.VisibleCardCount==4);
        Save(dock,Path.Combine(directory,"dock-horizontal-offscreen.png"));Save(stage,Path.Combine(directory,"stage-offscreen-synthetic.png"));
        s.MayDockEdge="Left";dock.Configure();Save(dock,Path.Combine(directory,"dock-vertical-offscreen.png"));
        Check("Vertical dock reflows while remaining entirely unshown",dock.DesiredPixels.Height>dock.DesiredPixels.Width&&!dock.IsVisible);
        using var preview=new MayDockPreviewWindow(manager,()=>{});
        var entry=new DockEntry("synthetic-writer",windows[0].Shortcut,false,windows.Take(2).ToArray());
        preview.Present(entry,new Rect(0,0,1600,900),new Rect(400,820,800,72),new Rect(750,820,54,54),"Bottom",1,false);
        Save(preview,Path.Combine(directory,"dock-window-preview-offscreen.png"));
        Check("Window preview layout renders two cards with zero live thumbnail registrations",!preview.IsVisible&&preview.VisibleCardCount==2&&preview.ThumbnailCount==0&&new WindowInteropHelper(preview).Handle==IntPtr.Zero);
        Check("No diagnostic surface was shown or activated",!dock.IsVisible&&!stage.IsVisible&&!preview.IsVisible);
        s.MayStageGroupByApp=true;s.MayStageCompactStack=true;stage.Configure();manager.SetFixture(windows);
        Check("Compact Stage groups the same app into one layered tile",stage.VisibleCardCount==3&&stage.DiagnosticGroupCount==1);
        Save(stage,Path.Combine(directory,"stage-compact-stack-offscreen.png"));
        stage.DiagnosticExpandGroup(windows[0].Handle);
        Check("Clicking a collapsed Stage group expands its individual windows",stage.VisibleCardCount==4);
        Save(stage,Path.Combine(directory,"stage-expanded-stack-offscreen.png"));
        stage.DiagnosticGroupWindows(windows[2],windows[3]);
        Check("Dragging synthetic windows together creates a separate persistent manual group",s.MayStageGroups.Count==1&&s.MayStageGroups[0].Members.Count==2&&stage.DiagnosticGroupCount==2);
        Save(stage,Path.Combine(directory,"stage-manual-group-offscreen.png"));
        MayStagePolicy.SetPrivate(s,windows[0],true);stage.Configure();
        Check("Private Stage preview hides the app's synthetic image and document caption",stage.DiagnosticPrivatePreview(windows[0].Handle)&&!Diagnostics.Descendants(stage).OfType<System.Windows.Controls.TextBlock>().Any(t=>t.Text==windows[0].Title));
        Save(stage,Path.Combine(directory,"stage-private-offscreen.png"));
        s.MayStageHideActive=true;stage.SetWindows(windows,windows[0].Handle);
        Check("Grouped private Stage still hides the active full preview and retains its minimize chip",stage.DiagnosticCardRoot(windows[0].Handle)==null&&stage.DiagnosticActiveChip(windows[0].Handle)!=null);
        int fails=report.Count(x=>x.StartsWith("FAIL",StringComparison.Ordinal));report.Add("RESULT: "+fails+" failures");File.WriteAllLines(Path.Combine(directory,"integration-report.txt"),report);
        Environment.ExitCode=fails==0?0:1;
    }
    private static void Save(Window window,string path)
    {
        if(window.Content is not FrameworkElement element)throw new InvalidOperationException("Missing visual root.");
        int w=(int)Math.Ceiling(window.Width),h=(int)Math.Ceiling(window.Height);
        element.Measure(new Size(w,h));element.Arrange(new Rect(0,0,w,h));element.UpdateLayout();
        var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bitmap.Render(element);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var output=File.Create(path);encoder.Save(output);
    }
}
