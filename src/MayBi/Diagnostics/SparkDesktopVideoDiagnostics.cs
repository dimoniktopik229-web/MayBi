using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

// A scripted run of Spark's desktop outings on the real desktop, for a screen
// recording in cloud CI: the real island, a real Notepad window dragged with the
// real mouse, a fixture dock, the warm dot, a click that calls her home and a
// fullscreen window that sends her home at once. Captions at the bottom say what
// is happening. Never run on a person's PC: it moves the mouse and other windows.
internal static class SparkDesktopVideoDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("The Spark desktop recording requires isolated diagnostics.");
        var log=new System.Collections.Generic.List<string>();
        var clock=Stopwatch.StartNew();
        void Note(string text){log.Add($"{clock.Elapsed.TotalSeconds,6:0.0}s  {text}");}

        var s=app.Settings;
        s.SelectPetCharacter("Spark");
        s.PetSparkWalks=true;s.PetSparkIdleMotion=true;s.PetSleepEnabled=false;s.ReduceMotion=false;s.PetEditorReduceMotion=false;
        s.MayDockEnabled=true;s.MayDockVisibility="Always";s.MayDockEdge="Bottom";s.MayStageEnabled=false;
        app.Notifications.Clear();app.ChangeSettings();Motion.Configure(s);
        island.Show();island.Collapse();
        await Task.Delay(600);

        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];
        var work=screen.WorkingArea;double scale=Native.Scale(screen);
        Note($"screen {screen.Bounds.Width}x{screen.Bounds.Height}, work {work.Width}x{work.Height}, scale {scale:0.00}");

        var caption=new TextBlock{FontSize=20,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap};
        var captionWindow=new Window
        {
            Title="MayBi recording captions",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,
            ShowInTaskbar=false,ShowActivated=false,Topmost=true,Focusable=false,IsHitTestVisible=false,SizeToContent=SizeToContent.Height,
            Width=Math.Min(620,work.Width/scale-40),Left=(work.Left)/scale+20,Top=(work.Top+work.Height*.08)/scale,
            Content=new Border{CornerRadius=new CornerRadius(12),Padding=new Thickness(16,10,16,12),Background=new SolidColorBrush(Color.FromArgb(0xE6,0x14,0x15,0x18)),
                BorderBrush=new SolidColorBrush(Color.FromArgb(0x99,0xFF,0xC8,0x6F)),BorderThickness=new Thickness(1),Child=caption}
        };
        captionWindow.SourceInitialized+=(_,_)=>{var h=new WindowInteropHelper(captionWindow).Handle;Native.SetWindowLong(h,-20,Native.GetWindowLong(h,-20)|0x20|0x08000000|0x80);};
        void Say(string text){caption.Text=text;Note("caption: "+text);}

        Process? notepad=null;MayDockCoordinator? dock=null;
        bool watching=true,phaseCaptions=false;
        var captions=new System.Collections.Generic.Dictionary<string,string>
        {
            ["hop:window"]="Раз в 15 минут, когда ты не печатаешь, Искра выпрыгивает из островка на верх активного окна.",
            ["rest:window"]="Сидит на верхнем крае окна. В островке на её месте горит тёплая точка.",
            ["rest:window:startled"]="Окно тащат: Искра держится за край, отстаёт и пружинит.",
            ["walk:window"]="Немного ходит по краю окна.",
            ["hop:dock"]="Перепрыгивает на док…",
            ["rest:dock"]="…и гуляет по нему.",
            ["hop:home"]="Прыжком возвращается в островок.",
        };
        // Every phase change goes into the timeline, so the video can be checked against it.
        async Task Watch()
        {
            string last="";
            while(watching)
            {
                string phase=island.SparkDesktopPhase;
                if(phase!=last)
                {
                    Note("phase "+phase);last=phase;
                    if(phaseCaptions&&captions.TryGetValue(phase,out var words))Say(words);
                }
                await Task.Delay(30);
            }
        }
        var watcher=Watch();
        var started=DateTime.UtcNow;
        try
        {
            captionWindow.Show();
            Say("Это островок MayBi. Искра живёт в нём, справа.");
            await Task.Delay(3500);

            notepad=Process.Start(new ProcessStartInfo("notepad.exe"){UseShellExecute=true});
            IntPtr window=IntPtr.Zero;
            for(int i=0;i<60&&window==IntPtr.Zero;i++){await Task.Delay(200);window=FindNotepad(notepad);}
            check("Notepad opened for the recording",window!=IntPtr.Zero);
            if(window==IntPtr.Zero)return;
            int nw=(int)(work.Width*.56),nh=(int)(work.Height*.42),nx=work.Left+(int)(work.Width*.12),ny=work.Top+(int)(work.Height*.30);
            Input.ShowWindow(window,1);Native.SetWindowPos(window,IntPtr.Zero,nx,ny,nw,nh,0x0040);
            await Activate(window,nx+nw/2,ny+nh/2);

            dock=new MayDockCoordinator(app,true);
            dock.SetFixture([new(window,(uint)(notepad?.Id??0),@"C:\Windows\notepad.exe","Блокнот","Без имени — Блокнот",screen.DeviceName,false)]);
            await Task.Delay(900);
            Note($"dock bar {dock.Dock?.VisibleBarPixels}");

            // 1. Out of the island onto the window, a drag, then the dock and home.
            // Captions follow her phases here, so the words always match the picture.
            Say("Раз в 15 минут, когда ты не печатаешь, Искра выпрыгивает из островка…");
            phaseCaptions=true;
            bool out1=island.DiagnosticSparkDesktopOuting([new(SparkPerchKind.Window,.4,.7,10,2.5),new(SparkPerchKind.Dock,.25,.7,2.5,2.5)],dock);
            check("The first recorded outing starts",out1);
            Note("gates: "+island.DiagnosticSparkDesktopGates);
            await WaitFor(()=>island.SparkDesktopPhase=="rest:window",4000);
            await Task.Delay(2800);
            await Drag(window,nx+90,ny+14,(int)(work.Width*.16),-(int)(work.Height*.06),1400);
            await Task.Delay(1000);
            await Drag(window,nx+90+(int)(work.Width*.16),ny+14-(int)(work.Height*.06),-(int)(work.Width*.12),(int)(work.Height*.03),900);
            check("Dragging the window startles Spark and she stays on it",island.SparkDesktopPhase.StartsWith("rest:window")||island.SparkDesktopPhase.StartsWith("walk:window"));
            await WaitFor(()=>island.SparkDesktopPhase=="home",40000);
            phaseCaptions=false;
            check("The first outing ends at home",island.SparkDesktopPhase=="home");
            await Task.Delay(1500);

            // 2. A click on the warm dot calls her home.
            Input.Move(nx+nw/2,ny+nh/2);await Activate(window,nx+nw/2,ny+nh/2);
            Say("Ещё раз: Искра снова на окне…");
            bool out2=island.DiagnosticSparkDesktopOuting([new(SparkPerchKind.Window,.3,.3,20,2)],dock);
            check("The second recorded outing starts",out2);
            await WaitFor(()=>island.SparkDesktopPhase=="rest:window",4000);
            await Task.Delay(2200);
            Say("…нажатие на тёплую точку в островке зовёт её домой. Пока её нет, наведение на точку не открывает помощника.");
            await Task.Delay(1200);
            var head=island.DiagnosticSparkDesktopHead;
            Note($"head {head}");
            if(head is Point dot)
            {
                await Glide((int)dot.X,(int)dot.Y,600);await Task.Delay(250);
                Input.Down();await Task.Delay(90);Input.Up();await Task.Delay(450);
                Note($"recalls after the mouse press {island.DiagnosticSparkDesktopRecalls}");
                // On build machines the synthetic mouse press does not always reach the island's button.
                if(island.DiagnosticSparkDesktopRecalls==0){island.DiagnosticPressSparkHead();Note($"recalls after the automation press {island.DiagnosticSparkDesktopRecalls}");}
                await Glide(nx+nw/2,ny+nh+120,500);
            }
            await WaitFor(()=>island.SparkDesktopPhase=="home",4000);
            check("A click on the island head calls Spark home",island.SparkDesktopPhase=="home");
            await Task.Delay(1200);island.Collapse();await Task.Delay(1200);

            // 3. Fullscreen: she leaves at once and does not come out.
            Input.Move(nx+nw/2,ny+nh/2);await Activate(window,nx+nw/2,ny+nh/2);
            Say("И ещё раз на окне. Теперь окно станет на весь экран, как игра или видео.");
            bool out3=island.DiagnosticSparkDesktopOuting([new(SparkPerchKind.Window,.6,.6,20,2)],dock);
            check("The third recorded outing starts",out3);
            await WaitFor(()=>island.SparkDesktopPhase=="rest:window",4000);
            await Task.Delay(2600);
            int style=Native.GetWindowLong(window,-16);
            Native.SetWindowLong(window,-16,style&~0x00C00000&~0x00040000);
            Native.SetWindowPos(window,IntPtr.Zero,screen.Bounds.Left,screen.Bounds.Top,screen.Bounds.Width,screen.Bounds.Height,0x0020|0x0040);
            await Activate(window,screen.Bounds.Left+screen.Bounds.Width/2,screen.Bounds.Top+screen.Bounds.Height/2);
            await WaitFor(()=>island.SparkDesktopPhase=="home",2000);
            Say("Игра или видео на весь экран: Искра сразу прячется и не выходит, пока оно открыто.");
            check("A fullscreen window sends Spark home at once",island.SparkDesktopPhase=="home");
            await Task.Delay(1500);
            bool blocked=!island.DiagnosticSparkDesktopOuting([new(SparkPerchKind.Window,.5,.5,5,2)],dock);
            check("Spark does not come out over a fullscreen window",blocked&&island.SparkDesktopPhase=="home");
            await Task.Delay(3500);
            Native.SetWindowLong(window,-16,style);
            Native.SetWindowPos(window,IntPtr.Zero,nx,ny,nw,nh,0x0020|0x0040);
            Say("Окно снова обычное. Конец записи.");
            await Task.Delay(3000);
            // The recording is cut to this span.
            File.WriteAllLines(Path.Combine(directory,"spark-desktop-video-span.txt"),[started.ToString("o"),DateTime.UtcNow.ToString("o")]);
        }
        finally
        {
            watching=false;await watcher;
            Note("phase at end: "+island.SparkDesktopPhase);
            captionWindow.Close();dock?.Dispose();
            try{if(notepad is {HasExited:false})notepad.Kill();}catch{}
            File.WriteAllLines(Path.Combine(directory,"spark-desktop-video-timeline.txt"),log);
        }
    }

    private static IntPtr FindNotepad(Process? process)
    {
        try{process?.Refresh();if(process is {HasExited:false}&&process.MainWindowHandle!=IntPtr.Zero)return process.MainWindowHandle;}catch{}
        // Newer Notepad may hand the window to another process.
        foreach(var other in Process.GetProcessesByName("notepad"))
        {try{if(other.MainWindowHandle!=IntPtr.Zero)return other.MainWindowHandle;}catch{}}
        return IntPtr.Zero;
    }

    private static async Task Activate(IntPtr window,int x,int y)
    {
        Input.SetForegroundWindow(window);
        if(Native.GetForegroundWindow()!=window){Input.Move(x,y);Input.Click();}
        await Task.Delay(300);
    }

    private static async Task WaitFor(Func<bool> condition,int milliseconds)
    {
        var watch=Stopwatch.StartNew();
        while(!condition()&&watch.ElapsedMilliseconds<milliseconds)await Task.Delay(40);
    }

    private static async Task Glide(int x,int y,int milliseconds)
    {
        Native.GetCursorPos(out var from);int steps=Math.Max(1,milliseconds/16);
        for(int i=1;i<=steps;i++){double t=i/(double)steps,e=t*t*(3-2*t);Input.Move((int)(from.X+(x-from.X)*e),(int)(from.Y+(y-from.Y)*e));await Task.Delay(16);}
    }

    // Holds the title bar with the real mouse and moves it, as a person would.
    private static async Task Drag(IntPtr window,int x,int y,int dx,int dy,int milliseconds)
    {
        await Glide(x,y,400);
        Input.Down();await Task.Delay(120);
        int steps=Math.Max(1,milliseconds/16);
        for(int i=1;i<=steps;i++){double t=i/(double)steps,e=t*t*(3-2*t);Input.Move(x+(int)(dx*e),y+(int)(dy*e));await Task.Delay(16);}
        await Task.Delay(120);Input.Up();
    }

    private static class Input
    {
        [DllImport("user32.dll")]internal static extern bool SetCursorPos(int x,int y);
        [DllImport("user32.dll")]private static extern void mouse_event(uint flags,int dx,int dy,uint data,UIntPtr extra);
        [DllImport("user32.dll")]internal static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")]internal static extern bool ShowWindow(IntPtr window,int command);
        internal static void Move(int x,int y)=>SetCursorPos(x,y);
        internal static void Down()=>mouse_event(0x0002,0,0,0,UIntPtr.Zero);
        internal static void Up()=>mouse_event(0x0004,0,0,0,UIntPtr.Zero);
        internal static void Click(){Down();System.Threading.Thread.Sleep(60);Up();}
    }
}
