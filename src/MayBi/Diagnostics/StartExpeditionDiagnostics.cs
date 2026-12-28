using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class StartExpeditionDiagnostics
{
    internal static async Task Run(App app, OverlayWindow island, string directory, Action<string,bool> check)
    {
        if (!app.DiagnosticMode || !Environment.GetCommandLineArgs().Contains("--isolated-diagnostics", StringComparer.Ordinal))
            throw new InvalidOperationException("Spark expedition checks require isolated diagnostics.");

        island.Hide();
        app.Settings.StartMenuEnabled = app.Settings.StartMenuPlayful = app.Settings.PetSparkIdleMotion = true;
        app.Settings.PetCharacter = "Spark";
        app.Settings.ReduceMotion = false;
        Motion.Configure(app.Settings);

        var menu = new CornerStartWindow(app, true);
        try
        {
            menu.Show();
            bool bottomFilm=Environment.GetCommandLineArgs().Contains("--start-bottom-film");
            bool footworkFilm=Environment.GetCommandLineArgs().Contains("--start-footwork-film");
            string[] corners=footworkFilm?CornerStartLayout.Corners:bottomFilm?["TopLeft","BottomLeft","BottomRight"]:["TopLeft","BottomRight"];
            foreach (string corner in corners)
            {
                app.Settings.StartMenuCorner = corner;
                menu.ApplySettings();
                Rect work = menu.ExpeditionWorkArea;
                bool left = CornerStartLayout.Left(corner), top = CornerStartLayout.Top(corner);
                double x = left ? work.Left : work.Right, y = top ? work.Top : work.Bottom;
                double w = Math.Min(work.Width, 740), h = Math.Min(work.Height, 540);
                Rect stage = new(left ? x : x-w, top ? y : y-h, w, h);
                Rect first = new(stage.Left+w*(left?.18:.44),stage.Top+h*(top?.18:.38),w*.38,h*.39);
                Rect second = new(stage.Left+w*(left?.49:.17),stage.Top+h*(top?.29:.18),w*.30,h*.50);

                int count = left||bottomFilm ? StartExpeditionChoreography.LongCount+StartExpeditionChoreography.ShortCount : 1;
                for (int scene = count-1; scene>=0; scene--)
                    await SampleRoute(menu,directory,corner,stage,first,second,scene,check);
                if (Environment.GetCommandLineArgs().Contains("--start-descent-film"))
                    await CaptureDescent(menu,directory,corner,first,second,check);
                if (bottomFilm&&!top)
                    await CaptureBottom(menu,directory,corner,first,second,check);
                if (footworkFilm)
                    await CaptureFootwork(menu,directory,corner,first,second,check);
                menu.Open(false);
                check("Opening Start cancels Spark's expedition: "+corner, menu.IsOpen && !menu.ExpeditionActive);
                menu.Collapse();
                await Task.Delay(400);
            }

            menu.DiagnosticExpedition(.38, Rect.Empty);
            app.Settings.ReduceMotion = true;
            Motion.Configure(app.Settings);
            menu.ApplySettings();
            check("Reduced motion cancels Spark's expedition immediately", !menu.ExpeditionActive);
        }
        finally { menu.DisposeMenu(); }
    }

    private static async Task CaptureFootwork(CornerStartWindow menu,string directory,string corner,Rect first,Rect second,Action<string,bool> check)
    {
        string output=Path.Combine(directory,corner);
        bool exit=await CaptureFilm(menu,Path.Combine(output,"first-steps"),corner,first,second,0,0,.325);
        bool returnToEdge=await CaptureFilm(menu,Path.Combine(output,"back-to-edge"),corner,first,second,0,.815,1);
        check("Spark's footwork stays on the selected monitor during departure and return: "+corner,exit&&returnToEdge);

        menu.DiagnosticExpedition(CornerStartLayout.Top(corner)?.19:.095,first,second);
        menu.DiagnosticExpeditionInput(.1);
        check("Input interrupts Spark during weight transfer: "+corner,!menu.ExpeditionActive);
        menu.DiagnosticExpedition(.02,first,second);
    }

    private static async Task CaptureDescent(CornerStartWindow menu, string directory, string corner, Rect first, Rect second, Action<string,bool> check)
    {
        bool onMonitor=await CaptureFilm(menu,Path.Combine(directory,"descent-"+corner),corner,first,second,0,0,.236);
        check("Spark's descent stays on the selected monitor at every film frame: "+corner,onMonitor);
        menu.DiagnosticExpedition(.129,first,second);
        menu.DiagnosticExpeditionInput(.1);
        check("Resumed input interrupts Spark while she is releasing the ledge: "+corner,!menu.ExpeditionActive);
        menu.DiagnosticExpedition(.02,first,second);
    }

    private static async Task CaptureBottom(CornerStartWindow menu, string directory, string corner, Rect first, Rect second, Action<string,bool> check)
    {
        (string Name,int Scene,double From,double To)[] clips=
            [("step-out",0,0,.237),("sit-back",0,.848,1),("wave",4,0,1),("boot-taps",5,0,1)];
        foreach(var clip in clips)
        {
            bool onMonitor=await CaptureFilm(menu,Path.Combine(directory,corner,clip.Name),corner,first,second,clip.Scene,clip.From,clip.To);
            check($"Spark's bottom {clip.Name} stays on the selected monitor: {corner}",onMonitor);
        }
        menu.DiagnosticExpedition(.108,first,second);
        menu.DiagnosticExpeditionInput(.1);
        check("Input interrupts Spark's step onto the lower edge: "+corner,!menu.ExpeditionActive);
        menu.DiagnosticExpedition(.02,first,second);
    }

    private static async Task<bool> CaptureFilm(CornerStartWindow menu, string frames, string corner, Rect first, Rect second, int scene, double from, double to)
    {
        Directory.CreateDirectory(frames);
        Rect work=menu.ExpeditionWorkArea;
        var menuHandle=new WindowInteropHelper(menu).Handle;
        double scale=Native.Scale(System.Windows.Forms.Screen.FromHandle(menuHandle));
        double width=Math.Min(work.Width,320*scale),height=Math.Min(work.Height,292*scale);
        Rect stage=new(CornerStartLayout.Left(corner)?work.Left:work.Right-width,
            CornerStartLayout.Top(corner)?work.Top:work.Bottom-height,width,height);
        const double framesPerSecond=24;
        double seconds=StartExpeditionChoreography.DurationMilliseconds(scene)/1000d;
        int frameCount=(int)Math.Ceiling(seconds*(to-from)*framesPerSecond);

        menu.DiagnosticExpedition(-1,first);
        bool onMonitor=true;
        for(int frame=0;frame<=frameCount;frame++)
        {
            menu.DiagnosticExpedition(Math.Min(to,from+frame/(framesPerSecond*seconds)),first,second,scene);
            await menu.Dispatcher.InvokeAsync(()=>{},System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            var window=menu.ExpeditionSurface??throw new InvalidOperationException("Spark's descent window was not created.");
            Rect bounds=WindowBounds(window);
            var center=new Point(bounds.X+bounds.Width/2,bounds.Y+bounds.Height/2);
            onMonitor&=work.Contains(center);
            WriteFrame(window,null,bounds,work,stage,Rect.Empty,Rect.Empty,corner,Path.Combine(frames,$"{frame:D3}.png"),menu);
        }
        return onMonitor;
    }

    private static async Task SampleRoute(CornerStartWindow menu, string directory, string corner, Rect stage, Rect first, Rect second, int scene, Action<string,bool> check)
    {
        menu.DiagnosticExpedition(-1, first);
        double[] phases = scene switch
        {
            1 => [.065,.145,.405,.503,.619,.815,.962],
            2 => [.065,.264,.42,.51,.59,.75,.962],
            3 => [.065,.305,.423,.57,.63,.74,.962],
            4 => [.19,.32,.51,.72,.9],
            5 => [.19,.36,.45,.63,.9],
            _ => [.065,.145,.275,.405,.58,.74,.962]
        };
        Point[] centers = new Point[phases.Length];
        string name = $"{corner}-{scene+1:00}";
        bool clickThrough = true, inside = true, dimCorrect = true;
        for (int i = 0; i < phases.Length; i++)
        {
            IntPtr foreground = Native.GetForegroundWindow();
            menu.DiagnosticExpedition(phases[i], first, second, scene);
            await menu.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);

            var window = menu.ExpeditionSurface ?? throw new InvalidOperationException("The synthetic Spark did not appear.");
            var handle = new WindowInteropHelper(window).Handle;
            Rect area=WindowBounds(window);
            centers[i] = new(area.Left+area.Width/2, area.Top+area.Height/2);
            int styles = Native.GetWindowLong(handle,-20);
            clickThrough &= (styles & 0x08000020) == 0x08000020 && !window.IsHitTestVisible && Native.GetForegroundWindow() == foreground;
            inside &= menu.ExpeditionWorkArea.Contains(centers[i]);
            var dim = menu.ExpeditionDimSurface;
            bool wantsDim = scene==3 && phases[i]>.27 && phases[i]<.78;
            dimCorrect &= wantsDim ? dim is not null && CheckDim(dim,menu.ExpeditionWorkArea) : dim is null;
            WriteFrame(window,dim,area,menu.ExpeditionWorkArea,stage,first,second,corner,Path.Combine(directory,$"start-spark-{name}-{i+1:00}.png"));
            StartVisualDiagnostics.Save(window, Path.Combine(directory,$"start-spark-detail-{name}-{i+1:00}.png"), 2, UI.Brush("#424C61"));
            if (scene==3 && i==2 && Environment.GetCommandLineArgs().Contains("--pet-native-hold"))
                await Task.Delay(TimeSpan.FromSeconds(8));
        }

        menu.DiagnosticExpedition(.02,first,second,scene);
        Rect initialFrame=WindowBounds(menu.ExpeditionSurface!);
        double initial=(new Point(initialFrame.X+initialFrame.Width/2,initialFrame.Y+initialFrame.Height/2)-menu.ExpeditionHome).Length;
        double returned = (centers[^1]-menu.ExpeditionHome).Length;
        check("Spark's native window is click-through and preserves focus: "+name, clickThrough);
        check("Spark stays on Start's selected monitor: "+name, inside);
        check("Spark's desktop veil is in bounds and limited to the flashlight scene: "+name, dimCorrect);
        if (scene==0)
            check("Spark travels to two distinct inspection stops and returns to the corner: "+corner,
                (centers[3]-centers[4]).Length>40 && (centers[3]-menu.ExpeditionHome).Length>80 && initial<50 && returned<80);
        if (scene==3)
        {
            menu.DiagnosticExpedition(.423,first,second,scene);
            bool visible = menu.ExpeditionDimSurface is not null;
            menu.DiagnosticExpeditionInput(.1);
            check("Resuming input removes both Spark and the dim overlay",visible && !menu.ExpeditionActive && menu.ExpeditionDimSurface is null);
        }
    }

    private static Rect WindowBounds(Window window)
    {
        if(!Native.GetWindowRect(new WindowInteropHelper(window).Handle,out var bounds))
            throw new InvalidOperationException("Spark has no native window bounds.");
        return new(bounds.Left,bounds.Top,bounds.Right-bounds.Left,bounds.Bottom-bounds.Top);
    }

    private static bool CheckDim(Window dim, Rect work)
    {
        var handle = new WindowInteropHelper(dim).Handle;
        return !dim.IsHitTestVisible && (Native.GetWindowLong(handle,-20)&0x08000020)==0x08000020 &&
            Native.GetWindowRect(handle,out var bounds) && bounds.Left==(int)work.Left && bounds.Top==(int)work.Top &&
            bounds.Right==(int)work.Right && bounds.Bottom==(int)work.Bottom && dim.Opacity>0 && dim.Opacity<=.24;
    }

    private static void WriteFrame(Window spark, Window? dim, Rect nativeWindow, Rect work, Rect stage, Rect first, Rect second, string corner, string path, CornerStartWindow? ledgeWindow=null)
    {
        var drawing = new DrawingVisual();
        using (var dc = drawing.RenderOpen())
        {
            dc.DrawRectangle(UI.Brush("#212A3B"), null, new Rect(0, 0, stage.Width, stage.Height));
            DrawWindow(first, "Тестовое окно A");
            DrawWindow(second, "Тестовое окно Б");
            double scale=nativeWindow.Width/spark.ActualWidth;
            var ledge = CornerStartVisual.Contour(new Size(stage.Width/scale,stage.Height/scale), 0, 0, corner);
            dc.PushTransform(new ScaleTransform(scale,scale));
            dc.DrawGeometry(UI.Brush("#171C27"), new Pen(UI.Brush("#556174"),1), ledge);
            dc.Pop();
            if(ledgeWindow?.Content is FrameworkElement ledgeVisual)
            {
                double width=ledgeVisual.ActualWidth*scale,height=ledgeVisual.ActualHeight*scale;
                dc.DrawRectangle(BrushFor(ledgeVisual),null,new Rect(CornerStartLayout.Left(corner)?0:stage.Width-width,
                    CornerStartLayout.Top(corner)?0:stage.Height-height,width,height));
            }
            if (dim?.Content is FrameworkElement lighting)
            {
                dc.PushTransform(new TranslateTransform(work.X-stage.X,work.Y-stage.Y));
                dc.PushTransform(new ScaleTransform(work.Width/lighting.ActualWidth,work.Height/lighting.ActualHeight));
                dc.PushOpacity(dim.Opacity);
                var local=new Rect(lighting.RenderSize);
                dc.DrawRectangle(dim.Background,null,local);
                dc.DrawRectangle(BrushFor(lighting),null,local);
                dc.Pop();
                dc.Pop();
                dc.Pop();
            }
            dc.DrawRectangle(BrushFor((FrameworkElement)spark.Content), null, new Rect(nativeWindow.X-stage.X,nativeWindow.Y-stage.Y,nativeWindow.Width,nativeWindow.Height));

            void DrawWindow(Rect frame, string label)
            {
                if(frame.IsEmpty)return;
                frame.Offset(-stage.X,-stage.Y);
                dc.DrawRoundedRectangle(UI.Brush("#303A4E"), new Pen(UI.Brush("#52617B"),1), frame, 8, 8);
                dc.DrawLine(new Pen(UI.Brush("#52617B"),1), new(frame.Left,frame.Top+28), new(frame.Right,frame.Top+28));
                var text = new FormattedText(label, Localization.DisplayCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 13, UI.Brush("#CCD6E9"), 1);
                dc.DrawText(text, new(frame.Left+12,frame.Top+5));
            }
        }

        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(stage.Width),(int)Math.Ceiling(stage.Height),96,96,PixelFormats.Pbgra32);
        bitmap.Render(drawing);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        png.Save(stream);
    }

    private static VisualBrush BrushFor(FrameworkElement element) => new(element)
    {
        ViewboxUnits=BrushMappingMode.Absolute, Viewbox=new Rect(element.RenderSize), Stretch=Stretch.Fill
    };
}
