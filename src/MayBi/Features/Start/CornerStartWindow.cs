using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Forms=System.Windows.Forms;

namespace MayBi;

internal sealed partial class CornerStartWindow:StableWindow
{
    private readonly App app;
    private readonly VisibilityCoordinator visibilityCoordinator;
    private readonly TranslateTransform visibilitySlide=new();
    private bool? environmentVisible;
    private int visibilityGeneration;
    private readonly bool diagnostic;
    private readonly Grid root=new();
    private readonly Path skin=new(){Fill=Brushes.Black,StrokeThickness=1,IsHitTestVisible=false};
    private readonly Grid content=new(){Margin=CornerStartVisual.ContentMargin,Opacity=0,Visibility=Visibility.Hidden};
    internal const double SparkLaneWidth=68;
    internal const double SparkLaneHeight=70;
    private readonly Button trigger;
    private CornerStartSpark? spark;
    private bool sparkHovered;
    private double sparkLane;
    // With Spark beside it the pane keeps its lane; otherwise a gap parts it from the screen edge.
    private double Lane=>spark!=null&&sparkLane>0?sparkLane:CornerStartVisual.PaneGap;
    private double WindowWidth=>viewportWidth+Lane;
    private double WindowHeight=>viewportHeight+CornerStartVisual.PaneGap;
    private readonly Grid faceHost=new(){Width=CornerStartVisual.FaceSize,Height=CornerStartVisual.FaceSize,IsHitTestVisible=false};
    private readonly ScaleTransform eyelid=new(1,1),leftEyelid=new(1,1);
    private readonly RotateTransform faceTilt=new(-9);
    private readonly TranslateTransform faceSlide=new(),contentSlide=new();
    private readonly TextBox search=UI.Input("Search MayBi Start","","Search pinned apps and tools");
    private readonly StackPanel entries=new();
    private int visibleEntryCount;
    private readonly TextBlock empty=UI.Caption("Nothing found",12,UI.Muted);
    private readonly List<(string Name,string Icon,Action Open,bool User,Shortcut? Saved)> actions=new();
    private Forms.Screen screen=Forms.Screen.PrimaryScreen??Forms.Screen.AllScreens[0];
    private OutsideClick? outside;
    private HwndSource? source;
    private IntPtr hwnd,previousWindow;
    private Geometry contour=Geometry.Empty;
    private bool opened,disposed,positioning,initializingSource;
    private bool paintQueued;
    private readonly Dictionary<DependencyProperty,(double Destination,int Generation)> animations=new();
    private int animationGeneration;
    internal int PaintCount {get;private set;}
    private double viewportWidth=CornerStartVisual.MaximumViewport.Width,viewportHeight=CornerStartVisual.MaximumViewport.Height;
    private static readonly DependencyProperty ProgressProperty=DependencyProperty.Register("Progress",typeof(double),typeof(CornerStartWindow),new PropertyMetadata(0d,Changed));
    private static readonly DependencyProperty HoverProperty=DependencyProperty.Register("Hover",typeof(double),typeof(CornerStartWindow),new PropertyMetadata(0d,Changed));
    private static void Changed(DependencyObject sender,DependencyPropertyChangedEventArgs e)=>((CornerStartWindow)sender).RequestPaint();
    private double Progress=>(double)GetValue(ProgressProperty);
    internal bool IsOpen=>opened;
    internal double RevealProgress=>Progress;
    internal Geometry Contour=>contour;
    // The icon while it stands on the desk by itself.
    internal FrameworkElement? SetupFace=>trigger.Visibility==Visibility.Visible?faceHost:null;
    internal TextBox SearchBox=>search;
    internal int VisibleEntryCount=>visibleEntryCount;

