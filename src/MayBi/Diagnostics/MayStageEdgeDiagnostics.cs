using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

internal static class MayStageEdgeDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Stage edge checks require isolated synthetic diagnostics.");
        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];
        var work=screen.WorkingArea;
        double scale=Native.Scale(screen);
        const string background="#466D73",preview="#388DAB";
        var back=new Window
        {
            Title="Synthetic backdrop for Stage corners",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            Width=420,Height=520,Left=work.Right/scale-420,Top=(work.Top+work.Height/2d)/scale-260,
            Background=UI.Brush(background),ShowInTaskbar=false,ShowActivated=false,Topmost=true
        };
        var source=new Window
        {
            Title="Synthetic browser preview",Width=525,Height=310,Left=work.Left/scale+80,Top=work.Top/scale+90,
            WindowStyle=WindowStyle.None,ShowInTaskbar=false,ShowActivated=false,Background=UI.Brush(preview)
        };
        var s=app.Settings;
        s.MayDockEnabled=false;s.MayStageEnabled=true;s.MayStageVisibility="Always";s.MayStageEdge="Right";
        s.MayStageShowWindowTitle=true;s.MayStageLivePreviews=true;s.MayStageHideActive=false;s.MayStageGroupByApp=false;
        s.MayStageAutoSize=false;s.MayStagePreviewSize=260;s.ReduceMotion=true;s.MayFinderStyle="Dark";
        app.ChangeSettings();
        VisibilityCoordinator.For(app).DiagnosticPublish(VisibilitySnapshot.Empty);
        using var coordinator=new MayDockCoordinator(app,true);
        try
        {
            back.Show();source.Show();
            var backHandle=new WindowInteropHelper(back).Handle;
            var sourceHandle=new WindowInteropHelper(source).Handle;
            coordinator.SetFixture([new(sourceHandle,(uint)Environment.ProcessId,@"C:\Fixture\Browser.exe","Synthetic browser",source.Title,
                screen.DeviceName,false,SourceWidth:525,SourceHeight:310)]);
            var stage=coordinator.Stage??throw new InvalidOperationException("Synthetic Stage did not start.");
            await Task.Delay(420);
            var stageHandle=new WindowInteropHelper(stage).Handle;
            var row=stage.DiagnosticCardRoot(sourceHandle)??throw new InvalidOperationException("Missing synthetic Stage card.");
            var title=Diagnostics.Descendants(row).OfType<Border>().Single(border=>border.Child is Grid&&Diagnostics.Descendants(border).OfType<TextBlock>().Any(label=>label.Text==source.Title));
            var name=Diagnostics.Descendants(title).OfType<TextBlock>().First(label=>label.Text==source.Title);
            var origin=name.PointToScreen(new Point());
            int x=(int)Math.Round(origin.X),y=(int)Math.Round(origin.Y);
            // Use physical coordinates obtained from the title, including at
            // non-integer scaling, to cover every sampled pixel behind Stage.
            Native.SetWindowPos(stageHandle,new(-1),0,0,0,0,0x0010|0x0002|0x0001|0x0200);
            bool placed=Native.SetWindowPos(backHandle,stageHandle,x-100,y-300,440,460,0x0010|0x0200);
            await Task.Delay(130);
            var samples=new System.Collections.Generic.List<string>();
            Read();
            File.WriteAllLines(Path.Combine(directory,"stage-edge-pixels.txt"),samples);
            check("Stage edge fixture has a live non-layered thumbnail",stage.NativeThumbnailCount==1&&!stage.AllowsTransparency);
            var center=stage.DiagnosticThumbnailPoint(sourceHandle);
            check("Native thumbnail still renders actual source pixels",center is {} sourcePoint&&
                ReadPixel(new(){X=(int)sourcePoint.X,Y=(int)sourcePoint.Y}).Color==0xAB8D38);
            var backdrop=ReadPixel(new(){X=x-2,Y=y-30}).Color;
            int across=(int)Math.Round(name.ActualWidth*scale),down=(int)Math.Round(name.ActualHeight*scale);
            var written=(from dy in Enumerable.Range(0,down/2) from dx in Enumerable.Range(0,Math.Min(across,120)/2)
                        select ReadPixel(new(){X=x+dx*2,Y=y+dy*2}).Color).ToArray();
            // White letters and their soft shadow, and between them the wallpaper itself: no plate behind the name.
            check("The name under a Stage card stands on the backdrop itself without a plate",
                written.Any(color=>color is {} pixel&&(pixel&0xff)>0xE0&&(pixel>>8&0xff)>0xE0)&&
                ReadPixel(new(){X=x+(int)Math.Round(title.PointToScreen(new Point(title.ActualWidth,0)).X)-x-3,Y=y+down/2}).Color==0x736D46);
            if(Environment.GetCommandLineArgs().Contains("--stage-edge-uia"))
            {
                File.WriteAllText(Path.Combine(directory,"uia-windows.json"),
                    System.Text.Json.JsonSerializer.Serialize(new{ProcessId=Environment.ProcessId,Stage=stageHandle.ToInt64()}));
                await NativeSettingsAutomationFixture.WaitForDriver(directory,check);
            }
            var minimizedWindows=Enumerable.Range(0,5).Select(i=>new Window
            {
                Title=$"Synthetic minimized window {i+1}",Width=400,Height=240,
                Left=work.Left/scale+100,Top=work.Top/scale+100,ShowActivated=false,ShowInTaskbar=false
            }).ToArray();
            try
            {
                foreach(var window in minimizedWindows)
                {
                    window.Show();
                    window.WindowState=WindowState.Minimized;
                }
                await Task.Delay(100);
                var minimized=minimizedWindows.Select((window,i)=>
                {
                    var hwnd=new WindowInteropHelper(window).Handle;
                    int appNumber=i<2?0:i;
                    return DockWindowCatalog.RefreshState(new(hwnd,(uint)Environment.ProcessId,
                        $@"C:\Fixture\App{appNumber}.exe",$"Synthetic app {appNumber}",window.Title,screen.DeviceName,false));
                }).OfType<DockWindow>().ToArray();
                s.MayStageIncludeMinimized=true;s.MayStageAutoSize=true;s.MayStageMaxCards=8;
                s.MayStageGroupByApp=true;s.MayStageCompactStack=true;
                stage.Configure();
                coordinator.SetFixture(minimized);
                check("All five synthetic minimized HWNDs enter Stage across four different apps",
                    minimized.Length==5&&minimized.All(window=>window.Minimized)&&stage.WindowCount==5);
                check("Compact Stage only folds the two windows of the same app",
                    stage.DiagnosticGroupCount==1&&stage.VisibleCardCount==4);
                s.MayStageIncludeMinimized=false;
                coordinator.SetFixture(minimized);
                check("Stage only filters valid minimized windows when the setting is off",stage.WindowCount==0);
            }
            finally{foreach(var window in minimizedWindows)window.Close();}

            void Read()
            {
                DwmFlush();
                Native.GetWindowRect(backHandle,out var bounds);
                samples.Add($"Stage title origin {x},{y}; synthetic backdrop {bounds.Left},{bounds.Top},{bounds.Right},{bounds.Bottom}; positioned={placed}");
                for(int dy=-2;dy<=10;dy++)
                    samples.Add(string.Join(" ",Enumerable.Range(-2,14).Select(dx=>Describe(new(){X=x+dx,Y=y+dy}))));
                var center=stage.DiagnosticThumbnailPoint(sourceHandle)??default;
                samples.Add("thumbnail: "+Describe(new(){X=(int)center.X,Y=(int)center.Y}));
            }
            string Describe(Native.Point point)
            {
                var pixel=ReadPixel(point);
                if(pixel.Color is not {} color)return "outside";
                return $"{(pixel.OnStage?"S":"B")}:{color&0xff:X2}{(color>>8)&0xff:X2}{(color>>16)&0xff:X2}";
            }
            (bool OnStage,uint? Color) ReadPixel(Native.Point point)
            {
                var owner=WindowFromPoint(point);
                if(owner!=backHandle&&owner!=stageHandle)return (false,null);
                var dc=GetDC(IntPtr.Zero);
                uint color;
                try{color=GetPixel(dc,point.X,point.Y);}finally{ReleaseDC(IntPtr.Zero,dc);}
                return (owner==stageHandle,color!=uint.MaxValue?color:null);
            }
        }
        finally{source.Close();back.Close();}
    }

    [DllImport("dwmapi.dll")]private static extern int DwmFlush();
    [DllImport("user32.dll")]private static extern IntPtr WindowFromPoint(Native.Point point);
    [DllImport("user32.dll")]private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")]private static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
    [DllImport("gdi32.dll")]private static extern uint GetPixel(IntPtr dc,int x,int y);
}
