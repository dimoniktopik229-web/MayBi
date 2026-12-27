using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MayBi;

// The person's own desktop at real scale: their wallpaper, the island and MayDock drawn from a
// settings draft. Elements can be picked; when editable, the island moves and resizes and the
// dock snaps to the nearest screen edge, writing straight into the draft.
internal sealed partial class StudioDesktop : Grid
{
    internal const string IslandPart="island",DockPart="dock";
    private static readonly Brush Accent=UI.Brush("#9FD3FF");
    private double screenWidth=Math.Max(800,SystemParameters.PrimaryScreenWidth);
    // A card scene that must stay whole on a low card: the screen gets wider instead of losing its lower part.
    internal double MinimumHeight;
    private readonly double baseWidth;
    private double screenHeight=Math.Max(450,SystemParameters.PrimaryScreenHeight);
    private readonly Canvas screen,dockLayer,chrome;
    // Page elements of a preview card (MayStage, MayFinder, Start) drawn over the desktop.
    private readonly Canvas extras;
    private readonly bool card;
    private readonly Border shade=new(){Background=UI.Brush("#8A0B121E"),IsHitTestVisible=false,Visibility=Visibility.Collapsed};
    private readonly Grid island=new(){HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
    private readonly IslandSurface surface=new(){IsHitTestVisible=false,SharedMaterial=true};
    private readonly Canvas content=new(){ClipToBounds=true,IsHitTestVisible=false};
    private readonly Border islandHit=new(){Background=Brushes.Transparent,Cursor=Cursors.Hand};
    private readonly Rectangle selection=Frame(false),hover=Frame(true);
    // Shown while the island snaps to the middle of the screen.
    private readonly Rectangle guide=new(){Fill=Accent,IsHitTestVisible=false,Visibility=Visibility.Collapsed,Opacity=.9};
    private readonly Border leftHandle=Handle(),rightHandle=Handle();
    private readonly Border notice=new(){CornerRadius=new(14),Padding=new(16,10,16,10),IsHitTestVisible=false,Visibility=Visibility.Collapsed};
    private readonly Border toast=new(){CornerRadius=new(10),Padding=new(14,10,14,10),Width=330,IsHitTestVisible=false,Visibility=Visibility.Collapsed};
    private readonly Border[] edgeTargets=new Border[4];
    private readonly bool editable,assistantEnabled,islandCharacter;
    private Settings? draft;
    private string selected=IslandPart;
    private bool showNotifications;
    private string? dragging;
    private Point dragStart;
    private double dragOrigin;
    private int resizeSide;
    private bool moved;

    internal event Action<string>? Picked;
    internal event Action? Edited;
    // A drag ended: editors showing the dragged values can catch up.
    internal event Action? Settled;
    // An edit is about to change the draft: the owner keeps the state for undo.
    internal event Action? Changing;

    // A card is a desktop as wide as the settings card: the screen keeps a moderate width and takes the card's
    // proportions, so the wallpaper runs edge to edge and every element keeps its place along the edges.
    internal StudioDesktop(bool editable,bool assistantEnabled,bool islandCharacter,Size? card=null,double cardScreen=1280)
    {
        this.editable=editable;this.assistantEnabled=assistantEnabled;this.islandCharacter=islandCharacter;
        if(card is {Width:>0,Height:>0} size)
        {
            this.card=true;
            screenWidth=baseWidth=Math.Min(screenWidth,cardScreen);
            selected="";
            screenHeight=CardHeight(screenWidth,size);
            IsHitTestVisible=false;
        }
        screen=new Canvas{Width=screenWidth,Height=screenHeight,ClipToBounds=true,
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill}};
        dockLayer=new Canvas{Width=screenWidth,Height=screenHeight,Cursor=Cursors.Hand};
        extras=new Canvas{Width=screenWidth,Height=screenHeight,IsHitTestVisible=false};
        chrome=new Canvas{Width=screenWidth,Height=screenHeight};
        shade.Width=screenWidth;shade.Height=screenHeight;
        screen.Children.Add(shade);
        string[] edges=DockPlacement.Edges;
        for(int i=0;i<4;i++)
        {
            edgeTargets[i]=new Border{Background=UI.Brush("#339FD3FF"),BorderBrush=UI.Brush("#669FD3FF"),BorderThickness=new(1),
                CornerRadius=new(16),IsHitTestVisible=false,Visibility=Visibility.Collapsed,Tag=edges[i]};
            screen.Children.Add(edgeTargets[i]);
        }
        screen.Children.Add(dockLayer);
        screen.Children.Add(extras);
        island.Children.Add(surface);island.Children.Add(content);island.Children.Add(islandHit);
        screen.Children.Add(island);
        screen.Children.Add(notice);screen.Children.Add(toast);
        chrome.IsHitTestVisible=true;
        chrome.Children.Add(guide);chrome.Children.Add(hover);chrome.Children.Add(selection);
        screen.Children.Add(chrome);
        if(editable){chrome.Children.Add(leftHandle);chrome.Children.Add(rightHandle);}
        surface.ContourChanged+=()=>content.Clip=surface.Contour;
        Children.Add(new Viewbox{Child=screen,Stretch=Stretch.Uniform});
        AutomationProperties.SetAutomationId(islandHit,"studio-island");
        AutomationProperties.SetName(islandHit,Localization.Text("Island"));
        AutomationProperties.SetAutomationId(dockLayer,"studio-dock");
        AutomationProperties.SetName(dockLayer,"MayDock");

        islandHit.MouseEnter+=(_,_)=>ShowHover(IslandPart);
        islandHit.MouseLeave+=(_,_)=>ShowHover(null);
        dockLayer.MouseEnter+=(_,_)=>ShowHover(DockPart);
        dockLayer.MouseLeave+=(_,_)=>ShowHover(null);
        islandHit.MouseLeftButtonDown+=(_,e)=>Begin(islandHit,IslandPart,0,e);
        dockLayer.MouseLeftButtonDown+=(_,e)=>Begin(dockLayer,DockPart,0,e);
        leftHandle.MouseLeftButtonDown+=(_,e)=>Begin(leftHandle,IslandPart,-1,e);
        rightHandle.MouseLeftButtonDown+=(_,e)=>Begin(rightHandle,IslandPart,1,e);
        foreach(var source in new UIElement[]{islandHit,dockLayer,leftHandle,rightHandle})
        {
            source.MouseMove+=(_,e)=>Drag(e);
            source.MouseLeftButtonUp+=(_,e)=>End(source,e);
            source.LostMouseCapture+=(_,_)=>{if(dragging!=null)Finish();};
        }
        SizeChanged+=(_,_)=>{if(this.card)Fit();PlaceFrames();};
    }

