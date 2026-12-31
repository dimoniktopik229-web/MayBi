using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// The strip on the other monitors: the same items and the same panels, only without an island between the two sides.
internal sealed partial class MayFinderWindow
{
    internal sealed class ScreenStrip
    {
        internal ScreenStrip(string name){Name=name;}
        internal readonly string Name;
        internal readonly StableWindow Left=Shell("MayFinder strip, left"),Right=Shell("MayFinder strip, right");
        internal readonly TranslateTransform LeftSlide=new(),RightSlide=new();
        internal readonly MayFinderTopReserve Reserve=new();
        internal MayFinderStrip? LeftSide,RightSide;
        internal MayFinderStrip.Faces Faces=new();
        internal StripBackdrop? Behind;
        internal bool Covered,Hidden,OverLeft,OverRight,Reading;
        internal double Span,Destination=double.NaN;
        internal long ReadAt;
        internal bool Owns(Window? window)=>window!=null&&(window==Left||window==Right);
        internal StripChip? Chip(string id)=>LeftSide?.Chip(id)??RightSide?.Chip(id);
        internal IEnumerable<StripChip> Chips=>(LeftSide?.Chips??[]).Concat(RightSide?.Chips??[]);
        internal System.Windows.Forms.Screen? Screen=>System.Windows.Forms.Screen.AllScreens.FirstOrDefault(screen=>screen.DeviceName==Name);
    }
    private readonly List<ScreenStrip> screens=[];
    private ImageSource? stripProgramImage;
    private StripChip? pressedChip;private long pressedAt;
    internal IReadOnlyList<ScreenStrip> OtherScreens=>screens;
    // One monitor is all a test machine has: there the second strip stands over the first.
    internal bool DiagnosticSecondScreen {get;set;}
    private ScreenStrip? ScreenOf(Window? window)=>window==null?null:screens.Find(screen=>screen.Owns(window));
    private bool OnStrip(Window? window)=>window==traffic||window==tools||ScreenOf(window)!=null;

    private void InitializeScreens()
    {
        tools.IsVisibleChanged+=(_,_)=>ShowScreens();
        if(!diagnostics)Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=ScreensChanged;
    }
    private void ScreensChanged(object? sender,EventArgs e)=>tools.Dispatcher.BeginInvoke(DispatcherPriority.Background,()=>{if(!disposed)RebuildScreens(false);});

