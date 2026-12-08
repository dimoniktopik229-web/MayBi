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
    private readonly Button trigger;
    private readonly Grid faceHost=new(){Width=CornerStartVisual.FaceSize,Height=CornerStartVisual.FaceSize,IsHitTestVisible=false};
    private readonly ScaleTransform eyelid=new(1,1),leftEyelid=new(1,1);
    private readonly RotateTransform faceTilt=new(-9);
    private int hoverVisits;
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
    internal TextBox SearchBox=>search;
    internal int VisibleEntryCount=>visibleEntryCount;

    internal CornerStartWindow(App app,bool diagnostic=false)
    {
        this.app=app;this.diagnostic=diagnostic;visibilityCoordinator=VisibilityCoordinator.For(app);visibilityCoordinator.Changed+=VisibilityChanged;
        root.RenderTransform=visibilitySlide;visibilitySlide.Changed+=(_,_)=>RequestPaint();
        Title=Localization.Text("MayBi Start");WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true;Background=Brushes.Transparent;MayFinderGlass.Attach(this,0,()=>contour);ShowInTaskbar=false;ShowActivated=false;Topmost=true;
        Width=viewportWidth;Height=viewportHeight;FontSize=13;FontFamily=new("Segoe UI Variable Text, Segoe UI");
        root.Children.Add(skin);Content=root;
        // A bare presenter avoids the standard button hover fill covering the drop's shape.
        trigger=UI.CaptionButton("Open MayBi Start",()=>Open());trigger.Template=Presenter();trigger.Background=Brushes.Transparent;
        trigger.Margin=new(0);trigger.Padding=new(0);trigger.HorizontalContentAlignment=HorizontalAlignment.Stretch;trigger.VerticalContentAlignment=VerticalAlignment.Stretch;
        var eyes=CornerStartVisual.Eyes(Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White,faceTilt,eyelid,leftEyelid);
        faceHost.RenderTransform=faceSlide;faceHost.Children.Add(eyes);trigger.Content=faceHost;root.Children.Add(trigger);
        root.Children.Add(content);content.RenderTransform=contentSlide;
        if(!diagnostic){phonePresence=new PhoneLinkPresence();phonePresence.Changed+=PhoneChanged;}
        trigger.MouseEnter+=(_,_)=>Hover(true);trigger.MouseLeave+=(_,_)=>Hover(false);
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
    internal void Open(bool activate=true)
    {
        if(disposed || !app.Settings.StartMenuEnabled || !IsVisible)return;
        if(opened)return;StopExpedition();EnsureContent();app.InterruptPetReaction();opened=true;app.PetEvent(PetCue.Menu);
        previousWindow=activate?Native.GetForegroundWindow():IntPtr.Zero;
        RefreshGreeting();if(search.Text.Length>0)search.Clear();content.Visibility=Visibility.Visible;trigger.IsHitTestVisible=false;trigger.Focusable=false;phonePresence?.SetInteractive(true);SyncCompanion();QueueRecent();
        outside?.Dispose();outside=diagnostic?null:new OutsideClick(this,()=>Collapse(false),p=>contour.FillContains(p),additionalScreenArea:AdditionalArea);
        if(activate)Activate();
        content.CacheMode=Motion.Enabled?new BitmapCache():null;Animate(HoverProperty,0,100);Animate(ProgressProperty,1,360,completed:()=>{ReleaseContentMotionCache();if(opened && activate && powerFlyout==null)search.Focus();});
    }
    internal void Collapse()=>Collapse(true);
    private void Collapse(bool restoreFocus)
    {
        if(!opened)return;app.MayFinder?.HideStartPanel();HidePower(true);CancelSearchRequest();companionRequested=false;opened=false;phonePresence?.SetInteractive(false);SyncCompanion();outside?.Dispose();outside=null;content.IsHitTestVisible=false;
        if(searchPathMenu is {IsOpen:true} menu)menu.IsOpen=false;
        content.CacheMode=Motion.Enabled?new BitmapCache():null;Animate(ProgressProperty,0,240,completed:()=>{ReleaseContentMotionCache();if(!opened){content.Visibility=Visibility.Hidden;trigger.IsHitTestVisible=true;trigger.Focusable=true;}});
        // Only return focus when our own menu still owns it, never after the person switched apps.
        if(restoreFocus && hwnd!=IntPtr.Zero && (Native.GetForegroundWindow()==hwnd || phone?.IsActive==true) && previousWindow!=IntPtr.Zero && Native.IsWindowVisible(previousWindow))SetForegroundWindow(previousWindow);
        previousWindow=IntPtr.Zero;
    }
    private void Animate(DependencyProperty property,double value,double milliseconds,Action? completed=null)
    {
        if(animations.TryGetValue(property,out var active)&&active.Destination==value)return;
        double current=(double)GetValue(property);int generation=++animationGeneration;animations[property]=(value,generation);
        // Removing a clock exposes its base value synchronously. Preserve the
        // current shape first so native region callbacks never see the endpoint
        // followed by the beginning of the same animation.
        SetValue(property,current);BeginAnimation(property,null);
        if(!Motion.Enabled || Math.Abs(current-value)<.001){SetValue(property,value);animations.Remove(property);completed?.Invoke();return;}
        var animation=new DoubleAnimation(current,value,TimeSpan.FromMilliseconds(milliseconds)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.HoldEnd};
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
        if(opened || disposed)return;Animate(HoverProperty,enter?1:0,180);
        if(enter && Motion.Enabled)
        {
            int reaction=app.Settings.StartMenuPlayful?hoverVisits++%3:0;
            Blink(eyelid);
            if(reaction==1)Blink(leftEyelid);
            if(reaction==2)Tilt(faceTilt,-9);
        }
    }
    private void Paint()
    {
        if(disposed)return;if(diagnostic)PaintCount++;double p=Progress,h=(double)GetValue(HoverProperty);
        string corner=app.Settings.StartMenuCorner;
        var paintedContour=CornerStartVisual.Contour(new(viewportWidth,viewportHeight),p,h,corner);skin.Data=paintedContour;root.Clip=paintedContour;
        contour=paintedContour;
        if(visibilitySlide.Y!=0){contour=paintedContour.Clone();contour.Transform=new TranslateTransform(0,visibilitySlide.Y);contour.Freeze();}
        MayFinderGlass.Shape(this);
        CornerStartVisual.PlaceFace(faceHost,faceSlide,corner,p,h);if(expedition!=null)faceHost.Opacity=1-expeditionFaceBlend;
        content.Opacity=Math.Clamp((p-.45)/.55,0,1);contentSlide.Y=(CornerStartLayout.Top(corner)?-1:1)*14*(1-p);content.IsHitTestVisible=opened && p>.9;PositionCompanion();
    }
    internal void ApplySettings()
    {
        if(disposed)return;StopExpedition();app.Settings.NormalizeStartMenu();if(!app.Settings.StartMenuEnabled)Collapse(false);ApplyContentCorner();CornerStartVisual.Color(skin,MayFinderAppearance.Live);MayFinderAppearance.Apply(content);MayFinderGlass.Apply(this);
        ApplyEyeColor(faceHost);if(dropFace?.Content is DependencyObject headerEyes)ApplyEyeColor(headerEyes);
        screen=Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==app.Settings.StartMenuMonitor)??Forms.Screen.PrimaryScreen??Forms.Screen.AllScreens[0];
        double scale=Native.Scale(screen);var bounds=screen.WorkingArea;
        var size=CornerStartVisual.Viewport(new(bounds.X,bounds.Y,bounds.Width,bounds.Height),scale);viewportWidth=size.Width;viewportHeight=size.Height;
        Width=viewportWidth;Height=viewportHeight;positionScale=scale;workArea=new(bounds.X,bounds.Y,bounds.Width,bounds.Height);phoneFits=bounds.Width/scale>=viewportWidth+StartCompanionPanel.PanelWidth+StartCompanionPanel.Gap;Paint();ConfigureStartKeys();phonePresence?.Configure(app.Settings.StartMenuEnabled && app.Settings.StartMenuPhonePanel);SyncCompanion();
        PositionCompanion();
        if(ContentBuilt){RefreshSearchSettings();RefreshActions();if(opened)QueueRecent();}CheckVisibility();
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
        // A windowed game (or disabling Start) must hide immediately, even
        // if a previous auto-hide decision is still animating out.
        bool hardHide=game||!app.Settings.StartMenuEnabled;
        bool motionMustSettle=!Motion.Enabled&&VisibilityTransition.IsActive(visibilitySlide,TranslateTransform.YProperty);
        if(environmentVisible==visible&&!motionMustSettle&&(visible||!hardHide||!IsVisible))return;bool first=environmentVisible==null;environmentVisible=visible;int generation=++visibilityGeneration;
        if(visible)
        {
            if(!IsVisible)Show();
            if(first){visibilitySlide.Y=0;Paint();}
            else VisibilityTransition.Go(visibilitySlide,TranslateTransform.YProperty,0,app.Settings);
        }
        else
        {
            Collapse(false);phone?.Hide();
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
        if(disposed)return;StopExpedition();HidePower(true);disposed=true;if(powerTimer!=app.PowerTimer)powerTimer?.Dispose();phonePresence?.Dispose();startKeys?.Dispose();phone?.Close();CancelSearchRequest();searchLifetime.Cancel();searchLifetime.Dispose();outside?.Dispose();outside=null;
        visibilityGeneration++;visibilityCoordinator.Changed-=VisibilityChanged;visibilitySlide.BeginAnimation(TranslateTransform.YProperty,null);animations.Clear();
        BeginAnimation(CompanionProperty,null);BeginAnimation(ProgressProperty,null);BeginAnimation(HoverProperty,null);eyelid.BeginAnimation(ScaleTransform.ScaleYProperty,null);leftEyelid.BeginAnimation(ScaleTransform.ScaleYProperty,null);faceTilt.BeginAnimation(RotateTransform.AngleProperty,null);headerTilt.BeginAnimation(RotateTransform.AngleProperty,null);headerLid.BeginAnimation(ScaleTransform.ScaleYProperty,null);
        app.SettingsChanged-=ApplySettings;app.Updated-=Tick;Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplayChanged;
        source?.RemoveHook(Message);Close();
    }
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
}