    internal Size ScreenSize=>new(screenWidth,screenHeight);
    internal Rect IslandBounds=>draft==null?Rect.Empty:IslandRect(draft);
    // Draws the page's own elements onto the extras layer after each repaint.
    internal Action<Canvas,Settings>? Decorate;

    // Keep room for both desktop margins (16), the taskbar (24) and a usable dock on very wide cards.
    internal static double CardHeight(double width,Size viewport)=>Math.Max(64,Math.Round(width*viewport.Height/viewport.Width));

    private void Fit()
    {
        if(ActualWidth<1||ActualHeight<1)return;
        double width=baseWidth,height=CardHeight(width,RenderSize);
        if(height<MinimumHeight){width*=MinimumHeight/height;height=MinimumHeight;}
        if(Math.Abs(height-screenHeight)<2&&Math.Abs(width-screenWidth)<2)return;
        screenWidth=width;screenHeight=height;
        foreach(var layer in new FrameworkElement[]{screen,dockLayer,extras,chrome,shade}){layer.Width=width;layer.Height=height;}
        if(draft!=null)Paint(draft);
    }

    internal string Selected
    {
        get=>selected;
        set{selected=value;PlaceFrames();}
    }

    // Closed, hover or open: the island state the scene shows. Position and width edits apply to the closed island.
    internal string State
    {
        get=>state;
        set{state=value is "hover" or "open"?value:"closed";if(draft!=null){PaintIsland(draft);PaintNotifications(draft);PaintExtras(draft);PlaceFrames();}}
    }
    private string state="closed";

