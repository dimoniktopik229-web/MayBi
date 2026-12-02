using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

internal static class StageRealPressDiagnostics
{
    // Unlike RaiseEvent(Button.ClickEvent), this fixture requires genuine
    // normal mouse clicks on the visible Stage card. It never clicks or
    // activates a real user's application or simulates native input itself.
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Stage input fixture requires isolated diagnostics.");
        var s=app.Settings;s.MayDockEnabled=false;s.MayStageEnabled=true;s.MayStageVisibility="Always";s.MayStageIncludeMinimized=true;s.MayStageHideActive=false;s.MayStageEdge="Right";s.MayStagePreviewSize=190;s.ReduceMotion=true;app.ChangeSettings();
        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];
        VisibilityCoordinator.For(app).DiagnosticPublish(new(1,Environment.TickCount64,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,Rect.Empty,Rect.Empty,screen.DeviceName,false,false));
        using var manager=new MayDockCoordinator(app,true);
        var target=new Window{Title="Stage toggle target · synthetic",Width=410,Height=250,ShowInTaskbar=true,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=UI.Brush("#35485B"),Content=new TextBlock{Text="MayStage synthetic test target",FontSize=24,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center}};
        var other=new Window{Title="Stage toggle instructions · synthetic",Width=540,Height=170,ShowInTaskbar=true,ShowActivated=true,WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=UI.Brush("#27363E"),Content=new TextBlock{Text="Три обычных щелчка по синей карточке MayStage справа:\nОткрыть → свернуть → восстановить",FontSize=20,TextWrapping=TextWrapping.Wrap,Foreground=Brushes.White,Margin=new(25)}};
        try
        {
            target.Show();other.Show();
            IntPtr hwnd=new WindowInteropHelper(target).Handle;var entry=new DockWindow(hwnd,(uint)Environment.ProcessId,@"C:\Fixture\StageToggle.exe","Fixture","Stage toggle target · synthetic",screen.DeviceName,false,SourceWidth:410,SourceHeight:250);
            manager.SetFixture([entry]);await Task.Delay(120);
            var stage=manager.Stage;
            check("Real press fixture exposes a visible native Stage card for a synthetic window",stage?.IsVisible==true&&stage.DiagnosticCardRoot(hwnd)!=null);
            if(stage?.DiagnosticCardRoot(hwnd) is not FrameworkElement card)return;
            // A synthetic routed Click is not evidence of a real HWND input
            // sequence; only native mouse-down/up increments this counter.
            if(card is Button button)button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("Artificial routed Click does not count as a native Stage press",stage.DiagnosticNativePressCount==0&&manager.DiagnosticLastWindowAction==null);
            manager.DiagnosticEnableWindowActions(entry);
            var point=card.PointToScreen(new Point(card.ActualWidth/2,card.ActualHeight/2));
            File.WriteAllText(Path.Combine(directory,"stage-press-ready.txt"),$"Synthetic Stage HWND={new WindowInteropHelper(stage).Handle}\nTarget HWND={hwnd}\nCard center={point.X},{point.Y}\nWaiting for three ordinary mouse clicks.");
            Task<DockWindowActionResult>? previous=null;
            var statuses=new[]{DockWindowActionStatus.Activated,DockWindowActionStatus.Minimized,DockWindowActionStatus.Activated};
            for(int i=0;i<statuses.Length;i++)
            {
                long deadline=Environment.TickCount64+45000;
                while(Environment.TickCount64<deadline&&(manager.DiagnosticLastWindowAction==null||ReferenceEquals(manager.DiagnosticLastWindowAction,previous)))await Task.Delay(40);
                var action=manager.DiagnosticLastWindowAction;
                if(action==null||ReferenceEquals(action,previous)){check($"Real Stage mouse press {i+1} received",false);return;}
                previous=action;var result=await action;await Task.Delay(80);
                bool iconic=Native.IsIconic(hwnd),foreground=Native.GetForegroundWindow()==hwnd;
                File.AppendAllText(Path.Combine(directory,"stage-press-ready.txt"),$"\nPress {i+1}: {result.Status}; iconic={iconic}; foreground={foreground}");
                check($"Real Stage mouse press {i+1}: {statuses[i]}",result.Status==statuses[i]&&(i==1?iconic:!iconic&&foreground));
                check($"Real Stage mouse press {i+1} used the native exact-card route",stage.DiagnosticNativePressCount==i+1);
            }
        }
        finally{other.Close();target.Close();}
    }
}
