using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

internal static class MayStageCollectionsDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Stage collections require isolated synthetic diagnostics.");
        var s=app.Settings;s.MayDockEnabled=false;s.MayStageEnabled=true;s.MayStageVisibility="Always";s.MayStageHideActive=false;s.MayStageIncludeMinimized=true;
        s.MayStageGroups=[];s.MayStagePrivateApps=[];s.MayStageGroupByApp=false;s.MayStageCompactStack=false;s.MayStageAutoSize=true;s.ReduceMotion=true;app.ChangeSettings();
        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];
        VisibilityCoordinator.For(app).DiagnosticPublish(VisibilitySnapshot.Empty);
        var sources=new List<Window>();var entries=new List<DockWindow>();
        using var manager=new MayDockCoordinator(app,true);
        Window Create(string title,string color)
        {
            var window=new Window{Title=title,Width=480,Height=270,ShowInTaskbar=false,ShowActivated=false,Background=UI.Brush(color),Content=UI.Text("Synthetic fixture only",22,Brushes.White)};
            window.Show();sources.Add(window);return window;
        }
        DockWindow Entry(Window window,string path,string name)=>new(new WindowInteropHelper(window).Handle,(uint)Environment.ProcessId,path,name,window.Title,screen.DeviceName,false,SourceWidth:480,SourceHeight:270);
        try
        {
            entries.Add(Entry(Create("Synthetic document A","#355A74"),@"C:\Fixture\Writer.exe","Writer"));
            entries.Add(Entry(Create("Synthetic document B","#3E7259"),@"C:\Fixture\Writer.exe","Writer"));
            entries.Add(Entry(Create("Synthetic information","#655176"),@"C:\Fixture\Browser.exe","Browser"));
            manager.SetFixture(entries.ToArray());await Task.Delay(180);var stage=manager.Stage!;
            check("Stage collection fixture renders three actual synthetic DWM sources",stage.NativeThumbnailCount==3&&stage.VisibleCardCount==3);
            string previousMonitor=s.MayStageMonitor;
            try
            {
                s.MayStageMonitor=screen.DeviceName;
                var differentlyCasedMonitor=screen.DeviceName.ToLowerInvariant();
                if(differentlyCasedMonitor==screen.DeviceName) differentlyCasedMonitor=screen.DeviceName.ToUpperInvariant();
                stage.SetWindows(entries.Select(entry=>entry with{Monitor=differentlyCasedMonitor}).ToArray(),IntPtr.Zero);
                check("Stage matches the selected physical monitor independently of display ID case",stage.WindowCount==3);
            }
            finally
            {
                s.MayStageMonitor=previousMonitor;stage.SetWindows(entries.ToArray(),IntPtr.Zero);
            }
            await MayStageMenuDiagnostics.Run(app,manager,stage,entries.ToArray(),check);
            MayStagePolicy.SetPrivate(s,entries[0],true);stage.Configure();await Task.Delay(100);
            check("Private app releases every DWM relationship for its windows",stage.NativeThumbnailCount==1&&stage.DiagnosticPrivatePreview(entries[0].Handle)&&stage.DiagnosticPrivatePreview(entries[1].Handle));
            check("Private preview removes source captions from visible and accessible labels",!Diagnostics.Descendants(stage).OfType<TextBlock>().Any(t=>t.Text==entries[0].Title||t.Text==entries[1].Title));
            sources[0].Close();entries.RemoveAt(0);manager.SetFixture(entries.ToArray());
            var reopened=Entry(Create("Synthetic reopened private document","#355A74"),@"C:\Fixture\Writer.exe","Writer");entries.Insert(0,reopened);
            manager.SetFixture(entries.ToArray());await Task.Delay(100);
            check("Reopening a private app with a new HWND keeps its preview private",stage.DiagnosticPrivatePreview(reopened.Handle)&&stage.NativeThumbnailCount==1);
            MayStagePolicy.SetPrivate(s,reopened,false);stage.Configure();await Task.Delay(100);
            check("Disabling private preview restores normal DWM sources",stage.NativeThumbnailCount==3);
            await StageDragPresentationDiagnostics.Run(app,reopened,check);
            s.MayStageGroupByApp=true;stage.Configure();await Task.Delay(100);
            bool SameRow(DockWindow first,DockWindow second)
            {
                var left=stage.DiagnosticCardRoot(first.Handle);var right=stage.DiagnosticCardRoot(second.Handle);
                if(left==null||right==null)return false;
                var a=left.TranslatePoint(new(0,0),stage);var b=right.TranslatePoint(new(0,0),stage);
                return Math.Abs(a.Y-b.Y)<1&&(a.X+left.ActualWidth<=b.X||b.X+right.ActualWidth<=a.X);
            }
            check("Normal automatic Stage groups show separate same-row thumbnails for every exact source",SameRow(reopened,entries[1])&&stage.VisibleCardCount==3&&stage.NativeThumbnailCount==3);
            StartVisualDiagnostics.Save(stage,Path.Combine(directory,"stage-group-side-by-side.png"));
            if(Environment.GetCommandLineArgs().Contains("--stage-uia-capture"))
            {
                File.WriteAllText(Path.Combine(directory,"uia-windows.json"),
                    System.Text.Json.JsonSerializer.Serialize(new{ProcessId=Environment.ProcessId,Stage=new WindowInteropHelper(stage).Handle.ToInt64()}));
                await NativeSettingsAutomationFixture.WaitForDriver(directory,check);
            }
            s.MayStageGroupByApp=true;s.MayStageCompactStack=true;stage.Configure();await Task.Delay(100);
            check("Automatic grouping collapses same-app sources and avoids hidden DWM relationships",stage.VisibleCardCount==2&&stage.DiagnosticGroupCount==1&&stage.NativeThumbnailCount==2);
            StartVisualDiagnostics.Save(stage,Path.Combine(directory,"stage-compact-native.png"));
            stage.DiagnosticExpandGroup(reopened.Handle);await Task.Delay(100);
            check("Expanding compact stack restores both exact source HWNDs",stage.VisibleCardCount==3&&stage.NativeThumbnailCount==3);
            IntPtr Position(DockWindow window)
            {
                var root=stage.DiagnosticCardRoot(window.Handle)??throw new InvalidOperationException("Missing synthetic drag card.");
                var point=root.TranslatePoint(new(root.ActualWidth*.7,root.ActualHeight*.3),stage);var dpi=VisualTreeHelper.GetDpi(stage);
                int x=(int)Math.Round(point.X*dpi.DpiScaleX),y=(int)Math.Round(point.Y*dpi.DpiScaleY);return new((y<<16)|(x&0xffff));
            }
            var surface=new WindowInteropHelper(stage).Handle;var from=Position(entries[1]);var to=Position(entries[2]);
            bool down=stage.CaptureMouseDown(surface,from);
            stage.TrackNativePress(from,true);
            check("Stage below-threshold native press keeps click semantics and creates no drag presentation",!stage.NativeDragging&&!stage.DiagnosticDragPresentation);
            stage.TrackNativePress(to,true);bool dragging=stage.NativeDragging;
            check("Stage native threshold starts an independent live DWM preview",dragging&&stage.DiagnosticDragPresentation&&System.Threading.SpinWait.SpinUntil(()=>stage.DiagnosticDragUsesLivePreview,2000));
            bool up=stage.CaptureMouseUp(surface,to);await Task.Delay(100);
            check("Native Stage press, drag and release form a group without activating or minimizing a source",down&&dragging&&up&&!stage.NativeDragging);
            check("Manual group contains only the dropped exact windows",s.MayStageGroups.Count==1&&s.MayStageGroups[0].Members.Count==2&&stage.VisibleCardCount==2);
            StartVisualDiagnostics.Save(stage,Path.Combine(directory,"stage-manual-native.png"));
            s.MayStageCompactStack=false;stage.Configure();await Task.Delay(80);
            check("Normal manual Stage group places the two dropped exact windows next to one another",SameRow(entries[1],entries[2])&&stage.NativeThumbnailCount==3);
            StartVisualDiagnostics.Save(stage,Path.Combine(directory,"stage-manual-side-by-side.png"));
            from=Position(reopened);to=Position(entries[1]);
            int groups=s.MayStageGroups.Count;
            MayStagePolicy.SetPrivate(s,reopened,true);stage.Configure();await Task.Delay(60);
            from=Position(reopened);to=Position(entries[1]);
            stage.CaptureMouseDown(surface,from);stage.TrackNativePress(to,true);
            check("Stage private native drag uses only an authored icon shell, never a DWM source",stage.DiagnosticDragPresentation&&!stage.DiagnosticDragUsesLivePreview&&stage.DiagnosticPrivatePreview(reopened.Handle));
            stage.CancelNativePress();
            check("Stage cancelled native drag disposes presentation without grouping or clicking",!stage.NativeDragging&&!stage.DiagnosticDragPresentation&&s.MayStageGroups.Count==groups&&stage.DiagnosticNativePressCount==0);
            MayStagePolicy.SetPrivate(s,reopened,false);stage.Configure();await Task.Delay(60);
            from=Position(reopened);to=Position(entries[1]);stage.CaptureMouseDown(surface,from);stage.TrackNativePress(to,true);
            stage.SetVisible(false,true);
            check("Hiding Stage releases capture and its independent drag presentation",!stage.NativeDragging&&!stage.DiagnosticDragPresentation);
            stage.SetVisible(true,true);await Task.Delay(60);
            var original=entries.Last();var source=sources.Single(w=>new WindowInteropHelper(w).Handle==original.Handle);source.WindowState=WindowState.Minimized;await Task.Delay(80);
            var minimized=DockWindowCatalog.RefreshState(original);
            check("Native state refresh detects minimizing despite an open catalog snapshot",minimized?.Minimized==true);
            if(minimized!=null)
            {
                manager.SetFixture([entries[0],entries[1],minimized]);await Task.Delay(60);
                check("Minimized grouped source uses fallback without hiding other live previews",stage.DiagnosticCardRoot(original.Handle)!=null&&stage.NativeThumbnailCount==2);
            }
            source.WindowState=WindowState.Normal;await Task.Delay(80);
            check("Native state refresh detects restoring despite a minimized catalog snapshot",minimized!=null&&DockWindowCatalog.RefreshState(minimized)?.Minimized==false);
            s.MayStageHideActive=true;stage.Configure();stage.SetWindows(entries.ToArray(),reopened.Handle);await Task.Delay(80);
            check("Grouping retains hidden active-window behavior and independent minimize chip",stage.DiagnosticCardRoot(reopened.Handle)==null&&stage.DiagnosticActiveChip(reopened.Handle)!=null);
        }
        finally{foreach(var source in sources)if(source.IsLoaded)source.Close();}
    }
}