    // "Light" on the theme preview: the wallpaper washed almost white, under the dock and the island.
    internal bool LightWallpaper
    {
        set{if(!value)return;shade.Background=UI.Brush("#96FFFFFF");shade.Visibility=Visibility.Visible;}
    }

    internal bool DarkWallpaper
    {
        set=>shade.Visibility=value?Visibility.Visible:Visibility.Collapsed;
    }

    internal bool ShowNotifications
    {
        set{showNotifications=value;if(draft!=null)PaintNotifications(draft);}
    }

    internal void Paint(Settings s)
    {
        draft=s;
        dockLayer.Children.Clear();
        if(Bare)
        {
            island.Visibility=notice.Visibility=toast.Visibility=Visibility.Collapsed;
            PaintExtras(s);
            return;
        }
        var dock=DockSurface??s;
        if(dock.MayDockEnabled&&!OwnElement)PanelSettingPreviewScene.DrawDockOn(dockLayer,s,dock,ShowDockSize||SampleDock);
        PaintIsland(s);
        PaintNotifications(s);
        PaintExtras(s);
        if(NoIsland)island.Visibility=Visibility.Collapsed;
        _=Dispatcher.BeginInvoke(DispatcherPriority.Loaded,PlaceFrames);
    }

    // MayFinder capsules follow the island, so the page elements repaint with it.
    private void PaintExtras(Settings s)
    {
        extras.Children.Clear();
        Decorate?.Invoke(extras,s);
        if(CapsuleIsland)DrawCapsule(s);
        // The close-up shows the dock alone.
        if(ShowDockSize)for(int i=extras.Children.Count-1;i>=0;i--)extras.Children.RemoveAt(i);
        if(ShowDockSize)Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>DrawDockSize(s));
    }

    // Pages that are not about the island show it as the mockups do: a black capsule with a green dot.
    internal bool CapsuleIsland;
    // The theme preview stands the real closed island there itself.
    internal bool NoIsland;
    // MayDock's own close-up: the dock is outlined and labelled with its icon size.
    internal bool ShowDockSize;
    // Only the wallpaper and the page's own element, which may answer clicks: the Start preview of mockup v3-05.
    internal bool Bare
    {
        get=>bare;
        set{bare=value;extras.IsHitTestVisible=value;dockLayer.IsHitTestVisible=!value;if(card)IsHitTestVisible=value;}
    }
    private bool bare;
    // The page's own element answers clicks; the island stays, the dock steps aside.
    internal bool OwnElement
    {
        get=>ownElement;
        set{ownElement=value;extras.IsHitTestVisible=value;dockLayer.IsHitTestVisible=!value;if(card)IsHitTestVisible=value;}
    }
    private bool ownElement;
    internal bool SampleDock;
    // A tile's dock stands a little above the bottom edge, in units of the drawn screen.
    internal double DockLift{set=>dockLayer.RenderTransform=new TranslateTransform(0,-value);}
    internal IMayDockSurfaceSettings? DockSurface;

    private void DrawCapsule(Settings s)
    {
        island.Visibility=Visibility.Collapsed;
        var rect=IslandRect(s);
        double width=screenWidth>800?190:120,height=screenWidth>800?40:26;
        var dot=new Ellipse{Width=height*.32,Height=height*.32,Fill=UI.Brush("#46D47E"),HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,0,height*.35,0)};
        var capsule=new Border{Width=width,Height=height,CornerRadius=new(height/2),Background=Brushes.Black,Child=dot};
        Canvas.SetLeft(capsule,rect.Left+(rect.Width-width)/2);Canvas.SetTop(capsule,Math.Max(8,rect.Top+8));
        extras.Children.Add(capsule);
    }

    private void DrawDockSize(Settings s)
    {
        if(!ReferenceEquals(draft,s))return;
        int iconSize=(DockSurface??s).MayDockIconSize;
        // As in the mockup, one application icon carries the accent frame and the size above it.
        var icons=new System.Collections.Generic.List<Rect>();
        void Walk(DependencyObject parent)
        {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
            {
                var child=VisualTreeHelper.GetChild(parent,i);
                if(child is Image {IsVisible:true} image&&image.ActualWidth>=iconSize*.6)
                    icons.Add(image.TransformToAncestor(dockLayer).TransformBounds(new Rect(image.RenderSize)));
                else Walk(child);
            }
        }
        Walk(dockLayer);
        if(icons.Count==0)return;
        var icon=icons.OrderBy(r=>r.Left).ElementAt(System.Math.Min(1,icons.Count-1));
        var accent=SettingsTheme.NeutralAccent;
        var outline=new Border{Width=icon.Width+8,Height=icon.Height+8,CornerRadius=new(14),BorderBrush=accent,BorderThickness=new(2.5)};
        Canvas.SetLeft(outline,icon.Left-4);Canvas.SetTop(outline,icon.Top-4);
        var chip=new Border{Width=76,Height=22,CornerRadius=new(11),Background=UI.Brush("#D0141416"),
            Child=new TextBlock{Text=iconSize.ToString()+" "+Localization.Text("px"),FontSize=11,Foreground=accent,
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
        // The size sits just above the outlined icon, as in mockup v3-1.
        double top=icon.Top-4-chip.Height-6;
        if(icon.Top<chip.Height+8&&icon.Bottom+chip.Height+12<=screenHeight)top=icon.Bottom+8;
        Canvas.SetLeft(chip,Math.Clamp(icon.Left+(icon.Width-chip.Width)/2,4,screenWidth-chip.Width-4));
        Canvas.SetTop(chip,Math.Clamp(top,4,Math.Max(4,screenHeight-chip.Height-4)));
        extras.Children.Add(outline);extras.Children.Add(chip);
    }

    private Rect IslandRect(Settings s)
    {
        if(NoticeIslandRect is {} opened)return opened;
        var (width,height)=IslandSize(s,new IslandProfilePreview(s,false,assistantEnabled,islandCharacter),out _);
        return Placed(s,width,height);
    }

    private (double Width,double Height) IslandSize(Settings s,IslandProfilePreview presentation,out StackPanel? panel)
    {
        panel=null;
        double availableWidth=screenWidth-24,availableHeight=screenHeight-16;
        if(state=="hover")return (Math.Min(s.HoverWidth,availableWidth),Math.Min(s.HoverHeight,availableHeight));
        if(state=="open")
        {
            string? page=presentation.PanelPages.FirstOrDefault();
            double width=Math.Clamp(presentation.PanelWidth(page,availableWidth,s.PanelAutoHeight),1,screenWidth);
            panel=presentation.Panel(width,page,null,Wave);
            panel.Measure(new(panel.Width,double.PositiveInfinity));
            double height=s.PanelAutoHeight
                ?AdaptiveIslandLayout.Height(panel.DesiredSize.Height,IslandPanelPresentation.Frame(s.CompactLayout),s.PanelScale,availableHeight,s.Height)
                :Math.Min(availableHeight,Math.Max(s.Height,s.PanelMaxHeight));
            return (width,height);
        }
        return (Math.Clamp(s.Width,1,screenWidth),Math.Clamp(s.Height,1,screenHeight));
    }

    private static ActivityVisual Wave(double width,double height,bool slender)=>new(){Width=width,Height=height,WaveOnly=true,Slender=slender};

    private Rect Placed(Settings s,double width,double height)
    {
        var point=MonitorFollowPolicy.Place(s,new System.Drawing.Rectangle(0,0,(int)screenWidth,(int)screenHeight),1,
            (int)Math.Ceiling(width),(int)Math.Ceiling(height),false,(int)Math.Ceiling(width));
        return new(point.X,point.Y,width,height);
    }

    private void PaintIsland(Settings s)
    {
        var presentation=new IslandProfilePreview(s,false,assistantEnabled,islandCharacter);
        if(PaintNoticeIsland(s,presentation))return;
        bool closed=state=="closed";
        IslandProfilePreview.ApplySurface(surface,s,closed,s.DockEdge);
        surface.GlassLift=closed?0:1;
        var (width,height)=IslandSize(s,presentation,out var panel);
        var rect=Placed(s,width,height);
        surface.BeginUpdate();surface.Width=surface.SurfaceWidth=rect.Width;surface.Height=surface.SurfaceHeight=rect.Height;surface.EndUpdate();surface.Refresh();
        island.Width=content.Width=rect.Width;island.Height=content.Height=rect.Height;
        content.Clip=surface.Contour;
        content.Children.Clear();
        if(closed)
        {
            double expanded=presentation.PanelWidth(null,screenWidth-24,s.PanelAutoHeight);
            content.Children.Add(presentation.Closed(rect.Width,rect.Height,expanded,surface.Notch,Wave));
        }
        else if(state=="hover")
        {
            var hover=presentation.Hover(rect.Width,rect.Height,surface.Notch,true,presentation.HoverPages.FirstOrDefault(),null,Wave);
            Canvas.SetLeft(hover,Math.Max(0,(rect.Width-hover.Width)/2));
            content.Children.Add(hover);
        }
        else if(panel!=null)
        {
            panel.LayoutTransform=new ScaleTransform(s.PanelScale,s.PanelScale);
            var holder=new ContentControl{Content=panel,Width=Math.Max(1,rect.Width-2*s.PanelPadding),
                Height=Math.Max(1,rect.Height-IslandPanelPresentation.Frame(s.CompactLayout)),ClipToBounds=true};
            Canvas.SetLeft(holder,s.PanelPadding);Canvas.SetTop(holder,IslandPanelPresentation.Top(s.CompactLayout));
            content.Children.Add(holder);
        }
        island.Opacity=Accessibility.HighContrast?1:s.Opacity;
        Canvas.SetLeft(island,rect.X);Canvas.SetTop(island,rect.Y);
    }

    private void PaintNotifications(Settings s)
    {
        bool inIsland=showNotifications&&s.NotificationDelivery is "Notch" or "Both";
        bool inWindows=showNotifications&&s.NotificationDelivery is "Windows" or "Both";
        if(PaintNoticeToast(s))return;
        var rect=IslandRect(s);
        notice.Visibility=inIsland?Visibility.Visible:Visibility.Collapsed;
        toast.Visibility=inWindows?Visibility.Visible:Visibility.Collapsed;
        if(inIsland)
        {
            notice.Background=surface.Fill??Brushes.Black;
            notice.Child=Message("Timer finished",Brushes.White);
            notice.Width=Math.Max(rect.Width+90,320);
            Canvas.SetLeft(notice,rect.X+rect.Width/2-notice.Width/2);
            Canvas.SetTop(notice,s.DockEdge=="Bottom"?rect.Y-70:rect.Bottom+10);
        }
        if(inWindows)
        {
            toast.Background=UI.Brush("#F2202226");
            toast.BorderBrush=UI.Brush("#24FFFFFF");toast.BorderThickness=new(1);
            toast.Child=Message("Timer finished",Brushes.White);
            Canvas.SetLeft(toast,screenWidth-toast.Width-16);
            Canvas.SetTop(toast,screenHeight-170);
        }
    }

    private static FrameworkElement Message(string title,Brush ink)
    {
        var heading=new TextBlock{Text=Localization.Text(title),Foreground=ink,FontSize=14,FontWeight=FontWeights.SemiBold,FontFamily=SettingsTheme.Body};
        var detail=new TextBlock{Text="MayBi · 12:30",Foreground=ink,Opacity=.7,FontSize=12,FontFamily=SettingsTheme.Body,Margin=new(0,2,0,0)};
        return new StackPanel{Children={heading,detail}};
    }

    private Rect? Bounds(string part)
    {
        if(draft==null)return null;
        if(part==IslandPart)return IslandRect(draft);
        if(part!=DockPart||dockLayer.Children.Count==0)return null;
        if(DockRail() is {} rail)
            try{return rail.TransformToAncestor(dockLayer).TransformBounds(new Rect(rail.RenderSize));}
            catch(InvalidOperationException){}
        var bounds=VisualTreeHelper.GetDescendantBounds(dockLayer);
        return bounds.IsEmpty?null:bounds;
    }

    private Path? DockRail()
    {
        foreach(var child in dockLayer.Children)
            if(child is Canvas host&&AutomationProperties.GetAutomationId(host)=="MayDockSettingsRail")
                return host.Children.OfType<Path>().FirstOrDefault();
        return null;
    }

    private void PlaceFrames()
    {
        Place(selection,Bounds(selected));
        bool resize=editable&&selected==IslandPart&&state=="closed"&&draft!=null;
        leftHandle.Visibility=rightHandle.Visibility=resize?Visibility.Visible:Visibility.Collapsed;
        if(resize)
        {
            var rect=IslandRect(draft!);
            Canvas.SetLeft(leftHandle,rect.Left-leftHandle.Width/2);Canvas.SetTop(leftHandle,rect.Top+rect.Height/2-leftHandle.Height/2);
            Canvas.SetLeft(rightHandle,rect.Right-rightHandle.Width/2);Canvas.SetTop(rightHandle,rect.Top+rect.Height/2-rightHandle.Height/2);
        }
    }

    private void ShowHover(string? part)
    {
        if(dragging!=null)return;
        Place(hover,part==null||part==selected?null:Bounds(part));
    }

    private static void Place(Rectangle frame,Rect? bounds)
    {
        if(bounds is not {} rect){frame.Visibility=Visibility.Collapsed;return;}
        // Kept inside the screen so a frame around an edge-hugging island stays whole.
        const double gap=6;
        double left=Math.Max(2,rect.X-gap),top=Math.Max(2,rect.Y-gap);
        frame.Width=rect.Right+gap-left;frame.Height=rect.Bottom+gap-top;
        Canvas.SetLeft(frame,left);Canvas.SetTop(frame,top);
        frame.Visibility=Visibility.Visible;
    }

    private static Rectangle Frame(bool dashed)=>new()
    {
        Stroke=Accent,StrokeThickness=dashed?2:3,RadiusX=14,RadiusY=14,IsHitTestVisible=false,Visibility=Visibility.Collapsed,
        StrokeDashArray=dashed?new DoubleCollection{4,3}:null,Opacity=dashed?.85:1
    };

    private static Border Handle()=>new()
    {
        Width=12,Height=34,CornerRadius=new(6),Background=Accent,BorderBrush=UI.Brush("#0E1A24"),BorderThickness=new(1.5),
        Cursor=Cursors.SizeWE,Visibility=Visibility.Collapsed,ToolTip=Localization.Text("Island width")
    };

    private void Begin(UIElement source,string part,int side,MouseButtonEventArgs e)
    {
        if(draft==null)return;
        dragging=part;resizeSide=side;moved=false;dragStart=e.GetPosition(screen);
        dragOrigin=side!=0?draft.Width:0;
        source.CaptureMouse();
        e.Handled=true;
    }

    private void Drag(MouseEventArgs e)
    {
        if(dragging==null||draft is not {} s)return;
        var point=e.GetPosition(screen);
        var delta=point-dragStart;
        if(!moved&&Math.Abs(delta.X)+Math.Abs(delta.Y)<4)return;
        if(!moved)
        {
            moved=true;
            if(!editable)return;
            Changing?.Invoke();
            selected=dragging;Picked?.Invoke(dragging);
            if(dragging==DockPart)foreach(var target in edgeTargets)target.Visibility=Visibility.Visible;
            hover.Visibility=Visibility.Collapsed;
        }
        if(!editable)return;
        if(dragging==IslandPart&&resizeSide!=0)
            s.Width=Math.Round(Math.Clamp(dragOrigin+delta.X*2*resizeSide,Settings.ClosedWidthMin,Settings.ClosedWidthMax));
        else if(dragging==IslandPart)
        {
            var rect=IslandRect(s);
            bool vertical=s.DockEdge is "Left" or "Right";
            double value=vertical
                ?Math.Clamp((point.Y-rect.Height/2)/Math.Max(1,screenHeight-rect.Height)*100,0,100)
                :Math.Clamp((point.X-rect.Width/2)/Math.Max(1,screenWidth-rect.Width)*100,0,100);
            // The middle of the screen pulls the island in; Alt moves freely.
            bool snap=Math.Abs(value-50)<2.5&&(Keyboard.Modifiers&ModifierKeys.Alt)==0;
            value=snap?50:Math.Round(value);
            if(vertical)s.DockVertical=value;else s.Horizontal=value;
            ShowGuide(snap,vertical);
        }
        else
        {
            double left=point.X,right=screenWidth-point.X,top=point.Y,bottom=screenHeight-point.Y;
            double nearest=Math.Min(Math.Min(left,right),Math.Min(top,bottom));
            string edge=nearest==bottom?"Bottom":nearest==left?"Left":nearest==right?"Right":"Top";
            PaintEdgeTargets(edge);
            if(s.MayDockEdge==edge)return;
            s.MayDockEdge=edge;
        }
        if(dragging==DockPart)Paint(s);
        else{PaintIsland(s);PaintNotifications(s);PaintExtras(s);PlaceFrames();}
        Edited?.Invoke();
        e.Handled=true;
    }

    private void PaintEdgeTargets(string active)
    {
        const double band=96,margin=10;
        foreach(var target in edgeTargets)
        {
            string edge=(string)target.Tag;
            bool horizontal=edge is "Top" or "Bottom";
            target.Width=horizontal?screenWidth*.5:band;
            target.Height=horizontal?band:screenHeight*.5;
            Canvas.SetLeft(target,edge=="Left"?margin:edge=="Right"?screenWidth-band-margin:screenWidth*.25);
            Canvas.SetTop(target,edge=="Top"?margin:edge=="Bottom"?screenHeight-band-margin:screenHeight*.25);
            target.Opacity=edge==active?1:.35;
        }
    }

    private void End(UIElement source,MouseButtonEventArgs e)
    {
        if(dragging==null)return;
        string part=dragging;
        bool click=!moved;
        source.ReleaseMouseCapture();
        Finish();
        if(click){selected=part;PlaceFrames();Picked?.Invoke(part);}
        e.Handled=true;
    }

    private void ShowGuide(bool visible,bool horizontalLine)
    {
        guide.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
        if(!visible)return;
        guide.Width=horizontalLine?screenWidth:2;guide.Height=horizontalLine?2:screenHeight;
        Canvas.SetLeft(guide,horizontalLine?0:screenWidth/2-1);Canvas.SetTop(guide,horizontalLine?screenHeight/2-1:0);
    }

    // Arrow keys move the selected island (Shift: in larger steps) or send the dock to that edge.
    internal bool Nudge(Key key,bool large)
    {
        if(!editable||draft is not {} s)return false;
        if(selected==DockPart)
        {
            string? edge=key switch{Key.Left=>"Left",Key.Right=>"Right",Key.Up=>"Top",Key.Down=>"Bottom",_=>null};
            if(edge==null||edge==s.MayDockEdge)return false;
            Changing?.Invoke();s.MayDockEdge=edge;Paint(s);
        }
        else if(selected==IslandPart&&state=="closed")
        {
            bool vertical=s.DockEdge is "Left" or "Right";
            int step=large?5:1;
            int direction=vertical?key switch{Key.Up=>-1,Key.Down=>1,_=>0}:key switch{Key.Left=>-1,Key.Right=>1,_=>0};
            if(direction==0)return false;
            Changing?.Invoke();
            if(vertical)s.DockVertical=Math.Clamp(Math.Round(s.DockVertical)+direction*step,0,100);
            else s.Horizontal=Math.Clamp(Math.Round(s.Horizontal)+direction*step,0,100);
            PaintIsland(s);PaintNotifications(s);PaintExtras(s);PlaceFrames();
        }
        else return false;
        Edited?.Invoke();Settled?.Invoke();
        return true;
    }

    private void Finish()
    {
        guide.Visibility=Visibility.Collapsed;
        bool edited=editable&&moved;
        dragging=null;moved=false;
        if(edited)Settled?.Invoke();
        foreach(var target in edgeTargets)target.Visibility=Visibility.Collapsed;
        PlaceFrames();
    }
}
