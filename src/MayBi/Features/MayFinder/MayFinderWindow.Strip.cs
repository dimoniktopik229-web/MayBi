using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// The strip styles live in the two capsule windows: the left one reaches from the monitor edge to the middle of the island,
// the right one from there to the other edge. Panels, hiding, games and glass work on them as on the capsules.
internal sealed partial class MayFinderWindow
{
    private MayFinderStrip? stripLeft,stripRight;
    private MayFinderStrip.Faces stripFaces=new();
    private (string Layout,string Items,string Order,string Icon,bool Start,bool Find)? stripContent;
    private readonly StripInk leftInk=new(),rightInk=new();
    private StripBackdrop? leftBehind,rightBehind;
    private bool stripCovered,stripHoverLeft,stripHoverRight,behindQueued;
    private long behindAt;
    private readonly MayFinderStripProgram programTarget=new();
    private DockWindow? stripProgram=>programTarget.Window;
    private readonly MayFinderTopReserve topReserve=new();
    private bool Strip=>MayFinderLayout.Strip(app.Settings);
    private bool RightShown=>Strip||app.Settings.MayFinderRightCapsuleEnabled;
    internal MayFinderStrip? StripLeft=>stripLeft;internal MayFinderStrip? StripRight=>stripRight;
    internal bool? DiagnosticStripCovered {get;set;}
    internal StripBackdrop? DiagnosticBehind {get;set;}