    private string screensHome="";
    // Which monitors need a strip of their own, given the one the island is on.
    internal static string[] OtherDisplays(IEnumerable<string> all,string home)=>all.Where(name=>name!=home).ToArray();
    private void RebuildScreens(bool refill)
    {
        var s=app.Settings;string home=StripScreen().DeviceName;screensHome=home;
        var wanted=!Strip||!s.MayFinderAllScreens?[]:DiagnosticSecondScreen?new[]{home}:diagnostics?[]:OtherDisplays(System.Windows.Forms.Screen.AllScreens.Select(screen=>screen.DeviceName),home);
        foreach(var gone in screens.Where(screen=>!wanted.Contains(screen.Name)).ToArray())CloseScreen(gone);
        foreach(string name in wanted)
        {
            var screen=screens.Find(other=>other.Name==name);bool fresh=screen==null;
            if(screen==null){screens.Add(screen=new(name));OpenScreen(screen);}
            if(fresh||refill)FillScreen(screen);
            PlaceScreen(screen);
        }
        ShowScreens();RefreshScreens();ClearScreens();MarkScreens();
    }
    private void OpenScreen(ScreenStrip screen)
    {
        foreach(var (window,slide,left) in new[]{(screen.Left,screen.LeftSlide,true),(screen.Right,screen.RightSlide,false)})
        {
            MayFinderGlass.Attach(window,18,()=>CapsuleContour(window));
            window.SourceInitialized+=(_,_)=>{var handle=new WindowInteropHelper(window).Handle;Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)|0x08000080);};
            window.MouseLeftButtonDown+=(_,e)=>{if(e.ClickCount==2&&StripDoubleClick(e.OriginalSource))e.Handled=true;};
            window.PreviewMouseWheel+=(_,e)=>{if(StripWheel(e.Delta))e.Handled=true;};
            window.MouseEnter+=(_,_)=>Over(true);window.MouseLeave+=(_,_)=>Over(false);
            window.DpiChanged+=(_,_)=>window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>{if(screens.Contains(screen))PlaceScreen(screen);});
            slide.Changed+=(_,_)=>{if(window.IsLoaded)MayFinderGlass.Shape(window);};
            void Over(bool over)
            {
                if(left)screen.OverLeft=over;else screen.OverRight=over;
                if(over)UpdateSmartHide();else QueueSmartHide();
                if(app.Settings.MayFinderLayout!=MayFinderLayout.Wings)return;
                if(over)ArrangeScreen(screen,true);else window.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,()=>{if(screens.Contains(screen))ArrangeScreen(screen,true);});
            }
        }
    }
    private void FillScreen(ScreenStrip screen)
    {
        screen.LeftSide=New(true,screen.Left,screen.LeftSlide);screen.RightSide=New(false,screen.Right,screen.RightSlide);
        screen.Faces=new(){Pressed=PressWindowButton};
        FillStrip(screen.LeftSide,true,screen.Faces,false);FillStrip(screen.RightSide,false,screen.Faces,false);
        MayFinderStrip New(bool left,StableWindow window,TranslateTransform slide)
        {
            var strip=new MayFinderStrip(left,MayFinderAppearance.Surface,MayFinderAppearance.Line);strip.Surface.RenderTransform=slide;strip.Surface.SetCapsuleLight(app,false);
            // The paint of the island is the same along its whole width, so the two sides meet without a seam.
            strip.Surface.Beside=()=>app.Island?.CapsulePaint;
            strip.Shaped+=()=>{if(window.IsLoaded)MayFinderGlass.Shape(window);};
            window.Content=strip.Surface;return strip;
        }
    }
    private void CloseScreen(ScreenStrip screen)
    {
        if(screen.Owns(sourceHost))HidePanel();
        screen.Reserve.Dispose();screens.Remove(screen);screen.Left.Close();screen.Right.Close();
    }
    private void CloseScreens()
    {
        if(!diagnostics)Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=ScreensChanged;
        foreach(var screen in screens.ToArray())CloseScreen(screen);
    }
    // Both windows are placed in pixels: every monitor may have its own scale.
    private void PlaceScreen(ScreenStrip screen)
    {
        if(screen.Screen is not {} monitor)return;
        foreach(var window in new[]{screen.Left,screen.Right})
        {
            var handle=new WindowInteropHelper(window).EnsureHandle();
            Native.SetWindowPos(handle,new IntPtr(-1),window==screen.Left?monitor.Bounds.Left:monitor.Bounds.Left+monitor.Bounds.Width/2,monitor.Bounds.Top,0,0,0x11);
        }
        screen.Span=Math.Ceiling(monitor.Bounds.Width/2d/Native.Scale(monitor));ArrangeScreen(screen,false);
        screen.Reserve.Keep(screen.Left,MayFinderLayout.Reserves(app.Settings)&&!diagnostics,MayFinderLayout.Look(app.Settings).Height,monitor);
    }
    private void ArrangeScreen(ScreenStrip screen,bool animate)
    {
        if(screen.LeftSide==null||screen.RightSide==null||screen.Span<1)return;
        var s=app.Settings;double height=MayFinderLayout.Look(s).Height;
        StripPlace Place(bool left)
        {
            bool grown=!s.MayFinderWingsGrow||(left?screen.OverLeft:screen.OverRight)||page.Length>0&&sourceHost==(left?screen.Left:screen.Right);
            return new(s.MayFinderLayout,screen.Span,height,new(0,s.Height,0,false),screen.Covered&&s.MayFinderPlatesJoin,grown);
        }
        screen.LeftSide.Arrange(Place(true),animate);screen.RightSide.Arrange(Place(false),animate);
    }
    private void ShowScreens()
    {
        bool visible=!disposed&&Strip&&island.IsVisible&&!island.GameSuppressed&&!app.DesktopLibraryVisible;
        foreach(var screen in screens)foreach(var window in new[]{screen.Left,screen.Right})
        {
            if(visible&&!window.IsVisible){window.Show();MayFinderGlass.Apply(window);PlaceScreen(screen);}
            else if(!visible&&window.IsVisible)window.Hide();
        }
    }

    // ---- The same words and marks as on the first monitor

    private void RefreshScreens()
    {
        foreach(var screen in screens)
        {
            var faces=screen.Faces;bool wider=faces.Network.Show(Rate(Widgets.NetworkRates.Download));
            if(faces.Language.Text!=language.Text)faces.Language.Text=language.Text;
            string name=stripFaces.Program.Name.Text;bool renamed=faces.Program.Name.Text!=name;
            if(screen.Chip(MayFinderLayout.App) is {} chip)
            {
                chip.Absent=name.Length==0;faces.Program.Name.Text=name;
                var shown=(faces.Program.Icon.Child as System.Windows.Controls.Image)?.Source;
                if(renamed||faces.Program.Icon.Child==null||shown!=stripProgramImage)
                    faces.Program.Icon.Child=stripProgramImage!=null?new System.Windows.Controls.Image{Source=stripProgramImage,Stretch=Stretch.Uniform}:name.Length==0?null:Icons.Create("windows",15,(screen.LeftSide!.Chip(MayFinderLayout.App)!=null?screen.LeftSide:screen.RightSide!).Ink.Main);
            }
            ShowScreenButtons(screen);
            if(wider||renamed)ArrangeScreen(screen,false);
        }
    }
    private void ShowScreenButtons(ScreenStrip screen)
    {
        var shown=app.Settings.MayFinderWindowButtons&&screen.Covered&&(stripProgram!=null||diagnostics)?Visibility.Visible:Visibility.Collapsed;
        screen.Faces.Buttons.Visibility=shown;
    }
    private void MarkScreens()
    {
        foreach(var screen in screens)
        {
            screen.Faces.Unread.Visibility=stripFaces.Unread.Visibility;
            bool here=screen.Owns(sourceHost);MayFinderStrip.TurnTray(screen.Faces,here&&trayView!=null);
            foreach(var chip in screen.Chips)chip.Open=here&&PageOpens(chip.Id)||chip.Id==MayFinderLayout.Find&&chip==pressedChip&&app.Find?.IsOpen==true;
            if(app.Settings.MayFinderLayout==MayFinderLayout.Wings)ArrangeScreen(screen,true);
        }
    }

    // ---- Glass and hiding, each monitor by its own windows

    private void ClearScreens()
    {
        foreach(var screen in screens)
        {
            if(screen.LeftSide==null||screen.RightSide==null)continue;
            if(DiagnosticBehind is {} given)screen.Behind=given;
            double clear=Accessibility.HighContrast?0:StripClear(screen.Covered);string style=MayFinderAppearance.EffectiveStyle;
            screen.LeftSide.Clear(clear,screen.Behind,style);screen.RightSide.Clear(clear,screen.Behind,style);
            foreach(var window in new[]{screen.Left,screen.Right})MayFinderGlass.Opacity(window,screen.Hidden?0:1-clear);
            if(clear>0)ReadBehind(screen);
        }
    }
    private void ReadBehind(ScreenStrip screen)
    {
        if(diagnostics||disposed||screen.Reading||Environment.TickCount64-screen.ReadAt<1500||screen.Screen is not {} monitor)return;
        var row=new Rect(monitor.Bounds.Left,monitor.Bounds.Top+Math.Ceiling(MayFinderLayout.Look(app.Settings).Height*Native.Scale(monitor))+8,monitor.Bounds.Width,2);
        // A window under the strip says nothing about the wallpaper: the last look stays.
        if(finderVisibility?.Current.Frame is {IsEmpty:false} frame&&frame.IntersectsWith(row))return;
        screen.Reading=true;screen.ReadAt=Environment.TickCount64;
        Task.Run(()=>StripBackdrop.Read(row)).ContinueWith(read=>tools.Dispatcher.BeginInvoke(DispatcherPriority.Background,()=>
        {
            screen.Reading=false;if(disposed||!screens.Contains(screen)||read.Status!=TaskStatus.RanToCompletion||read.Result is not {} seen||seen==screen.Behind)return;
            screen.Behind=seen;ClearScreens();
        }),TaskScheduler.Default);
    }
    private void HideScreens(VisibilitySnapshot snapshot)
    {
        foreach(var screen in screens)
        {
            if(screen.LeftSide==null||screen.RightSide==null||screen.Screen is not {} monitor)continue;
            bool covered=DiagnosticStripCovered??snapshot.Covers(monitor,false,true);
            if(covered!=screen.Covered){screen.Covered=covered;ShowScreenButtons(screen);ArrangeScreen(screen,true);}
            bool engaged=snapshot.FullscreenRevealed&&snapshot.Monitor==screen.Name||screen.Left.IsMouseOver||screen.Right.IsMouseOver||page.Length>0&&screen.Owns(sourceHost)||
                screen.Chips.Contains(pressedChip)&&(app.StartMenu?.IsOpen==true||app.Find?.IsOpen==true);
            screen.Hidden=!engaged&&(MayFinderLayout.Look(app.Settings).Hide||snapshot.Covers(monitor,app.Settings.HideFullscreen,app.Settings.HideMaximized));
            // Both sides are equally tall, so one way out serves them both.
            double destination=MayFinderHidePolicy.Offset(Math.Max(screen.LeftSide.Box.Y+screen.LeftSide.Box.Height,screen.RightSide.Box.Y+screen.RightSide.Box.Height),screen.Hidden);bool turned=screen.Destination!=destination;screen.Destination=destination;
            foreach(var (side,slide) in new[]{(screen.LeftSide,screen.LeftSlide),(screen.RightSide,screen.RightSlide)})
            {
                if(turned||!VisibilityTransition.CanKeepDestination(slide.Y,destination,VisibilityTransition.IsActive(slide,TranslateTransform.YProperty),Motion.Enabled))
                    VisibilityTransition.Go(slide,TranslateTransform.YProperty,destination,app.Settings);
                if(screen.Hidden?side.Surface.Opacity>.5:side.Surface.Opacity<.5)Motion.Fade(side.Surface,screen.Hidden?.02:1,screen.Hidden?260:120);
            }
        }
        ClearScreens();
    }
}