    internal CornerStartWindow(App app,bool diagnostic=false)
    {
        this.app=app;this.diagnostic=diagnostic;visibilityCoordinator=VisibilityCoordinator.For(app);visibilityCoordinator.Changed+=VisibilityChanged;
        root.RenderTransform=visibilitySlide;visibilitySlide.Changed+=(_,_)=>RequestPaint();
        Title=Localization.Text("MayBi Start");WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true;Background=Brushes.Transparent;MayFinderGlass.Attach(this,0,()=>contour,scaleBackdropWithThemeOpacity:false);MayFinderGlass.Blur(this,app.Settings.StartBackdropBlur);ShowInTaskbar=false;ShowActivated=false;Topmost=true;
        Width=WindowWidth;Height=WindowHeight;FontSize=13;FontFamily=StartCards.Font;
        root.Children.Add(skin);Content=root;
        // A bare presenter avoids the standard button hover fill covering the drop's shape.
        trigger=UI.CaptionButton("Open MayBi Start",()=>{if(opened&&spark!=null)Collapse();else Open();});trigger.Template=Presenter();trigger.Background=Brushes.Transparent;
        trigger.Margin=new(0);trigger.Padding=new(0);trigger.HorizontalContentAlignment=HorizontalAlignment.Stretch;trigger.VerticalContentAlignment=VerticalAlignment.Stretch;
        faceHost.RenderTransform=faceSlide;trigger.Content=faceHost;root.Children.Add(trigger);
        RefreshTrigger();sparkLane=spark==null?0:SparkLaneWidth;Width=WindowWidth;
        root.Children.Add(content);content.RenderTransform=contentSlide;
        if(!diagnostic){phonePresence=new PhoneLinkPresence();phonePresence.Changed+=PhoneChanged;}
        trigger.MouseEnter+=(_,_)=>Hover(true);trigger.MouseLeave+=(_,_)=>Hover(false);
        PreviewTextInput+=(_,e)=>TypeIntoSearch(e);
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){if(searchPathMenu is {IsOpen:true} menu)menu.IsOpen=false;else if(powerFlyout!=null)HidePower();else Collapse();e.Handled=true;}};
        Deactivated+=(_,_)=>{CompanionDeactivated(this,EventArgs.Empty);};
        SourceInitialized+=(_,_)=>
        {
            hwnd=new WindowInteropHelper(this).Handle;Native.SetWindowLong(hwnd,-20,Native.GetWindowLong(hwnd,-20)|0x80);
            source=HwndSource.FromHwnd(hwnd);source?.AddHook(Message);initializingSource=true;try{ApplySettings();}finally{initializingSource=false;}
        };
        Closing+=(_,e)=>{if(!disposed && !app.Quitting){e.Cancel=true;Collapse();}};
        app.SettingsChanged+=ApplySettings;app.Updated+=Tick;Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplayChanged;
        Paint();
    }
    private static ControlTemplate Presenter()
    {
        var hitSurface=new FrameworkElementFactory(typeof(Border));hitSurface.SetValue(Border.BackgroundProperty,Brushes.Transparent);
        hitSurface.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        return new(typeof(Button)){VisualTree=hitSurface};
    }
    internal bool DropReceivesInput(Point point)
    {
        var hit=root.InputHitTest(point) as DependencyObject;
        for(var current=hit;current!=null;current=VisualTreeHelper.GetParent(current))if(current==trigger)return true;
        return false;
    }
    private void Run(Action action)
    {
        Collapse(false);
        // Release this window's activation before opening the destination. Never dispatch an action twice.
        Dispatcher.BeginInvoke(new Action(()=>{try{action();app.PetEvent(PetCue.AppLaunch);}catch(Exception ex){app.Store.Log(ex);app.Notify(Localization.Text("Could not open item"),ex.Message);}}));
    }
    // Building everything at the first press made the person wait for it, and the first search had no programs yet.
    // A few seconds after MayBi has started, when it has nothing else to do, both are got ready.
    private bool prepared;
    private bool searchWarm;
    private void PrepareQuietly()
    {
        if(prepared||diagnostic)return;prepared=true;
        var later=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.ApplicationIdle){Interval=TimeSpan.FromSeconds(5)};
        later.Tick+=(_,_)=>
        {
            // Not during a game: then the first press builds it, as before.
            if(!disposed&&!ContentBuilt&&visibilityCoordinator.Current.GameOn(screen))return;
            if(disposed||!app.Settings.StartMenuEnabled){later.Stop();return;}
            if(app.SetupMoves){later.Interval=TimeSpan.FromMilliseconds(700);return;}
            // In steps, so that none is long enough to be noticed.
            if(!ContentBuilt){EnsureContent();later.Interval=TimeSpan.FromSeconds(1);return;}
            if(!searchWarm){searchWarm=true;WarmSearch();return;}
            later.Stop();StartUniversalSearch.Warm();if(app.Settings.StartSearchApps)SharedAppCatalog.Current.Warm();
        };
        later.Start();
    }
    internal void Open(bool activate=true)
    {
        if(disposed || !app.Settings.StartMenuEnabled || !IsVisible)return;
        if(opened)return;
        if(app.Settings.StartKind=="Windows"){if(!diagnostic)_=WindowsStartShell.Show();return;}
        StopExpedition();EnsureContent();
        // The dock may have moved or grown since the last time.
        bool dock=FromIcon;if(dock){MeasureViewport();Paint();}
        app.InterruptPetReaction();opened=true;if(!diagnostic&&app.Settings.StartSearchApps){installedApps=SharedAppCatalog.Current.Known??installedApps;SharedAppCatalog.Current.Warm();}app.PetEvent(PetCue.Menu);
        previousWindow=activate?Native.GetForegroundWindow():IntPtr.Zero;
        RefreshGreeting();if(search.Text.Length>0)search.Clear();FinishResults();content.Visibility=Visibility.Visible;trigger.IsHitTestVisible=spark!=null;trigger.Focusable=false;UpdateSparkPose();phonePresence?.SetInteractive(true);SyncCompanion();QueueRecent();
        outside?.Dispose();outside=diagnostic?null:new OutsideClick(this,()=>{if(!startPinned&&!backgroundEditorActive&&startBackgroundMenu?.IsOpen!=true)Collapse(false);},p=>contour.FillContains(p),additionalScreenArea:AdditionalArea);
        // The first letters may come before the pane has finished growing, so the field waits for them from the start.
        if(activate){Activate();search.Focus();}
        if(FromDock){app.DesktopDock?.RefreshAfterAction();RaiseDockParts();}
        // The parts move inside the growing pane, so there the picture cannot be kept.
        content.CacheMode=Motion.Enabled&&!dock?new BitmapCache():null;MayFinderGlass.Moving(this,true);Animate(HoverProperty,0,100);Animate(ProgressProperty,1,dock?StartDockLayout.OpenMs:360,dock?new QuarticEase{EasingMode=EasingMode.EaseOut}:null,completed:()=>{MayFinderGlass.Moving(this,false);ReleaseContentMotionCache();if(opened && activate && powerFlyout==null && !content.IsKeyboardFocusWithin)search.Focus();});
    }
    internal void Collapse()=>Collapse(true);
    private void Collapse(bool restoreFocus)
    {
        if(!opened)return;app.MayFinder?.HideStartPanel();HidePower(true);CancelSearchRequest();companionRequested=false;opened=false;UpdateSparkPose();phonePresence?.SetInteractive(false);SyncCompanion();outside?.Dispose();outside=null;content.IsHitTestVisible=false;
        if(searchPathMenu is {IsOpen:true} menu)menu.IsOpen=false;
        if(startBackgroundMenu!=null)startBackgroundMenu.IsOpen=false;
        content.CacheMode=Motion.Enabled?new BitmapCache():null;MayFinderGlass.Moving(this,true);Animate(ProgressProperty,0,240,completed:()=>{MayFinderGlass.Moving(this,false);ReleaseContentMotionCache();if(!opened){content.Visibility=Visibility.Hidden;trigger.IsHitTestVisible=true;trigger.Focusable=true;}});
        // Only return focus when our own menu still owns it, never after the person switched apps.
        if(restoreFocus && hwnd!=IntPtr.Zero && (Native.GetForegroundWindow()==hwnd || phone?.IsActive==true) && previousWindow!=IntPtr.Zero && Native.IsWindowVisible(previousWindow))SetForegroundWindow(previousWindow);
        previousWindow=IntPtr.Zero;
        if(FromDock)app.DesktopDock?.RefreshAfterAction();
    }
    private void Animate(DependencyProperty property,double value,double milliseconds,EasingFunctionBase? ease=null,Action? completed=null)
    {
        if(animations.TryGetValue(property,out var active)&&active.Destination==value)return;
        double current=(double)GetValue(property);int generation=++animationGeneration;animations[property]=(value,generation);
        // Removing a clock exposes its base value synchronously. Preserve the
        // current shape first so native region callbacks never see the endpoint
        // followed by the beginning of the same animation.
        SetValue(property,current);BeginAnimation(property,null);
        if(!Motion.Enabled || Math.Abs(current-value)<.001){SetValue(property,value);animations.Remove(property);completed?.Invoke();return;}
        var animation=new DoubleAnimation(current,value,TimeSpan.FromMilliseconds(milliseconds)){EasingFunction=ease??new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.HoldEnd};
        StartMotion.Pace(animation);
        animation.Completed+=(_,_)=>
        {
            if(!animations.TryGetValue(property,out var running)||running.Generation!=generation)return;
            SetValue(property,value);BeginAnimation(property,null);animations.Remove(property);completed?.Invoke();
        };
        BeginAnimation(property,animation);
    }
    private void RequestPaint()
    {
        if(disposed)return;if(!Motion.Enabled){Paint();return;}if(paintQueued)return;paintQueued=true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Render,()=>{paintQueued=false;if(!disposed)Paint();});
    }
    internal void Hover(bool enter)
    {
        if(disposed)return;
        if(spark!=null){sparkHovered=enter;UpdateSparkPose();return;}
        if(opened)return;Animate(HoverProperty,enter?1:0,180);
        if(enter && Motion.Enabled)
        {
            if(faceHost.Children.OfType<FrameworkElement>().FirstOrDefault() is {} icon)CornerStartIcon.React(icon,app.Settings);
        }
    }
    private void RefreshTrigger()
    {
        bool useSpark=!FromIcon&&!StartDockLayout.IconHidden(app.Settings)&&app.Settings.StartMenuIconStyle==CornerStartIcon.SparkStyle;
        var icon=CornerStartIcon.Create(app.Settings,useSpark?CornerStartIcon.SparkSize:34,MayFinderAppearance.Ink);
        spark=icon as CornerStartSpark;
        sparkHovered=trigger.IsMouseOver&&spark!=null;
        faceHost.Children.Clear();faceHost.Children.Add(icon);
        faceHost.Width=useSpark?SparkLaneWidth:CornerStartVisual.FaceSize;
        faceHost.Height=useSpark?SparkLaneHeight:CornerStartVisual.FaceSize;
        trigger.Width=useSpark?SparkLaneWidth:double.NaN;
        trigger.Height=useSpark?SparkLaneHeight:double.NaN;
        trigger.IsHitTestVisible=useSpark||!opened;
        trigger.Focusable=!opened;
        UpdateSparkPose();
    }
    private void UpdateSparkPose()
        =>spark?.SetPose(opened,CornerStartLayout.Left(app.Settings.StartMenuCorner),sparkHovered&&IsVisible,
            Motion.Enabled&&!app.Settings.ReduceMotion);
    private static Geometry Offset(Geometry geometry,double x,double y)
    {
        if(x==0&&y==0)return geometry;
        var result=geometry.Clone();
        var translation=result.Transform.Value;
        translation.Translate(x,y);
        result.Transform=new MatrixTransform(translation);
        result.Freeze();
        return result;
    }
    private void Paint()
    {
        if(disposed)return;if(diagnostic)PaintCount++;double p=Progress,h=(double)GetValue(HoverProperty);
        if(FromIcon){PaintDock(p);return;}
        string corner=app.Settings.StartMenuCorner;
        bool left=CornerStartLayout.Left(corner),top=CornerStartLayout.Top(corner);
        var paintedContour=CornerStartVisual.Contour(new(viewportWidth,viewportHeight),p,h,corner);
        Geometry inputShape=paintedContour;
        // Closed, the drop sits in the very corner; opening, the pane leaves the screen edges by the gap.
        double gap=CornerStartVisual.PaneGap,down=gap*(top?p:1-p),across=spark!=null?left?Lane:0:gap*(left?p:1-p);
        var pane=Offset(paintedContour,across,down);
        skin.Data=pane;inputShape=pane;
        if(spark!=null)
        {
            var petBounds=new Rect(left?0:WindowWidth-SparkLaneWidth,top?0:WindowHeight-SparkLaneHeight,SparkLaneWidth,SparkLaneHeight);
            var combined=new GeometryGroup{FillRule=FillRule.Nonzero};
            combined.Children.Add(CornerStartSpark.HitContour(petBounds,left));
            if(p>0)combined.Children.Add(pane);
            combined.Freeze();
            inputShape=combined;
        }
        // Without an icon the closed corner takes no clicks.
        if(p<=0&&StartDockLayout.IconHidden(app.Settings))inputShape=new RectangleGeometry(new Rect(-20,-20,1,1));
        root.Clip=inputShape;
        contour=Offset(inputShape,0,visibilitySlide.Y);
        // The foreground HWND must keep both Spark and the menu. Only the pane receives backdrop glass.
        MayFinderGlass.SetMaterialContour(this,spark==null?contour:Offset(skin.Data,0,visibilitySlide.Y));
        // The collapsed launcher keeps only the selected icon's own artwork.
        // Keep the corner contour for hit testing and the reveal morph, while
        // fading both paint and native glass in as the icon fades out.
        skin.Opacity=Math.Clamp(p*5,0,1);MayFinderGlass.Opacity(this,skin.Opacity);
        MayFinderGlass.Shape(this);
        if(spark==null)CornerStartVisual.PlaceFace(faceHost,faceSlide,corner,p,h);
        else
        {
            faceHost.Opacity=expedition==null?1:1-expeditionFaceBlend;faceSlide.X=faceSlide.Y=0;
            faceHost.HorizontalAlignment=HorizontalAlignment.Center;
            faceHost.VerticalAlignment=VerticalAlignment.Center;
            spark.HorizontalAlignment=left?HorizontalAlignment.Left:HorizontalAlignment.Right;
        }
        content.Opacity=Math.Clamp((p-.45)/.55,0,1);
        if(startPhoto!=null)startPhoto.Opacity=content.Opacity;
        // Spark stays beside the pane, so the pane's contents reveal at their final vertical position.
        contentSlide.Y=spark!=null?0:(top?-1:1)*14*(1-p);
        content.IsHitTestVisible=opened && p>.9;
        PlaceResizeGrips(opened&&p>.99);
        PositionCompanion();
    }
    internal void ApplySettings()
    {
        if(disposed)return;StopExpedition();app.Settings.NormalizeStartMenu();DropSearchHints();ArrangeSections();if(!app.Settings.StartMenuEnabled)Collapse(false);ApplyContentCorner();CornerStartVisual.Color(skin,MayFinderAppearance.Live);MayFinderAppearance.Apply(content);StartLineIcons.Apply(content,MayFinderAppearance.Live);if(startHeader!=null)CornerStartVisual.DressHeader(startHeader,greeting,mood,MayFinderAppearance.Live);RefreshPinButton();phone?.Invalidate();if(dropFace!=null)dropFace.Visibility=app.Settings.StartShowGreeting?System.Windows.Visibility.Visible:System.Windows.Visibility.Hidden;if(opened)RenderEntries();if(startSearch is System.Windows.Controls.Border box){CornerStartVisual.DressSearch(box,search,MayFinderAppearance.Live);}MayFinderGlass.Blur(this,app.Settings.StartBackdropBlur);MayFinderGlass.Apply(this);
        RefreshTrigger();DressPlace();
        if(dropFace?.Content is DependencyObject headerEyes)ApplyEyeColor(headerEyes);
        MeasureViewport();
        Paint();ConfigureStartKeys();phonePresence?.Configure(app.Settings.StartMenuEnabled && app.Settings.StartMenuPhonePanel);SyncCompanion();
        PositionCompanion();
        if(ContentBuilt){RefreshSearchSettings();RefreshActions();RefreshStartBackground();RefreshPinButton();if(opened)QueueRecent();}CheckVisibility();
    }
    private void MeasureViewport()
    {
        if(FromIcon){MeasureDock();return;}
        screen=Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==app.Settings.StartMenuMonitor)??Forms.Screen.PrimaryScreen??Forms.Screen.AllScreens[0];
        double scale=Native.Scale(screen);var bounds=screen.WorkingArea;
        var size=CornerStartVisual.Viewport(new(bounds.X,bounds.Y,bounds.Width,bounds.Height),scale,app.Settings);
        double availableWidth=Math.Max(160,bounds.Width/scale);
        sparkLane=spark==null?0:Math.Clamp(availableWidth-160,0,SparkLaneWidth);
        viewportWidth=Math.Min(size.Width,availableWidth-Lane);viewportHeight=Math.Min(size.Height,Math.Max(160,bounds.Height/scale)-CornerStartVisual.PaneGap);
        bool left=CornerStartLayout.Left(app.Settings.StartMenuCorner),top=CornerStartLayout.Top(app.Settings.StartMenuCorner);
        content.Margin=new(left?Lane:0,top?CornerStartVisual.PaneGap:0,left?0:Lane,top?0:CornerStartVisual.PaneGap);
        if(startPhoto!=null)startPhoto.Margin=StartPhotoMargin;
        trigger.HorizontalAlignment=spark==null?HorizontalAlignment.Stretch:left?HorizontalAlignment.Left:HorizontalAlignment.Right;
        trigger.VerticalAlignment=spark==null?VerticalAlignment.Stretch:top?VerticalAlignment.Top:VerticalAlignment.Bottom;
        Width=WindowWidth;Height=WindowHeight;positionScale=scale;workArea=new(bounds.X,bounds.Y,bounds.Width,bounds.Height);
        phoneFits=availableWidth>=WindowWidth+StartCompanionPanel.PanelWidth+StartCompanionPanel.Gap;
    }
    private static void ApplyEyeColor(DependencyObject parent)
    {
        if(parent is Border {Width:5,Height:13} eye)eye.Background=MayFinderAppearance.Ink;
        foreach(var child in LogicalTreeHelper.GetChildren(parent))if(child is DependencyObject next)ApplyEyeColor(next);
    }
    private void Tick(){if((app.CurrentUpdate&RuntimeChange.Clock)!=0){CheckVisibility();ExpeditionTick();}}
    private void VisibilityChanged(VisibilitySnapshot snapshot){ConfigureStartKeys(snapshot);CheckVisibility();if(expedition!=null&&!ExpeditionSafe)StopExpedition();}
    private void CheckVisibility()
    {
        if(disposed || initializingSource)return;
        if(!diagnostic&&!visibilityCoordinator.IsDispatching){visibilityCoordinator.Request();return;}
        bool syntheticShared=diagnostic&&visibilityCoordinator.Current.Sequence>0;
        bool game=visibilityCoordinator.Current.GameOn(screen);
        // Fullscreen masking keeps the corner's transparent wake zone alive;
        // local Start auto-hide still applies to its existing nonfullscreen rule.
        bool managed=visibilityCoordinator.Current.FullscreenManaged&&visibilityCoordinator.Current.Monitor==screen.DeviceName;
        bool visible=app.Settings.StartMenuEnabled && !game && (managed || diagnostic&&!syntheticShared || !app.Settings.StartMenuAutoHide || !visibilityCoordinator.Current.Covers(screen,app.Settings.HideFullscreen,false));
        ShowSideHandle(visible);
        // A windowed game (or disabling Start) must hide immediately, even
        // if a previous auto-hide decision is still animating out.
        bool hardHide=game||!app.Settings.StartMenuEnabled;
        bool motionMustSettle=!Motion.Enabled&&VisibilityTransition.IsActive(visibilitySlide,TranslateTransform.YProperty);
        if(environmentVisible==visible&&!motionMustSettle&&(visible||!hardHide||!IsVisible))return;bool first=environmentVisible==null;environmentVisible=visible;int generation=++visibilityGeneration;
        if(visible)
        {
            if(!IsVisible){Show();UpdateSparkPose();PrepareQuietly();}
            if(first){visibilitySlide.Y=0;Paint();}
            else VisibilityTransition.Go(visibilitySlide,TranslateTransform.YProperty,0,app.Settings);
        }
        else
        {
            sparkHovered=false;Collapse(false);UpdateSparkPose();phone?.Hide();
            if(first||hardHide){VisibilityTransition.Cancel(visibilitySlide,TranslateTransform.YProperty);visibilitySlide.Y=0;Hide();return;}
            VisibilityTransition.Go(visibilitySlide,TranslateTransform.YProperty,CornerStartLayout.Top(app.Settings.StartMenuCorner)?-64:64,app.Settings,()=>{if(generation==visibilityGeneration&&!disposed&&environmentVisible==false)Hide();});
        }
    }
    private void DisplayChanged(object? sender,EventArgs e)=>Dispatcher.BeginInvoke(new Action(ApplySettings));
    private IntPtr Message(IntPtr handle,int message,IntPtr wparam,IntPtr lparam,ref bool handled)
    {
        if(message==0x84)
        {
            long packed=lparam.ToInt64();var local=PointFromScreen(new((short)(packed&0xffff),(short)((packed>>16)&0xffff)));
            if(!contour.FillContains(local)){handled=true;return new(-1);}
        }
        if(message==0x21 && !opened){handled=true;return new(3);}
        if((message==0x2E0 || message==0x1A && wparam.ToInt32()==0x2F) && !positioning)Dispatcher.BeginInvoke(new Action(ApplySettings));
        return IntPtr.Zero;
    }
    internal void DisposeMenu()
    {
        if(disposed)return;StopExpedition();HidePower(true);disposed=true;if(powerTimer!=app.PowerTimer)powerTimer?.Dispose();phonePresence?.Dispose();startKeys?.Dispose();phone?.Close();sideHandle?.Close();CancelSearchRequest();searchLifetime.Cancel();searchLifetime.Dispose();outside?.Dispose();outside=null;
        visibilityGeneration++;visibilityCoordinator.Changed-=VisibilityChanged;visibilitySlide.BeginAnimation(TranslateTransform.YProperty,null);animations.Clear();
        BeginAnimation(CompanionProperty,null);BeginAnimation(ProgressProperty,null);BeginAnimation(HoverProperty,null);eyelid.BeginAnimation(ScaleTransform.ScaleYProperty,null);leftEyelid.BeginAnimation(ScaleTransform.ScaleYProperty,null);faceTilt.BeginAnimation(RotateTransform.AngleProperty,null);headerTilt.BeginAnimation(RotateTransform.AngleProperty,null);headerLid.BeginAnimation(ScaleTransform.ScaleYProperty,null);
        app.SettingsChanged-=ApplySettings;app.Updated-=Tick;Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplayChanged;
        source?.RemoveHook(Message);Close();
    }
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
}