    private void InitializeStrip()
    {
        InitializeScreens();
        foreach(var side in new[]{traffic,tools})
        {
            side.MouseLeftButtonDown+=(_,e)=>{if(e.ClickCount==2&&StripDoubleClick(e.OriginalSource))e.Handled=true;};
            side.PreviewMouseWheel+=(_,e)=>{if(StripWheel(e.Delta))e.Handled=true;};
            side.MouseEnter+=(_,_)=>StripHover(side,true);side.MouseLeave+=(_,_)=>StripHover(side,false);
        }
    }
    private void StripHover(Window side,bool over)
    {
        if(!Strip||app.Settings.MayFinderLayout!=MayFinderLayout.Wings)return;
        if(side==traffic)stripHoverLeft=over;else stripHoverRight=over;
        // Leaving waits a moment, so a pointer crossing a gap does not fold the wing.
        if(over)ArrangeStrip(true);else side.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,()=>{if(!disposed)ArrangeStrip(true);});
    }

    private void RebuildStrip(bool appearanceChanged)
    {
        var s=app.Settings;leftDrag.Off=rightDrag.Off=true;
        var content=(s.MayFinderLayout,s.MayFinderStripItems,s.MayFinderStripOrder,s.StartMenuIconStyle,MayFinderLayout.StartHere(s),s.StartSearchBeside);
        bool refill=false;
        if(stripLeft==null||stripRight==null||appearanceChanged||stripContent!=content)
        {
            bool fresh=stripLeft==null||stripRight==null||appearanceChanged;
            stripContent=content;slotBody=null;controlsSizer=null;rightCapsuleSize=null;
            if(fresh)
            {
                stripLeft=New(true,traffic);stripRight=New(false,tools);
            }
            stripFaces=new();stripFaces.Language.Text=language.Text.Length>0?language.Text:"…";language=stripFaces.Language;programTarget.Reask();stripFaces.Pressed=PressWindowButton;
            sources.Clear();
            FillStrip(stripLeft!,true,stripFaces,true);FillStrip(stripRight!,false,stripFaces,true);refill=true;
        }
        slotSource="Network";WeatherSlotVisibility();
        ArrangeStrip(false);ApplyStripClear();topReserve.Keep(traffic,MayFinderLayout.Reserves(s)&&!diagnostics,MayFinderLayout.Look(s).Height,StripScreen());
        RebuildScreens(refill);

        MayFinderStrip New(bool left,StableWindow window)
        {
            var strip=new MayFinderStrip(left,MayFinderAppearance.Surface,MayFinderAppearance.Line);
            strip.Surface.Beside=()=>app.Island?.CapsulePaint;
            strip.Shaped+=()=>{if(window.IsLoaded)MayFinderGlass.Shape(window);};
            window.Content=strip.Surface;return strip;
        }
    }
    // The items of the first monitor can be moved by hand and are the usual home of the panels.
    private void FillStrip(MayFinderStrip strip,bool left,MayFinderStrip.Faces faces,bool home)
    {
        var chips=MayFinderLayout.Side(app.Settings,left).Select(id=>strip.Make(id,app.Settings,faces)).ToArray();
        foreach(var chip in chips)
        {
            chip.Click+=(_,_)=>OpenChip(chip);
            // While one panel is open, pointing at another item opens that one, as in a menu.
            chip.MouseEnter+=(_,_)=>{if(page.Length>0&&draggedChip==null&&!chip.Open&&stripPages.ContainsKey(chip.Id)&&OnStrip(sourceHost))OpenChip(chip);};
            if(!home)continue;
            AttachStripDrag(chip);sources[stripPages.GetValueOrDefault(chip.Id,chip.Id==MayFinderLayout.Find?"find":"start")]=chip;
        }
        strip.Show(chips);
    }
    private void LeaveStrip()
    {
        if(stripLeft==null&&stripRight==null)return;
        stripLeft=stripRight=null;stripContent=null;programTarget.Forget();RebuildScreens(false);sources.Clear();capsuleAppearance=null;slotBody=null;language=new();traffic.Content=tools.Content=null;
        topReserve.Keep(traffic,false,0,null);ApplyStripClear();
    }
    private static readonly Dictionary<string,string> stripPages=new(){["Network"]="widget-network",["Language"]="language",["Tray"]="tray",["Control"]="control",["Notifications"]="notifications",[MayFinderLayout.App]="window"};
    private void OpenChip(StripChip chip)
    {
        string? page=stripPages.GetValueOrDefault(chip.Id);pressedChip=chip;pressedAt=Environment.TickCount64;
        if(page==null){HidePanel();if(chip.Id==MayFinderLayout.Find)app.ToggleFind(StartAnchor(chip.Id));else app.ToggleStartFromDock();return;}
        // The same item closes what it opened.
        if(this.page==page&&ScreenOf(sourceHost)==ScreenOf(Window.GetWindow(chip)))HidePanel();else{ShowPanel(page,chip);MarkStrip();}
    }

    private StripIsland StripNotch()
    {
        var s=app.Settings;
        // Tucked or floating, the island leaves no hole in the strip.
        bool notch=s.Preset=="Mac"&&s.DockEdge=="Top"&&!s.AlwaysTucked&&!island.ManualTuck;
        return new(island.MayFinderAnchorWidth,s.Height,s.Radius,notch);
    }
    private StripPlace StripPlaceFor(bool left,double span)
    {
        var look=MayFinderLayout.Look(app.Settings);string? open=page.Length==0||ScreenOf(sourceHost)!=null?null:Window.GetWindow(panelInvoker??tools)==traffic?"left":"right";
        bool grown=!app.Settings.MayFinderWingsGrow||(left?stripHoverLeft||traffic.IsMouseOver||open=="left":stripHoverRight||tools.IsMouseOver||open=="right");
        return new(app.Settings.MayFinderLayout,span,look.Height,StripNotch(),stripCovered&&app.Settings.MayFinderPlatesJoin,grown);
    }
    private double stripSpanLeft,stripSpanRight;
    private void ArrangeStrip(bool animate)
    {
        if(stripLeft==null||stripRight==null||stripSpanLeft<1)return;
        stripLeft.Arrange(StripPlaceFor(true,stripSpanLeft),animate);stripRight.Arrange(StripPlaceFor(false,stripSpanRight),animate);
    }
    // Called by Position with the island and its monitor in layout units.
    private (Point Left,Point Right) PlaceStrip(Rect anchor,Rect monitor,double pixel)
    {
        double middle=Math.Round((anchor.X+anchor.Width/2)*pixel)/pixel,left=middle-monitor.Left,right=monitor.Right-middle;
        bool moved=left!=stripSpanLeft||right!=stripSpanRight;stripSpanLeft=left;stripSpanRight=right;
        ArrangeStrip(!moved);
        return(monitor.TopLeft,new(middle,monitor.Top));
    }
    // Other companions of the island keep clear of the wings; the rest of a strip leaves them their usual place.
    private Rect StripAnchor(Rect anchor)
    {
        if(app.Settings.MayFinderLayout!=MayFinderLayout.Wings||stripLeft==null||stripRight==null)return anchor;
        double left=Math.Max(0,stripLeft.Reach-anchor.Width/2),right=Math.Max(0,stripRight.Reach-anchor.Width/2);
        return new(anchor.X-left,anchor.Y,anchor.Width+left+right,anchor.Height);
    }
    private System.Windows.Forms.Screen StripScreen()=>Native.ChooseScreen(app.Settings);

    // ---- Glass, clearness and ink

    internal double StripClear()=>StripClear(stripCovered);
    private double StripClear(bool covered)
    {
        bool smart=stripCovered&&app.Settings.MayFinderSmartClear;if(!Strip)return smart?0:app.Settings.MayFinderCapsuleTransparency/100d;
        var look=MayFinderLayout.Look(app.Settings);
        // Over a large window clear items could not be read, so there the strip is always glass.
        bool under=covered&&(app.Settings.MayFinderLayout==MayFinderLayout.Wings||!look.Reserve||look.Hide);
        // Windows start below a line that keeps its place, so a fully clear one always has the wallpaper behind it and never turns to glass.
        if(!under&&MayFinderLayout.Unseen(app.Settings))return 1;
        return under||smart?0:look.Transparency/100d;
    }
    private void ApplyStripClear()
    {
        double clear=Accessibility.HighContrast?0:StripClear();string style=MayFinderAppearance.EffectiveStyle;
        if(stripLeft!=null&&stripRight!=null){stripLeft.Clear(clear,leftBehind,style);stripRight.Clear(clear,rightBehind,style);}
        else
        {
            leftInk.Update(leftBehind,clear,style);rightInk.Update(rightBehind,clear,style);
            foreach(var (window,ink) in new[]{(traffic,leftInk),(tools,rightInk)})if(window.Content is SurfaceBorder card){card.Material=1-clear;card.Shade=ink.Shade;}
        }
        MayFinderGlass.Opacity(traffic,1-clear);MayFinderGlass.Opacity(tools,1-clear);
        ClearScreens();
        if(clear>0)QueueBehind();
    }
    // Looks at a thin row right under each side, off the UI thread and seldom: when something moved, never on a timer of its own.
    private void QueueBehind()
    {
        if(DiagnosticBehind is {} given){if(leftBehind!=given||rightBehind!=given){leftBehind=rightBehind=given;ApplyStripClear();}return;}
        if(diagnostics||disposed||behindQueued||StripClear()<=0||Environment.TickCount64-behindAt<1500)return;
        var frame=finderVisibility?.Current.Frame??Rect.Empty;
        Rect Row(Window window)
        {
            var bounds=ShownBounds(window) is {} shown?shown:Rect.Empty;if(bounds.IsEmpty)return Rect.Empty;
            var row=new Rect(bounds.X,bounds.Bottom+2,bounds.Width,2);
            // A window under the strip says nothing about the wallpaper: the last look stays.
            return !frame.IsEmpty&&frame.IntersectsWith(row)?Rect.Empty:row;
        }
        Rect left=Row(traffic),right=Row(tools);if(left.IsEmpty&&right.IsEmpty)return;
        behindQueued=true;behindAt=Environment.TickCount64;
        Task.Run(()=>(left.IsEmpty?null:StripBackdrop.Read(left),right.IsEmpty?null:StripBackdrop.Read(right))).ContinueWith(read=>traffic.Dispatcher.BeginInvoke(DispatcherPriority.Background,()=>
        {
            behindQueued=false;if(disposed||read.Status!=TaskStatus.RanToCompletion)return;
            var next=(read.Result.Item1??leftBehind,read.Result.Item2??rightBehind);if(next==(leftBehind,rightBehind))return;
            (leftBehind,rightBehind)=next;ApplyStripClear();
        }),TaskScheduler.Default);
    }
    internal void DiagnosticEnvironment(){if(!diagnostics)throw new InvalidOperationException("Strip fixtures require isolated diagnostics.");StripEnvironment(VisibilityCoordinator.For(app).Current,StripScreen());}
    private void StripEnvironment(VisibilitySnapshot snapshot,System.Windows.Forms.Screen screen)
    {
        bool covered=DiagnosticStripCovered??snapshot.Covers(screen,false,true);
        if(covered!=stripCovered){stripCovered=covered;ShowWindowButtons();ArrangeStrip(true);ApplyStripClear();}
        else QueueBehind();
    }

    // ---- What the items say

    private void RefreshStrip()
    {
        if(stripLeft==null||stripRight==null)return;
        bool wider=stripFaces.Network.Show(Rate(Widgets.NetworkRates.Download));
        ShowStripProgram();
        MayFinderStrip.TurnTray(stripFaces,trayView!=null&&ScreenOf(sourceHost)==null);
        if(wider)ArrangeStrip(false);RefreshScreens();
    }
    internal void MarkFind(bool open)
    {
        // Only the magnifier that opened the search stays marked.
        var home=stripLeft?.Chip(MayFinderLayout.Find)??stripRight?.Chip(MayFinderLayout.Find);var asked=Pressed(MayFinderLayout.Find)??home;
        foreach(var strip in new[]{stripLeft,stripRight}.Concat(screens.SelectMany(screen=>new[]{screen.LeftSide,screen.RightSide})))
            if(strip?.Chip(MayFinderLayout.Find) is {} chip){chip.Open=open&&chip==asked;MayFinderStrip.TurnFind(chip,chip.Open,strip.Ink);}
    }
    private void MarkStrip()
    {
        stripFaces.Unread.Visibility=app.Notifications.Unread>0&&page!="notifications"?Visibility.Visible:Visibility.Collapsed;
        bool here=ScreenOf(sourceHost)==null;MayFinderStrip.TurnTray(stripFaces,here&&trayView!=null);
        foreach(var strip in new[]{stripLeft,stripRight})if(strip!=null)foreach(var chip in strip.Chips)
            chip.Open=here&&PageOpens(chip.Id)||chip.Id==MayFinderLayout.Find&&app.Find?.IsOpen==true&&Pressed(chip.Id)==null;
        if(app.Settings.MayFinderLayout==MayFinderLayout.Wings)ArrangeStrip(true);
        MarkScreens();
    }
    private bool PageOpens(string item)=>page.Length>0&&item switch{"Network"=>page=="widget-network","Language"=>page=="language","Tray"=>page=="tray","Control"=>Family(page)=="control","Notifications"=>page=="notifications",MayFinderLayout.App=>page=="window",_=>false};
    // The program in front, read again only when another window comes to the front.
    private void ShowStripProgram()
    {
        if(stripLeft==null||stripRight==null||stripFaces.Program.Name.Foreground==null||!MayFinderLayout.Shows(app.Settings,MayFinderLayout.App))return;
        if(diagnostics){if(stripFaces.Program.Name.Text.Length==0)PutProgram(Localization.Text("Photos¦sample"),null);return;}
        var window=StripFront();
        if(!programTarget.Ask(window))return;
        if(window==IntPtr.Zero){PutProgram("",null);return;}
        _=ReadProgram(window);
    }
    private IntPtr StripFront()=>lastExternal!=IntPtr.Zero&&Native.IsWindowVisible(lastExternal)&&!Native.IsIconic(lastExternal)?lastExternal:IntPtr.Zero;
    private async Task ReadProgram(IntPtr window)
    {
        try
        {
            var found=await Task.Run(()=>DockWindowCatalog.Read(window));
            if(disposed||!programTarget.Read(window,found))return;
            if(found==null){PutProgram("",null);return;}
            PutProgram(found.Name,null);
            var image=await AppIconCache.GetAsync(found.Shortcut,48);
            if(!disposed&&programTarget.Asked(window)&&image!=null)PutProgram(found.Name,image);
        }
        catch(Exception ex)when(ex is System.ComponentModel.Win32Exception or InvalidOperationException or System.IO.IOException or UnauthorizedAccessException){app.Store.Log(ex);}
    }
    private void PutProgram(string name,ImageSource? image)
    {
        stripProgramImage=image;var face=stripFaces.Program;bool renamed=face.Name.Text!=name;face.Name.Text=name;
        face.Icon.Child=image!=null?new Image{Source=image,Stretch=Stretch.Uniform}:name.Length==0?null:Icons.Create("windows",15,(stripLeft!.Chip(MayFinderLayout.App)!=null?stripLeft:stripRight!).Ink.Main);
        // With no window there is no item, as when everything is minimised.
        var chip=stripLeft?.Chip(MayFinderLayout.App)??stripRight?.Chip(MayFinderLayout.App);
        if(chip!=null)chip.Absent=name.Length==0;
        ShowWindowButtons();
        if(renamed)ArrangeStrip(true);RefreshScreens();
    }

    // Only a maximized window has them: any other keeps its own title bar in plain sight.
    private void ShowWindowButtons()
    {
        bool shown=app.Settings.MayFinderWindowButtons&&stripCovered&&(stripProgram!=null||diagnostics);
        stripFaces.Buttons.Visibility=shown?Visibility.Visible:Visibility.Collapsed;
    }
    private void PressWindowButton(string id)
    {
        HidePanel();if(diagnostics)return;
        // A press right after a switch must not act on the window that was in front before.
        var front=GetForegroundWindow();
        if(Native.IsExternalWindow(front)&&!Native.ForegroundIsTransientShellOrOwn(front))lastExternal=front;
        if(programTarget.For(StripFront()) is not {} window){ShowStripProgram();return;}
        bool done=id switch{"minimize"=>DockWindowCatalog.Minimize(window),"close"=>DockWindowCatalog.Close(window),_=>Restore()};
        if(!done)app.Notify(Localization.Text("Window"),Localization.Text("Could not change this window."));
        bool Restore()
        {
            var actions=new MayFinderWindowActions(false);var target=actions.Capture(window.Handle);
            return target!=null&&actions.Apply(target,MayFinderWindowAction.Restore).EndsWith("изменено",StringComparison.Ordinal);
        }
    }

    // ---- An empty place of the strip

    private long wheelAt;
    internal Action<ushort[]> StripKeys {get;set;}=keys=>KeyChord.Press(keys);
    private bool Gestures=>Strip&&app.Settings.MayFinderGestures&&app.Find?.IsOpen!=true;
    private static bool OnItem(object? source)
    {
        for(var at=source as DependencyObject;at!=null;at=at is Visual?VisualTreeHelper.GetParent(at):LogicalTreeHelper.GetParent(at))if(at is Button)return true;
        return false;
    }
    internal bool StripDoubleClick(object? source)
    {
        if(!Gestures||OnItem(source))return false;
        HidePanel();StripKeys([0x5B,0x44]);return true;
    }
    internal bool StripWheel(int delta)
    {
        if(!Gestures||delta==0)return false;
        // One turn of the wheel sends several notches; one desktop at a time is enough.
        if(Environment.TickCount64-wheelAt<400)return true;
        wheelAt=Environment.TickCount64;HidePanel();StripKeys([0x11,0x5B,(ushort)(delta<0?0x27:0x25)]);return true;
    }

    // ---- Panels

    private FrameworkElement WindowPlacesPanel()
    {
        var actions=new MayFinderWindowActions(diagnostics);var target=actions.Capture(lastExternal);
        var row=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new(-4,0,-4,0)};
        foreach(var (action,name,x,width) in new[]{(MayFinderWindowAction.Left,"On the left¦window",0d,.5),(MayFinderWindowAction.Right,"On the right¦window",.5,.5),(MayFinderWindowAction.Maximize,"Whole screen¦window",0d,1d)})
        {
            var screen=new Border{Width=46,Height=29,CornerRadius=new(5),BorderThickness=new(1.2),BorderBrush=MayFinderAppearance.Muted,HorizontalAlignment=HorizontalAlignment.Center,
                Child=new Border{Width=38*width,Margin=new(3+38*x,3,0,3),HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new(3),Background=MayFinderAppearance.Ink}};
            var words=UI.Caption(name,12,MayFinderAppearance.Ink);words.HorizontalAlignment=HorizontalAlignment.Center;words.Margin=new(0,9,0,0);
            var tile=UI.CaptionButton(name,()=>{string said=actions.Apply(target,action);if(target==null||!said.EndsWith("изменено",StringComparison.Ordinal))app.Notify(Localization.Text("Window"),said);HidePanel();});
            tile.Content=new StackPanel{Children={screen,words}};tile.Height=82;tile.Margin=new(4,0,4,2);tile.Tag=new CornerRadius(16);tile.Background=MayFinderAppearance.Tile;tile.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            row.Children.Add(tile);
        }
        return row;
    }
    // The panel of a line or a wing hangs straight from the strip; under a plate it stands free.
    private bool PanelHangs=>Strip&&app.Settings.MayFinderLayout!=MayFinderLayout.Plates&&OnStrip(sourceHost);
    private Rect HangPanel(Rect source,Rect monitor,Size size)
    {
        var other=ScreenOf(sourceHost);bool onLeft=sourceHost==traffic||other!=null&&sourceHost==other.Left;var strip=other==null?onLeft?stripLeft:stripRight:onLeft?other.LeftSide:other.RightSide;double shoulder=SurfaceBorder.CapsuleShoulderPadding;
        double bottom=monitor.Top+(strip==null||strip.Box.Empty?source.Bottom-monitor.Top:strip.Box.Y+strip.Box.Height);
        double x=source.X+source.Width/2-size.Width/2;
        if(app.Settings.MayFinderLayout==MayFinderLayout.Wings&&strip!=null)
            x=onLeft?monitor.Left+strip.Box.X-shoulder:monitor.Right-strip.Box.X+shoulder-size.Width;
        // Near the screen edge the panel leans on it instead of leaving a sliver.
        double least=monitor.Left-shoulder,most=monitor.Right+shoulder-size.Width;
        if(x<least+40)x=least;else if(x>most-40)x=most;
        return new(x,bottom-1,size.Width,size.Height);
    }
    // The item on another monitor that was just pressed, or that what is open now came from.
    private StripChip? Pressed(string id)=>pressedChip is {} chip&&chip.Id==id&&screens.Any(screen=>screen.Chips.Contains(chip))&&
        (Environment.TickCount64-pressedAt<1000||(id==MayFinderLayout.Find?app.Find?.IsOpen:app.StartMenu?.IsOpen)==true)?chip:null;
    internal FrameworkElement? SetupStart=>MayFinderLayout.StartHere(app.Settings)?stripLeft?.Chip(MayFinderLayout.Start)??stripRight?.Chip(MayFinderLayout.Start):null;
    internal StartDockAnchor? StartAnchor(string id=MayFinderLayout.Start)
    {
        if(!MayFinderLayout.StartHere(app.Settings)||(Pressed(id)??stripLeft?.Chip(id)??stripRight?.Chip(id)) is not {} chip)return null;
        var icon=ScreenBounds(chip);if(icon.IsEmpty)return null;
        var screen=System.Windows.Forms.Screen.FromPoint(new((int)(icon.X+icon.Width/2),(int)(icon.Y+icon.Height/2)));
        return new(icon,icon,"Top",screen.DeviceName);
    }

    // ---- Moving the items of the plates by hand

    private StripChip? draggedChip;private Point dragFrom;private Window? dragGhost;private bool dragOut;private string? dragOrder;
    private void AttachStripDrag(StripChip chip)
    {
        chip.PreviewMouseLeftButtonDown+=(_,e)=>{dragOrder=null;dragFrom=chip.PointToScreen(e.GetPosition(chip));};
        chip.PreviewMouseMove+=(_,e)=>
        {
            if(app.Settings.MayFinderLayout!=MayFinderLayout.Plates||e.LeftButton!=System.Windows.Input.MouseButtonState.Pressed)return;
            var at=chip.PointToScreen(e.GetPosition(chip));
            if(draggedChip==null)
            {
                if((at-dragFrom).Length<6*VisualTreeHelper.GetDpi(chip).DpiScaleX||!chip.CaptureMouse())return;
                BeginStripDrag(chip);
            }
            if(draggedChip==chip){MoveStripDrag(at);e.Handled=true;}
        };
        chip.PreviewMouseLeftButtonUp+=(_,e)=>{if(draggedChip!=chip)return;e.Handled=true;EndStripDrag(true);chip.ReleaseMouseCapture();};
        chip.LostMouseCapture+=(_,_)=>{if(draggedChip==chip)EndStripDrag(false);};
    }
    private void BeginStripDrag(StripChip chip)
    {
        HidePanel();draggedChip=chip;dragOut=false;dragOrder=app.Settings.MayFinderStripOrder;
        double width=Math.Max(28,chip.ActualWidth),scale=VisualTreeHelper.GetDpi(chip).DpiScaleX;
        var picture=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(width*scale),(int)Math.Ceiling(chip.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);
        var paint=new DrawingVisual();using(var draw=paint.RenderOpen())draw.DrawRectangle(new VisualBrush((Visual)chip.Content){Stretch=Stretch.None},null,new Rect(0,0,width,chip.ActualHeight));picture.Render(paint);
        var plate=new Border{Width=width,Height=28,CornerRadius=new(11),Background=UI.Brush("#333842"),Child=new Image{Source=picture,Stretch=Stretch.None},Margin=new(14),
            Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=16,ShadowDepth=6,Direction=270,Opacity=.6}};
        dragGhost=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,Topmost=true,IsHitTestVisible=false,SizeToContent=SizeToContent.WidthAndHeight,Content=plate};
        chip.Opacity=.001;
        if(!diagnostics)dragGhost.Show();
    }
    private void MoveStripDrag(Point at)
    {
        if(draggedChip==null||stripLeft==null||stripRight==null)return;
        double scale=VisualTreeHelper.GetDpi(traffic).DpiScaleX;
        if(dragGhost is {IsVisible:true} ghost)Native.SetWindowPos(new WindowInteropHelper(ghost).Handle,new IntPtr(-1),(int)(at.X-ghost.ActualWidth*scale/2),(int)(at.Y-ghost.ActualHeight*scale/2),0,0,0x11);
        var local=traffic.PointFromScreen(at);
        // Pulled well below the strip, the item is taken off; Start itself always stays.
        bool gone=local.Y>90&&draggedChip.Id!=MayFinderLayout.Start;
        if(gone!=dragOut){dragOut=gone;if(dragGhost?.Content is Border plate)plate.Background=UI.Brush(gone?"#5B3A34":"#333842");}
        bool left=local.X<stripSpanLeft;var strip=left?stripLeft:stripRight;double x=left?local.X:tools.PointFromScreen(at).X;
        int place=strip.Chips.Where(c=>c!=draggedChip).Count(c=>c.To+c.Width/2<x);
        string next=MayFinderLayout.Move(app.Settings,draggedChip.Id,left,place);
        if(next==dragOrder)return;dragOrder=next;
        if(!strip.Chips.Contains(draggedChip)){return;}
        var probe=PreferenceReset.CloneOf(app.Settings);probe.MayFinderStripOrder=next;
        strip.Reorder(MayFinderLayout.Side(probe,left));ArrangeStrip(true);
    }
    private void EndStripDrag(bool keep)
    {
        var chip=draggedChip;string? order=dragOrder;bool gone=dragOut;draggedChip=null;dragOrder=null;dragOut=false;dragGhost?.Close();dragGhost=null;
        if(chip==null)return;chip.Opacity=1;
        var s=app.Settings;stripContent=null;
        if(keep&&gone&&chip.Id==MayFinderLayout.Find)s.StartSearchBeside=false;
        else if(keep&&gone)s.MayFinderStripItems=MayFinderLayout.NormalizeItems(string.Join(",",s.MayFinderStripItems.Split(',').Where(id=>id!=chip.Id)));
        else if(keep&&order!=null)s.MayFinderStripOrder=order;
        app.ChangeSettings();
    }
    internal void DiagnosticStripMove(string id,Point at){if(!diagnostics)throw new InvalidOperationException("Strip fixtures require isolated diagnostics.");var chip=stripLeft?.Chip(id)??stripRight?.Chip(id);if(chip==null)return;BeginStripDrag(chip);MoveStripDrag(at);EndStripDrag(true);}
    private void DisposeStrip(){dragGhost?.Close();topReserve.Dispose();CloseScreens();}
}
internal sealed partial class MayFinderWindow
{
    // The strip hides as one: under full screen by the same rules as the island, and, if chosen, whenever nobody needs it.
    private void HideStrip(VisibilitySnapshot snapshot)
    {
        if(stripLeft==null||stripRight==null)return;
        HideScreens(snapshot);
        var bounds=ScreenBounds(traffic);if(bounds.IsEmpty)bounds=ScreenBounds(tools);if(bounds.IsEmpty)return;
        var screen=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)(bounds.X+bounds.Width/2),(int)bounds.Y));
        StripEnvironment(snapshot,screen);
        bool engaged=snapshot.FullscreenRevealed&&snapshot.Monitor==screen.DeviceName||(diagnostics&&DiagnosticVisibilityEngaged.HasValue?DiagnosticVisibilityEngaged.Value:
            traffic.IsMouseOver||tools.IsMouseOver||page.Length>0||quickMenu?.IsOpen==true||draggedChip!=null||panels.PairingInProgress||(app.StartMenu?.IsOpen==true||app.Find?.IsOpen==true)&&MayFinderLayout.StartHere(app.Settings));
        bool hidden=island.IsVisible&&!engaged&&(MayFinderLayout.Look(app.Settings).Hide||snapshot.Covers(screen,app.Settings.HideFullscreen,app.Settings.HideMaximized));
        foreach(var (window,side) in new[]{(traffic,stripLeft),(tools,stripRight)})
        {
            ApplyCapsuleTuck(window,hidden);
            // Away, it leaves no line along the screen edge, only a place that still feels the pointer.
            if(side.Surface.Opacity is var shown&&(hidden?shown>.5:shown<.5))Motion.Fade(side.Surface,hidden?.02:1,hidden?260:120);
        }
        MayFinderGlass.Opacity(traffic,hidden?0:1-StripClear());MayFinderGlass.Opacity(tools,hidden?0:1-StripClear());
    }
}

// The window the strip names and its buttons act on. A read is slow, so the one in front may have moved on.
internal sealed class MayFinderStripProgram
{
    private IntPtr asked=new(-1);
    internal DockWindow? Window {get;private set;}
    internal bool Ask(IntPtr window){if(window==asked)return false;asked=window;if(window==IntPtr.Zero)Window=null;return true;}
    internal bool Asked(IntPtr window)=>window==asked;
    internal bool Read(IntPtr window,DockWindow? found){if(window!=asked)return false;Window=found;return true;}
    internal DockWindow? For(IntPtr front)=>Window!=null&&Window.Handle==front?Window:null;
    internal void Reask()=>asked=new(-1);
    internal void Forget(){Reask();Window=null;}
}
